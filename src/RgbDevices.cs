using System.Drawing;

namespace Svitac;

/// <summary>Spremljeni RGB uređaj drugih proizvođača (ASUS, MSI, Corsair, Razer). Spremljen = konfiguriran,
/// pa se pri pokretanju spaja samo on, bez skeniranja.</summary>
public sealed class RgbDeviceConfig
{
    /// <summary>Npr. "razer:1532:0226:0" ili "asus-smbus:4E".</summary>
    public string Id = "";
    /// <summary>"asus", "msi", "corsair" ili "razer".</summary>
    public string Brand = "";
    /// <summary>"asus-usb", "asus-smbus", "msi", "corsair", "razer".</summary>
    public string Kind = "";
    public string Name = "";
    public int Vid, Pid, Index;
    /// <summary>Adresa na SMBus-u (samo ASUS Aura na ploči ili memoriji), inače -1.</summary>
    public int Address = -1;
    public bool Enabled = true;
    /// <summary>Broj LED-ica po kanalu za ARGB izlaze koji to ne javljaju sami (0 = zadano).</summary>
    public int LedsPerChannel;
}

public sealed class RgbZone
{
    public string Name { get; init; }
    public int Leds { get; set; }
    public int Segments { get; set; }
}

/// <summary>
/// Zajednička osnova za RGB uređaje drugih proizvođača. Svaki uređaj ima svoju nit za slanje, pa spor uređaj
/// (npr. MSI ploča) ne usporava ostale. Boje dolaze kao virtualne zone (najviše 60 po zoni uređaja), a LED-ice između
/// dobivaju prijelaz, kao na ASRock izlazima.
/// </summary>
public abstract class RgbDevice
{
    public const int MaxSegmentsPerZone = 60;
    private readonly object _lock = new();
    private Color[] _wanted, _sent;
    private Thread _thread;
    private volatile bool _stop;
    private readonly AutoResetEvent _wake = new(false);
    private int _failures;
    private long _lastSend;
    private readonly object _gate = new();          // Open i Release ne smiju ići usporedo
    private long _retryAt;
    private int _retryMs = 15000;

    protected RgbDevice(RgbDeviceConfig cfg) { Config = cfg; }

    public RgbDeviceConfig Config { get; }
    public string LayoutId => "rgb:" + Config.Id;
    public string BrandName => RgbDeviceManager.BrandName(Config.Brand);
    public string DisplayName => string.IsNullOrWhiteSpace(Config.Name) ? Config.Id : Config.Name;
    public volatile bool Connected;
    public string Status { get; protected set; } = L.T("nije spojen");
    public List<RgbZone> Zones { get; } = new();
    public int TotalLeds => Zones.Sum(z => z.Leds);
    public int TotalSegments => Zones.Sum(z => z.Segments);
    /// <summary>Može li se broj LED-ica po kanalu mijenjati (ARGB izlazi koji ga ne javljaju).</summary>
    public virtual bool AdjustableLeds => false;
    /// <summary>Najkraći razmak između dva okvira (ms).</summary>
    protected virtual int MinFrameMs => 16;
    /// <summary>Ponovno slanje istog okvira (ms), za uređaje koji se bez poruka vrate na svoj način (0 = nikad).</summary>
    protected virtual int KeepAliveMs => 0;
    public event Action Changed;

    protected abstract void OpenCore();
    protected abstract void SendCore(Color[] leds);
    protected abstract void CloseCore(bool dark);
    /// <summary>Samo zatvori veze (uređaj nije spojen do kraja ili ne odgovara): ništa mu se više ne šalje.</summary>
    protected abstract void Abort();

    protected void Log(string msg) => Svitac.Log.Write(RgbDeviceManager.LogPrefix(Config.Brand) + ": " + msg);

    /// <summary>Smije li se nespojeni uređaj ponovno pokušati spojiti (razmak raste do 5 min, da log ne raste).</summary>
    public bool DueForRetry => Environment.TickCount64 >= Interlocked.Read(ref _retryAt);

    public void RetryNow()
    {
        Interlocked.Exchange(ref _retryAt, 0);
        _retryMs = 15000;
    }

    public bool Open()
    {
        lock (_gate) return OpenLocked();
    }

    private bool OpenLocked()
    {
        if (Connected) return true;
        try
        {
            Zones.Clear();
            OpenCore();
            foreach (var z in Zones) z.Segments = Math.Clamp(z.Leds, 0, MaxSegmentsPerZone);
            lock (_lock) { _wanted = new Color[TotalLeds]; _sent = null; }
            _failures = 0;
            _retryMs = 15000;
            Connected = true;
            Status = L.T("spojen") + " · " + string.Join(", ", Zones.Select(z => $"{z.Name} ({z.Leds})"));
            Log($"spojen {DisplayName}: " + string.Join(", ", Zones.Select(z => $"{z.Name} {z.Leds} LED")));
            _stop = false;
            _thread = new Thread(Loop) { IsBackground = true, Name = "RGB " + Config.Id };
            _thread.Start();
            Changed?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Log($"{DisplayName} se ne može spojiti: {ex.Message}");
            Status = L.T("nije spojen") + ": " + ex.Message;
            try { Abort(); } catch { }
            Interlocked.Exchange(ref _retryAt, Environment.TickCount64 + _retryMs);
            _retryMs = Math.Min(_retryMs * 2, 300000);
            return false;
        }
    }

    /// <summary>Boje virtualnih zona, redom zona (koliko je <see cref="TotalSegments"/>).</summary>
    public void SetSegments(Color[] segs)
    {
        lock (_lock)
        {
            if (!Connected || _wanted == null) return;
            int s = 0, led = 0;
            foreach (var z in Zones)
            {
                for (int i = 0; i < z.Leds && led < _wanted.Length; i++)
                {
                    Color col;
                    if (z.Segments <= 0 || s + z.Segments > segs.Length) col = Color.Black;
                    else if (z.Segments == 1) col = segs[s];
                    else
                    {
                        double pos = z.Leds <= 1 ? 0 : (double)i / (z.Leds - 1) * (z.Segments - 1);
                        int a = Math.Min((int)pos, z.Segments - 2);
                        col = Lerp(segs[s + a], segs[s + a + 1], pos - a);
                    }
                    _wanted[led++] = col;
                }
                s += z.Segments;
            }
        }
        _wake.Set();
    }

    public void SetAll(Color c) => SetSegments(Enumerable.Repeat(c, Math.Max(1, TotalSegments)).ToArray());

    private static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));

    private void Loop()
    {
        while (!_stop)
        {
            _wake.WaitOne(KeepAliveMs > 0 ? Math.Min(KeepAliveMs, 500) : 500);
            if (_stop) break;
            Color[] frame;
            lock (_lock)
            {
                if (_wanted == null) continue;
                bool same = _sent != null && _sent.SequenceEqual(_wanted);
                bool keep = KeepAliveMs > 0 && Environment.TickCount64 - _lastSend >= KeepAliveMs;
                if (same && !keep) continue;
                frame = (Color[])_wanted.Clone();
            }
            try
            {
                SendCore(frame);
                lock (_lock) _sent = frame;
                _lastSend = Environment.TickCount64;
                _failures = 0;
                Thread.Sleep(MinFrameMs);
            }
            catch (Exception ex)
            {
                if (++_failures >= 3)
                {
                    Log($"{DisplayName} ne odgovara, odspajam: {ex.Message}");
                    Connected = false;
                    Status = L.T("odspojen");
                    try { Abort(); } catch { }
                    _thread = null;
                    Changed?.Invoke();
                    return;
                }
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>Zaustavi slanje i uređaj ugasi (dark) ili ga vrati na njegov ugrađeni efekt.</summary>
    public void Release(bool dark)
    {
        lock (_gate) ReleaseLocked(dark);
    }

    private void ReleaseLocked(bool dark)
    {
        _stop = true;
        _wake.Set();
        var t = _thread;
        if (t != null && t != Thread.CurrentThread) t.Join(1000);
        _thread = null;
        if (!Connected) return;
        Connected = false;
        try
        {
            CloseCore(dark);
            Log($"{DisplayName} otpušten" + (dark ? " (ugašen)." : "."));
        }
        catch (Exception ex) { Log($"{DisplayName}: otpuštanje nije uspjelo: {ex.Message}"); }
        Status = L.T("isključen");
        Changed?.Invoke();
    }

    /// <summary>Pronađe HID sučelje spremljenog uređaja po VID/PID-u i rednom broju (samo popis sustava, bez upisa).</summary>
    protected HidDeviceInfo FindHid(Func<HidDeviceInfo, bool> suitable)
    {
        var list = HidEnumerator.Enumerate((ushort)Config.Vid)
            .Where(d => d.ProductId == Config.Pid && suitable(d)).OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0) throw new IOException(L.T("uređaj nije priključen"));
        return list[Math.Min(Config.Index, list.Count - 1)];
    }
}

/// <summary>Izvor skeniranja u modulu „Skeniranje novih uređaja“.</summary>
public sealed record RgbScanSource(string Id, string Brand, string Name, bool Smbus);

/// <summary>
/// Upravlja RGB uređajima drugih proizvođača. Pri pokretanju se spajaju SAMO spremljeni uređaji (zaštita: nema
/// skeniranja kad su uređaji već konfigurirani). Novi uređaji traže se samo iz modula u Postavkama, a ako za neku
/// uključenu marku nema nijednog spremljenog uređaja, pri pokretanju se jednom potraže njeni USB uređaji
/// (SMBus se nikad ne skenira sam).
/// </summary>
public sealed class RgbDeviceManager
{
    public static readonly RgbScanSource[] Sources =
    {
        new("asus-usb", "asus", "ASUS Aura (USB: ploča i ARGB headeri)", false),
        new("asus-smbus", "asus", "ASUS Aura (SMBus: ploča i memorija)", true),
        new("msi", "msi", "MSI Mystic Light (USB)", false),
        new("corsair", "corsair", "Corsair Lighting Node / Commander Pro (USB)", false),
        new("razer", "razer", "Razer Chroma (USB)", false),
    };

    public static readonly (string Id, string Name)[] Brands =
    {
        ("asus", "ASUS Aura"), ("msi", "MSI Mystic Light"), ("corsair", "Corsair"), ("razer", "Razer Chroma")
    };

    public static string BrandName(string brand) => Brands.FirstOrDefault(b => b.Id == brand).Name ?? brand;
    public static string LogPrefix(string brand) => brand switch { "asus" => "ASUS", "msi" => "MSI", "corsair" => "Corsair", "razer" => "Razer", _ => "RGB" };

    private readonly object _lock = new();
    private readonly List<RgbDevice> _devices = new();
    private HashSet<string> _brands = new();
    private int _ticks;
    private volatile bool _busy;
    public event Action Changed;

    public IReadOnlyList<RgbDevice> Devices { get { lock (_lock) return _devices.ToList(); } }
    public bool Busy => _busy;

    public static RgbDevice Create(RgbDeviceConfig c) => c.Kind switch
    {
        "asus-usb" => new AsusAuraUsb(c),
        "asus-smbus" => new AsusAuraSmbus(c),
        "msi" => new MsiMysticLight(c),
        "corsair" => new CorsairLightingNode(c),
        "razer" => new RazerChroma(c),
        _ => null
    };

    /// <summary>Učita spremljene uređaje i uključene marke (bez spajanja).</summary>
    public void Load(IEnumerable<RgbDeviceConfig> configs, IEnumerable<string> brands)
    {
        lock (_lock)
        {
            _brands = new HashSet<string>(brands ?? Array.Empty<string>());
            foreach (var c in configs ?? Array.Empty<RgbDeviceConfig>())
            {
                if (_devices.Any(d => d.Config.Id == c.Id)) continue;
                var d = Create(c);
                if (d == null) continue;
                d.Changed += () => Changed?.Invoke();
                _devices.Add(d);
            }
        }
    }

    public List<RgbDeviceConfig> SnapshotConfigs() { lock (_lock) return _devices.Select(d => d.Config).ToList(); }

    public bool BrandEnabled(string brand) { lock (_lock) return _brands.Contains(brand); }

    public void SetBrands(IEnumerable<string> brands)
    {
        HashSet<string> off;
        lock (_lock)
        {
            var now = new HashSet<string>(brands);
            off = new HashSet<string>(_brands.Where(b => !now.Contains(b)));
            _brands = now;
        }
        var toRelease = Devices.Where(d => off.Contains(d.Config.Brand)).ToList();
        if (toRelease.Count > 0) Task.Run(() => { foreach (var d in toRelease) d.Release(false); Changed?.Invoke(); });
        _ticks = 0;
        Changed?.Invoke();
    }

    private bool Wanted(RgbDevice d) => d.Config.Enabled && BrandEnabled(d.Config.Brand);

    /// <summary>
    /// Pri pokretanju: spoji spremljene uređaje. Skeniranje (samo USB) ide jedino za uključenu marku koja još nema
    /// nijednog spremljenog uređaja, i samo ako je to dopušteno postavkom.
    /// </summary>
    public void Start(bool scanUnconfigured)
    {
        var brandsToScan = Brands.Select(b => b.Id).Where(b => BrandEnabled(b) && Devices.All(d => d.Config.Brand != b)).ToList();
        Run(() =>
        {
            if (Devices.Count > 0) Svitac.Log.Write("RGB: spremljeni uređaji: " + string.Join(", ", Devices.Select(d => d.Config.Id)) + " – spajam samo njih, bez skeniranja.");
            ConnectWanted();
            if (scanUnconfigured && brandsToScan.Count > 0)
            {
                var src = Sources.Where(s => !s.Smbus && brandsToScan.Contains(s.Brand)).Select(s => s.Id).ToList();
                Svitac.Log.Write("RGB: uključene marke bez spremljenih uređaja (" + string.Join(", ", brandsToScan) + "), jednom tražim USB uređaje.");
                ScanCore(src);
            }
        });
    }

    /// <summary>Svakih ~3 s: svakih ~15 s pokušaj ponovno spojiti spremljene uređaje koji nisu spojeni.</summary>
    public void Tick()
    {
        if (_ticks++ % 5 != 0) return;
        if (!Devices.Any(d => Wanted(d) && !d.Connected && d.DueForRetry)) return;
        Run(ConnectWanted);
    }

    private void Run(Action a)
    {
        if (_busy) return;
        _busy = true;
        Task.Run(() =>
        {
            try { a(); }
            catch (Exception ex) { Svitac.Log.Write("RGB: " + ex.Message); }
            finally { _busy = false; Changed?.Invoke(); }
        });
    }

    private void ConnectWanted()
    {
        foreach (var d in Devices)
        {
            if (Wanted(d) && !d.Connected && d.DueForRetry) d.Open();
            else if (!Wanted(d) && d.Connected) d.Release(false);
        }
    }

    /// <summary>Skeniranje iz Postavki: traži samo odabrane izvore. Novi uređaji se spremaju i spajaju.
    /// Vraća opis rezultata.</summary>
    public Task<string> ScanAsync(IReadOnlyCollection<string> sources) => Task.Run(() =>
    {
        while (_busy) Thread.Sleep(50);
        _busy = true;
        try { return ScanCore(sources); }
        finally { _busy = false; Changed?.Invoke(); }
    });

    private string ScanCore(IEnumerable<string> sources)
    {
        var found = new List<RgbDeviceConfig>();
        var notes = new List<string>();
        foreach (var src in sources)
        {
            var s = Sources.FirstOrDefault(x => x.Id == src);
            if (s == null) continue;
            if (!BrandEnabled(s.Brand)) { notes.Add(L.F("{0}: podrška je isključena", BrandName(s.Brand))); continue; }
            try
            {
                var list = s.Id switch
                {
                    "asus-usb" => AsusAuraUsb.Detect(),
                    "asus-smbus" => AsusAuraSmbus.Detect(notes),
                    "msi" => MsiMysticLight.Detect(),
                    "corsair" => CorsairLightingNode.Detect(),
                    "razer" => RazerChroma.Detect(),
                    _ => new List<RgbDeviceConfig>()
                };
                Svitac.Log.Write($"RGB: skeniranje „{s.Name}“: " + (list.Count == 0 ? "ništa" : string.Join(", ", list.Select(c => c.Name + " [" + c.Id + "]"))));
                found.AddRange(list);
            }
            catch (Exception ex)
            {
                Svitac.Log.Write($"RGB: skeniranje „{s.Name}“ nije uspjelo: {ex.Message}");
                notes.Add(L.T(s.Name) + ": " + ex.Message);
            }
        }
        int added = 0;
        foreach (var c in found)
        {
            RgbDevice d;
            lock (_lock)
            {
                var old = _devices.FirstOrDefault(x => x.Config.Id == c.Id);
                if (old != null) { old.RetryNow(); continue; }
                d = Create(c);
                if (d == null) continue;
                d.Changed += () => Changed?.Invoke();
                _devices.Add(d);
            }
            added++;
            d.Open();
        }
        ConnectWanted();
        string res = found.Count == 0 ? L.T("Nije pronađen nijedan uređaj.")
            : L.F("Pronađeno uređaja: {0}, novih: {1}.", found.Count, added);
        if (notes.Count > 0) res += " " + string.Join(" · ", notes);
        return res;
    }

    /// <summary>Ukloni spremljeni uređaj (otpusti ga; ponovno ga može naći samo skeniranje).</summary>
    public void Forget(string id)
    {
        RgbDevice d;
        lock (_lock)
        {
            d = _devices.FirstOrDefault(x => x.Config.Id == id);
            if (d == null) return;
            _devices.Remove(d);
        }
        Task.Run(() => { d.Release(false); Changed?.Invoke(); });
    }

    /// <summary>Uključi ili isključi spremljeni uređaj.</summary>
    public void SetEnabled(string id, bool on)
    {
        var d = Devices.FirstOrDefault(x => x.Config.Id == id);
        if (d == null) return;
        d.Config.Enabled = on;
        d.RetryNow();
        if (!on) Task.Run(() => d.Release(false));
        else { _ticks = 0; Tick(); }
        Changed?.Invoke();
    }

    /// <summary>Novi broj LED-ica po kanalu: uređaj se ponovno spoji.</summary>
    public void SetLeds(string id, int leds)
    {
        var d = Devices.FirstOrDefault(x => x.Config.Id == id);
        if (d == null) return;
        d.Config.LedsPerChannel = leds;
        Task.Run(() => { d.Release(false); if (Wanted(d)) d.Open(); Changed?.Invoke(); });
    }

    public void SetFrame(string layoutId, Color[] segs)
    {
        foreach (var d in Devices) if (d.Connected && d.LayoutId == layoutId) { d.SetSegments(segs); return; }
    }

    public void SetAll(Color c)
    {
        foreach (var d in Devices) if (d.Connected) d.SetAll(c);
    }

    public void Release(bool dark)
    {
        var tasks = Devices.Where(d => d.Connected).Select(d => Task.Run(() => d.Release(dark))).ToArray();
        try { Task.WaitAll(tasks, 3000); } catch { }
    }
}

using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Svitac;

/// <summary>Spremljene postavke jednog WLED uređaja (u settings.json).</summary>
public sealed class WledDeviceConfig
{
    public string Id = "";          // MAC adresa (mala slova, bez dvotočki), ili adresa ako MAC nije poznat
    public string Host = "";        // zadnja poznata IP adresa ili ime
    public string Name = "";        // ime iz WLED-a
    public int Leds;                // zadnji poznati broj LED-ica
    public bool Enabled = true;     // SVITAC upravlja uređajem
    public bool Follow = true;      // true = prati efekte SVITCA (UDP u stvarnom vremenu), false = vlastiti efekt WLED-a
    public bool OffOnExit = true;   // pri izlazu (uz opću kvačicu „Pri izlazu ugasi LED-ice“) ugasi uređaj
    public int Points;              // točaka na slici i u efektima (0 = automatski, najviše 60)
    public bool UseSections;        // traka je položena u pravokutnik (npr. oko stola) i podijeljena u sekcije
    public List<WledSection> Sections = new();   // sekcije redom duž trake (od prve LED-ice)
}

/// <summary>Dio WLED trake koji leži uz jednu stranu pravokutnika (ili se preskače).</summary>
public sealed class WledSection
{
    public string Side = "top";     // "top", "right", "bottom", "left" ili "skip" (LED-ice koje ne svijetle, npr. kabel ili kut)
    public int Count;               // broj LED-ica u sekciji
    public bool Reverse;            // false = u smjeru kazaljke na satu (gore →, desno ↓, dolje ←, lijevo ↑), true = suprotno

    public WledSection Clone() => new() { Side = Side, Count = Count, Reverse = Reverse };
}

/// <summary>Jedna sekcija s izračunatim položajem: prva LED-ica, broj zona u efektima i mjesto uz stranu pravokutnika.</summary>
public readonly record struct WledSectionPlan(string Side, int Start, int Count, bool Reverse, int ZoneStart, int Zones, double Offset)
{
    public bool Lit => Side != "skip" && Zones > 0;

    /// <summary>Udaljenost (u LED-icama) od početka strane u smjeru kazaljke na satu za LED-icu k (može biti necijeli broj).</summary>
    public double Along(double k) => Reverse ? Offset + Count - k - 0.5 : Offset + k + 0.5;

    /// <summary>LED-ica (necijeli indeks unutar sekcije) koju predstavlja zona j.</summary>
    public double ZoneLed(int j) => Zones <= 1 || Count <= 1 ? (Count - 1) / 2.0 : (double)j * (Count - 1) / (Zones - 1);
}

/// <summary>
/// Raspored trake položene u pravokutnik: sekcije redom duž trake, zone u efektima po sekcijama i veličina
/// pravokutnika u LED-icama (širina = dulja od gornje i donje strane, visina = dulja od lijeve i desne).
/// </summary>
public sealed class WledRectPlan
{
    public WledSectionPlan[] Sections = Array.Empty<WledSectionPlan>();
    public int Zones;               // ukupno zona u efektima
    public int Covered;             // LED-ica obuhvaćenih sekcijama (uključujući preskočene)
    public double W, H;             // pravokutnik u LED-icama
    public string Key = "";         // potpis za usporedbu (promjena = nova slika)

    public static readonly string[] Sides = { "top", "right", "bottom", "left", "skip" };

    /// <summary>Točka na obodu pravokutnika (u LED-icama, od gornjeg lijevog kuta) za stranu i udaljenost u smjeru kazaljke.</summary>
    public (double X, double Y) Point(string side, double s) => side switch
    {
        "right" => (W, s),
        "bottom" => (W - s, H),
        "left" => (0, H - s),
        _ => (s, 0)
    };

    /// <summary>Izračunaj raspored. <paramref name="points"/> je željeni ukupan broj zona (dijeli se razmjerno broju LED-ica).</summary>
    public static WledRectPlan Build(IReadOnlyList<WledSection> sections, int leds, int points)
    {
        var plan = new WledRectPlan();
        if (sections == null || leds <= 0) return plan;
        var list = new List<(string Side, int Start, int Count, bool Reverse)>();
        int start = 0;
        foreach (var s in sections)
        {
            if (s == null || s.Count <= 0 || start >= leds) continue;
            int n = Math.Min(s.Count, leds - start);
            string side = Sides.Contains(s.Side) ? s.Side : "top";
            list.Add((side, start, n, s.Reverse));
            start += n;
        }
        plan.Covered = start;
        int lit = list.Where(x => x.Side != "skip").Sum(x => x.Count);
        if (lit == 0) return plan;
        points = Math.Max(points, 1);

        int Total(string side) => list.Where(x => x.Side == side).Sum(x => x.Count);
        double w = Math.Max(Total("top"), Total("bottom")), h = Math.Max(Total("left"), Total("right"));
        if (w <= 0) w = Math.Max(1, h * 1.6);
        if (h <= 0) h = Math.Max(1, w * 0.5);
        plan.W = w;
        plan.H = h;

        var cw = new Dictionary<string, double>();
        var ccw = new Dictionary<string, double>();
        var result = new List<WledSectionPlan>();
        int zone = 0;
        foreach (var (side, st, n, rev) in list)
        {
            int z = 0;
            double off = 0;
            if (side != "skip")
            {
                // zone razmjerno LED-icama, najmanje dvije (smjer prijelaza), najviše jedna po LED-ici
                z = Math.Clamp((int)Math.Round((double)points * n / lit), Math.Min(n, 2), n);
                double len = side is "top" or "bottom" ? w : h;
                if (!rev) { off = cw.GetValueOrDefault(side); cw[side] = off + n; }
                else { double used = ccw.GetValueOrDefault(side); off = len - used - n; ccw[side] = used + n; }
            }
            result.Add(new WledSectionPlan(side, st, n, rev, zone, z, off));
            zone += z;
        }
        plan.Sections = result.ToArray();
        plan.Zones = zone;
        plan.Key = $"{leds}/{points}:" + string.Join(",", list.Select(x => $"{x.Side[0]}{x.Count}{(x.Reverse ? "r" : "")}"));
        return plan;
    }
}

/// <summary>Stanje WLED-a kako ga javlja JSON API (/json/state).</summary>
public sealed class WledState
{
    public bool On;
    public int Bri = 128;
    public int Fx;
    public int Pal;
    public int Sx = 128;
    public int Ix = 128;
    public Color Color = Color.FromArgb(255, 0, 200, 255);
    public bool Live;               // WLED trenutno prikazuje podatke u stvarnom vremenu
    public int LiveOverride;        // „lor“: 1 ili 2 = WLED ignorira podatke u stvarnom vremenu
}

/// <summary>Jedan WLED uređaj na mreži.</summary>
public sealed class WledDevice
{
    public WledDeviceConfig Config { get; }
    public WledDevice(WledDeviceConfig cfg) { Config = cfg; }

    public string Id => Config.Id;
    public string LayoutId => "wled:" + Config.Id;
    public string DisplayName => string.IsNullOrWhiteSpace(Config.Name) ? Config.Host : Config.Name;
    public int LedCount => Config.Leds;
    /// <summary>Broj zona u efektima: svaka zona boji jednak dio trake (među zonama se boje prelijevaju).</summary>
    public int Points => LedCount <= 0 ? 0 : Math.Min(LedCount, Config.Points > 0 ? Math.Min(Config.Points, 300) : 60);

    private WledRectPlan _plan;
    private string _planSig;

    /// <summary>Raspored po sekcijama (traka u pravokutniku) ili null kad je traka ravna.</summary>
    public WledRectPlan Rect
    {
        get
        {
            var cfg = Config;
            var secs = cfg.Sections;
            if (!cfg.UseSections || secs == null || secs.Count == 0 || LedCount <= 0) return null;
            string sig = LedCount + "/" + Points + ":" + string.Join(",", secs.Select(s => s == null ? "" : s.Side + s.Count + (s.Reverse ? "r" : "")));
            if (sig != _planSig)
            {
                var p = WledRectPlan.Build(secs, LedCount, Points);
                _plan = p.Zones > 0 ? p : null;
                _planSig = sig;
                LoggedFirstFrame = false;
            }
            return _plan;
        }
    }

    /// <summary>Broj zona u efektima (po sekcijama ili za cijelu traku).</summary>
    public int Zones => Rect?.Zones ?? Points;

    public volatile bool Online;
    public string Version = "";
    public string Arch = "";
    public bool Rgbw;
    public int UdpPort = 21324;
    public int Failures;
    public DateTime LastRefresh;
    public WledState State = new();
    public string[] Effects = Array.Empty<string>();
    public string[] Palettes = Array.Empty<string>();
    /// <summary>SVITAC ga je ugasio zbog „sve ugašeno“ (ugašeni monitori, efekt Isključeno), pa ga mora i upaliti.</summary>
    public bool DarkenedByUs;

    // slanje u stvarnom vremenu
    internal readonly object FrameLock = new();
    internal Color[] Frame;
    internal bool FrameDirty;
    internal long LastSentMs;
    internal bool Streaming;
    internal IPEndPoint Endpoint;
    internal bool LoggedFirstFrame;
    // provjera sekcija (dijalog „Sekcije trake“): boje svih LED-ica koje se šalju umjesto efekata
    internal volatile byte[] TestRgb;
    internal volatile bool TestDirty;
    internal long TestSentMs;
}

/// <summary>
/// WLED (ESP8266/ESP32 kontroleri LED traka): otkrivanje na mreži (mDNS „_wled._tcp“ i sken podmreže),
/// upravljanje preko JSON API-ja (uključeno, svjetlina, boja, efekt, paleta) i slanje efekata SVITCA
/// u stvarnom vremenu preko UDP-a (protokol DNRGB na portu 21324). WLED se sam vraća na svoj efekt
/// 2 s nakon zadnjeg paketa, pa nakon rušenja programa traka ne ostane „zamrznuta“.
/// </summary>
public sealed class WledManager : IDisposable
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromMilliseconds(1500),
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    })
    { Timeout = TimeSpan.FromSeconds(4) };

    private const byte RealtimeTimeoutSec = 2;
    private const int MaxLedsPerPacket = 489;

    private readonly object _lock = new();
    private readonly List<WledDevice> _devices = new();
    private readonly UdpClient _udp = new(AddressFamily.InterNetwork);
    private readonly AutoResetEvent _wake = new(false);
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private Thread _thread;
    private volatile bool _stop;
    private volatile bool _discovering, _scanning;
    private DateTime _lastDiscover = DateTime.MinValue;
    private bool _udpErrorLogged;

    /// <summary>Uređaji su se promijenili (pronađen novi, spojen, odspojen, novo stanje). Poziva se s pozadinske niti.</summary>
    public event Action Changed;

    public volatile bool Enabled = true;
    public volatile bool AutoDiscover = true;
    public string Status { get; private set; } = "";
    public bool Busy => _discovering || _scanning;

    public IReadOnlyList<WledDevice> Devices { get { lock (_lock) return _devices.ToList(); } }

    public WledDevice Find(string id) { lock (_lock) return _devices.FirstOrDefault(d => d.Id == id); }

    /// <summary>Spremljene postavke svih uređaja (za settings.json).</summary>
    public List<WledDeviceConfig> SnapshotConfigs() { lock (_lock) return _devices.Select(d => d.Config).ToList(); }

    public void Load(IEnumerable<WledDeviceConfig> configs)
    {
        lock (_lock)
        {
            _devices.Clear();
            foreach (var c in configs ?? Enumerable.Empty<WledDeviceConfig>())
                if (c != null && !string.IsNullOrWhiteSpace(c.Id) && _devices.All(d => d.Id != c.Id))
                    _devices.Add(new WledDevice(c));
        }
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(SendLoop) { IsBackground = true, Name = "WLED", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
        if (Enabled) Task.Run(StartupAsync);
    }

    private async Task StartupAsync()
    {
        // najprije poznati uređaji (zadnja adresa), zatim mDNS za nove i one kojima se promijenila adresa
        await Task.WhenAll(Devices.Select(RefreshAsync));
        if (AutoDiscover) await DiscoverAsync();
    }

    private void Raise() { try { Changed?.Invoke(); } catch { } }

    // ================================================================= periodično (svake ~3 s s UI niti)

    public void Tick()
    {
        if (!Enabled || _stop) return;
        var now = DateTime.UtcNow;
        foreach (var d in Devices)
        {
            if (!d.Config.Enabled) continue;
            // spojeni svakih 10 s, nedostupni svakih 30 s
            var every = TimeSpan.FromSeconds(d.Online ? 10 : 30);
            if (now - d.LastRefresh < every) continue;
            d.LastRefresh = now;
            _ = Task.Run(() => RefreshAsync(d));
        }
        // nedostupan uređaj je možda dobio novu adresu: mDNS svake minute dok nešto nedostaje
        bool missing = Devices.Count == 0 || Devices.Any(d => d.Config.Enabled && !d.Online);
        if (AutoDiscover && missing && !_discovering && now - _lastDiscover > TimeSpan.FromSeconds(60))
            _ = Task.Run(DiscoverAsync);
    }

    // ================================================================= JSON API

    /// <summary>Adresa bez „http://“ i porta.</summary>
    private static string HostOnly(string host)
    {
        host = (host ?? "").Trim();
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host[7..];
        host = host.TrimEnd('/');
        int c = host.LastIndexOf(':');
        return c > 0 ? host[..c] : host;
    }

    private static string Url(string host, string path)
    {
        host = host.Trim();
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host[7..];
        host = host.TrimEnd('/');
        return "http://" + host + path;
    }

    private static async Task<JsonNode> GetJsonAsync(string host, string path, int timeoutMs)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        using var resp = await Http.GetAsync(Url(host, path), cts.Token).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) return null;
        string text = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
        return JsonNode.Parse(text);
    }

    private static async Task<JsonNode> PostStateAsync(string host, string json, int timeoutMs = 2000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var resp = await Http.PostAsync(Url(host, "/json/state"), content, cts.Token).ConfigureAwait(false);
        string text = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) throw new IOException($"HTTP {(int)resp.StatusCode}: {text}");
        try { return JsonNode.Parse(text); } catch { return null; }
    }

    /// <summary>Je li na adresi WLED? Vraća /json/info ili null.</summary>
    public static async Task<JsonNode> ProbeAsync(string host, int timeoutMs = 1500)
    {
        try
        {
            var info = await GetJsonAsync(host, "/json/info", timeoutMs).ConfigureAwait(false);
            if (info == null) return null;
            string brand = (string)info["brand"];
            bool looksLikeWled = string.Equals(brand, "WLED", StringComparison.OrdinalIgnoreCase)
                                 || (brand == null && info["ver"] != null && info["leds"]?["count"] != null);
            return looksLikeWled ? info : null;
        }
        catch
        {
            return null;
        }
    }

    private static int Int(JsonNode n, int fallback = 0)
    {
        try { return n == null ? fallback : n.GetValue<int>(); }
        catch
        {
            try { return n.GetValue<bool>() ? 1 : 0; } catch { return fallback; }
        }
    }

    private static bool Bool(JsonNode n, bool fallback = false)
    {
        try { return n == null ? fallback : n.GetValue<bool>(); } catch { return Int(n, fallback ? 1 : 0) != 0; }
    }

    /// <summary>Dodaj ili osvježi uređaj iz /json/info. Vraća uređaj i je li novi.</summary>
    private (WledDevice Dev, bool New) Upsert(JsonNode info, string host)
    {
        string mac = ((string)info["mac"] ?? "").Replace(":", "").Trim().ToLowerInvariant();
        string id = mac.Length >= 6 ? mac : host.Trim().ToLowerInvariant();
        // adresu koju javlja uređaj koristimo, osim kad je upisana s portom (npr. iza proxyja)
        string ip = (string)info["ip"];
        if (string.IsNullOrWhiteSpace(ip) || HostOnly(host) != host.Trim()) ip = host.Trim();
        bool isNew = false;
        WledDevice dev;
        lock (_lock)
        {
            dev = _devices.FirstOrDefault(d => d.Id == id)
                  ?? _devices.FirstOrDefault(d => string.Equals(d.Config.Host, host, StringComparison.OrdinalIgnoreCase) && d.Id == d.Config.Host.ToLowerInvariant());
            if (dev == null)
            {
                dev = new WledDevice(new WledDeviceConfig { Id = id });
                _devices.Add(dev);
                isNew = true;
            }
            dev.Config.Id = id;
            dev.Config.Host = ip;
        }
        ApplyInfo(dev, info);
        return (dev, isNew);
    }

    private static void ApplyInfo(WledDevice dev, JsonNode info)
    {
        string name = (string)info["name"];
        if (!string.IsNullOrWhiteSpace(name)) dev.Config.Name = name;
        int leds = Int(info["leds"]?["count"]);
        if (leds > 0) dev.Config.Leds = Math.Min(leds, 4096);
        dev.Version = (string)info["ver"] ?? "";
        dev.Arch = (string)info["arch"] ?? "";
        dev.Rgbw = Bool(info["leds"]?["rgbw"]);
        int port = Int(info["udpport"], 21324);
        dev.UdpPort = port > 0 && port < 65536 ? port : 21324;
        string h = HostOnly(dev.Config.Host);
        if (IPAddress.TryParse(h, out var addr)) dev.Endpoint = new IPEndPoint(addr, dev.UdpPort);
        else
        {
            try
            {
                var a = Dns.GetHostAddresses(h).FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork);
                dev.Endpoint = a != null ? new IPEndPoint(a, dev.UdpPort) : null;
            }
            catch { dev.Endpoint = null; }
        }
    }

    private static void ApplyState(WledDevice dev, JsonNode st)
    {
        if (st == null) return;
        var s = dev.State;
        s.On = Bool(st["on"], s.On);
        s.Bri = Int(st["bri"], s.Bri);
        s.LiveOverride = Int(st["lor"], 0);
        var seg = st["seg"] is JsonArray arr && arr.Count > 0 ? arr[Math.Clamp(Int(st["mainseg"]), 0, arr.Count - 1)] : null;
        if (seg != null)
        {
            s.Fx = Int(seg["fx"], s.Fx);
            s.Pal = Int(seg["pal"], s.Pal);
            s.Sx = Int(seg["sx"], s.Sx);
            s.Ix = Int(seg["ix"], s.Ix);
            if (seg["col"] is JsonArray cols && cols.Count > 0 && cols[0] is JsonArray c && c.Count >= 3)
                s.Color = Color.FromArgb(255, Math.Clamp(Int(c[0]), 0, 255), Math.Clamp(Int(c[1]), 0, 255), Math.Clamp(Int(c[2]), 0, 255));
        }
    }

    private static string[] Names(JsonNode n) =>
        n is JsonArray a ? a.Select(x => (string)x ?? "").ToArray() : Array.Empty<string>();

    /// <summary>Pročitaj stanje, podatke i (prvi put) popis efekata i paleta.</summary>
    public async Task RefreshAsync(WledDevice dev)
    {
        if (dev == null || string.IsNullOrWhiteSpace(dev.Config.Host)) return;
        dev.LastRefresh = DateTime.UtcNow;
        bool wasOnline = dev.Online;
        try
        {
            var all = await GetJsonAsync(dev.Config.Host, "/json", 2500).ConfigureAwait(false);
            if (all?["info"] == null) throw new IOException(L.T("odgovor nije WLED"));
            int oldLeds = dev.LedCount;
            ApplyInfo(dev, all["info"]);
            ApplyState(dev, all["state"]);
            dev.State.Live = Bool(all["info"]?["live"]);
            var fx = Names(all["effects"]);
            if (fx.Length > 0) dev.Effects = fx;
            var pal = Names(all["palettes"]);
            if (pal.Length > 0) dev.Palettes = pal;
            dev.Failures = 0;
            dev.Online = true;
            if (!wasOnline || oldLeds != dev.LedCount)
            {
                Log.Write($"WLED: spojen \"{dev.Config.Name}\" na {dev.Config.Host} (MAC {dev.Id}), {dev.LedCount} LED-ica{(dev.Rgbw ? " RGBW" : "")}, " +
                          $"verzija {dev.Version} {dev.Arch}, UDP port {dev.UdpPort}, uključen={dev.State.On}, svjetlina={dev.State.Bri}, efekt={dev.State.Fx}, " +
                          $"lor={dev.State.LiveOverride}, efekata {dev.Effects.Length}, paleta {dev.Palettes.Length}.");
                if (dev.State.LiveOverride != 0)
                    Log.Write($"WLED: \"{dev.Config.Name}\" ima uključeno „live override“ (lor={dev.State.LiveOverride}) i neće prikazivati efekte SVITCA dok se to ne isključi.");
                if (dev.Config.Enabled && dev.Config.Follow && Enabled) EnsureOnForStreaming(dev);
            }
            Raise();
        }
        catch (Exception ex)
        {
            dev.Failures++;
            // jedan izgubljeni odgovor na Wi-Fi-ju nije prekid; tek treći zaredom
            if (dev.Online && dev.Failures < 3) return;
            if (dev.Online || dev.Failures == 1 || dev.Failures % 20 == 0)
                Log.Write($"WLED: \"{dev.DisplayName}\" ({dev.Config.Host}) ne odgovara: {ex.Message}");
            dev.Online = false;
            dev.Streaming = false;
            if (wasOnline) Raise();
        }
    }

    /// <summary>Dodaj uređaj po adresi (ručni unos). Vraća poruku za sučelje.</summary>
    public async Task<string> AddByAddressAsync(string host)
    {
        host = (host ?? "").Trim();
        if (host.Length == 0) return Status = L.T("Upiši IP adresu ili ime uređaja.");
        var info = await ProbeAsync(host, 3000).ConfigureAwait(false);
        if (info == null)
        {
            Log.Write($"WLED: na adresi {host} nije pronađen WLED (/json/info ne odgovara).");
            Status = L.F("Na adresi {0} nije pronađen WLED.", host);
            Raise();
            return Status;
        }
        var (dev, isNew) = Upsert(info, host);
        Log.Write($"WLED: ručno dodan {host}: " + Trim(info.ToJsonString(), 400));
        await RefreshAsync(dev).ConfigureAwait(false);
        Status = isNew ? L.F("Dodan: {0}", dev.DisplayName) : L.F("Već postoji: {0}", dev.DisplayName);
        Raise();
        return Status;
    }

    private static string Trim(string s, int max) => s == null ? "" : s.Length <= max ? s : s[..max] + "…";

    public void Remove(WledDevice dev)
    {
        if (dev == null) return;
        StopLive(dev);
        lock (_lock) _devices.Remove(dev);
        Log.Write($"WLED: uklonjen \"{dev.DisplayName}\" ({dev.Config.Host}).");
        Raise();
    }

    // ================================================================= otkrivanje

    private static IEnumerable<(IPAddress Addr, IPAddress Mask)> LocalIPv4()
    {
        NetworkInterface[] nics;
        try { nics = NetworkInterface.GetAllNetworkInterfaces(); } catch { yield break; }
        foreach (var nic in nics)
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties props;
            try { props = nic.GetIPProperties(); } catch { continue; }
            foreach (var u in props.UnicastAddresses)
            {
                if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var b = u.Address.GetAddressBytes();
                if (b[0] == 169 && b[1] == 254) continue;   // APIPA, nema DHCP-a
                yield return (u.Address, u.IPv4Mask ?? IPAddress.Parse("255.255.255.0"));
            }
        }
    }

    private static byte[] MdnsQuery(params string[] names)
    {
        var q = new List<byte> { 0, 0, 0, 0, 0, (byte)names.Length, 0, 0, 0, 0, 0, 0 };
        foreach (var name in names)
        {
            foreach (var label in name.Split('.'))
            {
                var bytes = Encoding.ASCII.GetBytes(label);
                q.Add((byte)bytes.Length);
                q.AddRange(bytes);
            }
            q.Add(0);
            q.AddRange(new byte[] { 0x00, 0x0C, 0x80, 0x01 });   // PTR, IN, odgovor izravno (QU)
        }
        return q.ToArray();
    }

    private static bool Contains(byte[] hay, int len, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= len; i++)
        {
            int j = 0;
            while (j < needle.Length && char.ToLowerInvariant((char)hay[i + j]) == (char)needle[j]) j++;
            if (j == needle.Length) return true;
        }
        return false;
    }

    /// <summary>mDNS (Bonjour) upit za „_wled._tcp.local“ na svim mrežnim karticama, pa provjera svakog odgovora.</summary>
    public async Task<int> DiscoverAsync()
    {
        if (_discovering || !Enabled) return 0;
        _discovering = true;
        _lastDiscover = DateTime.UtcNow;
        Status = L.T("Tražim WLED uređaje (mDNS)…");
        Raise();
        int found = 0;
        var sockets = new List<UdpClient>();
        var senders = new List<UdpClient>();
        try
        {
            var group = IPAddress.Parse("224.0.0.251");
            var target = new IPEndPoint(group, 5353);
            var query = MdnsQuery("_wled._tcp.local");
            var local = LocalIPv4().ToList();
            var own = new HashSet<string>(local.Select(l => l.Addr.ToString()));
            var candidates = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>();
            var marker = Encoding.ASCII.GetBytes("_wled");

            // slušač na 5353 (odgovori poslani svima); Windowsov mDNS već drži port, pa uz ReuseAddress
            try
            {
                var l = new UdpClient(AddressFamily.InterNetwork);
                l.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                l.Client.Bind(new IPEndPoint(IPAddress.Any, 5353));
                foreach (var (addr, _) in local) { try { l.JoinMulticastGroup(group, addr); } catch { } }
                sockets.Add(l);
            }
            catch (Exception ex) { Log.Write("WLED: mDNS slušač na portu 5353 nije otvoren (" + ex.Message + "), čekam samo izravne odgovore."); }

            // po jedan pošiljatelj na svakoj kartici (izravni odgovori stižu na njegov port)
            foreach (var (addr, _) in local)
            {
                try
                {
                    var s = new UdpClient(new IPEndPoint(addr, 0));
                    s.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, addr.GetAddressBytes());
                    s.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
                    sockets.Add(s);
                    senders.Add(s);
                }
                catch (Exception ex) { Log.Write($"WLED: mDNS na {addr}: {ex.Message}"); }
            }

            using var cts = new CancellationTokenSource(3000);
            var receivers = sockets.Select(s => Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    UdpReceiveResult r;
                    try { r = await s.ReceiveAsync(cts.Token).ConfigureAwait(false); }
                    catch { break; }
                    var buf = r.Buffer;
                    if (buf.Length < 12 || (buf[2] & 0x80) == 0) continue;   // samo odgovori
                    string src = r.RemoteEndPoint.Address.ToString();
                    if (own.Contains(src)) continue;
                    if (Contains(buf, buf.Length, marker)) candidates.TryAdd(src, 0);
                }
            })).ToList();

            // upit tri puta (UDP se na Wi-Fi-ju zna izgubiti)
            for (int i = 0; i < 3 && !cts.IsCancellationRequested; i++)
            {
                foreach (var s in senders)
                    try { await s.SendAsync(query, query.Length, target).ConfigureAwait(false); } catch { }
                await Task.Delay(700).ConfigureAwait(false);
            }
            await Task.WhenAll(receivers).ConfigureAwait(false);

            Log.Write($"WLED: mDNS na {local.Count} kartica, odgovorilo {candidates.Count}: {string.Join(", ", candidates.Keys)}");
            found = await ProbeAllAsync(candidates.Keys.ToList()).ConfigureAwait(false);
            Status = found > 0 ? L.F("Pronađeno WLED uređaja: {0}", found) : L.T("mDNS nije pronašao WLED uređaje. Probaj „Skeniraj mrežu“ ili upiši adresu.");
        }
        catch (Exception ex)
        {
            Log.Write("WLED: mDNS greška: " + ex.Message);
            Status = L.T("Traženje nije uspjelo: ") + ex.Message;
        }
        finally
        {
            foreach (var s in sockets) { try { s.Dispose(); } catch { } }
            _discovering = false;
            Raise();
        }
        return found;
    }

    private async Task<int> ProbeAllAsync(List<string> hosts, int timeoutMs = 1500, int parallel = 16)
    {
        int found = 0;
        using var sem = new SemaphoreSlim(parallel);
        var tasks = hosts.Select(async h =>
        {
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_stop) return;
                var info = await ProbeAsync(h, timeoutMs).ConfigureAwait(false);
                if (info == null) return;
                Interlocked.Increment(ref found);
                var (dev, isNew) = Upsert(info, h);
                if (isNew) Log.Write($"WLED: pronađen novi uređaj {h}: " + Trim(info.ToJsonString(), 400));
                await RefreshAsync(dev).ConfigureAwait(false);
            }
            finally { sem.Release(); }
        });
        await Task.WhenAll(tasks).ConfigureAwait(false);
        return found;
    }

    /// <summary>Provjeri svaku adresu lokalne podmreže (najviše 1024 po kartici) – za mreže na kojima mDNS ne prolazi.</summary>
    public async Task<int> ScanAsync()
    {
        if (_scanning || !Enabled) return 0;
        _scanning = true;
        Status = L.T("Skeniram mrežu…");
        Raise();
        int found = 0;
        try
        {
            var hosts = new HashSet<string>();
            foreach (var (addr, mask) in LocalIPv4())
            {
                uint a = ToUint(addr), m = ToUint(mask);
                if (m < 0xFFFFFC00) m = 0xFFFFFF00;    // preveliku mrežu svedi na /24 oko vlastite adrese
                uint net = a & m, bcast = net | ~m;
                for (uint h = net + 1; h < bcast; h++) if (h != a) hosts.Add(FromUint(h).ToString());
            }
            Log.Write($"WLED: skeniram {hosts.Count} adresa.");
            found = await ProbeAllAsync(hosts.ToList(), 900, 64).ConfigureAwait(false);
            Log.Write($"WLED: sken gotov, pronađeno {found}.");
            Status = found > 0 ? L.F("Pronađeno WLED uređaja: {0}", found) : L.T("Na mreži nije pronađen nijedan WLED.");
        }
        catch (Exception ex)
        {
            Log.Write("WLED: sken greška: " + ex.Message);
            Status = L.T("Skeniranje nije uspjelo: ") + ex.Message;
        }
        finally
        {
            _scanning = false;
            Raise();
        }
        return found;
    }

    private static uint ToUint(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    private static IPAddress FromUint(uint v) => new(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });

    // ================================================================= upravljanje (JSON API)

    private void Send(WledDevice dev, string json, Action onOk = null)
    {
        if (dev == null || !dev.Online) return;
        Task.Run(async () =>
        {
            try
            {
                var st = await PostStateAsync(dev.Config.Host, json).ConfigureAwait(false);
                onOk?.Invoke();
                if (st != null && st["on"] != null) ApplyState(dev, st);
                Raise();
            }
            catch (Exception ex)
            {
                Log.Write($"WLED: \"{dev.DisplayName}\" odbio {json}: {ex.Message}");
            }
        });
    }

    public void SetOn(WledDevice dev, bool on) { dev.State.On = on; dev.DarkenedByUs = false; Send(dev, on ? "{\"on\":true}" : "{\"on\":false}"); }

    public void SetBrightness(WledDevice dev, int bri)
    {
        bri = Math.Clamp(bri, 1, 255);
        dev.State.Bri = bri;
        Send(dev, $"{{\"bri\":{bri}}}");
    }

    public void SetColor(WledDevice dev, Color c)
    {
        dev.State.Color = c;
        // boja vrijedi za sve odabrane segmente; efekt 0 (jedna boja) da se boja stvarno vidi
        Send(dev, $"{{\"on\":true,\"seg\":{{\"fx\":0,\"col\":[[{c.R},{c.G},{c.B}]]}}}}");
    }

    public void SetEffect(WledDevice dev, int fx) { dev.State.Fx = fx; Send(dev, $"{{\"on\":true,\"seg\":{{\"fx\":{fx}}}}}"); }
    public void SetPalette(WledDevice dev, int pal) { dev.State.Pal = pal; Send(dev, $"{{\"seg\":{{\"pal\":{pal}}}}}"); }
    public void SetSpeed(WledDevice dev, int sx) { dev.State.Sx = sx; Send(dev, $"{{\"seg\":{{\"sx\":{Math.Clamp(sx, 0, 255)}}}}}"); }
    public void SetIntensity(WledDevice dev, int ix) { dev.State.Ix = ix; Send(dev, $"{{\"seg\":{{\"ix\":{Math.Clamp(ix, 0, 255)}}}}}"); }

    /// <summary>Prati li uređaj efekte SVITCA ili vrti vlastiti efekt.</summary>
    public void SetFollow(WledDevice dev, bool follow)
    {
        dev.Config.Follow = follow;
        if (follow) EnsureOnForStreaming(dev);
        else StopLive(dev);
        Raise();
    }

    public void SetEnabled(WledDevice dev, bool enabled)
    {
        dev.Config.Enabled = enabled;
        if (!enabled) StopLive(dev);
        else _ = Task.Run(() => RefreshAsync(dev));
        Raise();
    }

    private void EnsureOnForStreaming(WledDevice dev)
    {
        // ugašen WLED ne prikazuje podatke u stvarnom vremenu
        if (!dev.State.On && !dev.DarkenedByUs) Send(dev, "{\"on\":true}");
    }

    /// <summary>Prestani slati efekte: WLED se odmah vraća na svoj efekt.</summary>
    private void StopLive(WledDevice dev)
    {
        lock (dev.FrameLock) { dev.Frame = null; dev.FrameDirty = false; }
        if (dev.Streaming) Send(dev, "{\"live\":false}");
        dev.Streaming = false;
    }

    /// <summary>„Sve ugašeno“ (ugašeni monitori, efekt Isključeno, tray): uređaji s vlastitim efektom se gase i poslije pale.</summary>
    public void ApplyDark(bool dark)
    {
        if (!Enabled) return;
        foreach (var d in Devices)
        {
            if (!d.Online || !d.Config.Enabled || d.Config.Follow) continue;
            if (dark && d.State.On)
            {
                d.DarkenedByUs = true;
                d.State.On = false;
                Send(d, "{\"on\":false}");
            }
            else if (!dark && d.DarkenedByUs)
            {
                d.DarkenedByUs = false;
                d.State.On = true;
                Send(d, "{\"on\":true}");
            }
        }
    }

    // ================================================================= efekti SVITCA u stvarnom vremenu (UDP)

    /// <summary>Iz petlje efekata: boje zona uređaja (redom duž trake). Šalje ih nit „WLED“.</summary>
    public void SetFrame(string layoutId, Color[] cols)
    {
        if (!Enabled) return;
        WledDevice dev;
        lock (_lock) dev = _devices.FirstOrDefault(d => d.LayoutId == layoutId);
        if (dev == null || !dev.Online || !dev.Config.Enabled || !dev.Config.Follow) return;
        lock (dev.FrameLock)
        {
            if (dev.Frame == null || dev.Frame.Length != cols.Length) dev.Frame = new Color[cols.Length];
            if (!dev.FrameDirty && dev.Frame.AsSpan().SequenceEqual(cols)) return;
            Array.Copy(cols, dev.Frame, cols.Length);
            dev.FrameDirty = true;
        }
        _wake.Set();
    }

    private void SendLoop()
    {
        while (!_stop)
        {
            _wake.WaitOne(100);
            if (_stop) break;
            if (!Enabled) continue;
            long now = _clock.ElapsedMilliseconds;
            WledDevice[] list;
            lock (_lock) list = _devices.ToArray();
            foreach (var d in list)
            {
                var test = d.TestRgb;
                if (test != null)
                {
                    if (!d.Online || d.Endpoint == null) continue;
                    if (!d.TestDirty && now - d.TestSentMs < 500) continue;
                    d.TestDirty = false;
                    d.TestSentMs = now;
                    SendRgb(d, test, 0, false, test: true);
                    continue;
                }
                if (!d.Online || !d.Config.Enabled || !d.Config.Follow || d.Endpoint == null) continue;
                Color[] frame = null;
                lock (d.FrameLock)
                {
                    if (d.Frame == null) continue;
                    // najviše ~60 okvira u sekundi; nepromijenjena slika ponovno svake sekunde (WLED inače nakon 2 s izlazi iz načina)
                    bool due = d.FrameDirty ? now - d.LastSentMs >= 15 : now - d.LastSentMs >= 1000;
                    if (!due) continue;
                    frame = (Color[])d.Frame.Clone();
                    d.FrameDirty = false;
                }
                d.LastSentMs = now;
                SendRealtime(d, frame);
            }
            // ako je neki okvir čekao zbog ograničenja brzine, probudi se uskoro
            Thread.Sleep(4);
        }
    }

    private void SendRealtime(WledDevice d, Color[] zones)
    {
        int n = d.LedCount;
        if (n <= 0 || zones.Length == 0) return;
        var rgb = new byte[n * 3];
        int pts = zones.Length;
        var rect = d.Rect;
        if (rect != null && rect.Zones == pts)
        {
            // traka u pravokutniku: svaka sekcija prelijeva svoje zone, preskočene LED-ice ostaju ugašene
            foreach (var s in rect.Sections)
            {
                if (!s.Lit) continue;
                for (int k = 0; k < s.Count; k++)
                {
                    int i = s.Start + k;
                    if (i >= n) break;
                    Color c;
                    if (s.Zones == 1 || s.Count == 1) c = zones[s.ZoneStart];
                    else
                    {
                        double pos = (double)k * (s.Zones - 1) / (s.Count - 1);
                        int a = (int)pos, b = Math.Min(a + 1, s.Zones - 1);
                        c = ColorUtil.Lerp(zones[s.ZoneStart + a], zones[s.ZoneStart + b], pos - a);
                    }
                    rgb[i * 3] = c.R;
                    rgb[i * 3 + 1] = c.G;
                    rgb[i * 3 + 2] = c.B;
                }
            }
        }
        else
        for (int i = 0; i < n; i++)
        {
            Color c;
            if (pts == 1 || n == 1) c = zones[0];
            else
            {
                double pos = (double)i * (pts - 1) / (n - 1);
                int a = (int)pos, b = Math.Min(a + 1, pts - 1);
                c = ColorUtil.Lerp(zones[a], zones[b], pos - a);
            }
            rgb[i * 3] = c.R;
            rgb[i * 3 + 1] = c.G;
            rgb[i * 3 + 2] = c.B;
        }
        SendRgb(d, rgb, pts, rect != null && rect.Zones == pts);
    }

    /// <summary>Pošalji boje svih LED-ica (n × RGB) u DNRGB paketima.</summary>
    private void SendRgb(WledDevice d, byte[] rgb, int pts, bool sections, bool test = false)
    {
        int n = rgb.Length / 3;
        try
        {
            // DNRGB: [4, timeout s, početni indeks (hi, lo), R, G, B, …], najviše 489 LED-ica po paketu
            for (int start = 0; start < n; start += MaxLedsPerPacket)
            {
                int count = Math.Min(MaxLedsPerPacket, n - start);
                var pkt = new byte[4 + count * 3];
                pkt[0] = 4;
                pkt[1] = RealtimeTimeoutSec;
                pkt[2] = (byte)(start >> 8);
                pkt[3] = (byte)start;
                Buffer.BlockCopy(rgb, start * 3, pkt, 4, count * 3);
                _udp.Send(pkt, pkt.Length, d.Endpoint);
            }
            if (!d.LoggedFirstFrame && !test)
            {
                d.LoggedFirstFrame = true;
                Log.Write($"WLED: \"{d.DisplayName}\" prima efekte SVITCA (UDP DNRGB na {d.Endpoint}, {n} LED-ica, {pts} zona{(sections ? $", sekcije {d.Rect?.Key}" : "")}, {(n + MaxLedsPerPacket - 1) / MaxLedsPerPacket} paketa po okviru).");
            }
            d.Streaming = true;
        }
        catch (Exception ex)
        {
            if (!_udpErrorLogged) Log.Write($"WLED: slanje na {d.Endpoint} nije uspjelo: {ex.Message}");
            _udpErrorLogged = true;
        }
    }

    /// <summary>
    /// Provjera sekcija: dok je <paramref name="rgb"/> zadan (n × RGB), uređaj prikazuje te boje umjesto efekata
    /// (i kad vrti vlastiti efekt). null = kraj provjere.
    /// </summary>
    public void ShowTest(WledDevice dev, byte[] rgb)
    {
        if (dev == null) return;
        bool was = dev.TestRgb != null;
        dev.TestRgb = rgb;
        dev.TestDirty = true;
        if (rgb != null)
        {
            if (!was) Log.Write($"WLED: \"{dev.DisplayName}\" provjera sekcija na traci uključena.");
            if (!dev.State.On) Send(dev, "{\"on\":true}");
            _wake.Set();
            return;
        }
        if (!was) return;
        Log.Write($"WLED: \"{dev.DisplayName}\" provjera sekcija na traci završena.");
        // vlastiti efekt: WLED se odmah vraća na njega; prati efekte: sljedeći okvir stiže sam
        if (!dev.Config.Follow || !dev.Config.Enabled) { Send(dev, "{\"live\":false}"); dev.Streaming = false; }
        else lock (dev.FrameLock) dev.FrameDirty = true;
        _wake.Set();
    }

    // ================================================================= izlaz

    /// <summary>Pri izlazu: prestani slati i, ako treba, ugasi uređaje. Čeka najviše ~2 s.</summary>
    public void Release(bool dark)
    {
        _stop = true;
        _wake.Set();
        _thread?.Join(500);
        if (!Enabled) return;
        var tasks = new List<Task>();
        foreach (var d in Devices)
        {
            if (!d.Online || !d.Config.Enabled) continue;
            bool off = dark && d.Config.OffOnExit;
            string json = off ? "{\"on\":false,\"live\":false}" : d.Config.Follow ? "{\"live\":false}" : null;
            if (d.DarkenedByUs && !off) json = "{\"on\":true,\"live\":false}";
            if (json == null) continue;
            string name = d.DisplayName;
            tasks.Add(Task.Run(async () =>
            {
                try { await PostStateAsync(d.Config.Host, json, 1800).ConfigureAwait(false); Log.Write($"WLED: izlaz, \"{name}\" ← {json}"); }
                catch (Exception ex) { Log.Write($"WLED: izlaz, \"{name}\" nije odgovorio: {ex.Message}"); }
            }));
        }
        try { Task.WaitAll(tasks.ToArray(), 2200); } catch { }
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        try { _udp.Dispose(); } catch { }
    }
}

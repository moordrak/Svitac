using LibreHardwareMonitor.Hardware;

namespace Svitac;

/// <summary>Jedan kanal ventilatora na matičnoj ploči (Super I/O): okretaji i snaga koju mu ploča trenutno daje.</summary>
public sealed class FanReading
{
    public string Id = "";        // npr. "/lpc/nct6796d/0/fan/0"
    public string Name = "";      // naziv iz LibreHardwareMonitora („Fan #1“, „CPU Fan“ …)
    public int Index;
    public float? Rpm;
    public float? Percent;        // trenutna snaga (PWM) u postocima, ako je čip daje
}

public sealed class TempReading
{
    public string Id = "";
    public string Group = "";     // „CPU“, „GPU“, „Ploča“
    public string Name = "";
    public float Value;
}

/// <summary>Stanje svih senzora u jednom trenutku (nepromjenjivo, smije se čitati iz bilo koje niti).</summary>
public sealed class FanSnapshot
{
    public string Chip = "";                  // npr. „Nuvoton NCT6796D“
    public string Board = "";                 // npr. „ASRock B760M Pro RS“
    public List<FanReading> Fans = new();
    public List<TempReading> Temps = new();
    public float? CpuTemp, GpuTemp;
    public DateTime Time = DateTime.Now;
    /// <summary>Kanal → snaga koju je SVITAC zadnja postavio (kanali kojima upravlja BIOS nisu ovdje).</summary>
    public Dictionary<int, float> Applied = new();
    public bool Critical;          // zaštita od pregrijavanja je aktivna
    public int TestChannel = -1;   // kanal koji se upravo testira
}

/// <summary>Što treba raditi s ventilatorima: nepromjenjiva slika postavki koju čita pozadinska nit.</summary>
public sealed class FanPlan
{
    public string ProfileId = "bios";
    public int Critical = 90;
    public Dictionary<int, (FanChannelSetup Setup, bool Pump)> Channels = new();
    private FanProfile _profile;

    public static FanPlan From(AppSettings s)
    {
        var prof = s.FanProfiles.FirstOrDefault(p => p.Id == s.ActiveFanProfile) ?? new FanProfile { Id = "bios" };
        var plan = new FanPlan { ProfileId = prof.Id, Critical = s.FanCriticalTemp, _profile = SettingsStore.Clone(prof) };
        foreach (var kv in s.FanChannels)
            if (int.TryParse(kv.Key, out int i)) plan.Channels[i] = (null, kv.Value?.Pump == true);
        return plan;
    }

    public FanChannelSetup SetupFor(int ch) => _profile?.Get(ch) ?? FanProfile.DefaultSetup("bios");
    public bool IsPump(int ch) => Channels.TryGetValue(ch, out var c) && c.Pump;

    public const int MinFan = 20, MinPump = 60;

    /// <summary>
    /// Ciljana snaga kanala u postocima ili null (kanalom upravlja BIOS).
    /// Bez očitanja temperature krivulja ide na 100 %, a nikad ispod minimuma (20 %, pumpa 60 %).
    /// </summary>
    public float? Target(int ch, float? cpu, float? gpu, out bool critical)
    {
        critical = false;
        var setup = SetupFor(ch);
        if (setup.Mode == FanMode.Bios) return null;
        float min = IsPump(ch) ? MinPump : MinFan;
        if (cpu >= Critical || gpu >= Critical + 5) { critical = true; return 100; }
        float pct;
        if (setup.Mode == FanMode.Fixed) pct = setup.Fixed;
        else
        {
            float? t = setup.Source switch
            {
                FanSource.Gpu => gpu,
                FanSource.Max => cpu is float a && gpu is float b ? Math.Max(a, b) : cpu ?? gpu,
                _ => cpu,
            };
            pct = t is float temp ? Interpolate(setup.Curve, temp) : 100;
        }
        return Math.Clamp(pct, min, 100);
    }

    public static float Interpolate(List<FanPoint> curve, float t)
    {
        if (curve == null || curve.Count == 0) return 100;
        var pts = curve.OrderBy(p => p.T).ToList();
        if (t <= pts[0].T) return pts[0].P;
        for (int i = 1; i < pts.Count; i++)
        {
            if (t <= pts[i].T)
            {
                var a = pts[i - 1];
                var b = pts[i];
                float k = b.T == a.T ? 1 : (t - a.T) / (b.T - a.T);
                return a.P + (b.P - a.P) * k;
            }
        }
        return pts[^1].P;
    }
}

/// <summary>
/// Ventilatori i temperature preko LibreHardwareMonitorLib (MPL-2.0). Do matične ploče (Super I/O) i procesora dolazi
/// preko drajvera PawnIO, pa program mora raditi kao administrator. Ova verzija samo čita: ništa ne upisuje u čip,
/// ventilatorima i dalje upravlja BIOS.
/// Sav pristup biblioteci ide iz jedne pozadinske niti (biblioteka nije sigurna za više niti).
/// </summary>
public sealed class FanMonitor : IDisposable
{
    private readonly object _lock = new();
    private Thread _thread;
    private volatile bool _stop;
    private volatile FanSnapshot _snap;
    private volatile string _status = "";

    /// <summary>Okida se iz pozadinske niti nakon svakog očitanja (oko svake 2 s).</summary>
    public event Action Changed;

    public bool IsRunning => _thread != null;
    public bool IsReady => _snap != null;
    public FanSnapshot Snapshot => _snap;
    public string Status => _status;
    public int IntervalMs { get; set; } = 2000;

    private volatile FanPlan _plan = new();
    private volatile bool _suspended;
    private int _testChannel = -1;
    private DateTime _testStart;
    // kanal → upravljanje; drži ga pozadinska nit, a pri rušenju programa koristi ga EmergencyRestore
    private Dictionary<int, IControlRef> _controls = new();
    private readonly Dictionary<int, float> _applied = new();
    private static volatile FanMonitor _current;

    /// <summary>Nove postavke (profil, krivulje, pumpe); primjenjuju se pri sljedećem očitanju.</summary>
    public void SetPlan(FanPlan plan) => _plan = plan ?? new FanPlan();

    /// <summary>Kanal na 4 s ide na 100 %, pa na 4 s na najmanju dopuštenu snagu, a zatim natrag na profil.</summary>
    public void TestChannel(int channel)
    {
        _testStart = DateTime.Now;
        _testChannel = channel;
    }

    /// <summary>Spavanje računala: ventilatori se vraćaju BIOS-u, a nakon buđenja SVITAC ih ponovno preuzme.</summary>
    public void Suspend(bool on) => _suspended = on;

    /// <summary>Pri rušenju programa: odmah vrati sve kanale BIOS-u (poziva se iz bilo koje niti).</summary>
    public static void EmergencyRestore()
    {
        var m = _current;
        if (m == null) return;
        foreach (var c in m._controls.Values.ToList())
        {
            try { c.Restore(); } catch { }
        }
        Log.Write("Ventilatori: hitni povratak upravljanja BIOS-u.");
    }

    public static string ReportPath => Path.Combine(SettingsStore.Folder, "ventilatori-izvjestaj.txt");

    public void Start()
    {
        lock (_lock)
        {
            if (_thread != null) return;
            _stop = false;
            _status = L.T("Spajam…");
            _thread = new Thread(Run) { IsBackground = true, Name = "SVITAC ventilatori" };
            _thread.Start();
        }
    }

    public void Stop()
    {
        Thread t;
        lock (_lock) { t = _thread; _stop = true; }
        if (t == null) return;
        if (!t.Join(5000)) Log.Write("Ventilatori: nit se nije zaustavila na vrijeme.");
        lock (_lock) { _thread = null; }
        _snap = null;
        _status = "";
        Changed?.Invoke();
    }

    public void Dispose() => Stop();

    // Run ne smije spominjati tipove iz biblioteke: ako se biblioteka ne može učitati, greška nastaje tek pri
    // pozivu RunCore i uhvati se ovdje, umjesto da sruši cijeli program iz pozadinske niti.
    private void Run()
    {
        try { RunCore(); }
        catch (Exception ex)
        {
            _status = L.T("Greška: ") + ex.Message;
            Log.Write("Ventilatori: " + ex);
            Changed?.Invoke();
        }
    }

    private void RunCore()
    {
        Computer pc = null;
        try
        {
            if (!PawnIoHost.IsElevated) { _status = L.T("Za ventilatore program mora raditi kao administrator."); return; }
            string err = PawnIoHost.Ensure();
            if (err != null) { _status = err; Log.Write("Ventilatori: " + err); return; }

            // samo ploča, procesor i grafička: memoriju (SMBus) drži SVITAC za RGB, a diskove i mrežu ne trebamo
            pc = new Computer { IsMotherboardEnabled = true, IsCpuEnabled = true, IsGpuEnabled = true };
            pc.Open();
            var first = Read(pc);
            LogInventory(pc, first);
            _controls = FindControls(pc);
            _current = this;
            Control(first);
            _snap = first;
            _status = first.Fans.Count > 0
                ? L.F("{0}: {1} ventilatora", string.IsNullOrEmpty(first.Chip) ? L.T("Ploča") : first.Chip, first.Fans.Count)
                : L.T("Ploča ne javlja ventilatore (vidi log.txt).");
            Changed?.Invoke();

            while (!_stop)
            {
                for (int waited = 0; waited < IntervalMs && !_stop; waited += 100) Thread.Sleep(100);
                if (_stop) break;
                try
                {
                    var snap = Read(pc);
                    Control(snap);
                    _snap = snap;
                    Changed?.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Write("Ventilatori: očitanje nije uspjelo: " + ex.Message);
                }
            }
        }
        catch (Exception ex)
        {
            _status = L.T("Greška: ") + ex.Message;
            Log.Write("Ventilatori: " + ex);
        }
        finally
        {
            RestoreAll("izlaz");
            _current = null;
            try { pc?.Close(); } catch (Exception ex) { Log.Write("Ventilatori: zatvaranje: " + ex.Message); }
            if (_stop) _status = "";
            Changed?.Invoke();
        }
    }

    private static IEnumerable<IHardware> All(IHardware hw)
    {
        yield return hw;
        foreach (var sub in hw.SubHardware)
            foreach (var h in All(sub)) yield return h;
    }

    private static FanSnapshot Read(Computer pc)
    {
        var s = new FanSnapshot();
        foreach (var top in pc.Hardware)
        {
            foreach (var hw in All(top))
            {
                hw.Update();
                if (hw.HardwareType == HardwareType.Motherboard) s.Board = hw.Name;
                bool superIo = hw.HardwareType == HardwareType.SuperIO;
                if (superIo && string.IsNullOrEmpty(s.Chip)) s.Chip = hw.Name;

                string group = hw.HardwareType switch
                {
                    HardwareType.Cpu => "CPU",
                    HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "GPU",
                    _ => L.T("Ploča"),
                };

                var controls = new Dictionary<int, float?>();
                if (superIo)
                    foreach (var c in hw.Sensors.Where(x => x.SensorType == SensorType.Control))
                        controls[c.Index] = c.Value;

                foreach (var sensor in hw.Sensors)
                {
                    if (superIo && sensor.SensorType == SensorType.Fan)
                    {
                        s.Fans.Add(new FanReading
                        {
                            Id = sensor.Identifier.ToString(),
                            Name = sensor.Name,
                            Index = sensor.Index,
                            Rpm = sensor.Value,
                            Percent = controls.TryGetValue(sensor.Index, out var pct) ? pct : null,
                        });
                    }
                    else if (sensor.SensorType == SensorType.Temperature && sensor.Value is float t && t > -50 && t < 150)
                    {
                        s.Temps.Add(new TempReading { Id = sensor.Identifier.ToString(), Group = group, Name = sensor.Name, Value = t });
                    }
                }
            }
        }

        s.Fans.Sort((a, b) => a.Index.CompareTo(b.Index));

        s.CpuTemp = PickTemp(s.Temps, "CPU", "Package", "Tctl", "Tdie", "Core (Tctl/Tdie)", "Core Average", "Core Max");
        s.GpuTemp = PickTemp(s.Temps, "GPU", "GPU Core", "GPU Hot Spot");
        return s;
    }

    private static float? PickTemp(List<TempReading> temps, string group, params string[] names)
    {
        var g = temps.Where(t => t.Group == group).ToList();
        foreach (var n in names)
        {
            var hit = g.FirstOrDefault(t => t.Name.Contains(n, StringComparison.OrdinalIgnoreCase));
            if (hit != null) return hit.Value;
        }
        return g.Count > 0 ? g.Max(t => t.Value) : null;
    }

    /// <summary>Prvo očitanje: popis svega u log.txt i puni izvještaj biblioteke u zasebnu datoteku (za sljedeći korak, upravljanje).</summary>
    private static void LogInventory(Computer pc, FanSnapshot s)
    {
        Log.Write($"Ventilatori: ploča „{s.Board}“, čip „{(string.IsNullOrEmpty(s.Chip) ? "nije pronađen" : s.Chip)}“, {s.Fans.Count} kanala, {s.Temps.Count} temperatura.");
        foreach (var top in pc.Hardware)
        {
            foreach (var hw in All(top))
            {
                Log.Write($"Ventilatori: [{hw.HardwareType}] {hw.Name} ({hw.Identifier})");
                foreach (var sensor in hw.Sensors.Where(x => x.SensorType is SensorType.Fan or SensorType.Control or SensorType.Temperature))
                {
                    string extra = "";
                    if (sensor.Control is IControl c)
                        extra = $"  · upravljanje: {c.ControlMode}, raspon {c.MinSoftwareValue}–{c.MaxSoftwareValue}";
                    Log.Write($"Ventilatori:    {sensor.SensorType,-11} #{sensor.Index} {sensor.Name} = {Fmt(sensor.Value)}{extra}  ({sensor.Identifier})");
                }
            }
        }
        try
        {
            var report = new System.Text.StringBuilder();
            foreach (var top in pc.Hardware)
            {
                report.AppendLine(top.GetReport());
                foreach (var sub in top.SubHardware) report.AppendLine(sub.GetReport());
            }
            File.WriteAllText(ReportPath, report.ToString());
            Log.Write("Ventilatori: puni izvještaj spremljen u " + ReportPath);
        }
        catch (Exception ex)
        {
            Log.Write("Ventilatori: izvještaj nije spremljen: " + ex.Message);
        }
    }

    /// <summary>Omotač oko IControl, da ostatak klase (i EmergencyRestore) ne ovisi o tipovima biblioteke.</summary>
    private sealed class IControlRef
    {
        private readonly IControl _c;
        public bool Owned;
        public IControlRef(IControl c) { _c = c; }
        public float Min => _c.MinSoftwareValue;
        public void Set(float pct) { _c.SetSoftware(Math.Clamp(pct, _c.MinSoftwareValue, _c.MaxSoftwareValue)); Owned = true; }
        public void Restore() { if (!Owned) return; _c.SetDefault(); Owned = false; }
    }

    private static Dictionary<int, IControlRef> FindControls(Computer pc)
    {
        var map = new Dictionary<int, IControlRef>();
        foreach (var top in pc.Hardware)
            foreach (var hw in All(top))
            {
                if (hw.HardwareType != HardwareType.SuperIO) continue;
                foreach (var sensor in hw.Sensors.Where(x => x.SensorType == SensorType.Control && x.Control != null))
                    map.TryAdd(sensor.Index, new IControlRef(sensor.Control));
                if (map.Count > 0) break;   // samo prvi Super I/O čip (kanali odgovaraju ventilatorima u Read)
            }
        return map;
    }

    private void RestoreAll(string why)
    {
        bool any = false;
        foreach (var kv in _controls)
        {
            if (!kv.Value.Owned) continue;
            try { kv.Value.Restore(); any = true; }
            catch (Exception ex) { Log.Write($"Ventilatori: kanal {kv.Key} nije vraćen BIOS-u: {ex.Message}"); }
        }
        _applied.Clear();
        if (any) Log.Write($"Ventilatori: upravljanje vraćeno BIOS-u ({why}).");
    }

    private bool _wasCritical;

    /// <summary>Jedan korak upravljanja: izračunaj snagu za svaki kanal i upiši je ako se promijenila.</summary>
    private void Control(FanSnapshot snap)
    {
        if (_suspended) { RestoreAll("spavanje"); return; }
        var plan = _plan;
        int test = _testChannel;
        double testAge = (DateTime.Now - _testStart).TotalSeconds;
        if (test >= 0 && testAge > 8) { _testChannel = test = -1; Log.Write("Ventilatori: test kanala završen."); }
        bool anyCritical = false;

        foreach (var (ch, ctl) in _controls)
        {
            float? target;
            if (ch == test)
                target = testAge < 4 ? 100 : plan.IsPump(ch) ? FanPlan.MinPump : FanPlan.MinFan;
            else
            {
                target = plan.Target(ch, snap.CpuTemp, snap.GpuTemp, out bool crit);
                anyCritical |= crit;
            }

            try
            {
                if (target is not float want)
                {
                    if (ctl.Owned) { ctl.Restore(); _applied.Remove(ch); Log.Write($"Ventilatori: kanal {ch} vraćen BIOS-u."); }
                    continue;
                }
                // gore odmah, dolje polako (najviše 4 % po očitanju), da ventilatori ne „pumpaju“
                if (_applied.TryGetValue(ch, out float last) && want < last && ch != test) want = Math.Max(want, last - 4);
                if (!_applied.TryGetValue(ch, out last) || Math.Abs(last - want) >= 1 || !ctl.Owned)
                {
                    if (!ctl.Owned) Log.Write($"Ventilatori: SVITAC preuzima kanal {ch} ({plan.ProfileId}).");
                    ctl.Set(want);
                    _applied[ch] = want;
                }
            }
            catch (Exception ex)
            {
                Log.Write($"Ventilatori: kanal {ch}: {ex.Message}");
            }
        }

        if (anyCritical != _wasCritical)
        {
            Log.Write(anyCritical
                ? $"Ventilatori: ZAŠTITA – CPU {Fmt(snap.CpuTemp)} °C, GPU {Fmt(snap.GpuTemp)} °C; ventilatori pod upravljanjem na 100 %."
                : "Ventilatori: temperatura je pala, zaštita isključena.");
            _wasCritical = anyCritical;
        }
        snap.Applied = new Dictionary<int, float>(_applied);
        snap.Critical = anyCritical;
        snap.TestChannel = test;
    }

    private static string Fmt(float? v) => v is float f ? f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "—";

    /// <summary>Podaci za snimke zaslona i pregled bez hardvera.</summary>
    public static FanSnapshot Demo()
    {
        var s = new FanSnapshot { Board = "ASRock B760M Pro RS", Chip = "Nuvoton NCT6796D", CpuTemp = 47, GpuTemp = 41 };
        (string n, float? rpm, float? pct)[] fans =
        {
            ("CPU Fan #1", 1184, 42), ("CPU Fan #2 / WP", 2310, 75), ("Chassis Fan #1", 862, 38),
            ("Chassis Fan #2", 871, 38), ("Chassis Fan #3", 0, 30), ("Chassis Fan #4", 0, 30),
        };
        for (int i = 0; i < fans.Length; i++)
            s.Fans.Add(new FanReading { Id = "/lpc/nct6796d/0/fan/" + i, Index = i, Name = fans[i].n, Rpm = fans[i].rpm, Percent = fans[i].pct });
        s.Temps.AddRange(new[]
        {
            new TempReading { Group = "CPU", Name = "CPU Package", Value = 47 },
            new TempReading { Group = "CPU", Name = "Core Max", Value = 52 },
            new TempReading { Group = "GPU", Name = "GPU Core", Value = 41 },
            new TempReading { Group = "GPU", Name = "GPU Hot Spot", Value = 49 },
            new TempReading { Group = L.T("Ploča"), Name = "Motherboard", Value = 34 },
            new TempReading { Group = L.T("Ploča"), Name = "CPU Socket", Value = 39 },
        });
        return s;
    }
}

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
                    _snap = Read(pc);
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

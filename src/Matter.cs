using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Svitac;

/// <summary>Jedan efekt koji se u Google Homeu pojavi kao zaseban prekidač (2.14.0+).</summary>
public sealed class MatterEffectConfig
{
    /// <summary>Naziv efekta (EffectType).</summary>
    public string Effect = "";
    /// <summary>Ime uređaja u Google Homeu („Hey Google, upali …“).</summary>
    public string Name = "";
    /// <summary>Paleta (Id) koja se primijeni na efekt kad se prekidač upali; prazno = efekt ostaje u svojim bojama (2.16.0+).</summary>
    public string Palette = "";

    /// <summary>Oznaka prekidača u mostu: „Matrix“ ili „Matrix@suma“.</summary>
    public string Key => string.IsNullOrEmpty(Palette) ? Effect : Effect + "@" + Palette;
}

/// <summary>Paleta boja koja se u Google Homeu pojavi kao zaseban prekidač: upaljena oboji efekt koji svijetli (2.16.0+).</summary>
public sealed class MatterPaletteConfig
{
    /// <summary>Id palete (ugrađene ili vlastite).</summary>
    public string Palette = "";
    /// <summary>Ime uređaja u Google Homeu.</summary>
    public string Name = "";
}

/// <summary>Stanje uparivanja koje javlja most.</summary>
public sealed record MatterPairing(bool Commissioned, string Qr, string Manual, string[] QrMatrix, int Fabrics);

/// <summary>
/// Matter most za Google Home (2.14.0+). Sam Matter protokol vrti pomoćni proces <c>svitac-matter.exe</c>
/// (matter.js u jednoj Node exe datoteci, ugrađen u SVITAC.exe i pri prvom pokretanju raspakiran u
/// %LOCALAPPDATA%\SVITAC\matter). SVITAC s njim razgovara preko stdin/stdout:
/// most javlja naredbe iz Google Homea (svjetlo, svjetlina, boja, efekt), a SVITAC mostu javlja svoje stanje,
/// da aplikacija Google Home pokazuje ono što stvarno svijetli. Sve se zapisuje u log.txt s oznakom „Matter:“.
/// </summary>
public sealed class MatterBridge : IDisposable
{
    public const string ResourceName = "svitac-matter.exe.br";
    public const string ExeName = "svitac-matter.exe";

    private readonly object _lock = new();
    private Process _proc;
    private bool _wanted, _disposed;
    private int _restarts;
    private DateTime _startedAt;
    private System.Threading.Timer _restartTimer;
    private string _lastState = "";
    private JsonObject _pendingState;

    /// <summary>Most radi i javio je da je spreman.</summary>
    public bool Running { get; private set; }
    /// <summary>Kratak opis stanja za sučelje.</summary>
    public string Status { get; private set; } = "";
    public bool StatusIsError { get; private set; }
    public MatterPairing Pairing { get; private set; }
    /// <summary>Mrežni adapteri koje most vidi (ime, IPv4, IPv6).</summary>
    public IReadOnlyList<(string Name, string[] Ipv4, string[] Ipv6)> Interfaces { get; private set; } = Array.Empty<(string, string[], string[])>();
    /// <summary>Putanja do raspakiranog mosta (za pravilo vatrozida).</summary>
    public string ExePath { get; private set; }

    /// <summary>Stanje mosta se promijenilo (bilo koja nit).</summary>
    public event Action Changed;
    /// <summary>Naredbe iz Google Homea (bilo koja nit).</summary>
    public event Action<bool> LightCommand;
    public event Action<int> LevelCommand;
    public event Action<Color> ColorCommand;
    public event Action<string, bool> EffectCommand;

    // ------------------------------------------------------------------ pokretanje i gašenje

    /// <summary>Pokreni (ili ponovno pokreni) most s ovim postavkama.</summary>
    public void Start(AppSettings s)
    {
        lock (_lock)
        {
            if (_disposed) return;
            StopLocked("ponovno pokretanje");
            _wanted = true;
            _restarts = 0;
            _lastState = "";
            StartLocked(s);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _wanted = false;
            StopLocked("isključeno");
            SetStatus(L.T("Isključeno."), false);
        }
        Changed?.Invoke();
    }

    private AppSettings _settings;

    private void StartLocked(AppSettings s)
    {
        _settings = s;
        Running = false;
        try
        {
            string exe = ExtractBridge();
            if (exe == null)
            {
                SetStatus(L.T("Ova verzija SVITCA nema ugrađen Matter most (izrada bez Node.js)."), true);
                Log.Write("Matter: most nije ugrađen u SVITAC.exe i nema ga ni pored exe datoteke");
                return;
            }
            ExePath = exe;
            KillOrphans(exe);

            string dir = Folder;
            Directory.CreateDirectory(dir);
            string cfgPath = Path.Combine(dir, "config.json");
            var cfg = new JsonObject
            {
                ["storagePath"] = Path.Combine(dir, "storage"),
                ["port"] = s.MatterPort,
                ["passcode"] = s.MatterPasscode,
                ["discriminator"] = s.MatterDiscriminator,
                ["vendorId"] = s.MatterVendorId,
                ["productId"] = s.MatterProductId,
                ["serial"] = s.MatterSerial,
                ["networkInterface"] = s.MatterInterface ?? "",
                ["lightName"] = string.IsNullOrWhiteSpace(s.MatterLightName) ? "Svitac" : s.MatterLightName.Trim(),
                ["softwareVersion"] = VersionNumber(),
                ["softwareVersionString"] = Application.ProductVersion.Split('+')[0],
                ["effects"] = new JsonArray(s.MatterEffects
                    .Where(e => Enum.TryParse<EffectType>(e.Effect, out _) && !string.IsNullOrWhiteSpace(e.Name)
                                && (string.IsNullOrEmpty(e.Palette) || Palettes.ColorsOf(e.Palette, s) != null))
                    .Select(e => (JsonNode)new JsonObject { ["id"] = e.Key, ["name"] = e.Name.Trim() }).ToArray()),
                ["palettes"] = new JsonArray(s.MatterPalettes
                    .Where(p => Palettes.ColorsOf(p.Palette, s) != null && !string.IsNullOrWhiteSpace(p.Name))
                    .Select(p => (JsonNode)new JsonObject { ["id"] = p.Palette, ["name"] = p.Name.Trim() }).ToArray()),
            };
            File.WriteAllText(cfgPath, cfg.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = dir,
            };
            psi.Environment["SVITAC_MATTER_CONFIG"] = cfgPath;
            if (s.MatterDebugLog) psi.Environment["SVITAC_MATTER_DEBUG"] = "1";
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) OnLine(p, e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) OnLog(e.Data); };
            p.Exited += (_, _) => OnExited(p);
            p.Start();
            p.StandardInput.AutoFlush = true;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _proc = p;
            _startedAt = DateTime.UtcNow;
            SetStatus(L.T("Pokrećem most…"), false);
            Log.Write($"Matter: most pokrenut (pid {p.Id}, port {s.MatterPort}, {s.MatterEffects.Count} efekata, {s.MatterPalettes.Count} paleta, VID 0x{s.MatterVendorId:X4}, PID 0x{s.MatterProductId:X4})");
        }
        catch (Exception ex)
        {
            SetStatus(L.F("Most se nije pokrenuo: {0}", ex.Message), true);
            Log.Write("Matter: pokretanje nije uspjelo: " + ex);
            ScheduleRestart();
        }
    }

    private void StopLocked(string why)
    {
        _restartTimer?.Dispose();
        _restartTimer = null;
        var p = _proc;
        _proc = null;
        Running = false;
        if (p == null) return;
        try
        {
            if (!p.HasExited)
            {
                // uredno: zatvaranje stdin-a mostu znači „ugasi se“ (zatvori Matter vezu i spremi stanje)
                try { p.StandardInput.WriteLine("{\"cmd\":\"quit\"}"); p.StandardInput.Close(); } catch { }
                if (!p.WaitForExit(3000)) p.Kill(true);
            }
            Log.Write("Matter: most zaustavljen (" + why + ")");
        }
        catch (Exception ex)
        {
            Log.Write("Matter: zaustavljanje: " + ex.Message);
        }
        finally
        {
            try { p.Dispose(); } catch { }
        }
    }

    private void OnExited(Process p)
    {
        lock (_lock)
        {
            if (p != _proc) return;   // namjerno zaustavljen
            int code = -1;
            try { code = p.ExitCode; } catch { }
            _proc = null;
            Running = false;
            Log.Write($"Matter: most je izašao (kod {code})");
            if (_wanted && !_disposed)
            {
                SetStatus(L.F("Most je stao (kod {0}); ponovno pokretanje…", code), true);
                ScheduleRestart();
            }
        }
        Changed?.Invoke();
    }

    private void ScheduleRestart()
    {
        if (!_wanted || _disposed) return;
        // ako je most radio barem 10 minuta, brojač kreće iznova
        if (DateTime.UtcNow - _startedAt > TimeSpan.FromMinutes(10)) _restarts = 0;
        int[] delays = { 3, 10, 30, 60, 300 };
        int delay = delays[Math.Min(_restarts, delays.Length - 1)];
        _restarts++;
        Log.Write($"Matter: ponovno pokretanje za {delay} s (pokušaj {_restarts})");
        _restartTimer?.Dispose();
        _restartTimer = new System.Threading.Timer(_ =>
        {
            lock (_lock)
            {
                if (!_wanted || _disposed || _proc != null) return;
                StartLocked(_settings);
            }
            Changed?.Invoke();
        }, null, delay * 1000, Timeout.Infinite);
    }

    /// <summary>Obriši uparivanja (sve kontrolere) i novi kod za uparivanje. Most se ponovno pokrene.</summary>
    public void ResetPairing(AppSettings s)
    {
        lock (_lock)
        {
            StopLocked("novo uparivanje");
            try
            {
                string st = Path.Combine(Folder, "storage");
                if (Directory.Exists(st)) Directory.Delete(st, true);
                Log.Write("Matter: spremljena uparivanja obrisana");
            }
            catch (Exception ex)
            {
                Log.Write("Matter: brisanje uparivanja nije uspjelo: " + ex.Message);
            }
            NewIdentity(s);
            Pairing = null;
            if (_wanted) StartLocked(s);
        }
        Changed?.Invoke();
    }

    /// <summary>Novi kod za uparivanje, diskriminator i serijski broj (pri prvom uključivanju ili brisanju uparivanja).</summary>
    public static void NewIdentity(AppSettings s)
    {
        s.MatterPasscode = RandomPasscode();
        s.MatterDiscriminator = RandomNumberGenerator.GetInt32(0, 4096);
        s.MatterSerial = "svitac-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
    }

    /// <summary>Matter zabranjuje lake kodove (00000000, 11111111, …, 12345678, 87654321).</summary>
    public static int RandomPasscode()
    {
        while (true)
        {
            int p = RandomNumberGenerator.GetInt32(1, 99999999);
            if (IsValidPasscode(p)) return p;
        }
    }

    public static bool IsValidPasscode(int p)
    {
        if (p <= 0 || p >= 99999999 || p == 12345678 || p == 87654321) return false;
        for (int d = 1; d <= 9; d++) if (p == d * 11111111) return false;
        return true;
    }

    // ------------------------------------------------------------------ poruke mosta

    private void OnLine(Process p, string line)
    {
        if (!line.StartsWith("@@")) { OnLog(line); return; }
        JsonNode msg;
        try { msg = JsonNode.Parse(line.AsSpan(2).ToString()); }
        catch { OnLog(line); return; }
        string ev = msg?["ev"]?.GetValue<string>() ?? "";
        try
        {
            switch (ev)
            {
                case "ready":
                    lock (_lock)
                    {
                        if (p != _proc) return;
                        Running = true;
                        _lastState = "";
                        SetStatus(L.T("Most radi."), false);
                    }
                    Log.Write("Matter: most spreman (" + (msg["effects"]?.AsArray().Count ?? 0) + " efekata)");
                    // stanje SVITCA odmah u most, da Google Home od početka pokazuje pravo stanje
                    JsonObject pending;
                    lock (_lock) pending = _pendingState;
                    if (pending != null) SendState(pending);
                    break;
                case "pairing":
                {
                    var m = msg["qrMatrix"]?.AsArray().Select(n => n.GetValue<string>()).ToArray() ?? Array.Empty<string>();
                    var np = new MatterPairing(
                        msg["commissioned"]?.GetValue<bool>() ?? false,
                        msg["qr"]?.GetValue<string>() ?? "",
                        msg["manual"]?.GetValue<string>() ?? "",
                        m,
                        msg["fabrics"]?.AsArray().Count ?? 0);
                    var old = Pairing;
                    Pairing = np;
                    if (old == null || old.Commissioned != np.Commissioned || old.Fabrics != np.Fabrics)
                    {
                        var labels = msg["fabrics"]?.AsArray().Select(f => $"{f?["label"]} (VID 0x{(f?["vendorId"]?.GetValue<int>() ?? 0):X4})") ?? Enumerable.Empty<string>();
                        Log.Write(np.Commissioned
                            ? $"Matter: uparen s {np.Fabrics} kontrolera: {string.Join(", ", labels)}"
                            : $"Matter: čeka uparivanje, ručni kod {FormatManual(np.Manual)}");
                    }
                    break;
                }
                case "light":
                {
                    bool on = msg["on"]?.GetValue<bool>() ?? true;
                    Log.Write("Matter: Google Home → svjetlo " + (on ? "upali" : "ugasi"));
                    LightCommand?.Invoke(on);
                    break;
                }
                case "level":
                {
                    int v = msg["value"]?.GetValue<int>() ?? 254;
                    Log.Write($"Matter: Google Home → svjetlina {v}/254");
                    LevelCommand?.Invoke(v);
                    break;
                }
                case "color":
                {
                    var c = Color.FromArgb(msg["r"]?.GetValue<int>() ?? 255, msg["g"]?.GetValue<int>() ?? 255, msg["b"]?.GetValue<int>() ?? 255);
                    string mode = msg["mode"]?.GetValue<string>() ?? "";
                    Log.Write($"Matter: Google Home → boja {ColorUtil.ToHex(c)} ({mode}{(mode == "ct" ? ", " + msg["mireds"] + " mired" : "")})");
                    ColorCommand?.Invoke(c);
                    break;
                }
                case "effect":
                {
                    string id = msg["id"]?.GetValue<string>() ?? "";
                    bool on = msg["on"]?.GetValue<bool>() ?? true;
                    Log.Write($"Matter: Google Home → {(id.StartsWith("pal:") ? "paleta " + id[4..] : "efekt " + id)} {(on ? "upali" : "ugasi")}");
                    EffectCommand?.Invoke(id, on);
                    break;
                }
                case "interfaces":
                {
                    var list = msg["list"]?.AsArray().Select(n => (
                        n["name"]?.GetValue<string>() ?? "",
                        n["ipv4"]?.AsArray().Select(a => a.GetValue<string>()).ToArray() ?? Array.Empty<string>(),
                        n["ipv6"]?.AsArray().Select(a => a.GetValue<string>()).ToArray() ?? Array.Empty<string>())).ToList()
                        ?? new();
                    Interfaces = list;
                    foreach (var (name, v4, v6) in list)
                        Log.Write($"Matter: adapter „{name}“: IPv4 {(v4.Length > 0 ? string.Join(", ", v4) : "—")}; IPv6 {(v6.Length > 0 ? string.Join(", ", v6) : "—")}");
                    // Google Home zvučnici s Matter uređajima razgovaraju samo preko IPv6: pravi adapter bez IPv6
                    // znači da uparivanje (mobitel, IPv4) uspije, a uređaj je poslije „izvanmrežno“
                    var noV6 = list.Where(i => IsPhysical(i.Item1) && i.Item2.Any(IsLanIpv4)
                        && !i.Item3.Any(a => a.StartsWith("fe80", StringComparison.OrdinalIgnoreCase))).Select(i => i.Item1).ToList();
                    Ipv6Missing = noV6.Count > 0 ? string.Join(", ", noV6) : null;
                    if (Ipv6Missing != null)
                        Log.Write($"Matter: UPOZORENJE: adapter „{Ipv6Missing}“ nema IPv6 (fe80::); Google Home ga neće moći dohvatiti. Uključi IPv6 u svojstvima adaptera.");
                    break;
                }
                case "identify":
                    Log.Write("Matter: identifikacija " + ((msg["on"]?.GetValue<bool>() ?? false) ? "počinje" : "gotova"));
                    break;
                case "log":
                    Log.Write("Matter: " + msg["msg"]);
                    break;
                case "error":
                    Log.Write("Matter: GREŠKA mosta: " + msg["msg"]);
                    if (msg["fatal"]?.GetValue<bool>() == true)
                        SetStatus(L.F("Greška mosta: {0}", FirstLine(msg["msg"]?.ToString())), true);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Matter: poruka mosta „" + line + "“: " + ex.Message);
        }
        Changed?.Invoke();
    }

    // matter.js piše puno; u log.txt idu samo upozorenja, greške i važne obavijesti (NOTICE)
    private void OnLog(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        // QR u konzoli (polublokovi) nije za log
        if (line.IndexOfAny(new[] { '█', '▀', '▄' }) >= 0) return;
        if (_settings?.MatterDebugLog == true || line.Contains(" WARN ") || line.Contains(" ERROR ") || line.Contains(" FATAL ")
            || line.Contains(" NOTICE ") || line.StartsWith("  Caused by") || line.StartsWith("Error"))
            Log.Write("Matter: [js] " + line.TrimEnd());
    }

    /// <summary>Pravi (ne virtualni) adapter: Hyper-V/WSL, VirtualBox, VMware, VPN i Bluetooth se preskaču.</summary>
    public static bool IsPhysical(string name)
    {
        string n = name.ToLowerInvariant();
        string[] skip = { "vethernet", "virtualbox", "vmware", "hyper-v", "wsl", "loopback", "bluetooth", "tailscale", "zerotier", "wireguard", "openvpn", "tap-", "vpn", "docker" };
        return !skip.Any(n.Contains);
    }

    private static bool IsLanIpv4(string ip) =>
        ip.StartsWith("192.168.") || ip.StartsWith("10.") || (ip.StartsWith("172.") && int.TryParse(ip.Split('.')[1], out int b) && b is >= 16 and <= 31);

    /// <summary>Imena pravih adaptera bez IPv6 (null = sve u redu).</summary>
    public string Ipv6Missing { get; private set; }

    private static string FirstLine(string s) => (s ?? "").Split('\n')[0].Trim();

    public static string FormatManual(string m) =>
        m != null && m.Length == 11 ? $"{m[..4]}-{m[4..7]}-{m[7..]}" : m ?? "";

    // ------------------------------------------------------------------ stanje SVITCA → most

    /// <summary>Javi mostu stanje SVITCA (šalje se samo kad se promijeni).</summary>
    /// <param name="active">Prekidači koji trebaju biti upaljeni: efekti („Matrix“, „Matrix@suma“) i palete („pal:suma“).</param>
    public void PushState(bool on, int level, Color color, IEnumerable<string> active)
    {
        var st = new JsonObject
        {
            ["cmd"] = "state",
            ["on"] = on,
            ["level"] = Math.Clamp(level, 1, 254),
            ["r"] = (int)color.R, ["g"] = (int)color.G, ["b"] = (int)color.B,
            ["active"] = new JsonArray((active ?? Enumerable.Empty<string>()).Select(a => (JsonNode)a).ToArray()),
        };
        lock (_lock) _pendingState = st;
        if (!Running) return;
        SendState(st);
    }

    private void SendState(JsonObject st)
    {
        string json = st.ToJsonString();
        lock (_lock)
        {
            if (json == _lastState || _proc == null) return;
            try
            {
                _proc.StandardInput.WriteLine(json);
                _lastState = json;
            }
            catch (Exception ex)
            {
                Log.Write("Matter: slanje stanja mostu: " + ex.Message);
                return;
            }
        }
        Log.Write($"Matter: SVITAC → Google Home: {(st["on"]!.GetValue<bool>() ? "upaljeno" : "ugašeno")}, svjetlina {st["level"]}/254, boja #{st["r"]!.GetValue<int>():X2}{st["g"]!.GetValue<int>():X2}{st["b"]!.GetValue<int>():X2}, upaljeno {(st["active"]!.AsArray().Count > 0 ? string.Join(", ", st["active"]!.AsArray().Select(a => a!.GetValue<string>())) : "—")}");
    }

    // ------------------------------------------------------------------ datoteke

    public static string Folder => Path.Combine(SettingsStore.Folder, "matter");

    /// <summary>Raspakiraj most iz SVITAC.exe (ili uzmi svitac-matter.exe pored SVITAC.exe). Null = nema ga.</summary>
    private static string ExtractBridge()
    {
        string beside = Path.Combine(AppContext.BaseDirectory, ExeName);
        using var res = typeof(MatterBridge).Assembly.GetManifestResourceStream(ResourceName);
        if (res == null) return File.Exists(beside) ? beside : null;

        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SVITAC", "matter");
        Directory.CreateDirectory(dir);
        // ime nosi verziju i veličinu, pa nova verzija SVITCA raspakira novi most
        string tag = Application.ProductVersion.Split('+')[0] + "-" + res.Length;
        string exe = Path.Combine(dir, $"svitac-matter-{tag}.exe");
        if (File.Exists(exe) && new FileInfo(exe).Length > 1_000_000) return exe;

        var sw = Stopwatch.StartNew();
        string tmp = exe + ".tmp";
        using (var br = new BrotliStream(res, CompressionMode.Decompress))
        using (var f = File.Create(tmp))
            br.CopyTo(f);
        File.Move(tmp, exe, true);
        Log.Write($"Matter: most raspakiran u {exe} ({new FileInfo(exe).Length / 1_000_000} MB, {sw.ElapsedMilliseconds} ms)");
        // stare verzije mosta
        foreach (var old in Directory.GetFiles(dir, "svitac-matter-*.exe"))
            if (!string.Equals(old, exe, StringComparison.OrdinalIgnoreCase))
                try { File.Delete(old); } catch { }
        return exe;
    }

    /// <summary>Most koji je ostao od prijašnjeg (srušenog) SVITCA drži port i spremište, pa se ugasi.</summary>
    private static void KillOrphans(string exe)
    {
        string name = Path.GetFileNameWithoutExtension(exe);
        foreach (var p in Process.GetProcessesByName(name))
        {
            try
            {
                Log.Write($"Matter: gasim zaostali most (pid {p.Id})");
                p.Kill(true);
                p.WaitForExit(2000);
            }
            catch { }
            finally { p.Dispose(); }
        }
    }

    private static int VersionNumber()
    {
        var v = typeof(MatterBridge).Assembly.GetName().Version ?? new Version(1, 0);
        return v.Major * 10000 + v.Minor * 100 + v.Build;
    }

    // ------------------------------------------------------------------ vatrozid

    /// <summary>
    /// Dopusti mostu dolazne veze (UDP 5540 i mDNS 5353) u Windows vatrozidu. Kao administrator odmah,
    /// inače kroz UAC upit. Vraća poruku za korisnika.
    /// </summary>
    public string AllowFirewall()
    {
        string exe = ExePath ?? ExtractBridge();
        if (exe == null) return L.T("Most nije pronađen.");
        // pravilo vrijedi za mapu (sve verzije mosta), da ga nova verzija SVITCA ne traži ponovno
        string args = $"advfirewall firewall delete rule name=\"SVITAC Matter\" & netsh advfirewall firewall add rule name=\"SVITAC Matter\" dir=in action=allow program=\"{exe}\" enable=yes profile=private,domain";
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", "/c netsh " + args)
            {
                UseShellExecute = true,
                Verb = PawnIoHost.IsElevated ? "" : "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(15000);
            Log.Write($"Matter: pravilo vatrozida za {exe} (kod {p?.ExitCode})");
            return p?.ExitCode == 0 ? L.T("Pravilo u vatrozidu je dodano (privatne mreže).") : L.T("Pravilo u vatrozidu nije dodano.");
        }
        catch (Exception ex)
        {
            Log.Write("Matter: vatrozid: " + ex.Message);
            return L.T("Pravilo u vatrozidu nije dodano.");
        }
    }

    private void SetStatus(string text, bool error)
    {
        Status = text;
        StatusIsError = error;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _wanted = false;
            StopLocked("izlaz iz SVITCA");
        }
    }
}

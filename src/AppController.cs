using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Svitac;

/// <summary>Središnja logika: povezuje tipkovnicu, efekte, makroe, profile i postavke. Živi na UI niti.</summary>
public sealed partial class AppController : IDisposable
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    private readonly SynchronizationContext _ui;
    private readonly System.Windows.Forms.Timer _connectTimer;
    private readonly System.Windows.Forms.Timer _watchTimer;
    private readonly System.Windows.Forms.Timer _saveTimer;
    private readonly System.Windows.Forms.Timer _connNotifyTimer;
    private readonly List<(string Key, string Single, string Kind, string Name)> _connPending = new();
    private DateTime _connFirst, _connLast;
    private readonly string _ownExe = (Process.GetCurrentProcess().ProcessName + ".exe").ToLowerInvariant();
    private bool _connecting;
    private bool _disposed;

    public AppSettings Settings { get; }
    public G815Keyboard Keyboard { get; } = new();
    public LogitechMouse Mouse { get; } = new();
    private bool _mouseConnecting;
    public AsrockPolychrome Pc { get; } = new();
    public KingstonFury Ram { get; } = new();
    public FanMonitor Fans { get; } = new();
    public WledManager Wled { get; } = new();
    /// <summary>RGB uređaji drugih proizvođača: ASUS Aura, MSI Mystic Light, Corsair, Razer (2.9.0+).</summary>
    public RgbDeviceManager Rgb { get; } = new();
    /// <summary>Popis ili stanje RGB uređaja drugih proizvođača se promijenilo.</summary>
    public event Action RgbChanged;
    /// <summary>WLED uređaji su se promijenili (na UI niti).</summary>
    public event Action WledChanged;
    public HomeAssistantManager Ha { get; } = new();
    /// <summary>Google Home preko Matter mosta (2.14.0+).</summary>
    public MatterBridge Matter { get; } = new();
    /// <summary>Stanje Matter mosta se promijenilo (na UI niti).</summary>
    public event Action MatterChanged;
    /// <summary>Home Assistant: veza ili popis lampi su se promijenili (na UI niti).</summary>
    public event Action HaChanged;
    /// <summary>Nove boje za lampe u Home Assistantu (na UI niti).</summary>
    public event Action HaTargetsChanged;
    /// <summary>Zadnje boje koje SVITAC želi na lampama (entity_id → boja), za prikaz u sučelju.</summary>
    public IReadOnlyDictionary<string, HaTarget> HaTargets { get; private set; } = new Dictionary<string, HaTarget>();
    /// <summary>Novo očitanje ventilatora i temperatura (na UI niti, oko svake 2 s).</summary>
    public event Action FansUpdated;
    private bool _ramConnecting;
    private int _ramInLayout = -1;
    private bool _pcConnecting;
    private int _pcTicks;
    private string _pcLayoutKey = "";
    private int _mouseZonesInLayout = -1;
    public LightingEngine Engine { get; }
    /// <summary>Video pozadina radne površine (2.13.0+).</summary>
    public VideoWallpaper Wallpaper { get; }
    /// <summary>Stanje video pozadine se promijenilo (na UI niti).</summary>
    public event Action WallpaperChanged;
    private readonly DisplayPowerWatcher _display;
    private bool _userLightsOff;
    public KeyboardHook Hook { get; } = new();
    public MacroPlayer Player { get; } = new();
    public MacroRecorder Recorder { get; }

    public List<KeyDef> Keys { get; private set; }
    public int Bank { get; private set; } = 1;
    public Profile EffectiveProfile { get; private set; }
    public bool HardwareRecording { get; private set; }
    public string LastConnectError { get; private set; }
    public string ForegroundApp { get; private set; }

    public event Action StateChanged;
    public event Action MacrosChanged;
    public event Action<string> Notify;

    public bool IsIso => !string.Equals(Settings.Layout, "ANSI", StringComparison.OrdinalIgnoreCase);

    public Profile ManualProfile =>
        Settings.Profiles.FirstOrDefault(p => p.Name == Settings.ActiveProfile) ?? Settings.Profiles[0];

    public AppController()
    {
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        Settings = SettingsStore.Load();
        AudioDevices.SelectedId = Settings.AudioDevice;
        Engine = new LightingEngine(Keyboard) { Fps = Settings.Fps, Mouse = Mouse, Pc = Pc, Ram = Ram, Wled = Wled, Rgb = Rgb };
        EffectRenderer.CpuTempSource = () => Fans.IsReady ? Fans.Snapshot?.CpuTemp : null;
        Wled.Load(Settings.WledDevices);
        Wled.Enabled = Settings.WledEnabled;
        Wled.AutoDiscover = Settings.WledAutoDiscover;
        Wled.Changed += () => _ui.Post(_ => OnWledChanged(), null);
        Rgb.Load(Settings.RgbDevices, Settings.RgbBrands);
        Rgb.Changed += () => _ui.Post(_ => OnRgbChanged(), null);
        Ha.Configure(Settings.HaUrl, HomeAssistantManager.UnprotectToken(Settings.HaToken));
        ApplyHaExitSettings();
        if (Settings.HaEnabled) Ha.LoadSnapshots(Settings.HaSnapshots);
        // početna stanja lampi spremaju se odmah, da ih ne izgubi rušenje ili gašenje računala
        Ha.SnapshotsChanged += () => _ui.Post(_ => { if (!_disposed) { Settings.HaSnapshots = Ha.SnapshotsCopy(); SaveSoon(); } }, null);
        // gašenje ili odjava iz Windowsa: uredan izlaz (lampe, tipkovnica…) prije nego Windows ugasi program
        Microsoft.Win32.SystemEvents.SessionEnding += OnSessionEnding;
        // nakon učitavanja popisa zna se koje lampe nemaju boju, pa se ciljevi ponovno izračunaju
        Ha.Changed += () => _ui.Post(_ => { if (!_disposed) { UpdateHa(); HaChanged?.Invoke(); StateChanged?.Invoke(); } }, null);
        Ram.Changed += () => _ui.Post(_ => OnRamChanged(), null);
        Matter.Changed += () => _ui.Post(_ => { if (!_disposed) MatterChanged?.Invoke(); }, null);
        Matter.LightCommand += on => _ui.Post(_ => { if (!_disposed) OnMatterLight(on); }, null);
        Matter.LevelCommand += v => _ui.Post(_ => { if (!_disposed) OnMatterLevel(v); }, null);
        Matter.ColorCommand += c => _ui.Post(_ => { if (!_disposed) OnMatterColor(c); }, null);
        Matter.EffectCommand += (id, on) => _ui.Post(_ => { if (!_disposed) OnMatterEffect(id, on); }, null);
        Pc.SwapRG = Settings.PcSwapRG;
        Pc.Changed += () => _ui.Post(_ => OnPcChanged(), null);
        Mouse.HostMode = Settings.MouseHostMode;
        Mouse.Changed += () => _ui.Post(_ => OnMouseChanged(), null);
        Fans.Changed += () => _ui.Post(_ => { if (!_disposed) FansUpdated?.Invoke(); }, null);
        Recorder = new MacroRecorder(Hook);

        Keyboard.GKeyDown += g => _ui.Post(_ => OnGKeyDown(g), null);
        Keyboard.GKeyUp += g => _ui.Post(_ => OnGKeyUp(g), null);
        Keyboard.MKeyPressed += m => _ui.Post(_ => { SetBank(m); ShowBankOsd(); }, null);
        Keyboard.MrPressed += () => _ui.Post(_ => OnMr(), null);
        Keyboard.Disconnected += () => _ui.Post(_ => OnDisconnected(), null);
        Hook.KeyEvent += OnHookKey;
        Player.Error += msg => _ui.Post(_ => Notify?.Invoke(L.T("Greška makroa: ") + msg), null);
        Player.Info += msg => _ui.Post(_ => Notify?.Invoke(msg), null);
        Player.Ui = func =>
        {
            string result = null;
            _ui.Send(_ => result = func(), null);
            return result;
        };

        RebuildKeys();
        Apply(ManualProfile);
        Engine.Start();
        Wallpaper = new VideoWallpaper(Engine);
        Wallpaper.Changed += () => _ui.Post(_ => { if (!_disposed) WallpaperChanged?.Invoke(); }, null);
        if (Settings.Wallpaper.Enabled) Wallpaper.Apply(Settings.Wallpaper);

        _display = new DisplayPowerWatcher();
        _display.Changed += _ => UpdateLightsOff();

        _connectTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _connectTimer.Tick += (_, _) => { TryConnect(); TryConnectMouse(); TryConnectPc(); PollMouseLive(); Wled.Tick(); Rgb.Tick(); };
        _connectTimer.Start();

        _watchTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _watchTimer.Tick += (_, _) => { WatchForeground(); if (_haCycling) UpdateHa(); PushMatterState(); };
        _watchTimer.Start();

        _saveTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Settings.WledDevices = Wled.SnapshotConfigs(); SettingsStore.Save(Settings); };

        _connNotifyTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _connNotifyTimer.Tick += (_, _) => FlushConnectedIfDue();

        TryConnect();
        TryConnectMouse();
        TryConnectPc();
        TryConnectRam();
        StartFans();
        Wled.Start();
        // zaštita: spremljeni uređaji spajaju se bez skeniranja; skenira se samo marka bez ijednog spremljenog uređaja
        Rgb.Start(Settings.RgbScanWhenEmpty);
        Ha.Start();
        if (Settings.HaEnabled) Task.Run(Ha.LoadAsync);
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        UpdateHook();
        ApplyExclusions();
        if (Settings.MatterEnabled) MatterSettingsChanged();
    }

    // ------------------------------------------------------------ spajanje

    public void TryConnect()
    {
        if (_connecting || Keyboard.IsConnected || _disposed) return;
        _connecting = true;
        var scheduler = TaskScheduler.FromCurrentSynchronizationContext();
        Task.Run(() =>
        {
            bool ok = Keyboard.TryConnect(out string err);
            return (ok, err);
        }).ContinueWith(t =>
        {
            _connecting = false;
            if (_disposed) return;
            var (ok, err) = t.Result;
            string previous = LastConnectError;
            LastConnectError = ok ? null : err;
            if (ok)
            {
                ApplyBankLeds();
                Engine.ForceResend();
                NotifyConnected("kb", L.T("Tipkovnica spojena: "), L.T("Tipkovnica"), Keyboard.DeviceName);
            }
            if (ok || previous != err) StateChanged?.Invoke();
        }, scheduler);
    }

    public void Reconnect()
    {
        Keyboard.Release();
        StateChanged?.Invoke();
        TryConnect();
        TryConnectMouse();
    }

    private void OnDisconnected()
    {
        if (HardwareRecording) CancelHardwareRecording();
        Player.StopAll();
        StateChanged?.Invoke();
    }

    // ------------------------------------------------------------ profili

    /// <summary>Samo za snimke zaslona: nacrtaj miša s ovoliko LED-ica i kad miš nije spojen.</summary>
    public int PreviewMouseZones { get; set; }

    private int MouseZonesForLayout() =>
        Settings.MouseEnabled && Mouse.IsConnected ? Mouse.ClusterCount : PreviewMouseZones;

    public void RebuildKeys()
    {
        int mz = MouseZonesForLayout();
        _mouseZonesInLayout = mz;
        var pc = PcChannelsForLayout();
        _pcLayoutKey = PcLayoutKey(pc);
        int ram = Settings.RamEnabled && Ram.IsConnected ? Ram.StickCount : PreviewRamSticks;
        _ramInLayout = ram;
        Keys = KeyLayouts.Build(IsIso, Settings.ZoneOverrides, mz, pc, ram, Settings.Placements,
                               Settings.LayoutView3D ? Settings.Scene : null);
        Engine.SetKeys(Keys);
        StateChanged?.Invoke();
    }

    private void Apply(Profile p)
    {
        EffectiveProfile = p;
        Engine.SetConfig(BuildActiveLighting(p));
        UpdateHook();
        ApplySolidModes();
        StateChanged?.Invoke();
    }

    public void SetActiveProfile(string name)
    {
        if (Settings.Profiles.All(p => p.Name != name)) return;
        ClearMatterColor();
        Settings.ActiveProfile = name;
        Apply(ManualProfile);
        SaveSoon();
    }

    /// <summary>Pozvati nakon svake izmjene osvjetljenja u nekom profilu.</summary>
    public void LightingChanged(Profile p)
    {
        // promjena u sučelju (ili tipkom miša) poništava boju iz Google Homea
        if (p == EffectiveProfile) ClearMatterColor(apply: false);
        ApplyLighting(p);
    }

    private void ApplyLighting(Profile p)
    {
        if (p == EffectiveProfile)
        {
            Engine.SetConfig(BuildActiveLighting(p));
            UpdateHook();
            ApplySolidModes();
        }
        SaveSoon();
        PushMatterState();
    }

    // ------------------------------------------------------------ Google Home (Matter)

    /// <summary>Boja iz Google Homea: dok je postavljena, sve svijetli tom bojom (statično), a profil ostaje netaknut.</summary>
    public Color? MatterColor { get; private set; }
    /// <summary>Osvjetljenje koje stvarno svijetli: profil, ili profil s bojom iz Google Homea.</summary>
    public LightingConfig ActiveLighting { get; private set; } = new();
    private EffectType? _matterPrevEffect;

    private LightingConfig BuildActiveLighting(Profile p)
    {
        var l = SettingsStore.Clone(p.Lighting);
        if (MatterColor is Color c)
        {
            l.Effect = EffectType.Static;
            l.KeyColors = new();
            l.For(EffectType.Static).Color1 = ColorUtil.ToHex(c);
            l.For(EffectType.Static).Colors = 1;          // boja iz Google Homea: jedna boja, bez preljeva
        }
        ActiveLighting = SettingsStore.Clone(l);
        return l;
    }

    public void ClearMatterColor(bool apply = true)
    {
        if (MatterColor == null) return;
        MatterColor = null;
        Log.Write("Matter: boja iz Google Homea poništena, vraćen efekt profila");
        if (apply && EffectiveProfile != null) ApplyLighting(EffectiveProfile);
        MatterChanged?.Invoke();
    }

    /// <summary>Uključi, isključi ili ponovno pokreni most nakon promjene postavki na stranici Google Home.</summary>
    public void MatterSettingsChanged(bool restart = true)
    {
        SaveSoon();
        if (!Settings.MatterEnabled)
        {
            Task.Run(Matter.Stop);
            return;
        }
        if (Settings.MatterPasscode == 0 || !MatterBridge.IsValidPasscode(Settings.MatterPasscode)
            || Settings.MatterDiscriminator is < 0 or > 4095 || string.IsNullOrEmpty(Settings.MatterSerial))
            MatterBridge.NewIdentity(Settings);
        if (restart || !Matter.Running) Task.Run(() => Matter.Start(Settings));
        PushMatterState();
    }

    public void ResetMatterPairing()
    {
        Task.Run(() => Matter.ResetPairing(Settings));
        SaveSoon();
    }

    /// <summary>Javi mostu što SVITAC trenutno radi (most šalje dalje samo promjene).</summary>
    private void PushMatterState()
    {
        if (!Settings.MatterEnabled || _disposed || EffectiveProfile == null) return;
        var l = ActiveLighting;
        bool on = !_userLightsOff && l.Effect != EffectType.Off;
        int level = (int)Math.Round(Math.Clamp(l.Brightness, 1, 100) * 254 / 100.0);
        var color = MatterColor ?? HaThemeColors()[0];
        var active = new List<string>();
        if (MatterColor == null)
        {
            string fx = l.Effect.ToString(), pal = l.Current.Palette ?? "";
            // efekt je upaljen u bilo kojoj paleti, efekt s paletom samo u svojoj
            foreach (var e in Settings.MatterEffects)
                if (e.Effect == fx && (string.IsNullOrEmpty(e.Palette) || e.Palette == pal)) active.Add(e.Key);
            if (pal.Length > 0 && Settings.MatterPalettes.Any(p => p.Palette == pal)) active.Add("pal:" + pal);
        }
        Matter.PushState(on, level, color, active.Distinct());
    }

    private void OnMatterLight(bool on)
    {
        var p = EffectiveProfile;
        if (on && p != null && p.Lighting.Effect == EffectType.Off)
        {
            p.Lighting.Effect = EffectType.Static;
            ApplyLighting(p);
            EffectChangedExternally?.Invoke();
        }
        SetLightsOff(!on);
        PushMatterState();
    }

    private void OnMatterLevel(int level)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        int pct = Math.Clamp((int)Math.Round(level * 100 / 254.0), 1, 100);
        if (p.Lighting.Brightness == pct) return;
        p.Lighting.Brightness = pct;
        ApplyLighting(p);
        EffectChangedExternally?.Invoke();
    }

    private void OnMatterColor(Color c)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        MatterColor = c;
        ApplyLighting(p);
        MatterChanged?.Invoke();
    }

    private void OnMatterEffect(string id, bool on)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        if (id.StartsWith("pal:", StringComparison.Ordinal)) { OnMatterPalette(id[4..], on); return; }
        // "Matrix" ili "Matrix@suma" (efekt u toj paleti)
        int at = id.IndexOf('@');
        string pal = at > 0 ? id[(at + 1)..] : "";
        if (!Enum.TryParse<EffectType>(at > 0 ? id[..at] : id, out var fx)) return;
        if (on)
        {
            if (Settings.MatterEffects.All(e => e.Effect != p.Lighting.Effect.ToString())) _matterPrevEffect = p.Lighting.Effect;
            MatterColor = null;
            p.Lighting.Effect = fx;
            if (pal.Length > 0 && Palettes.ColorsOf(pal, Settings) is { } cols && MainForm.UsesColors(fx))
            {
                MainForm.ApplyPaletteTo(p.Lighting.For(fx), fx, cols, pal);
                Log.Write($"Matter: efekt {fx} u paleti {pal}");
            }
            ApplyLighting(p);
            if (_userLightsOff) SetLightsOff(false);
        }
        else
        {
            if (p.Lighting.Effect != fx || (pal.Length > 0 && p.Lighting.For(fx).Palette != pal)) { PushMatterState(); return; }
            // ugašen efekt: vrati efekt od prije Google Homea (ili statično)
            p.Lighting.Effect = _matterPrevEffect is EffectType prev && prev != EffectType.Off ? prev : EffectType.Static;
            ApplyLighting(p);
        }
        EffectChangedExternally?.Invoke();
        MatterChanged?.Invoke();
    }

    /// <summary>Prekidač palete: upaljen oboji efekt koji upravo svijetli tom paletom; ugašen ne mijenja ništa.</summary>
    private void OnMatterPalette(string pal, bool on)
    {
        var p = EffectiveProfile;
        var fx = p.Lighting.Effect;
        if (!on || Palettes.ColorsOf(pal, Settings) is not { } cols) { PushMatterState(); return; }
        if (!MainForm.UsesColors(fx))
        {
            Log.Write($"Matter: paleta {pal} nije primijenjena, efekt {fx} ne koristi boje");
            PushMatterState();
            return;
        }
        MatterColor = null;
        MainForm.ApplyPaletteTo(p.Lighting.For(fx), fx, cols, pal);
        Log.Write($"Matter: paleta {pal} primijenjena na efekt {fx}");
        ApplyLighting(p);
        if (_userLightsOff) SetLightsOff(false);
        EffectChangedExternally?.Invoke();
        MatterChanged?.Invoke();
    }

    /// <summary>Sve ugašeno: „Ugasi osvjetljenje“ u traci ili efekt Isključeno (gasi i miš i računalo u načinu jedne boje).</summary>
    public bool AllDark => Engine.LightsOff || (EffectiveProfile != null && ActiveLighting.Effect == EffectType.Off);

    /// <summary>Korisnik je ugasio rasvjetu (traka ili Google Home).</summary>
    public bool UserLightsOff => _userLightsOff;

    public void SetLightsOff(bool off)
    {
        _userLightsOff = off;
        UpdateLightsOff();
        PushMatterState();
    }

    /// <summary>Monitori su ugašeni (štednja energije) i zato je ugašena i rasvjeta.</summary>
    public bool DarkForDisplays => Settings.LightsOffWithDisplays && _display != null && _display.DisplaysOff;

    /// <summary>Pozvati nakon promjene opcije „ugasi rasvjetu kad se ugase monitori“.</summary>
    public void DisplaySettingsChanged()
    {
        UpdateLightsOff();
        SaveSoon();
    }

    /// <summary>Rasvjeta je ugašena ako ju je korisnik ugasio ili ako su monitori ugašeni (kad je opcija uključena).</summary>
    private void UpdateLightsOff()
    {
        if (_disposed) return;
        bool off = _userLightsOff || DarkForDisplays;
        if (off == Engine.LightsOff) return;
        Engine.LightsOff = off;
        Engine.ForceResend();
        ApplySolidModes();
        StateChanged?.Invoke();
    }

    private void ApplySolidModes()
    {
        if (Mouse != null) ApplyMouseMode();
        if (Pc != null) ApplyPcMode();
        Wled?.ApplyDark(AllDark);
        if (Ha != null) UpdateHa();
    }

    public void ProfilesChanged()
    {
        if (!Settings.Profiles.Contains(EffectiveProfile)) Apply(ManualProfile);
        SaveSoon();
        StateChanged?.Invoke();
    }

    private void WatchForeground()
    {
        string exe = GetForegroundExe();
        if (exe != null) ForegroundApp = exe;
        if (!Settings.AutoSwitch)
        {
            if (EffectiveProfile != ManualProfile) Apply(ManualProfile);
            return;
        }
        if (exe == null || exe == _ownExe) return;
        var match = Settings.Profiles.FirstOrDefault(p =>
            p.Apps.Any(a => string.Equals(a, exe, StringComparison.OrdinalIgnoreCase)));
        var target = match ?? ManualProfile;
        if (target != EffectiveProfile)
        {
            Apply(target);
            if (match != null) Notify?.Invoke(L.F("Profil: {0}", target.Name));
        }
    }

    private static string GetForegroundExe()
    {
        try
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return null;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == 0) return null;
            using var p = Process.GetProcessById((int)pid);
            return (p.ProcessName + ".exe").ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    public void SaveSoon()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ------------------------------------------------------------ makroi

    public Macro GetMacro(Profile p, int bank, int g)
    {
        p.Macros.TryGetValue(Profile.MacroKey(bank, g), out var m);
        return m;
    }

    public Macro GetOrCreateMacro(Profile p, int bank, int g)
    {
        string key = Profile.MacroKey(bank, g);
        if (!p.Macros.TryGetValue(key, out var m))
        {
            m = new Macro();
            p.Macros[key] = m;
        }
        return m;
    }

    public Macro GetMouseMacro(Profile p, string role)
    {
        p.Macros.TryGetValue(Profile.MouseMacroKey(role), out var m);
        return m;
    }

    public Macro GetOrCreateMouseMacro(Profile p, string role)
    {
        string key = Profile.MouseMacroKey(role);
        if (!p.Macros.TryGetValue(key, out var m))
        {
            m = new Macro();
            p.Macros[key] = m;
        }
        return m;
    }

    public void SetBank(int bank)
    {
        if (bank < 1 || bank > 3) return;
        Bank = bank;
        ApplyBankLeds();
        StateChanged?.Invoke();
    }

    /// <summary>Lampice M1–M3: svijetli lampica odabrane banke, ili nijedna ako je to uključeno u Postavkama.</summary>
    public void ApplyBankLeds() => Keyboard.SetMLeds(Settings.BankLedsOff ? 0 : 1 << (Bank - 1));

    private void OnGKeyDown(int g)
    {
        if (HardwareRecording)
        {
            var steps = Recorder.Stop();
            HardwareRecording = false;
            Keyboard.SetMrLed(false);
            UpdateHook();
            if (steps.Count == 0)
            {
                Notify?.Invoke(L.T("Ništa nije snimljeno."));
            }
            else
            {
                var m = GetOrCreateMacro(EffectiveProfile, Bank, g);
                m.Steps = steps;
                m.Action = MacroAction.Steps;   // snimljeni slijed zamjenjuje radnju tipke
                if (string.IsNullOrWhiteSpace(m.Name)) m.Name = L.F("Snimljeno {0:dd.MM. HH:mm}", DateTime.Now);
                SaveSoon();
                MacrosChanged?.Invoke();
                Notify?.Invoke(L.F("Makro spremljen na M{0} / G{1} (profil {2}).", Bank, g, EffectiveProfile.Name));
            }
            StateChanged?.Invoke();
            return;
        }
        var gm = GetMacro(EffectiveProfile, Bank, g);
        if (RunMacroAction(g, gm)) return;
        Player.OnKeyDown(g, gm);
    }

    private void OnGKeyUp(int g)
    {
        var gm = GetMacro(EffectiveProfile, Bank, g);
        if (gm?.Action is null or MacroAction.Steps) Player.OnKeyUp(g, gm);
    }

    private void OnMr()
    {
        if (HardwareRecording)
        {
            CancelHardwareRecording();
            Notify?.Invoke(L.T("Snimanje otkazano."));
            return;
        }
        if (Recorder.IsRecording) return; // već snima iz sučelja
        Recorder.Start(Settings.RecordDelays);
        HardwareRecording = true;
        UpdateHook();
        Keyboard.SetMrLed(true);
        Notify?.Invoke(L.F("Snimam makro (M{0}). Pritisni G tipku za spremanje ili MR za odustajanje.", Bank));
        StateChanged?.Invoke();
    }

    private void CancelHardwareRecording()
    {
        Recorder.Stop();
        HardwareRecording = false;
        Keyboard.SetMrLed(false);
        UpdateHook();
        StateChanged?.Invoke();
    }

    public bool StartUiRecording()
    {
        if (Recorder.IsRecording) return false;
        Recorder.Start(Settings.RecordDelays);
        UpdateHook();
        return true;
    }

    public List<MacroStep> StopUiRecording()
    {
        if (HardwareRecording) return new List<MacroStep>();
        var steps = Recorder.Stop();
        UpdateHook();
        return steps;
    }

    // ------------------------------------------------------------ hook

    private bool EffectNeedsPresses =>
        EffectiveProfile != null && ActiveLighting.Effect is EffectType.Reactive or EffectType.Ripple or EffectType.TypingHeatmap;

    private void UpdateHook()
    {
        if (Recorder.IsRecording || EffectNeedsPresses || MouseNeedsHook) Hook.Install();
        else Hook.Uninstall();
    }

    private void OnHookKey(KeyHookEvent e)
    {
        if (e.Vk >= LogitechMouse.FirstFKeyVk && e.Vk < LogitechMouse.FirstFKeyVk + 12 && !e.OwnInjected && OnMouseKey(e)) return;
        if (!e.Down || !EffectNeedsPresses) return;
        int usage = ScanMap.ToUsage(e.Scan, e.Extended, e.Vk, IsIso);
        if (usage > 0) Engine.NotifyKeyPress("U" + usage.ToString("X2"));
    }

    // ------------------------------------------------------------ uređaji u efektima

    /// <summary>Je li uređaj ("kb", "mouse", "pc", "ram", "wled", "ha") isključen iz efekata.</summary>
    public bool IsExcluded(string id) => Settings.ExcludedDevices.Contains(id);

    /// <summary>Uključi ili isključi uređaj iz efekata (isključen = njegove LED-ice su ugašene).</summary>
    public void SetExcluded(string id, bool excluded)
    {
        Settings.ExcludedDevices.Remove(id);
        if (excluded) Settings.ExcludedDevices.Add(id);
        ApplyExclusions();
        SaveSoon();
        StateChanged?.Invoke();
    }

    private void ApplyExclusions()
    {
        Engine.KbExcluded = IsExcluded("kb");
        Engine.MouseExcluded = IsExcluded("mouse");
        Engine.PcExcluded = IsExcluded("pc");
        Engine.RamExcluded = IsExcluded("ram");
        Engine.WledExcluded = IsExcluded("wled");
        Engine.RgbExcluded = IsExcluded("rgb");
        Engine.SetExcludedGroups(Settings.ExcludedDevices.Where(d => d.StartsWith("wled:", StringComparison.Ordinal) || d.StartsWith("rgb:", StringComparison.Ordinal)));
        Engine.ForceResend();
        ApplySolidModes();
    }

    // ------------------------------------------------------------ tipke miša sa SVITAC radnjama

    // tipke miša s radnjom programa u memoriji miša "pritisnu" F13–F24, a ovdje se to pretvara u radnju
    private bool MouseNeedsHook =>
        Settings.MouseSetup?.Buttons?.Values.Any(b => b?.Kind == MouseActionKind.Svitac && b.Vk != 0) == true;

    private readonly HashSet<int> _mouseKeysHeld = new();

    /// <summary>SVITAC radnje za tipke miša.</summary>
    public const int ActNextEffect = 10, ActNextBank = 11, ActPrevEffect = 12, ActNextFanProfile = 13;
    /// <summary>Tipka miša izvodi svoj makro (uređuje se na stranici Makroi).</summary>
    public const int ActMouseMacro = 20;

    // makroi tipki miša imaju svoje utore u izvođaču, da se ne miješaju s G1–G5
    private static int MouseMacroSlot(int vk) => 100 + vk - LogitechMouse.FirstFKeyVk;

    private bool OnMouseKey(KeyHookEvent e)
    {
        MouseButtonAction act = null;
        string role = null;
        foreach (var kv in Settings.MouseSetup?.Buttons ?? new())
            if (kv.Value?.Kind == MouseActionKind.Svitac && kv.Value.Vk == e.Vk) { act = kv.Value; role = kv.Key; break; }
        if (act == null) return false;
        if (e.Down)
        {
            if (!_mouseKeysHeld.Add(e.Vk)) return true;   // ponavljanje dok se drži
            switch (act.Code)
            {
                case >= 1 and <= 5: OnGKeyDown(act.Code); break;
                case ActNextEffect: StepEffect(1); break;
                case ActPrevEffect: StepEffect(-1); break;
                case ActNextBank: SetBank(Bank % 3 + 1); ShowBankOsd(); break;
                case ActNextFanProfile: NextFanProfile(); break;
                case ActMouseMacro:
                {
                    var mm = GetMouseMacro(EffectiveProfile, role);
                    if (!RunMacroAction(MouseMacroSlot(e.Vk), mm)) Player.OnKeyDown(MouseMacroSlot(e.Vk), mm);
                    break;
                }
            }
        }
        else
        {
            _mouseKeysHeld.Remove(e.Vk);
            if (act.Code is >= 1 and <= 5) OnGKeyUp(act.Code);
            else if (act.Code == ActMouseMacro && GetMouseMacro(EffectiveProfile, role) is { Action: MacroAction.Steps } mm)
                Player.OnKeyUp(MouseMacroSlot(e.Vk), mm);
        }
        return true;
    }

    /// <summary>Sljedeći ili prethodni efekt osvjetljenja (tipkom miša).</summary>
    public void StepEffect(int dir)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        var all = Enum.GetValues<EffectType>().Where(t => t != EffectType.Off).ToArray();
        int i = Array.IndexOf(all, p.Lighting.Effect);
        p.Lighting.Effect = all[((i < 0 ? 0 : i) + dir + all.Length) % all.Length];
        LightingChanged(p);
        EffectChangedExternally?.Invoke();
    }

    public event Action EffectChangedExternally;

    /// <summary>Pozvati nakon upisa profila u miš: spremi postavke i (po potrebi) uključi hook za SVITAC radnje.</summary>
    public void MouseSetupChanged(MouseConfig cfg)
    {
        Settings.MouseSetup = cfg;
        SaveSoon();
        UpdateHook();
    }

    private int _mouseLiveTicks;

    private void PollMouseLive()
    {
        if (!Mouse.IsConnected || _disposed || _mouseLiveTicks++ % 10 != 0) return;   // svakih ~30 s
        Task.Run(() => { try { Mouse.ReadLive(); } catch { } })
            .ContinueWith(_ => _ui.Post(__ => StateChanged?.Invoke(), null));
    }

    // ------------------------------------------------------------ kraj

    // ------------------------------------------------------------ miš

    private int _mouseTicks;

    public void TryConnectMouse()
    {
        if (!Settings.MouseEnabled || Mouse.IsConnected || _mouseConnecting || _disposed) return;
        if (_mouseTicks++ % 2 != 0) return;     // svakih ~6 s
        _mouseConnecting = true;
        Task.Run(() => Mouse.TryConnect()).ContinueWith(_ => _ui.Post(__ => { _mouseConnecting = false; StateChanged?.Invoke(); }, null));
    }

    /// <summary>Pozvati nakon promjene postavki miša.</summary>
    public void MouseSettingsChanged()
    {
        if (!Settings.MouseEnabled || Mouse.HostMode != Settings.MouseHostMode)
        {
            Mouse.Release();
        }
        Mouse.HostMode = Settings.MouseHostMode;
        if (!Settings.MouseEnabled)
        {
        }
        else
        {
            _mouseTicks = 0;
            TryConnectMouse();
        }
        ApplyMouseMode();
        SaveSoon();
        StateChanged?.Invoke();
    }

    private void ApplyMouseMode()
    {
        Engine.MouseFollow = Settings.MouseFollow;
        if (Settings.MouseEnabled && !Settings.MouseFollow && Mouse.IsConnected)
            Mouse.SetColors(new[] { AllDark || IsExcluded("mouse") ? Color.Black : ColorUtil.Parse(Settings.MouseColor) });
    }

    private void OnMouseChanged()
    {
        int mz = MouseZonesForLayout();
        if (mz != _mouseZonesInLayout) RebuildKeys();
        ApplyMouseMode();
        if (Mouse.IsConnected) NotifyConnected("mouse", L.T("Miš spojen: "), L.T("Miš"), Mouse.Name);
        StateChanged?.Invoke();
    }

    // ------------------------------------------------------------ računalo (ASRock RGB)

    /// <summary>Samo za snimke zaslona: nacrtaj izlaze računala i kad kontroler nije spojen.</summary>
    public List<PcChannelLayout> PreviewPcChannels { get; set; }

    /// <summary>Samo za snimke zaslona: nacrtaj WLED trake i kad ih nema na mreži.</summary>
    public List<PcChannelLayout> PreviewWledChannels { get; set; }

    private List<PcChannelLayout> PcChannelsForLayout()
    {
        var list = Settings.PcEnabled && Pc.IsConnected
            ? Pc.Channels.Where(c => c.Segments > 0).Select(c => new PcChannelLayout(PcDeviceId(c.ZoneType), c.Name, c.Segments)).ToList()
            : PreviewPcChannels?.ToList() ?? new List<PcChannelLayout>();
        // WLED trake idu iza izlaza računala, pa zone ASRock LED-ica ostaju iste
        if (Settings.WledEnabled)
        {
            var wled = Wled.Devices.Where(d => d.Online && d.Config.Enabled && d.Config.Follow && d.Zones > 0)
                .Select(d => new PcChannelLayout(d.LayoutId, d.DisplayName, d.Zones, d.Rect)).ToList();
            if (wled.Count == 0 && PreviewWledChannels != null) wled = PreviewWledChannels;
            list.AddRange(wled);
        }
        // ASUS, MSI, Corsair i Razer idu na kraj, pa zone ASRocka i WLED-a ostaju iste
        list.AddRange(Rgb.Devices.Where(d => d.Connected && d.TotalSegments > 0)
            .Select(d => new PcChannelLayout(d.LayoutId, d.DisplayName, d.TotalSegments)));
        return list.Count == 0 ? null : list;
    }

    public static string PcDeviceId(byte zoneType) => "pc:" + zoneType;

    private static string PcLayoutKey(List<PcChannelLayout> pc) =>
        pc == null ? "" : string.Join("|", pc.Select(c => c.Id + ":" + c.Leds + (c.Rect != null ? ":" + c.Rect.Key : "")));

    // ------------------------------------------------------------ raspored uređaja na slici

    public DevicePlacement GetPlacement(string device)
    {
        if (!Settings.Placements.TryGetValue(device, out var p) || p == null)
            Settings.Placements[device] = p = new DevicePlacement();
        return p;
    }

    /// <summary>Uređaj je premješten na slici (gornji lijevi kut, u jedinicama tipki).</summary>
    public void MoveDevice(string device, float x, float y)
    {
        var p = GetPlacement(device);
        p.X = (float)Math.Round(x, 2);
        p.Y = (float)Math.Round(y, 2);
        PlacementChanged();
    }

    /// <summary>WLED okvir (pravokutnik) rastegnut mišem: novi gornji lijevi kut, širina i visina (jedinice tipki).</summary>
    public void ResizeDevice(string device, float x, float y, float w, float h)
    {
        var p = GetPlacement(device);
        p.X = (float)Math.Round(x, 2);
        p.Y = (float)Math.Round(y, 2);
        p.Width = (float)Math.Round(w, 2);
        p.Height = (float)Math.Round(h, 2);
        PlacementChanged();
    }

    /// <summary>Pozvati nakon promjene oblika, smjera ili veličine uređaja.</summary>
    public void PlacementChanged()
    {
        SaveSoon();
        RebuildKeys();
    }

    /// <summary>Uključi ili isključi 3D prikaz platna. Pri prvom uključivanju stvarni uređaji dobiju mjesta na kućištu.</summary>
    public void SetLayoutView3D(bool on)
    {
        if (Settings.LayoutView3D == on) return;
        Settings.LayoutView3D = on;
        if (on && !Settings.Scene.Initialized)
        {
            int n = SceneGeo.AddMissing(Settings.Scene, Keys, id => Settings.Placements.TryGetValue(id, out var p) ? p : null);
            if (n == 0 && Settings.Scene.Items.Count == 0) SceneGeo.AddDecor(Settings.Scene);
            Settings.Scene.Initialized = true;
        }
        Log.Write("Raspored: " + (on ? "3D prikaz" : "2D prikaz"));
        SaveSoon();
        RebuildKeys();
    }

    /// <summary>Uređaji koji još nisu na 3D sceni dobiju svoje mjesto na kućištu.</summary>
    public int AddMissingToScene()
    {
        int n = SceneGeo.AddMissing(Settings.Scene, Keys, id => Settings.Placements.TryGetValue(id, out var p) ? p : null);
        if (n > 0) SceneChanged();
        return n;
    }

    /// <summary>Pozvati nakon promjene 3D scene (mjere, predmeti, mjesta): efekti dobiju nova mjesta LED-ica.</summary>
    public void SceneChanged()
    {
        Settings.Scene.ClampAll();
        SaveSoon();
        if (Settings.LayoutView3D) RebuildKeys();
    }

    public void ResetPlacements()
    {
        Settings.Placements.Clear();
        PlacementChanged();
    }

    public void TryConnectPc()
    {
        if (!Settings.PcEnabled || Pc.IsConnected || _pcConnecting || _disposed) return;
        if (_pcTicks++ % 5 != 0) return;        // svakih ~15 s
        _pcConnecting = true;
        Task.Run(() => Pc.TryConnect()).ContinueWith(_ => _ui.Post(__ => { _pcConnecting = false; StateChanged?.Invoke(); }, null));
    }

    /// <summary>Pozvati nakon promjene postavki računala.</summary>
    public void PcSettingsChanged()
    {
        Pc.SwapRG = Settings.PcSwapRG;
        if (!Settings.PcEnabled) Task.Run(() => Pc.Release());
        else
        {
            _pcTicks = 0;
            TryConnectPc();
        }
        ApplyPcMode();
        SaveSoon();
        StateChanged?.Invoke();
    }

    public void SetPcLedCount(byte zoneType, int count) => Task.Run(() => Pc.SetLedCount(zoneType, count));

    private void ApplyPcMode()
    {
        Engine.PcFollow = Settings.PcFollow;
        if (Settings.PcEnabled && !Settings.PcFollow && Pc.IsConnected)
        {
            var c = AllDark || IsExcluded("pc") ? Color.Black : ColorUtil.Parse(Settings.PcColor);
            Pc.SetSegmentColors(Enumerable.Repeat(c, Math.Max(1, Pc.TotalSegments)).ToArray());
        }
    }

    private void OnPcChanged()
    {
        if (_disposed) return;
        if (PcLayoutKey(PcChannelsForLayout()) != _pcLayoutKey) RebuildKeys();
        ApplyPcMode();
        if (Pc.IsConnected) NotifyConnected("pc", L.T("Računalo spojeno: "), L.T("Računalo"), Pc.Name);
        StateChanged?.Invoke();
    }

    // ------------------------------------------------------------ ASUS, MSI, Corsair, Razer

    private string _rgbKey = "";

    private void OnRgbChanged()
    {
        if (_disposed) return;
        if (PcLayoutKey(PcChannelsForLayout()) != _pcLayoutKey) RebuildKeys();
        string key = string.Join("|", Rgb.Devices.Select(d => $"{d.Config.Id},{d.Config.Enabled},{d.Config.LedsPerChannel},{d.Connected}"));
        if (key != _rgbKey)
        {
            _rgbKey = key;
            Settings.RgbDevices = Rgb.SnapshotConfigs();
            SaveSoon();
        }
        RgbChanged?.Invoke();
        StateChanged?.Invoke();
    }

    /// <summary>Pozvati nakon uključivanja ili isključivanja podrške za neku marku.</summary>
    public void RgbSettingsChanged()
    {
        Rgb.SetBrands(Settings.RgbBrands);
        Rgb.Tick();
        SaveSoon();
        StateChanged?.Invoke();
    }

    /// <summary>Izvori u modulu „Skeniranje novih uređaja“: postojeći uređaji programa i nove marke.</summary>
    public static readonly (string Id, string Name)[] BuiltinScanSources =
    {
        ("asrock", "ASRock Polychrome (USB)"), ("fury", "Kingston Fury memorija (SMBus)"), ("wled", "WLED trake (mreža)")
    };

    /// <summary>Modul „Skeniranje novih uređaja“: traži samo odabrane izvore. Vraća opis rezultata.</summary>
    public async Task<string> ScanNewDevicesAsync(IReadOnlyCollection<string> sources)
    {
        Log.Write("Skeniranje: " + string.Join(", ", sources));
        var parts = new List<string>();
        if (sources.Contains("asrock"))
        {
            if (!Settings.PcEnabled) parts.Add("ASRock: " + L.T("isključeno"));
            else if (Pc.IsConnected) parts.Add("ASRock: " + L.T("već spojen"));
            else
            {
                bool ok = await Task.Run(() => Pc.TryConnect());
                parts.Add("ASRock: " + (ok ? L.T("spojen") : L.T("nije pronađen")));
            }
        }
        if (sources.Contains("fury"))
        {
            if (!Settings.RamEnabled) parts.Add("Kingston Fury: " + L.T("isključeno"));
            else if (Ram.IsConnected) parts.Add("Kingston Fury: " + L.F("{0} modula", Ram.StickCount));
            else if (!PawnIoHost.IsElevated) parts.Add("Kingston Fury: " + L.T("treba administrator"));
            else
            {
                bool ok = await Task.Run(() => Ram.TryConnect());
                parts.Add("Kingston Fury: " + (ok ? L.F("{0} modula", Ram.StickCount) : L.T("nije pronađena")));
                OnRamChanged();
            }
        }
        if (sources.Contains("wled"))
        {
            if (!Settings.WledEnabled) parts.Add("WLED: " + L.T("isključeno"));
            else
            {
                int n = await Wled.DiscoverAsync();
                parts.Add("WLED: " + L.F("pronađeno {0}", n));
            }
        }
        var rgb = sources.Where(s => RgbDeviceManager.Sources.Any(x => x.Id == s)).ToList();
        if (rgb.Count > 0) parts.Add(await Rgb.ScanAsync(rgb));
        StateChanged?.Invoke();
        return parts.Count == 0 ? L.T("Ništa nije odabrano.") : string.Join("  ·  ", parts);
    }

    // ------------------------------------------------------------ WLED (LED trake na mreži)

    private void OnWledChanged()
    {
        if (_disposed) return;
        if (PcLayoutKey(PcChannelsForLayout()) != _pcLayoutKey) RebuildKeys();
        // spremi samo kad se promijenilo nešto što se pamti (novi uređaj, adresa, broj LED-ica, postavke)
        string key = string.Join("|", Wled.SnapshotConfigs().Select(c => $"{c.Id},{c.Host},{c.Name},{c.Leds},{c.Enabled},{c.Follow},{c.OffOnExit},{c.Points},{c.UseSections}," +
            string.Join(";", (c.Sections ?? new()).Select(x => x == null ? "" : x.Side + x.Count + (x.Reverse ? "r" : "")))));
        if (key != _wledSavedKey) { _wledSavedKey = key; SaveSoon(); }
        WledChanged?.Invoke();
        StateChanged?.Invoke();
    }

    private string _wledSavedKey;

    /// <summary>Pozvati nakon uključivanja ili isključivanja WLED-a ili automatskog traženja.</summary>
    /// <summary>Pozvati nakon promjene postavki video pozadine.</summary>
    public void WallpaperSettingsChanged()
    {
        Wallpaper.Apply(Settings.Wallpaper);
        SaveSoon();
        WallpaperChanged?.Invoke();
    }

    public void WledSettingsChanged()
    {
        Wled.AutoDiscover = Settings.WledAutoDiscover;
        if (Wled.Enabled != Settings.WledEnabled)
        {
            Wled.Enabled = Settings.WledEnabled;
            if (Settings.WledEnabled) Task.Run(async () =>
            {
                await Task.WhenAll(Wled.Devices.Select(Wled.RefreshAsync));
                if (Settings.WledAutoDiscover) await Wled.DiscoverAsync();
            });
        }
        RebuildKeys();
        SaveSoon();
        WledChanged?.Invoke();
    }

    // ------------------------------------------------------------ Home Assistant (lampe)

    /// <summary>Spremi adresu i token (token šifriran) i ponovno se spoji.</summary>
    public void SetHaConnection(string url, string token)
    {
        Settings.HaUrl = HomeAssistantManager.NormalizeUrl(url);
        Settings.HaToken = HomeAssistantManager.ProtectToken(token?.Trim());
        Ha.Configure(Settings.HaUrl, token?.Trim());
        SaveSoon();
        if (Settings.HaEnabled) Task.Run(Ha.LoadAsync);
    }

    /// <summary>Pozvati nakon promjene načina izlaza ili tople bijele.</summary>
    public void ApplyHaExitSettings()
    {
        Ha.ExitMode = Settings.HaEnabled ? Settings.HaExit : "keep";
        Ha.WarmKelvin = Settings.HaExitKelvin;
        Ha.WarmBrightness = Settings.HaExitBrightness;
    }

    private void OnSessionEnding(object sender, Microsoft.Win32.SessionEndingEventArgs e)
    {
        Log.Write("Windows se gasi ili odjavljuje (" + e.Reason + "): vraćam uređaje i lampe.");
        Dispose();
    }

    public string HaPlainToken => HomeAssistantManager.UnprotectToken(Settings.HaToken);

    /// <summary>Pozvati nakon promjene postavki Home Assistanta (uključeno, lampe, boje, izlaz).</summary>
    public void HaSettingsChanged()
    {
        ApplyHaExitSettings();
        UpdateHa();
        SaveSoon();
        HaChanged?.Invoke();
        StateChanged?.Invoke();
    }

    /// <summary>Postavke lampe (stvara se kad je korisnik prvi put dira).</summary>
    public HaLampConfig HaLamp(string entityId, string name)
    {
        var l = Settings.HaLamps.FirstOrDefault(x => x.EntityId == entityId);
        if (l == null) Settings.HaLamps.Add(l = new HaLampConfig { EntityId = entityId, Name = name ?? "" });
        else if (!string.IsNullOrEmpty(name)) l.Name = name;
        return l;
    }

    private bool _haCycling;

    /// <summary>Boja dovoljno svijetla za lampu (crna i jako tamne boje lampu ne upale).</summary>
    public static bool HaUsableColor(Color c) => Math.Max(c.R, Math.Max(c.G, c.B)) >= 48;

    /// <summary>
    /// Boje teme bez crnih i jako tamnih (lampa ih preskače i uzima sljedeću). Ako su sve tamne,
    /// najsvjetlija se pojača do pune svjetline, da lampa ipak dobije nijansu teme.
    /// </summary>
    public static Color[] HaBrightColors(Color[] colors)
    {
        var ok = colors.Where(HaUsableColor).ToArray();
        if (ok.Length > 0) return ok;
        var c = colors.OrderByDescending(x => Math.Max(x.R, Math.Max(x.G, x.B))).First();
        int m = Math.Max(c.R, Math.Max(c.G, c.B));
        return m == 0 ? new[] { Color.White } : new[] { Color.FromArgb(c.R * 255 / m, c.G * 255 / m, c.B * 255 / m) };
    }

    /// <summary>Boje teme za lampe: boje trenutnog efekta (statično = Boja 1, efekti s prijelazom = sve boje u upotrebi).</summary>
    public Color[] HaThemeColors()
    {
        var lc = EffectiveProfile == null ? null : ActiveLighting;
        if (lc == null) return new[] { Color.FromArgb(0, 200, 255) };
        var p = lc.Current;
        string[] hex = EffectParams.SupportsMultiColors(lc.Effect) ? p.ActiveColors()
            : new[] { p.Color1 ?? lc.Color1, p.Color2 ?? lc.Color2 };
        var cols = hex.Where(h => !string.IsNullOrEmpty(h)).Select(h => ColorUtil.Parse(h, Color.Empty)).Where(c => !c.IsEmpty).ToArray();
        return cols.Length > 0 ? cols : new[] { Color.FromArgb(0, 200, 255) };
    }

    /// <summary>Izračunaj boje za lampe koje prate temu i predaj ih slanju (slanje samo skuplja i ograničava pozive).</summary>
    public void UpdateHa()
    {
        if (_disposed) return;
        bool dark = AllDark;
        // ako se lampe ne gase s ostalom rasvjetom, ostaju u zadnjim bojama
        if (dark && !Settings.HaOffWhenDark && Settings.HaEnabled) return;
        var targets = new Dictionary<string, HaTarget>();
        _haCycling = false;
        Ha.SetUserOff(Settings.HaEnabled && !IsExcluded("ha")
            ? Settings.HaLamps.Where(l => l.Follow && IsExcluded(HaDeviceId(l.EntityId))).Select(l => l.EntityId) : null);
        if (Settings.HaEnabled && !IsExcluded("ha"))
        {
            var colors = HaBrightColors(HaThemeColors());
            int bri = Math.Clamp(EffectiveProfile != null ? ActiveLighting.Brightness : 100, 0, 100);
            int i = 0;
            var lights = Ha.Lights;
            // stalna Boja N: ako je tamna, uzima se prva sljedeća svijetla boja teme
            var all = HaThemeColors();
            int SlotIndex(int n)
            {
                for (int k = 0; k < all.Length; k++)
                {
                    var c = all[(n + k) % all.Length];
                    int at = Array.IndexOf(colors, c);
                    if (at >= 0) return at;
                }
                return 0;
            }
            foreach (var lamp in Settings.HaLamps.Where(l => l.Follow))
            {
                // lampa bez boje (samo pali/gasi): upali se, ne broji se u redoslijedu boja
                var hl = lights.FirstOrDefault(x => x.EntityId == lamp.EntityId);
                if (IsExcluded(HaDeviceId(lamp.EntityId)))
                {
                    // ugašena G tipkom: ostaje ugašena i ne prima boje efekta
                    targets[lamp.EntityId] = new HaTarget(false, Color.Black, 0, PowerOnly: hl != null && !hl.SupportsColor);
                    continue;
                }
                if (hl != null && !hl.SupportsColor)
                {
                    targets[lamp.EntityId] = new HaTarget(!dark && bri > 0, Color.White, 100, PowerOnly: true);
                    continue;
                }
                int idx = lamp.Slot > 0 ? SlotIndex(lamp.Slot - 1) : Settings.HaSpread ? i : 0;
                i++;
                int pct = bri <= 0 ? 0 : Math.Max(1, (int)Math.Round(bri * lamp.Brightness / 100.0));
                if (lamp.Mode == "effect" && !string.IsNullOrEmpty(lamp.Effect))
                {
                    // ugrađeni efekt lampe (npr. duga na traci): vrti ga sama lampa, SVITAC ga samo uključi
                    targets[lamp.EntityId] = new HaTarget(!dark && pct > 0, Color.White, pct, Effect: lamp.Effect);
                    continue;
                }
                if (lamp.Mode == "cycle" && colors.Length > 1)
                {
                    // izmjena boja: svakih CycleSeconds sljedeća boja teme, svaka lampa kreće od svoje boje
                    long step = Environment.TickCount64 / 1000 / Math.Clamp(lamp.CycleSeconds, 3, 120);
                    idx += (int)(step % colors.Length);
                    _haCycling = true;
                }
                var col = colors[idx % colors.Length];
                targets[lamp.EntityId] = new HaTarget(!dark && pct > 0, col, pct);
            }
        }
        bool same = targets.Count == HaTargets.Count && targets.All(kv => HaTargets.TryGetValue(kv.Key, out var t) && t == kv.Value);
        if (same) return;
        HaTargets = targets;
        Ha.SetTargets(targets);
        HaTargetsChanged?.Invoke();
    }

    // ------------------------------------------------------------ memorija (Kingston Fury)

    /// <summary>Samo za snimke zaslona: nacrtaj module memorije i kad nisu spojeni.</summary>
    public int PreviewRamSticks { get; set; }

    /// <summary>Spajanje memorije: jednom pri pokretanju i kad se opcija uključi (SMBus se ne pretražuje stalno).</summary>
    public void TryConnectRam()
    {
        if (!Settings.RamEnabled || Ram.IsConnected || _ramConnecting || _disposed) return;
        if (!PawnIoHost.IsElevated)
        {
            StateChanged?.Invoke();
            return;
        }
        _ramConnecting = true;
        Task.Run(() => Ram.TryConnect()).ContinueWith(_ => _ui.Post(__ => { _ramConnecting = false; StateChanged?.Invoke(); }, null));
    }

    /// <summary>Gumb „Oživi tamni modul“: ponovno traženje modula s više pokušaja (samo RGB registri, nikad SPD).</summary>
    public Task<string> ReviveRamAsync()
    {
        if (!PawnIoHost.IsElevated) return Task.FromResult(L.T("Za memoriju program mora raditi kao administrator."));
        if (_ramConnecting) return Task.FromResult(L.T("Spajam…"));
        _ramConnecting = true;
        StateChanged?.Invoke();
        return Task.Run(() =>
        {
            bool ok;
            try { ok = Ram.Revive(); }
            catch (Exception ex) { Log.Write("RAM: oživljavanje nije uspjelo: " + ex.Message); return L.T("Greška: ") + ex.Message; }
            int found = Ram.StickCount;
            var miss = Ram.Unconfirmed;
            if (!Settings.RamEnabled) Ram.Release();      // upravljanje je isključeno: samo popravi izgled i pusti module
            if (!ok) return Ram.Status;
            string msg = L.F("Pronađeno modula: {0}.", found);
            if (miss.Count > 0)
                msg += " " + L.F("Ne odgovara pouzdano: {0}. Isključi računalo iz struje na minutu pa pokušaj ponovno.", string.Join(", ", miss.Select(x => $"0x{x:X2}")));
            return msg;
        }).ContinueWith(t => { _ui.Post(_ => { _ramConnecting = false; StateChanged?.Invoke(); }, null); return t.Result; });
    }

    public string RamStatus =>
        !Settings.RamEnabled ? L.T("Isključeno.") :
        !PawnIoHost.IsElevated ? L.T("Za memoriju program mora raditi kao administrator.") :
        _ramConnecting ? L.T("Spajam…") : Ram.Status;

    public void RamSettingsChanged()
    {
        if (!Settings.RamEnabled) Task.Run(() => Ram.Release());
        else TryConnectRam();
        SaveSoon();
        StateChanged?.Invoke();
    }

    private void OnRamChanged()
    {
        if (_disposed) return;
        int ram = Settings.RamEnabled && Ram.IsConnected ? Ram.StickCount : PreviewRamSticks;
        if (ram != _ramInLayout) RebuildKeys();
        StateChanged?.Invoke();
    }

    // ------------------------------------------------------------ ventilatori i temperature (samo čitanje)

    private void StartFans()
    {
        Fans.SetPlan(FanPlan.From(Settings));
        if (Settings.FansEnabled && PawnIoHost.IsElevated && !_disposed) Fans.Start();
    }

    public FanProfile ActiveFanProfile => Settings.FanProfiles.FirstOrDefault(p => p.Id == Settings.ActiveFanProfile);

    /// <summary>Promjena profila ventilatora (stranica, izbornik u traci ili tipka miša).</summary>
    public void SetFanProfile(string id)
    {
        if (!FanProfile.Ids.Contains(id) || Settings.ActiveFanProfile == id) return;
        Settings.ActiveFanProfile = id;
        Log.Write("Ventilatori: profil " + id);
        FanSetupChanged();
    }

    public void NextFanProfile()
    {
        int i = Array.IndexOf(FanProfile.Ids, Settings.ActiveFanProfile);
        SetFanProfile(FanProfile.Ids[(i + 1) % FanProfile.Ids.Length]);
        Notify?.Invoke(L.T("Ventilatori: ") + FanProfile.DisplayName(Settings.ActiveFanProfile));
    }

    /// <summary>Promijenjene krivulje, nazivi, pumpe ili profil: nova slika postavki za pozadinsku nit.</summary>
    public void FanSetupChanged()
    {
        Fans.SetPlan(FanPlan.From(Settings));
        SaveSoon();
        FansUpdated?.Invoke();
    }

    public void TestFanChannel(int channel) => Fans.TestChannel(channel);

    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Suspend) { Log.Write("Ventilatori: spavanje, vraćam BIOS-u."); Fans.Suspend(true); }
        else if (e.Mode == Microsoft.Win32.PowerModes.Resume) Task.Delay(5000).ContinueWith(_ => Fans.Suspend(false));
    }

    public string FansStatus =>
        !Settings.FansEnabled ? L.T("Isključeno.") :
        !PawnIoHost.IsElevated ? L.T("Za ventilatore program mora raditi kao administrator.") :
        Fans.Status;

    public void FansSettingsChanged()
    {
        if (Settings.FansEnabled) StartFans();
        else Task.Run(() => Fans.Stop());
        SaveSoon();
        FansUpdated?.Invoke();
    }

    /// <summary>Boje palete (ugrađene ili vlastite) po Id-u; null ako je nema.</summary>
    public Color[] PaletteColors(string id)
    {
        var def = Palettes.All.FirstOrDefault(p => p.Id == id);
        string[] hex = def?.Colors ?? Settings.CustomPalettes.FirstOrDefault(p => p.Id == id)?.Colors;
        return hex == null || hex.Length == 0 ? null : hex.Select(h => ColorUtil.Parse(h)).ToArray();
    }

    /// <summary>Boja palete na položaju 0..1 (lijevo → desno preko tipkovnice).</summary>
    public static Color PaletteAt(Color[] pal, float x)
    {
        if (pal.Length == 1) return pal[0];
        float f = Math.Clamp(x, 0, 1) * (pal.Length - 1);
        int i = Math.Min((int)f, pal.Length - 2);
        return ColorUtil.Lerp(pal[i], pal[i + 1], f - i);
    }

    /// <summary>
    /// Završno stanje tipkovnice pri izlazu (petlja efekata je već zaustavljena). Vraća true ako tipkovnica treba ostati
    /// u host načinu (ugašena, boja, paleta ili ugrađeni efekt), a false za povratak na ugrađeni profil tipkovnice.
    /// </summary>
    private bool ApplyKeyboardExit()
    {
        string mode = Settings.ExitKeyboard;
        if (!Keyboard.IsConnected) return mode != "onboard";
        Log.Write("Izlaz: tipkovnica → " + mode);
        try
        {
            var color = ColorUtil.Parse(Settings.ExitColor, Color.FromArgb(255, 122, 0));
            switch (mode)
            {
                case "onboard":
                    return false;
                case "color":
                    Engine.PushFinal(_ => color);
                    return true;
                case "palette":
                {
                    var pal = PaletteColors(Settings.ExitPalette) ?? new[] { color };
                    Engine.PushFinal(k => PaletteAt(pal, k.NX));
                    return true;
                }
                case "effect":
                {
                    var fx = Settings.ExitEffect == "breathe" ? G815Keyboard.FirmwareEffect.Breathe : G815Keyboard.FirmwareEffect.Cycle;
                    if (Keyboard.SetFirmwareEffect(fx, color, Settings.ExitEffectSeconds * 1000)) return true;
                    // tipkovnica ne prihvaća ugrađeni efekt: barem ostavi boju
                    Engine.PushFinal(_ => color);
                    return true;
                }
                default:
                    Engine.PushFinal(_ => Color.Black);
                    return true;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Izlaz: tipkovnica: " + ex.Message);
            return mode != "onboard";
        }
    }

    // ------------------------------------------------------------ obavijesti o spajanju

    /// <summary>Uređaji se pri pokretanju spajaju jedan za drugim; skupljamo ih i javljamo jednom obaviješću
    /// kad se ~2,5 s ništa novo ne spoji (najkasnije 10 s nakon prvog).</summary>
    private void NotifyConnected(string key, string single, string kind, string name)
    {
        if (_disposed) return;
        if (_connPending.Count == 0) _connFirst = DateTime.Now;
        _connLast = DateTime.Now;
        _connPending.RemoveAll(c => c.Key == key);
        _connPending.Add((key, single, kind, name));
        _connNotifyTimer.Start();
    }

    private void FlushConnectedIfDue()
    {
        var now = DateTime.Now;
        if (_connPending.Count == 0) { _connNotifyTimer.Stop(); return; }
        if ((now - _connLast).TotalSeconds < 2.5 && (now - _connFirst).TotalSeconds < 10) return;
        _connNotifyTimer.Stop();
        string msg = _connPending.Count == 1
            ? _connPending[0].Single + _connPending[0].Name
            : L.T("Spojeni uređaji:") + "\n" + string.Join("\n", _connPending.Select(c => "• " + c.Kind + ": " + c.Name));
        _connPending.Clear();
        Notify?.Invoke(msg);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _connectTimer.Stop();
        _watchTimer.Stop();
        _saveTimer.Stop();
        _connNotifyTimer.Stop();
        _display.Dispose();
        Player.StopAll();
        if (Recorder.IsRecording) Recorder.Stop();
        Hook.Dispose();
        Wallpaper.Dispose();
        var matterTask = Task.Run(Matter.Dispose);
        Engine.Dispose();
        // lampe u Home Assistantu idu preko mreže (oblak ~1 s), pa usporedo s ostalim uređajima
        Microsoft.Win32.SystemEvents.SessionEnding -= OnSessionEnding;
        ApplyHaExitSettings();
        var haTask = Task.Run(Ha.Release);
        bool dark = Settings.LightsOffOnExit;
        bool kbHost = ApplyKeyboardExit();
        Keyboard.Release(stayDark: kbHost);
        Mouse.Release(dark);
        Pc.Release(dark);
        Ram.Release(dark);
        Wled.Release(dark);
        Wled.Dispose();
        Rgb.Release(dark);
        Settings.RgbDevices = Rgb.SnapshotConfigs();
        try { haTask.Wait(12000); } catch { }
        try { matterTask.Wait(5000); } catch { }
        Ha.Dispose();
        if (Settings.HaEnabled) Settings.HaSnapshots = Ha.SnapshotsCopy();   // što nije vraćeno, vraća se pri sljedećem izlazu
        Settings.WledDevices = Wled.SnapshotConfigs();
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        Fans.Stop();
        PawnIoHost.RemoveIfOurs();
        SettingsStore.Save(Settings);
    }
}

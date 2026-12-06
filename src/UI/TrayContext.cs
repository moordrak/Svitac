namespace Svitac;

internal static class IconFactory
{
    private static Icon _icon;
    private static readonly Dictionary<int, Icon> Sizes = new();

    /// <summary>Ikona programa (svitac u šesterokutu), ugrađena kao res/svitac.ico sa svim veličinama.</summary>
    public static Icon AppIcon => _icon ??= Load();

    /// <summary>Ikona u određenoj veličini (Windows bira najbližu sliku iz .ico datoteke).</summary>
    public static Icon LogoIcon(int size)
    {
        if (!Sizes.TryGetValue(size, out var ic)) Sizes[size] = ic = new Icon(AppIcon, size, size);
        return ic;
    }

    /// <summary>Mala ikona za tray (16 px na 100 %, veća na većem skaliranju).</summary>
    public static Icon TrayIcon => LogoIcon(SystemInformation.SmallIconSize.Width);

    private static Icon Load()
    {
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("svitac.ico");
        return s != null ? new Icon(s) : SystemIcons.Application;
    }
}

/// <summary>Aplikacija živi u trayu; glavni prozor se otvara po potrebi.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly AppController _c;
    private readonly NotifyIcon _icon;
    private readonly SynchronizationContext _ui;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _profilesMenu, _fansMenu, _lightsOff, _status, _open, _reconnect, _exit;
    private MainForm _form;

    public TrayContext(bool startHidden)
    {
        Current = this;
        _ui = SynchronizationContext.Current;
        _c = new AppController();
        Theme.Use(Theme.Parse(_c.Settings.UiTheme));

        _menu = new ContextMenuStrip { Renderer = new DarkRenderer(), BackColor = Theme.Surface, ForeColor = Theme.TextSoft, Font = Theme.UiFont(10f) };
        _status = new ToolStripMenuItem("…") { Enabled = false };   // naslov popisa uređaja
        _profilesMenu = new ToolStripMenuItem();
        _fansMenu = new ToolStripMenuItem();
        _lightsOff = new ToolStripMenuItem { CheckOnClick = true };
        _lightsOff.CheckedChanged += (_, _) => _c.SetLightsOff(_lightsOff.Checked);
        _open = new ToolStripMenuItem("", null, (_, _) => ShowForm()) { Font = Theme.UiFont(10f, FontStyle.Bold) };
        _reconnect = new ToolStripMenuItem("", null, (_, _) => _c.Reconnect());
        _exit = new ToolStripMenuItem("", null, (_, _) => Exit());

        _menu.Items.Add(_open);
        _menu.Items.Add(_status);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_profilesMenu);
        _menu.Items.Add(_fansMenu);
        _menu.Items.Add(_lightsOff);
        _menu.Items.Add(_reconnect);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_exit);
        _menu.Opening += (_, _) => RebuildMenu();

        _icon = new NotifyIcon
        {
            Icon = IconFactory.TrayIcon,
            Text = "SVITAC",
            Visible = true,
            ContextMenuStrip = _menu
        };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowForm(); };

        _c.Notify += msg => _icon.ShowBalloonTip(2500, "SVITAC", msg, ToolTipIcon.Info);
        _c.StateChanged += UpdateTooltip;
        _c.FansUpdated += () => { if ((DateTime.Now - _tipTime).TotalSeconds >= 5) UpdateTooltip(); };
        UpdateTooltip();

        if (!startHidden) ShowForm();
    }

    public void PostShow() => _ui?.Post(_ => ShowForm(), null);

    /// <summary>Zatvara i ponovno otvara glavni prozor (nakon promjene jezika), na istom mjestu.</summary>
    public void ReopenForm()
    {
        if (_form == null || _form.IsDisposed) return;
        var bounds = _form.WindowState == FormWindowState.Normal ? _form.Bounds : _form.RestoreBounds;
        var state = _form.WindowState;
        int page = _form.CurrentPage;
        _form.Close();
        _form = new MainForm(_c) { StartPosition = FormStartPosition.Manual, Bounds = bounds };
        _form.FormClosed += (s, _) => { if (ReferenceEquals(_form, s)) _form = null; };
        _form.ShowPage(page);
        _form.Show();
        if (state == FormWindowState.Maximized) _form.WindowState = state;
        _form.Activate();
        UpdateTooltip();
    }

    private void RebuildMenu()
    {
        _menu.BackColor = Theme.Surface;
        _menu.ForeColor = Theme.TextSoft;
        _open.Text = L.T("Otvori SVITAC");
        _profilesMenu.Text = L.T("Profil");
        _lightsOff.Text = L.T("Ugasi osvjetljenje");
        // rasvjetu može ugasiti i Google Home, pa kvačica prati stvarno stanje
        if (_lightsOff.Checked != _c.UserLightsOff) _lightsOff.Checked = _c.UserLightsOff;
        _reconnect.Text = L.T("Ponovno spoji uređaje");
        _exit.Text = L.T("Izlaz");
        _status.Text = L.T("Uređaji u efektima");
        RebuildDevices();
        _fansMenu.Text = L.T("Ventilatori");
        _fansMenu.Visible = _c.Settings.FansEnabled;
        _fansMenu.DropDownItems.Clear();
        foreach (var id in FanProfile.Ids)
        {
            string fid = id;
            _fansMenu.DropDownItems.Add(new ToolStripMenuItem(FanProfile.DisplayName(fid), null, (_, _) => _c.SetFanProfile(fid))
            {
                Checked = _c.Settings.ActiveFanProfile == fid
            });
        }
        _profilesMenu.DropDownItems.Clear();
        foreach (var p in _c.Settings.Profiles)
        {
            string name = p.Name;
            var item = new ToolStripMenuItem(name, null, (_, _) =>
            {
                _c.SetActiveProfile(name);
            })
            {
                Checked = _c.EffectiveProfile == p
            };
            _profilesMenu.DropDownItems.Add(item);
        }
    }

    private readonly List<ToolStripItem> _deviceItems = new();

    /// <summary>Svi uređaji ispod naslova: kvačica = uređaj prati efekte, klik ga isključuje ili uključuje.</summary>
    private void RebuildDevices()
    {
        foreach (var it in _deviceItems) { _menu.Items.Remove(it); it.Dispose(); }
        _deviceItems.Clear();
        var s = _c.Settings;
        var m = _c.Mouse;
        var list = new (string Id, string Name, bool Enabled, bool Connected, string Detail)[]
        {
            ("kb", _c.Keyboard.IsConnected ? _c.Keyboard.DeviceName : "G815", true, _c.Keyboard.IsConnected,
                _c.Keyboard.IsConnected ? L.T("spojena") : L.T("nije spojena")),
            ("mouse", m.IsConnected ? m.Name : L.T("Miš"), s.MouseEnabled, m.IsConnected,
                !s.MouseEnabled ? L.T("isključeno") : !m.IsConnected ? L.T("nije pronađen") : m.Battery >= 0 ? $"{m.Battery} %" : L.T("spojen")),
            ("pc", "ASRock RGB", s.PcEnabled, _c.Pc.IsConnected,
                !s.PcEnabled ? L.T("isključeno") : _c.Pc.IsConnected ? L.T("spojen") : L.T("nije pronađen")),
            ("ram", "Kingston Fury", s.RamEnabled, _c.Ram.IsConnected,
                !s.RamEnabled ? L.T("isključeno") : _c.Ram.IsConnected ? L.F("{0} modula", _c.Ram.StickCount) : L.T("nije spojena")),
            ("wled", "WLED", s.WledEnabled && _c.Wled.Devices.Count > 0, _c.Wled.Devices.Any(d => d.Online),
                !s.WledEnabled ? L.T("isključeno") : _c.Wled.Devices.Count == 0 ? L.T("nema uređaja")
                    : L.F("{0} / {1} na mreži", _c.Wled.Devices.Count(d => d.Online), _c.Wled.Devices.Count)),
            ("rgb", L.T("Ostali RGB"), s.RgbBrands.Count > 0 && _c.Rgb.Devices.Count > 0, _c.Rgb.Devices.Any(d => d.Connected),
                s.RgbBrands.Count == 0 ? L.T("isključeno") : _c.Rgb.Devices.Count == 0 ? L.T("nema uređaja")
                    : L.F("{0} / {1} spojeno", _c.Rgb.Devices.Count(d => d.Connected), _c.Rgb.Devices.Count)),
            ("ha", "Home Assistant", s.HaEnabled && s.HaLamps.Any(l => l.Follow), _c.Ha.Connected,
                !s.HaEnabled ? L.T("isključeno") : !_c.Ha.Connected ? L.T("nije spojen") : L.F("{0} lampi", s.HaLamps.Count(l => l.Follow)))
        };
        int at = _menu.Items.IndexOf(_status) + 1;
        foreach (var d in list)
        {
            string id = d.Id;
            bool excluded = _c.IsExcluded(id);
            var item = new ToolStripMenuItem((d.Connected ? "● " : "○ ") + d.Name + "  –  " + d.Detail)
            {
                Checked = d.Enabled && !excluded,
                Enabled = d.Enabled,
                ToolTipText = excluded ? L.T("Isključen iz efekata – klik ga uključuje.") : L.T("Prati efekte – klik ga isključuje iz efekata.")
            };
            item.Click += (_, _) => _c.SetExcluded(id, !excluded);
            _menu.Items.Insert(at++, item);
            _deviceItems.Add(item);
        }
    }

    private DateTime _tipTime;

    private void UpdateTooltip()
    {
        _tipTime = DateTime.Now;
        var lines = new List<string>
        {
            KeyboardLine()
        };
        var m = _c.Mouse;
        if (_c.Settings.MouseEnabled && m.IsConnected)
        {
            var parts = new List<string>();
            if (m.Battery >= 0) parts.Add(L.T("baterija") + $" {m.Battery} %" + (m.Charging ? " ⚡" : ""));
            if (m.CurrentDpi > 0) parts.Add($"{m.CurrentDpi} DPI");
            if (m.ReportRate > 0) parts.Add($"{m.ReportRate} Hz");
            if (m.ActiveSlot > 0) parts.Add(L.F("profil miša {0}", m.ActiveSlot));
            lines.Add(m.Name + (parts.Count > 0 ? ": " + string.Join(" · ", parts) : ""));
        }
        var fans = _c.Settings.FansEnabled ? _c.Fans.Snapshot : null;
        if (fans != null && (fans.CpuTemp != null || fans.GpuTemp != null))
        {
            var parts = new List<string>();
            if (fans.CpuTemp is float ct) parts.Add($"CPU {ct:0} °C");
            if (fans.GpuTemp is float gt) parts.Add($"GPU {gt:0} °C");
            var cpuFan = fans.Fans.FirstOrDefault(f => f.Rpm > 0);
            if (cpuFan != null) parts.Add($"{cpuFan.Rpm:0} o/min");
            if (_c.Settings.ActiveFanProfile != "bios") parts.Add(FanProfile.DisplayName(_c.Settings.ActiveFanProfile));
            lines.Add(string.Join(" · ", parts));
        }
        string t = string.Join("\n", lines);
        _icon.Text = t.Length > 127 ? t[..127] : t;   // Windows dopušta najviše 127 znakova
    }

    /// <summary>Prvi redak oblačića: naziv tipkovnice i banka; profil samo kad nije zadani (prvi) profil.</summary>
    private string KeyboardLine()
    {
        var kb = _c.Keyboard;
        string name = kb.IsConnected && !string.IsNullOrWhiteSpace(kb.DeviceName) ? kb.DeviceName : "SVITAC";
        var p = _c.EffectiveProfile;
        bool custom = p != null && _c.Settings.Profiles.Count > 0 && !ReferenceEquals(p, _c.Settings.Profiles[0]);
        return name + (custom ? " · " + p.Name : "") + $" (M{_c.Bank})"
            + (kb.IsConnected ? "" : " · " + L.T("tipkovnica nije spojena"));
    }

    private bool _creatingForm;

    /// <summary>
    /// Otvara glavni prozor. Uvijek postoji najviše jedan: klik, dvoklik ili više brzih klikova na ikonu
    /// u trayu (i signal iz drugog pokretanja) samo aktiviraju postojeći prozor.
    /// </summary>
    private void ShowForm()
    {
        if (_creatingForm) return;   // prozor se upravo stvara (npr. drugi klik dok se prvi još obrađuje)
        if (_form == null || _form.IsDisposed)
        {
            _creatingForm = true;
            try
            {
                var form = new MainForm(_c);
                form.FormClosed += (s, _) => { if (ReferenceEquals(_form, s)) _form = null; };
                _form = form;
            }
            finally
            {
                _creatingForm = false;
            }
        }
        _form.Show();
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
        _form.BringToFront();
    }

    /// <summary>Trenutni primjerak (za uredan izlaz iz drugih dijelova programa).</summary>
    public static TrayContext Current { get; private set; }

    public void RequestExit() => Exit();

    private void Exit()
    {
        _form?.Close();
        _icon.Visible = false;
        _icon.Dispose();
        _c.Dispose();
        ExitThread();
    }
}

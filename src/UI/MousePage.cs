using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Svitac;

/// <summary>
/// Stranica „Miš“: DPI razine, DPI shift, brzina izvještavanja, radnje tipki i ugrađeni profili (G502 X PLUS).
/// Postavke se čitaju iz miša i upisuju u njegovu ugrađenu memoriju, pa rade i kad SVITAC nije pokrenut.
/// </summary>
internal sealed class MousePage : Panel
{
    private readonly AppController _c;
    private readonly Action<int> _showPage;
    private MouseConfig _cfg;
    private MouseState _state;
    private bool _busy, _dirty, _loading;
    private string _role = "G6";
    private int _stage = 1;
    private string _statusText = "";
    private bool _statusError;

    private TeleBox _tBat, _tDpi, _tRate, _tSlot;
    private Button _readBtn, _applyBtn, _enableBtn;
    private Label _status;
    private SegmentBar _tabs;
    private MouseDiagram _diagram;
    private readonly Control[] _panels = new Control[3];

    private FlowLayoutPanel _stages;
    private Label _stageTitle, _rangeLbl;
    private TrackBar _dpiBar;
    private NumericUpDown _dpiNum;
    private Button _defBtn, _addBtn, _delBtn;
    private ComboBox _shiftCombo;

    private ListBox _btnList;
    private Label _btnTitle, _btnNote;
    private ComboBox _actCombo;

    private SegmentBar _rateSeg;
    private static readonly int[] _rateValues = { 125, 250, 500, 1000 };
    private FlowLayoutPanel _slotRow;
    private readonly List<HexButton> _slots = new();
    private Label _slotInfo, _modeInfo;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 5000 };

    // tvornički raspored G502 X PLUS – prikazuje se dok miš nije spojen
    private static readonly string[] DefaultRoles = { "L", "R", "M", "TL", "TR", "G4", "G5", "G6", "G7", "G8", "G9" };

    public MousePage(AppController c, Action<int> showPage)
    {
        _c = c;
        _showPage = showPage;
        BackColor = Theme.Ground;
        _cfg = SettingsStore.Clone(_c.Settings.MouseSetup ?? new MouseConfig());
        Build();
        _c.StateChanged += OnStateChanged;
        _timer.Tick += (_, _) => PollLive();
        LoadUi();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _c.StateChanged -= OnStateChanged;
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }

    // ================================================================= izgled

    private void Build()
    {
        // ---- gornja traka: stanje miša i gumbi
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tBat = new TeleBox(L.T("Baterija"), 96) { Template = "100 % ⚡" };
        _tDpi = new TeleBox("DPI", 92) { Template = "25600" };
        _tRate = new TeleBox(L.T("Odziv"), 92) { Template = "1000 Hz" };
        _tSlot = new TeleBox(L.T("Profil u mišu"), 110) { Template = "0 / 0" };
        foreach (var t in new[] { _tBat, _tDpi, _tRate, _tSlot }) { t.Fit(); top.Controls.Add(t); }
        _readBtn = Ui.Btn(L.T("Pročitaj iz miša"), (_, _) => Read(_cfg.Slot), 170);
        _readBtn.Margin = new Padding(16, 4, 3, 3);
        _applyBtn = Ui.Btn(L.T("Primijeni"), (_, _) => Apply(), 150);
        _applyBtn.Margin = new Padding(6, 4, 3, 3);
        Primary(_applyBtn);
        _enableBtn = Ui.Btn(L.T("Uključi miš"), (_, _) =>
        {
            _c.Settings.MouseEnabled = true;
            _c.MouseSettingsChanged();
            SetStatus(L.T("Tražim miš…"), false);
        }, 150);
        _enableBtn.Margin = new Padding(16, 4, 3, 3);
        Primary(_enableBtn);
        _status = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.AddRange(new Control[] { _readBtn, _applyBtn, _enableBtn, _status });

        // ---- kartice
        var tabRow = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Ground };
        var tabNames = new[] { L.T("DPI i senzor"), L.T("Tipke"), L.T("Izvedba i memorija") };
        int tabW;
        using (var tf = Theme.Mono(11f))
            tabW = tabNames.Max(n => TextRenderer.MeasureText(n, tf).Width) + 40;   // dugi prijevodi („Performance and memory“) moraju stati
        _tabs = new SegmentBar(tabNames) { Location = new Point(0, 2), Size = new Size(Math.Max(560, tabW * tabNames.Length), 36) };
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            for (int i = 0; i < _panels.Length; i++) _panels[i].Visible = i == _tabs.SelectedIndex;
        };
        tabRow.Controls.Add(_tabs);

        // ---- tijelo: slika miša lijevo, kartica desno
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ground };
        // slika miša je pločica visoka koliko treba crtežu (ne ide do dna stranice)
        var diagramHost = new Panel { Dock = DockStyle.Left, Width = 366, BackColor = Theme.Ground };
        _diagram = new MouseDiagram { Location = new Point(0, 6) };
        diagramHost.Controls.Add(_diagram);
        diagramHost.Resize += (_, _) =>
        {
            int w = diagramHost.ClientSize.Width;
            int h = Math.Min(diagramHost.ClientSize.Height - 12, _diagram.PreferredHeightFor(w));
            _diagram.Bounds = new Rectangle(0, 6, w, Math.Max(200, h));
        };
        _diagram.RoleClicked += role =>
        {
            SelectRole(role);
            if (_tabs.SelectedIndex != 1) _tabs.SelectedIndex = 1;
        };
        var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ground, Padding = new Padding(16, 0, 0, 0) };
        _panels[0] = BuildDpiPanel();
        _panels[1] = BuildButtonsPanel();
        _panels[2] = BuildPerfPanel();
        foreach (var p in _panels) { p.Dock = DockStyle.Fill; p.Visible = false; right.Controls.Add(p); }
        body.Controls.Add(right);
        body.Controls.Add(diagramHost);

        Controls.Add(body);
        Controls.Add(tabRow);
        Controls.Add(top);
        _tabs.SelectedIndex = 0;
    }

    private static Button Primary(Button b)
    {
        b.Tag = "primary";
        return b;
    }

    private static FlowLayoutPanel Scroller()
    {
        var f = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Ground
        };
        CardLayout.Attach(f);
        return f;
    }

    private static Label Note(string text, int width = 560) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(width, 0),
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(3, 6, 3, 3)
    };

    private Control BuildDpiPanel()
    {
        var page = Scroller();

        var levels = Ui.Flow(FlowDirection.TopDown);
        _rangeLbl = Note("");
        levels.Controls.Add(_rangeLbl);
        _stages = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 8), BackColor = Theme.Surface };
        levels.Controls.Add(_stages);

        var row = Ui.Flow();
        _stageTitle = new Label { AutoSize = true, Margin = new Padding(3, 9, 12, 3), Font = Theme.Heading(11f), ForeColor = Theme.Text };
        _dpiNum = new NumericUpDown { Width = 110, Minimum = 50, Maximum = 25600, Increment = 50, Margin = new Padding(3, 6, 3, 3) };
        _dpiNum.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            SetStageDpi((int)_dpiNum.Value);
        };
        row.Controls.Add(_stageTitle);
        row.Controls.Add(_dpiNum);
        row.Controls.Add(new Label { Text = "DPI", AutoSize = true, Margin = new Padding(3, 10, 3, 3), ForeColor = SystemColors.GrayText });
        levels.Controls.Add(row);

        _dpiBar = new TrackBar { Width = 560, Minimum = 100, Maximum = 25600, TickStyle = TickStyle.None, SmallChange = 50, LargeChange = 400, Margin = new Padding(0, 4, 0, 4) };
        _dpiBar.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            SetStageDpi(_dpiBar.Value);
        };
        levels.Controls.Add(_dpiBar);

        var btns = Ui.Flow();
        _defBtn = Ui.Btn(L.T("Postavi kao zadanu"), (_, _) =>
        {
            _cfg.DefaultDpi = _stage;
            Changed();
        });
        _addBtn = Ui.Btn(L.T("Dodaj razinu"), (_, _) =>
        {
            if (_cfg.Dpi.Count >= 5) return;
            int max = _state?.DpiMax ?? 25600;
            _cfg.Dpi.Add(Math.Min(max, Math.Max(400, _cfg.Dpi.LastOrDefault() * 2)));
            _stage = _cfg.Dpi.Count - 1;
            Changed();
        });
        _delBtn = Ui.Btn(L.T("Ukloni razinu"), (_, _) =>
        {
            if (_cfg.Dpi.Count <= 1) return;
            _cfg.Dpi.RemoveAt(_stage);
            if (_cfg.DefaultDpi > _stage || _cfg.DefaultDpi >= _cfg.Dpi.Count) _cfg.DefaultDpi = Math.Max(0, _cfg.DefaultDpi - 1);
            if (_cfg.ShiftDpi > _stage || _cfg.ShiftDpi >= _cfg.Dpi.Count) _cfg.ShiftDpi = Math.Max(0, _cfg.ShiftDpi - 1);
            _stage = Math.Clamp(_stage, 0, _cfg.Dpi.Count - 1);
            Changed();
        });
        btns.Controls.AddRange(new Control[] { _defBtn, _addBtn, _delBtn });
        levels.Controls.Add(btns);
        levels.Controls.Add(Note(L.T("Tipke za DPI gore i dolje kruže kroz ove razine. Zadana razina vrijedi kad se miš uključi ili promijeni profil.")));
        page.Controls.Add(Ui.Group(L.T("DPI razine"), levels));

        var shift = Ui.Flow(FlowDirection.TopDown);
        _shiftCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        _shiftCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _shiftCombo.SelectedIndex < 0) return;
            _cfg.ShiftDpi = _shiftCombo.SelectedIndex;
            Changed();
        };
        shift.Controls.Add(_shiftCombo);
        shift.Controls.Add(Note(L.T("Dok držiš tipku za DPI shift (snajper), miš radi na odabranoj razini, a kad je otpustiš vraća se na prethodnu.")));
        page.Controls.Add(Ui.Group(L.T("DPI shift (snajper)"), shift));
        return page;
    }

    private Control BuildButtonsPanel()
    {
        var page = Scroller();
        var wrap = Ui.Flow();
        _btnList = new ListBox { Width = 290, Height = 340, IntegralHeight = false, Margin = new Padding(3, 3, 16, 3), Font = Theme.UiFont(10f) };
        _btnList.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _btnList.SelectedItem is not RoleItem ri) return;
            SelectRole(ri.Role);
        };
        wrap.Controls.Add(_btnList);

        var detail = Ui.Flow(FlowDirection.TopDown);
        _btnTitle = new Label { AutoSize = true, Font = Theme.Heading(14f), ForeColor = Theme.Text, Margin = new Padding(3, 3, 3, 10) };
        detail.Controls.Add(_btnTitle);
        detail.Controls.Add(new Label { Text = L.T("Radnja").ToUpperInvariant(), AutoSize = true, Font = Theme.Mono(7.5f), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 3, 3, 4) });
        _actCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320, MaxDropDownItems = 20 };
        _actCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _actCombo.SelectedItem is not ActionItem ai) return;
            PickAction(ai);
        };
        detail.Controls.Add(_actCombo);
        _btnNote = Note("", 320);
        detail.Controls.Add(_btnNote);
        detail.Controls.Add(Note(L.T("Radnje „SVITAC“ rade dok je program pokrenut (miš tada pošalje tipku F13–F24, a SVITAC je pretvori u radnju). Sve ostale radnje izvodi sam miš."), 320));
        wrap.Controls.Add(detail);
        page.Controls.Add(Ui.Group(L.T("Tipke"), wrap));
        return page;
    }

    private Control BuildPerfPanel()
    {
        var page = Scroller();

        var rate = Ui.Flow(FlowDirection.TopDown);
        _rateSeg = new SegmentBar(new[] { "125 Hz", "250 Hz", "500 Hz", "1000 Hz" }) { Size = new Size(480, 36) };
        _rateSeg.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _rateSeg.SelectedIndex < 0 || _rateSeg.SelectedIndex >= _rateValues.Length) return;
            _cfg.ReportRate = _rateValues[_rateSeg.SelectedIndex];
            Changed();
        };
        rate.Controls.Add(_rateSeg);
        rate.Controls.Add(Note(L.T("Viša brzina daje manji zastoj, ali brže troši bateriju.")));
        page.Controls.Add(Ui.Group(L.T("Brzina izvještavanja"), rate));

        var slots = Ui.Flow(FlowDirection.TopDown);
        _slotRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 4) };
        slots.Controls.Add(_slotRow);
        _slotInfo = Note("");
        slots.Controls.Add(_slotInfo);
        slots.Controls.Add(Note(L.T("Klik na utor čita njegove postavke. „Primijeni“ ih upisuje u taj utor i uključuje ga. Postavke ostaju u mišu i rade i bez SVITCA, i na drugom računalu.")));
        page.Controls.Add(Ui.Group(L.T("Ugrađeni profili"), slots));

        var info = Ui.Flow(FlowDirection.TopDown);
        _modeInfo = Note("");
        info.Controls.Add(_modeInfo);
        var link = new LinkLabel
        {
            Text = L.T("Rasvjeta miša je na stranici Osvjetljenje."),
            AutoSize = true,
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.Text,
            Margin = new Padding(3, 8, 3, 3)
        };
        link.LinkClicked += (_, _) => _showPage(0);
        info.Controls.Add(link);
        page.Controls.Add(Ui.Group(L.T("Stanje"), info));
        return page;
    }

    // ================================================================= podaci

    private sealed record RoleItem(string Role, string Text)
    {
        public override string ToString() => Text;
    }

    private sealed class ActionItem
    {
        public string Text;
        public MouseButtonAction Act;
        public bool Capture;
        public bool Factory;
        public override string ToString() => Text;
    }

    private IEnumerable<string> Roles =>
        _state?.Buttons?.Select(b => b.Role) ?? DefaultRoles;

    private MouseButtonSlot SlotOf(string role) => _state?.Buttons?.FirstOrDefault(b => b.Role == role);

    internal static string RoleLabel(string role) => role switch
    {
        "TL" => "←",
        "TR" => "→",
        _ => role
    };

    internal static string RoleName(string role) => role switch
    {
        "L" => L.T("Lijeva tipka"),
        "R" => L.T("Desna tipka"),
        "M" => L.T("Klik kotačića"),
        "TL" => L.T("Kotačić lijevo"),
        "TR" => L.T("Kotačić desno"),
        "G4" => L.T("Palac, prednja"),
        "G5" => L.T("Palac, stražnja"),
        "G6" => L.T("Snajper (palac)"),
        "G7" => L.T("Uz lijevu tipku, stražnja"),
        "G8" => L.T("Uz lijevu tipku, prednja"),
        "G9" => L.T("Iza kotačića"),
        _ when role.StartsWith('B') => L.F("Tipka {0}", role[1..]),
        _ => role
    };

    private static readonly (int Code, string Name)[] MouseBtns =
    {
        (1, L.N("Lijevi klik")), (2, L.N("Desni klik")), (3, L.N("Srednji klik")), (4, L.N("Natrag")), (5, L.N("Naprijed"))
    };

    private static readonly (int Code, string Name)[] Specials =
    {
        (0x01, L.N("Pomak kotačića lijevo")), (0x02, L.N("Pomak kotačića desno")),
        (0x03, L.N("DPI gore")), (0x04, L.N("DPI dolje")), (0x05, L.N("DPI kruženje")), (0x06, L.N("Zadani DPI")),
        (0x07, L.N("DPI shift (snajper)")),
        (0x08, L.N("Sljedeći profil")), (0x09, L.N("Prethodni profil")), (0x0A, L.N("Kruženje profila"))
    };

    private static readonly (int Code, string Name)[] Media =
    {
        (0xCD, L.N("Play / Pauza")), (0xB5, L.N("Sljedeća pjesma")), (0xB6, L.N("Prethodna pjesma")), (0xB7, L.N("Stop")),
        (0xE9, L.N("Glasnoća +")), (0xEA, L.N("Glasnoća −")), (0xE2, L.N("Utišaj"))
    };

    private static readonly (int Code, string Name)[] SvitacActions =
    {
        (1, L.N("SVITAC: makro G1")), (2, L.N("SVITAC: makro G2")), (3, L.N("SVITAC: makro G3")),
        (4, L.N("SVITAC: makro G4")), (5, L.N("SVITAC: makro G5")),
        (AppController.ActNextEffect, L.N("SVITAC: sljedeći efekt")), (AppController.ActPrevEffect, L.N("SVITAC: prethodni efekt")),
        (AppController.ActNextBank, L.N("SVITAC: sljedeća banka (M1–M3)")),
        (AppController.ActNextFanProfile, L.N("SVITAC: sljedeći profil ventilatora")),
        (AppController.ActMouseMacro, L.N("SVITAC: makro ove tipke (stranica Makroi)"))
    };

    internal static string Describe(MouseButtonAction a)
    {
        if (a == null) return L.T("tvornička radnja");
        switch (a.Kind)
        {
            case MouseActionKind.Mouse:
                return MouseBtns.Where(m => m.Code == a.Code).Select(m => L.T(m.Name)).FirstOrDefault() ?? L.F("Tipka miša {0}", a.Code);
            case MouseActionKind.Special:
                return Specials.Where(m => m.Code == a.Code).Select(m => L.T(m.Name)).FirstOrDefault() ?? L.F("Posebna radnja 0x{0:X2}", a.Code);
            case MouseActionKind.Media:
                return Media.Where(m => m.Code == a.Code).Select(m => L.T(m.Name)).FirstOrDefault() ?? L.F("Medijska tipka 0x{0:X2}", a.Code);
            case MouseActionKind.Svitac:
                return SvitacActions.Where(m => m.Code == a.Code).Select(m => L.T(m.Name)).FirstOrDefault() ?? "SVITAC";
            case MouseActionKind.Key:
                return KeyText(a);
            case MouseActionKind.Disabled:
                return L.T("Onemogućeno");
            default:
                return L.T("Ugrađena radnja") + " (" + a.Raw + ")";
        }
    }

    private static string KeyText(MouseButtonAction a)
    {
        var parts = new List<string>();
        if ((a.Mods & 0x11) != 0) parts.Add("Ctrl");
        if ((a.Mods & 0x22) != 0) parts.Add("Shift");
        if ((a.Mods & 0x44) != 0) parts.Add("Alt");
        if ((a.Mods & 0x88) != 0) parts.Add("Win");
        int vk = a.Vk != 0 ? a.Vk : LogitechMouse.UsageToVk(a.Code);
        parts.Add(vk != 0 ? MacroStep.KeyName(vk) : $"0x{a.Code:X2}");
        return string.Join("+", parts);
    }

    private MouseButtonAction ActionOf(string role)
    {
        _cfg.Buttons.TryGetValue(role, out var a);
        if (a == null && SlotOf(role) is { } s) a = LogitechMouse.Decode(s.Default);
        return a;
    }

    // ================================================================= prikaz

    private void LoadUi()
    {
        _loading = true;
        try
        {
            if (_cfg.Dpi.Count == 0) _cfg.Dpi.Add(1600);
            _stage = Math.Clamp(_stage, 0, _cfg.Dpi.Count - 1);
            _cfg.DefaultDpi = Math.Clamp(_cfg.DefaultDpi, 0, _cfg.Dpi.Count - 1);
            _cfg.ShiftDpi = Math.Clamp(_cfg.ShiftDpi, 0, _cfg.Dpi.Count - 1);

            // DPI
            int min = _state?.DpiMin ?? 100, max = _state?.DpiMax ?? 25600, step = Math.Max(1, _state?.DpiStep ?? 50);
            _rangeLbl.Text = L.F("Senzor: {0}–{1} DPI, korak {2}. Do 5 razina.", min, max, step);
            _dpiBar.Minimum = min;
            _dpiBar.Maximum = max;
            _dpiBar.SmallChange = step;
            _dpiNum.Minimum = min;
            _dpiNum.Maximum = max;
            _dpiNum.Increment = step;
            int v = Math.Clamp(_cfg.Dpi[_stage], min, max);
            _dpiBar.Value = v;
            _dpiNum.Value = v;
            _stageTitle.Text = L.F("Razina {0}", _stage + 1);
            RebuildStages();
            _addBtn.Enabled = _cfg.Dpi.Count < 5;
            _delBtn.Enabled = _cfg.Dpi.Count > 1;
            _defBtn.Enabled = _cfg.DefaultDpi != _stage;
            _shiftCombo.Items.Clear();
            for (int i = 0; i < _cfg.Dpi.Count; i++) _shiftCombo.Items.Add($"R{i + 1} · {_cfg.Dpi[i]} DPI");
            _shiftCombo.SelectedIndex = _cfg.ShiftDpi;

            // tipke
            var roles = Roles.ToList();
            if (!roles.Contains(_role)) _role = roles.FirstOrDefault() ?? "L";
            _btnList.BeginUpdate();
            _btnList.Items.Clear();
            foreach (var r in roles)
                _btnList.Items.Add(new RoleItem(r, $"{RoleLabel(r),-3}  {RoleName(r)}  ·  {Describe(ActionOf(r))}"));
            _btnList.SelectedIndex = roles.IndexOf(_role);
            _btnList.EndUpdate();
            LoadButtonDetail();

            // izvedba
            int ri = Array.IndexOf(_rateValues, _cfg.ReportRate);
            if (_rateSeg.SelectedIndex != ri) _rateSeg.SelectedIndex = ri < 0 ? _rateValues.Length - 1 : ri;
            RebuildSlots();

            _diagram.Roles = roles.ToHashSet();
            _diagram.Selected = _role;
            _diagram.Caption = $"{RoleLabel(_role)}  {RoleName(_role)}";
            _diagram.ActionText = Describe(ActionOf(_role));
            _diagram.Invalidate();
        }
        finally { _loading = false; }
        UpdateHeader();
    }

    private void RebuildStages()
    {
        _stages.SuspendLayout();
        while (_stages.Controls.Count > _cfg.Dpi.Count) _stages.Controls[^1].Dispose();
        while (_stages.Controls.Count < _cfg.Dpi.Count)
        {
            int idx = _stages.Controls.Count;
            var t = new StageTile();
            t.Click += (_, _) => { _stage = idx; LoadUi(); };
            _stages.Controls.Add(t);
        }
        int max = _state?.DpiMax ?? 25600;
        for (int i = 0; i < _cfg.Dpi.Count; i++)
        {
            var t = (StageTile)_stages.Controls[i];
            t.Number = i + 1;
            t.Dpi = _cfg.Dpi[i];
            t.Fraction = _cfg.Dpi[i] / (float)max;
            t.IsDefault = i == _cfg.DefaultDpi;
            t.IsShift = i == _cfg.ShiftDpi;
            t.Selected = i == _stage;
            t.Invalidate();
        }
        _stages.ResumeLayout();
    }

    private void RebuildSlots()
    {
        int n = Math.Max(1, _state?.ProfileCount ?? 5);
        if (_slots.Count != n)
        {
            foreach (var s in _slots) s.Dispose();
            _slots.Clear();
            _slotRow.Controls.Clear();
            for (int i = 1; i <= n; i++)
            {
                int slot = i;
                var hb = new HexButton(i.ToString()) { Margin = new Padding(0, 0, 6, 0) };
                hb.Click += (_, _) =>
                {
                    if (slot == _cfg.Slot || _busy) return;
                    if (_c.Mouse.IsConnected) Read(slot);
                    else { _cfg.Slot = slot; LoadUi(); }
                };
                _slots.Add(hb);
                _slotRow.Controls.Add(hb);
            }
        }
        for (int i = 0; i < _slots.Count; i++)
        {
            bool on = i + 1 == _cfg.Slot;
            if (_slots[i].Checked != on) { _slots[i].Checked = on; _slots[i].Invalidate(); }
        }
        _slotInfo.Text = _state == null
            ? L.F("Utor {0}.", _cfg.Slot)
            : _state.FromRom
                ? L.F("Utor {0} još nije upisan: prikazane su tvorničke postavke. Aktivan je utor {1}.", _cfg.Slot, _state.CurrentSlot)
                : L.F("Utor {0}. Aktivan je utor {1}.", _cfg.Slot, _state.CurrentSlot);
    }

    private void LoadButtonDetail()
    {
        var act = ActionOf(_role);
        _btnTitle.Text = $"{RoleLabel(_role)}  ·  {RoleName(_role)}";
        _actCombo.BeginUpdate();
        _actCombo.Items.Clear();
        var items = new List<ActionItem>();
        if (SlotOf(_role) is { } slot)
            items.Add(new ActionItem { Text = L.T("Tvornička radnja") + ": " + Describe(LogitechMouse.Decode(slot.Default)), Factory = true });
        foreach (var m in MouseBtns) items.Add(new ActionItem { Text = L.T(m.Name), Act = new MouseButtonAction { Kind = MouseActionKind.Mouse, Code = m.Code } });
        foreach (var m in Specials) items.Add(new ActionItem { Text = L.T(m.Name), Act = new MouseButtonAction { Kind = MouseActionKind.Special, Code = m.Code } });
        foreach (var m in Media) items.Add(new ActionItem { Text = L.T(m.Name), Act = new MouseButtonAction { Kind = MouseActionKind.Media, Code = m.Code } });
        items.Add(new ActionItem { Text = act?.Kind == MouseActionKind.Key ? L.T("Tipka:") + " " + KeyText(act) : L.T("Tipka ili kombinacija…"), Capture = true, Act = act?.Kind == MouseActionKind.Key ? act : null });
        foreach (var m in SvitacActions) items.Add(new ActionItem { Text = L.T(m.Name), Act = new MouseButtonAction { Kind = MouseActionKind.Svitac, Code = m.Code } });
        items.Add(new ActionItem { Text = L.T("Onemogućeno"), Act = new MouseButtonAction { Kind = MouseActionKind.Disabled } });
        if (act?.Kind == MouseActionKind.Raw) items.Insert(0, new ActionItem { Text = Describe(act), Act = act });
        foreach (var i in items) _actCombo.Items.Add(i);

        int sel = items.FindIndex(i => i.Act != null && act != null && i.Act.Kind == act.Kind && (i.Act.Code == act.Code || i.Act.Kind is MouseActionKind.Disabled or MouseActionKind.Raw or MouseActionKind.Key));
        if (sel < 0) sel = items.FindIndex(i => i.Factory);
        _actCombo.SelectedIndex = sel;
        _actCombo.EndUpdate();

        bool isDefault = SlotOf(_role) is { } s2 && act != null && LogitechMouse.Encode(act, s2).SequenceEqual(s2.Default);
        _btnNote.Text = act?.Kind == MouseActionKind.Svitac && SlotOf(_role) is { Index: >= 12 }
            ? L.T("Ova tipka ne može imati SVITAC radnju.")
            : isDefault ? L.T("Tipka ima tvorničku radnju.") : L.T("Tipka ima promijenjenu radnju.");
    }

    private void SelectRole(string role)
    {
        _role = role;
        LoadUi();
    }

    private void PickAction(ActionItem ai)
    {
        MouseButtonAction act;
        if (ai.Factory)
        {
            act = SlotOf(_role) is { } s ? LogitechMouse.Decode(s.Default) : null;
        }
        else if (ai.Capture)
        {
            using var dlg = new KeyCaptureDialog();
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.Result == Keys.None) { LoadUi(); return; }
            var k = dlg.Result;
            int vk = (int)(k & Keys.KeyCode);
            int usage = LogitechMouse.VkToUsage(vk);
            if (usage == 0)
            {
                SetStatus(L.T("Tu tipku miš ne može poslati."), true);
                LoadUi();
                return;
            }
            int mods = (k.HasFlag(Keys.Control) ? 0x01 : 0) | (k.HasFlag(Keys.Shift) ? 0x02 : 0) | (k.HasFlag(Keys.Alt) ? 0x04 : 0);
            act = new MouseButtonAction { Kind = MouseActionKind.Key, Code = usage, Mods = mods, Vk = vk };
        }
        else act = ai.Act;

        // lijevi klik mora ostati na barem jednoj tipki
        if (act?.Kind != MouseActionKind.Mouse || act.Code != 1)
        {
            bool leftElsewhere = Roles.Where(r => r != _role).Any(r => ActionOf(r) is { Kind: MouseActionKind.Mouse, Code: 1 });
            if (!leftElsewhere && ActionOf(_role) is { Kind: MouseActionKind.Mouse, Code: 1 })
            {
                SetStatus(L.T("Lijevi klik mora ostati na barem jednoj tipki."), true);
                LoadUi();
                return;
            }
        }
        _cfg.Buttons[_role] = act;
        Changed();
    }

    private void SetStageDpi(int value)
    {
        int step = Math.Max(1, _state?.DpiStep ?? 50);
        int min = _state?.DpiMin ?? 100;
        value = min + (int)Math.Round((value - min) / (double)step) * step;
        if (_cfg.Dpi[_stage] == value) return;
        _cfg.Dpi[_stage] = value;
        Changed();
    }

    private void Changed()
    {
        _dirty = true;
        SetStatus(L.T("Promjene još nisu upisane u miš."), false);
        LoadUi();
    }

    private void SetStatus(string text, bool error)
    {
        _statusText = text;
        _statusError = error;
        UpdateHeader();
    }

    private void UpdateHeader()
    {
        var m = _c.Mouse;
        bool on = _c.Settings.MouseEnabled && m.IsConnected;
        _tBat.Set(on && m.Battery >= 0 ? $"{m.Battery} %" + (m.Charging ? " ⚡" : "") : "—");
        _tBat.ValueColor = !on || m.Battery < 0 ? Theme.Text : m.Battery <= 15 ? Theme.Danger : m.Battery <= 30 ? Theme.Warn : Theme.Good;
        _tDpi.Set(on && m.CurrentDpi > 0 ? m.CurrentDpi.ToString() : "—");
        _tDpi.ValueColor = Theme.Accent;
        _tRate.Set(_state != null ? $"{_cfg.ReportRate} Hz" : "—");
        _tSlot.Set(_state != null ? $"{_state.CurrentSlot} / {_state.ProfileCount}" : "—");

        _enableBtn.Visible = !_c.Settings.MouseEnabled;
        _readBtn.Enabled = on && !_busy;
        _applyBtn.Enabled = on && !_busy && _state != null;
        _applyBtn.Text = _dirty ? L.T("Primijeni") + " ●" : L.T("Primijeni");
        // isključeni gumb ne smije izgledati kao istaknuti
        if (_applyBtn.Enabled) { Theme.StyleFlat(_applyBtn, Theme.Accent, Theme.Accent); _applyBtn.ForeColor = Theme.AccentInk; }
        else Theme.StyleFlat(_applyBtn, Theme.ControlBg, Theme.Border);

        string text = _statusText;
        bool err = _statusError;
        if (!_c.Settings.MouseEnabled) { text = L.T("Miš je isključen. Uključi ga ovdje ili u Postavkama."); err = false; }
        else if (!m.IsConnected) { text = L.T("Miš nije spojen (ili spava). Prikazane su zadnje upisane postavke."); err = false; }
        _status.Text = text;
        _status.ForeColor = err ? Theme.DangerText : _dirty ? Theme.Warn : Theme.Muted;

        if (_state != null)
        {
            _modeInfo.Text = L.F("Miš: {0}\nNačin rada: {1}\nUgrađeni profili: {2} (format 0x{3:X2}, sektor {4} B)",
                m.Name, _state.OnboardMode ? L.T("ugrađena memorija") : L.T("host (upravlja program)"),
                _state.ProfileCount, _state.ProfileFormat, _state.SectorSize)
                + (_c.Settings.MouseHostMode ? "\n" + L.T("Uključen je host način u Postavkama: dok SVITAC radi, miš ne koristi svoje profile.") : "");
        }
        else _modeInfo.Text = on ? L.T("Čitam iz miša…") : L.T("Miš nije spojen.");
    }

    // ================================================================= miš

    private void OnStateChanged()
    {
        if (IsDisposed) return;
        if (!_c.Mouse.IsConnected && _state != null) _state = null;
        if (Visible && _c.Mouse.IsConnected && _state == null && !_busy) Read(0);
        UpdateHeader();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            _timer.Start();
            if (_c.Mouse.IsConnected && _state == null && !_busy) Read(0);
            else PollLive();
            UpdateHeader();
        }
        else _timer.Stop();
    }

    private void PollLive()
    {
        if (!_c.Mouse.IsConnected || _busy) return;
        Task.Run(() => { try { _c.Mouse.ReadLive(); } catch { } })
            .ContinueWith(_ => { if (!IsDisposed) UpdateHeader(); }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Čita profil iz utora (0 = aktivni) i prikazuje ga.</summary>
    private void Read(int slot)
    {
        if (_busy || !_c.Mouse.IsConnected) return;
        _busy = true;
        SetStatus(L.T("Čitam iz miša…"), false);
        Task.Run(() => _c.Mouse.ReadState(slot)).ContinueWith(t =>
        {
            _busy = false;
            if (IsDisposed) return;
            if (t.IsFaulted)
            {
                var ex = t.Exception?.GetBaseException();
                Log.Write("Miš: čitanje postavki nije uspjelo: " + ex);
                SetStatus(L.T("Čitanje nije uspjelo:") + " " + ex?.Message, true);
                return;
            }
            _state = t.Result;
            _cfg = Merge(_state.Profile);
            _dirty = false;
            _stage = _cfg.DefaultDpi;
            SetStatus(_state.FromRom
                ? L.F("Utor {0} još nije upisan: prikazane su tvorničke postavke.", _cfg.Slot)
                : L.F("Pročitano iz miša (utor {0}).", _cfg.Slot), false);
            LoadUi();
            PollLive();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Tipke koje u mišu šalju F13–F24 zadržavaju SVITAC radnju iz postavki.</summary>
    private MouseConfig Merge(MouseConfig fromMouse)
    {
        var saved = _c.Settings.MouseSetup?.Buttons ?? new();
        foreach (var kv in fromMouse.Buttons.ToList())
        {
            if (kv.Value?.Kind != MouseActionKind.Key || kv.Value.Mods != 0) continue;
            if (saved.TryGetValue(kv.Key, out var s) && s?.Kind == MouseActionKind.Svitac
                && kv.Value.Code == LogitechMouse.FirstFKeyUsage + (s.Vk - LogitechMouse.FirstFKeyVk))
                fromMouse.Buttons[kv.Key] = SettingsStore.Clone(s);
        }
        return fromMouse;
    }

    private void Apply()
    {
        if (_busy || _state == null || !_c.Mouse.IsConnected) return;
        var cfg = SettingsStore.Clone(_cfg);
        foreach (var b in _state.Buttons)
        {
            if (!cfg.Buttons.TryGetValue(b.Role, out var a) || a == null) continue;
            if (a.Kind == MouseActionKind.Svitac)
            {
                if (b.Index >= 12) { SetStatus(L.F("Tipka {0} ne može imati SVITAC radnju.", RoleLabel(b.Role)), true); return; }
                a.Vk = LogitechMouse.FirstFKeyVk + b.Index;
            }
        }
        _busy = true;
        SetStatus(L.F("Upisujem u memoriju miša (utor {0})…", cfg.Slot), false);
        Task.Run(() => _c.Mouse.WriteProfile(cfg)).ContinueWith(t =>
        {
            _busy = false;
            if (IsDisposed) return;
            if (t.IsFaulted)
            {
                var ex = t.Exception?.GetBaseException();
                Log.Write("Miš: upis profila nije uspio: " + ex);
                SetStatus(L.T("Upis nije uspio:") + " " + ex?.Message, true);
                return;
            }
            _c.MouseSetupChanged(cfg);
            _cfg = SettingsStore.Clone(cfg);
            _dirty = false;
            _state.CurrentSlot = cfg.Slot;
            _state.FromRom = false;
            _state.OnboardMode = !_c.Settings.MouseHostMode;
            SetStatus(L.F("Upisano u memoriju miša (utor {0}) i uključeno.", cfg.Slot), false);
            LoadUi();
            PollLive();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Tipke miša koje mogu imati vlastiti makro (bez lijeve i desne tipke).</summary>
    internal List<string> MacroRoles() =>
        Roles.Where(r => r is not "L" and not "R" && SlotOf(r) is not { Index: >= 12 }).ToList();

    /// <summary>S pločice na stranici Makroi: tipki dodijeli radnju „makro ove tipke“ (upisuje se tek na Primijeni).</summary>
    internal void AssignMacro(string role)
    {
        if (!Roles.Contains(role)) return;
        _cfg.Buttons[role] = new MouseButtonAction { Kind = MouseActionKind.Svitac, Code = AppController.ActMouseMacro };
        _role = role;
        if (_tabs.SelectedIndex != 1) _tabs.SelectedIndex = 1;
        Changed();
        SetStatus(L.F("Tipki {0} dodijeljen je makro. Klikni Primijeni da se upiše u miš.", RoleLabel(role)), false);
    }

    /// <summary>Za snimke zaslona: prikaži stranicu s primjerom (bez miša).</summary>
    internal void ShowDemo()
    {
        _cfg = new MouseConfig { Slot = 1, Dpi = new() { 800, 1600, 3200, 6400, 12800 }, DefaultDpi = 1, ShiftDpi = 0, ReportRate = 1000 };
        _cfg.Buttons["G6"] = new MouseButtonAction { Kind = MouseActionKind.Special, Code = 0x07 };
        _cfg.Buttons["G9"] = new MouseButtonAction { Kind = MouseActionKind.Svitac, Code = AppController.ActNextEffect };
        _stage = 1;
        _role = "G6";
        LoadUi();
    }
}

/// <summary>Pločica jedne DPI razine.</summary>
internal sealed class StageTile : Control
{
    private bool _hover;
    public int Number { get; set; }
    public int Dpi { get; set; }
    public float Fraction { get; set; }
    public bool IsDefault { get; set; }
    public bool IsShift { get; set; }
    public bool Selected { get; set; }

    public StageTile()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(108, 72);
        Margin = new Padding(0, 0, 8, 0);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var shape = Theme.Hud ? new GraphicsPath() : Theme.SmallShape(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 0))
        {
            if (Theme.Hud) shape.AddRectangle(r);
            using (var b = new SolidBrush(_hover && !Selected ? Theme.Hover : Theme.ControlBg)) g.FillPath(b, shape);
            if (Selected)
            {
                using var lb = new LinearGradientBrush(r, Color.FromArgb(Theme.Light ? 40 : 60, Theme.Accent), Color.FromArgb(8, Theme.Accent), 90f);
                g.FillPath(lb, shape);
            }
            using (var p = new Pen(Selected ? Theme.Accent : Theme.BorderSoft)) g.DrawPath(p, shape);
        }
        using var small = Theme.Mono(7.5f);
        using var big = Theme.Mono(13f);
        TextRenderer.DrawText(g, "R" + Number, small, new Point(8, 6), Theme.Muted);
        string tag = (IsDefault ? "★" : "") + (IsShift ? " ◎" : "");
        TextRenderer.DrawText(g, tag, small, new Rectangle(0, 6, Width - 8, 16), Theme.Warn, TextFormatFlags.Right);
        TextRenderer.DrawText(g, Dpi.ToString(), big, new Point(6, 24), Theme.Text);
        var bar = new Rectangle(8, Height - 12, Width - 16, 4);
        using (var bb = new SolidBrush(Theme.BorderSoft)) g.FillRectangle(bb, bar);
        using (var fb = new SolidBrush(Theme.Accent)) g.FillRectangle(fb, bar.X, bar.Y, Math.Max(2, bar.Width * Math.Clamp(Fraction, 0, 1)), bar.Height);
    }
}

/// <summary>Stilizirana slika miša (pogled odozgo) s tipkama koje se mogu odabrati.</summary>
internal sealed class MouseDiagram : Control
{
    private const float DesignW = 340, DesignH = 500;
    private static readonly Dictionary<string, PointF> Spots = new()
    {
        ["L"] = new(140, 56), ["R"] = new(214, 56), ["M"] = new(176, 106),
        ["TL"] = new(146, 160), ["TR"] = new(212, 160), ["G9"] = new(176, 184),
        ["G8"] = new(126, 96), ["G7"] = new(126, 130), ["G6"] = new(50, 165),
        ["G4"] = new(64, 224), ["G5"] = new(64, 262)
    };

    public HashSet<string> Roles { get; set; } = new();
    public string Selected { get; set; }
    public string Caption { get; set; } = "";
    public string ActionText { get; set; } = "";
    public event Action<string> RoleClicked;
    private string _hover;

    public MouseDiagram()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Default;
    }

    /// <summary>Visina pri kojoj crtež (najviše 85 % izvorne veličine) stane bez praznog prostora.</summary>
    public int PreferredHeightFor(int width)
    {
        float s = Math.Clamp((width - 40) / DesignW, 0.4f, 0.85f);
        return (int)Math.Ceiling(DesignH * s + 90);
    }

    private (float Scale, PointF Origin) Fit()
    {
        float availH = Height - 90, availW = Width - 40;
        float s = Math.Max(0.4f, Math.Min(availW / DesignW, availH / DesignH));
        return (s, new PointF((Width - DesignW * s) / 2, 34));
    }

    private RectangleF SpotRect(string role, float s, PointF o)
    {
        var p = Spots[role];
        float w = 34 * Math.Max(0.8f, s), h = 22 * Math.Max(0.8f, s);
        return new RectangleF(o.X + p.X * s - w / 2, o.Y + p.Y * s - h / 2, w, h);
    }

    private string Hit(Point pt)
    {
        var (s, o) = Fit();
        foreach (var role in Spots.Keys)
            if (Roles.Contains(role) && SpotRect(role, s, o).Contains(pt)) return role;
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var h = Hit(e.Location);
        Cursor = h != null ? Cursors.Hand : Cursors.Default;
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = null; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var h = Hit(e.Location);
        if (h != null) RoleClicked?.Invoke(h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Ground);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // okvir s mrežom (mreža samo u HUD-u)
        var frame = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Shape(frame, 14))
        {
            using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
            var clip = g.Clip;
            g.SetClip(path);
            if (Theme.Hud)
            using (var gp = new Pen(Theme.Grid))
            {
                for (int x = 0; x < Width; x += 24) g.DrawLine(gp, x, 0, x, Height);
                for (int y = 0; y < Height; y += 24) g.DrawLine(gp, 0, y, Width, y);
            }
            g.Clip = clip;
            using (var p = new Pen(Theme.BorderSoft)) g.DrawPath(p, path);
        }
        using (var lf = Theme.Mono(7.5f))
            TextRenderer.DrawText(g, Theme.Caps ? L.T("Odaberi tipku na slici").ToUpperInvariant() : L.T("Odaberi tipku na slici"), lf, new Point(16, 12), Theme.Muted);

        var (s, o) = Fit();
        var state = g.Save();
        g.TranslateTransform(o.X, o.Y);
        g.ScaleTransform(s, s);
        DrawBody(g);
        g.Restore(state);

        // tipke
        using var hf = Theme.Mono(8.5f);
        foreach (var role in Spots.Keys)
        {
            if (!Roles.Contains(role)) continue;
            var r = SpotRect(role, s, o);
            bool sel = role == Selected, hot = role == _hover;
            if (sel && Theme.Hud)
                for (int i = 3; i >= 1; i--)
                {
                    using var glow = new Pen(Color.FromArgb(40, Theme.Accent), i * 3);
                    g.DrawRectangle(glow, r.X, r.Y, r.Width, r.Height);
                }
            using (var b = new SolidBrush(sel ? Theme.Accent : hot ? Theme.ControlBg : Theme.Input)) g.FillRectangle(b, r);
            using (var p = new Pen(sel || hot ? Theme.Accent : Theme.Border)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            TextRenderer.DrawText(g, MousePage.RoleLabel(role), hf, Rectangle.Round(r), sel ? Theme.AccentInk : Theme.TextSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // odabrana tipka i njezina radnja
        var info = new Rectangle(16, Height - 52, Width - 32, 36);
        using (var b = new SolidBrush(Theme.Input)) g.FillRectangle(b, info);
        using (var p = new Pen(Theme.BorderSoft)) g.DrawRectangle(p, info);
        using var cf = Theme.UiFont(9.5f);
        using var af = Theme.UiFont(9.5f, FontStyle.Bold);
        TextRenderer.DrawText(g, Caption, cf, new Rectangle(info.X + 10, info.Y, info.Width / 2, info.Height), Theme.TextSoft,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, ActionText, af, new Rectangle(info.X + info.Width / 2, info.Y, info.Width / 2 - 10, info.Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
    }

    /// <summary>Tijelo miša u koordinatama 340 × 500.</summary>
    private static void DrawBody(Graphics g)
    {
        using var body = new GraphicsPath();
        var pts = new PointF[]
        {
            new(118, 38), new(140, 16), new(214, 16), new(236, 40),
            new(264, 72), new(272, 142), new(270, 212),
            new(268, 282), new(263, 342), new(251, 392),
            new(239, 442), new(211, 472), new(176, 474),
            new(141, 476), new(113, 454), new(101, 412),
            new(93, 382), new(71, 352), new(53, 322),
            new(41, 302), new(45, 272), new(63, 257),
            new(79, 244), new(89, 232), new(91, 202),
            new(93, 142), new(98, 68), new(118, 38)
        };
        body.AddBeziers(pts);
        body.CloseFigure();
        using (var fill = new PathGradientBrush(body) { CenterColor = Theme.Hud ? Color.FromArgb(26, 34, 51) : Theme.Light ? Theme.Surface : Theme.Hover, SurroundColors = new[] { Theme.Hud ? Color.FromArgb(11, 15, 23) : Theme.Light ? Theme.ControlBg : Theme.Surface }, CenterPoint = new PointF(176, 170) })
            g.FillPath(fill, body);
        using (var edge = new Pen(Theme.Border, 2)) g.DrawPath(edge, body);

        using var line = new Pen(Theme.Border, 2);
        g.DrawLine(line, 176, 26, 176, 196);
        using (var soft = new Pen(Theme.BorderSoft, 2)) g.DrawBezier(soft, 100, 196, 130, 206, 222, 206, 262, 196);

        // kotačić
        using (var wheel = Rounded(new RectangleF(164, 74, 24, 64), 11))
        {
            using (var b = new SolidBrush(Theme.Input)) g.FillPath(b, wheel);
            using (var p = new Pen(Theme.Accent, 1.5f)) g.DrawPath(p, wheel);
        }
        for (int y = 86; y <= 126; y += 10) g.DrawLine(line, 168, y, 184, y);

        // ostale tipke
        foreach (var r in new[]
        {
            new RectangleF(168, 152, 16, 16), new RectangleF(116, 82, 20, 28), new RectangleF(116, 116, 20, 28),
            new RectangleF(88, 208, 12, 32), new RectangleF(88, 246, 12, 32)
        })
        {
            using var path = Rounded(r, 4);
            using (var b = new SolidBrush(Theme.ControlBg)) g.FillPath(b, path);
            using (var p = new Pen(Theme.Border, 1.5f)) g.DrawPath(p, path);
        }
        using (var sniper = Rounded(new RectangleF(74, 150, 20, 30), 6))
        {
            using (var b = new SolidBrush(Theme.ControlBg)) g.FillPath(b, sniper);
            using (var p = new Pen(Theme.Plasma, 1.5f)) g.DrawPath(p, sniper);
        }

        // luk LED-ica
        var leds = new PointF[] { new(132, 316), new(142, 330), new(155, 340), new(169, 345), new(183, 345), new(197, 340), new(210, 330), new(220, 316) };
        using (var glow = new Pen(Color.FromArgb(36, Theme.Accent), 14)) g.DrawBezier(glow, 126, 312, 150, 360, 202, 360, 226, 312);
        using (var led = new SolidBrush(Theme.Accent))
            foreach (var p in leds) g.FillEllipse(led, p.X - 6, p.Y - 6, 12, 12);
    }

    private static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

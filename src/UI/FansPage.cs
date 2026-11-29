using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace Svitac;

/// <summary>
/// Stranica „Ventilatori“: profil (BIOS, Tiho, Normalno, Puna snaga), kartica za svaki ventilator na ploči,
/// uređivač odabranog kanala (način, fiksna snaga ili krivulja, naziv, pumpa, test) i temperature.
/// </summary>
internal sealed class FansPage : Panel
{
    private readonly AppController _c;
    private bool _demo, _loading;
    private FanSnapshot _snap;
    private int _sel = -1;          // indeks kanala na čipu
    private bool _ready;            // ima očitanja (ne ovisi o tome je li stranica trenutno vidljiva)
    private bool _showHidden;       // privremeno prikaži i skrivene ventilatore (ne sprema se)
    private readonly HashSet<int> _everSpun = new();   // kanali koji su se od pokretanja barem jednom okrenuli

    private TeleBox _tCpu, _tGpu, _tCount, _tProfile;
    private Button _enableBtn, _disableBtn, _adminBtn, _reportBtn;
    private Label _status, _chip, _emptyNote;
    private FlowLayoutPanel _fanRow, _tempRow;
    private Control _profileCard, _fanCard, _editCard, _tempCard;
    private readonly List<FanCard> _cards = new();
    private readonly Dictionary<string, TeleBox> _tempBoxes = new();
    private string _tempKey = "";

    private SegmentBar _profileSeg, _modeSeg;
    private NumericUpDown _critNum;
    private Label _profileNote, _editTitle, _editNote, _fixedLbl;
    private TextBox _nameBox;
    private CheckBox _pumpBox, _hiddenBox, _hideIdleBox;
    private Button _showHiddenBtn;
    private Label _allHiddenNote;
    private Button _testBtn, _resetBtn;
    private TrackBar _fixedBar;
    private ComboBox _sourceCombo;
    private CurveEditor _curve;
    private Panel _fixedRow, _curveRow;

    private readonly System.Windows.Forms.Timer _spin = new() { Interval = 40 };

    // pojedinačne jezgre i „udaljenost do TjMax“ samo zatrpaju popis; prikazujemo zbirne vrijednosti
    private static readonly Regex Noise = new(@"(#\d+|Distance to TjMax)", RegexOptions.IgnoreCase);

    public FansPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _c.FansUpdated += Refresh;
        _c.StateChanged += Refresh;
        _spin.Tick += (_, _) =>
        {
            if (!Visible) return;
            foreach (var card in _cards) card.Step();
        };
        _spin.Start();
        Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _c.FansUpdated -= Refresh;
            _c.StateChanged -= Refresh;
            _spin.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: primjer s ploče B760M Pro RS, profil Normalno, odabran ventilator procesora.</summary>
    public void ShowDemo()
    {
        _demo = true;
        _c.Settings.ActiveFanProfile = "normal";
        _c.Settings.FanChannels["0"] = new FanChannelInfo { Name = L.T("Radijator") };
        _c.Settings.FanChannels["1"] = new FanChannelInfo { Name = L.T("Pumpa"), Pump = true };
        _c.Settings.FanChannels["2"] = new FanChannelInfo { Name = L.T("Kućište") };
        var prof = _c.ActiveFanProfile;
        prof.Channels["0"] = FanProfile.DefaultSetup("normal");
        prof.Channels["1"] = new FanChannelSetup { Mode = FanMode.Fixed, Fixed = 75 };
        prof.Channels["2"] = FanProfile.DefaultSetup("quiet");
        _sel = 0;
        for (int i = 0; i < 30; i++) Refresh();   // nekoliko očitanja, da krivulje u poljima nisu prazne
    }

    // ================================================================= izgled

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tCpu = new TeleBox("CPU", 104) { Spark = true, SparkMax = 100, Template = "100 °C" };
        _tGpu = new TeleBox("GPU", 104) { Spark = true, SparkMax = 100, Template = "100 °C" };
        _tCount = new TeleBox(L.T("Ventilatori"), 96) { Template = "0 / 0" };
        _tProfile = new TeleBox(L.T("Profil"), 110) { Template = "Puna snaga" };
        foreach (var t in new[] { _tCpu, _tGpu, _tCount, _tProfile }) { t.Fit(); top.Controls.Add(t); }

        _enableBtn = Ui.Btn(L.T("Uključi ventilatore"), (_, _) => SetEnabled(true), 190);
        _enableBtn.Tag = "primary";
        _enableBtn.Margin = new Padding(16, 4, 3, 3);
        _adminBtn = Ui.Btn(L.T("Ponovno pokreni kao administrator"), (_, _) =>
        {
            if (PawnIoHost.RestartElevated()) { if (TrayContext.Current != null) TrayContext.Current.RequestExit(); else Application.Exit(); }
        }, 260);
        _adminBtn.Tag = "primary";
        _adminBtn.Margin = new Padding(16, 4, 3, 3);
        _reportBtn = Ui.Btn(L.T("Otvori izvještaj"), (_, _) => OpenReport(), 160);
        _reportBtn.Margin = new Padding(16, 4, 3, 3);
        _disableBtn = Ui.Btn(L.T("Isključi"), (_, _) => SetEnabled(false), 110);
        _disableBtn.Margin = new Padding(6, 4, 3, 3);
        _status = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.AddRange(new Control[] { _enableBtn, _adminBtn, _reportBtn, _disableBtn, _status });

        var flow = Ui.Flow(FlowDirection.TopDown);
        flow.BackColor = Theme.Ground;
        CardLayout.Attach(flow);

        // ---- profil i zaštita
        var prof = Ui.Flow(FlowDirection.TopDown);
        var names = FanProfile.Ids.Select(FanProfile.DisplayName).ToArray();
        int segW;
        using (var tf = Theme.Mono(11f)) segW = names.Max(n => TextRenderer.MeasureText(n, tf).Width) + 40;
        _profileSeg = new SegmentBar(names, new[]
        {
            L.T("SVITAC ne dira ventilatore, upravlja BIOS (kao bez programa)."),
            L.T("Niža snaga dok je procesor hladan."),
            L.T("Uravnoteženo: tiho u mirovanju, brzo pod opterećenjem."),
            L.T("Svi ventilatori na 100 %."),
        }) { Size = new Size(Math.Max(520, segW * names.Length), 36), Margin = new Padding(3, 0, 3, 8) };
        _profileSeg.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _profileSeg.SelectedIndex < 0) return;
            _c.SetFanProfile(FanProfile.Ids[_profileSeg.SelectedIndex]);
        };
        prof.Controls.Add(_profileSeg);
        _profileNote = new Label { AutoSize = true, MaximumSize = new Size(760, 0), ForeColor = Theme.TextSoft, Margin = new Padding(3, 0, 3, 8) };
        prof.Controls.Add(_profileNote);
        var critRow = Ui.Flow(FlowDirection.LeftToRight);
        critRow.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 7, 3, 3), Text = L.T("Zaštita: svi ventilatori pod upravljanjem na 100 % kad CPU dosegne") });
        _critNum = new NumericUpDown { Minimum = 60, Maximum = 100, Width = 64, Margin = new Padding(3, 3, 3, 3) };
        _critNum.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.FanCriticalTemp = (int)_critNum.Value;
            _c.FanSetupChanged();
        };
        critRow.Controls.Add(_critNum);
        critRow.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 7, 3, 3), Text = L.T("°C (GPU 5 °C više)") });
        prof.Controls.Add(critRow);
        _profileCard = Ui.Group(L.T("Profil ventilatora"), prof);

        // ---- ventilatori
        _chip = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 2, 3, 6) };
        _fanRow = Ui.Flow(FlowDirection.LeftToRight);
        _fanRow.MaximumSize = new Size(1500, 0);
        var fanBody = Ui.Flow(FlowDirection.TopDown);
        fanBody.Controls.Add(_chip);
        var hideRow = Ui.Flow(FlowDirection.LeftToRight);
        _hideIdleBox = new CheckBox { AutoSize = true, Text = L.T("Sakrij ventilatore koji se ne okreću (0 o/min)"), Margin = new Padding(3, 6, 12, 6) };
        _hideIdleBox.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.FansHideIdle = _hideIdleBox.Checked;
            _c.FanSetupChanged();
        };
        hideRow.Controls.Add(_hideIdleBox);
        _showHiddenBtn = Ui.Btn(L.T("Prikaži skrivene"), (_, _) => { _showHidden = !_showHidden; Refresh(); }, 190);
        _showHiddenBtn.Margin = new Padding(3, 2, 3, 6);
        hideRow.Controls.Add(_showHiddenBtn);
        fanBody.Controls.Add(hideRow);
        _allHiddenNote = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 2, 3, 8), Text = L.T("Svi ventilatori su skriveni. Klikni „Prikaži skrivene“ za njihov prikaz.") };
        fanBody.Controls.Add(_allHiddenNote);
        fanBody.Controls.Add(_fanRow);
        fanBody.Controls.Add(new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 3), Text = L.T("Klikni ventilator za uređivanje.") });
        _fanCard = Ui.Group(L.T("Ventilatori na ploči"), fanBody);

        // ---- uređivač kanala
        _editCard = Ui.Group(L.T("Odabrani ventilator"), BuildEditor());

        // ---- temperature
        _tempRow = Ui.Flow(FlowDirection.LeftToRight);
        _tempRow.MaximumSize = new Size(1500, 0);
        _tempCard = Ui.Group(L.T("Temperature"), _tempRow);

        _emptyNote = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Theme.TextSoft, Margin = new Padding(3, 4, 3, 12),
            Text = L.T("SVITAC može očitati ventilatore spojene na matičnu ploču i temperature procesora, ploče i grafičke kartice. Za to koristi biblioteku LibreHardwareMonitor i drajver PawnIO (isti koji služi za RGB na memoriji), pa program mora raditi kao administrator.")
        };
        var note = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 10, 3, 3),
            Text = L.T("Dok je odabran profil BIOS, SVITAC samo čita. U ostalim profilima SVITAC preuzima kanale koji nisu na „BIOS“, a pri izlazu, spavanju ili rušenju programa vraća ih BIOS-u s njegovim postavkama. Ventilator nikad ne ide ispod 20 % (pumpa ispod 60 %), a bez očitanja temperature krivulja daje 100 %.")
        };

        flow.Controls.Add(_emptyNote);
        flow.Controls.Add(_profileCard);
        flow.Controls.Add(_fanCard);
        flow.Controls.Add(_editCard);
        flow.Controls.Add(_tempCard);
        flow.Controls.Add(note);

        Resize += (_, _) =>
        {
            var max = new Size(Math.Max(300, ClientSize.Width - 80), 0);
            _fanRow.MaximumSize = max;
            _tempRow.MaximumSize = max;
        };
        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    private Control BuildEditor()
    {
        var ed = Ui.Flow(FlowDirection.TopDown);

        var row1 = Ui.Flow(FlowDirection.LeftToRight);
        _editTitle = new Label { AutoSize = true, ForeColor = Theme.Text, Font = Theme.Heading(11f), Margin = new Padding(3, 6, 16, 3) };
        row1.Controls.Add(_editTitle);
        row1.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 7, 3, 3), Text = L.T("Naziv:") });
        _nameBox = new TextBox { Width = 180, Margin = new Padding(3, 3, 12, 3) };
        _nameBox.Leave += (_, _) => SaveName();
        _nameBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SaveName(); e.SuppressKeyPress = true; } };
        row1.Controls.Add(_nameBox);
        _pumpBox = new CheckBox { AutoSize = true, Text = L.T("Pumpa (najmanje 60 %)"), Margin = new Padding(3, 6, 12, 3) };
        _pumpBox.CheckedChanged += (_, _) =>
        {
            if (_loading || _sel < 0) return;
            Info(_sel).Pump = _pumpBox.Checked;
            _c.FanSetupChanged();
        };
        row1.Controls.Add(_pumpBox);
        _hiddenBox = new CheckBox { AutoSize = true, Text = L.T("Sakrij na popisu"), Margin = new Padding(3, 6, 12, 3) };
        _hiddenBox.CheckedChanged += (_, _) =>
        {
            if (_loading || _sel < 0) return;
            Info(_sel).Hidden = _hiddenBox.Checked;
            _c.FanSetupChanged();
        };
        row1.Controls.Add(_hiddenBox);
        _testBtn = Ui.Btn(L.T("Test kanala"), (_, _) =>
        {
            if (_sel < 0) return;
            _c.TestFanChannel(_sel);
            _editNote.Text = L.T("Test: 4 s na 100 %, pa 4 s na najmanjoj snazi. Gledaj koji se ventilator ubrzao.");
        }, 140);
        row1.Controls.Add(_testBtn);
        ed.Controls.Add(row1);

        _modeSeg = new SegmentBar(new[] { "BIOS", L.T("Fiksno"), L.T("Krivulja") }) { Size = new Size(420, 34), Margin = new Padding(3, 10, 3, 6) };
        _modeSeg.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _sel < 0 || _modeSeg.SelectedIndex < 0) return;
            Edit(s => s.Mode = (FanMode)_modeSeg.SelectedIndex);
        };
        ed.Controls.Add(_modeSeg);

        // fiksna snaga
        _fixedRow = new Panel { Size = new Size(620, 46), Margin = new Padding(0, 4, 0, 0) };
        _fixedBar = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, Location = new Point(0, 4), Width = 480, AutoSize = false, Height = 34 };
        _fixedLbl = new Label { AutoSize = true, Location = new Point(492, 10), ForeColor = Theme.Text, Font = Theme.Mono(12f) };
        _fixedBar.ValueChanged += (_, _) =>
        {
            _fixedLbl.Text = $"{_fixedBar.Value} %";
            if (_loading || _sel < 0) return;
            Edit(s => s.Fixed = _fixedBar.Value);
        };
        _fixedRow.Controls.Add(_fixedBar);
        _fixedRow.Controls.Add(_fixedLbl);
        ed.Controls.Add(_fixedRow);

        // krivulja
        _curveRow = new Panel { Size = new Size(640, 270), Margin = new Padding(0, 4, 0, 0) };
        var srcLbl = new Label { AutoSize = true, Location = new Point(3, 6), ForeColor = Theme.TextSoft, Text = L.T("Prema temperaturi:") };
        _sourceCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(150, 2), Width = 190 };
        _sourceCombo.Items.AddRange(new object[] { L.T("procesora (CPU)"), L.T("grafičke (GPU)"), L.T("toplijeg od njih") });
        _sourceCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _sel < 0 || _sourceCombo.SelectedIndex < 0) return;
            Edit(s => s.Source = (FanSource)_sourceCombo.SelectedIndex);
        };
        _resetBtn = Ui.Btn(L.T("Zadana krivulja"), (_, _) =>
        {
            if (_sel < 0) return;
            string id = _c.Settings.ActiveFanProfile;
            Edit(s => s.Curve = FanProfile.DefaultSetup(id == "quiet" ? "quiet" : "normal").Curve);
        }, 150);
        _resetBtn.Location = new Point(356, 0);
        _curve = new CurveEditor { Location = new Point(0, 38), Size = new Size(620, 228) };
        _curve.CurveChanged += pts =>
        {
            if (_loading || _sel < 0) return;
            Edit(s => s.Curve = pts.Select(p => new FanPoint(p.T, p.P)).ToList());
        };
        _curveRow.Controls.AddRange(new Control[] { srcLbl, _sourceCombo, _resetBtn, _curve });
        ed.Controls.Add(_curveRow);

        _editNote = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3) };
        ed.Controls.Add(_editNote);
        return ed;
    }

    // ================================================================= postavke

    private FanChannelInfo Info(int ch)
    {
        string key = ch.ToString();
        if (!_c.Settings.FanChannels.TryGetValue(key, out var info) || info == null)
            _c.Settings.FanChannels[key] = info = new FanChannelInfo();
        return info;
    }

    private string ChannelName(int ch, string fallback)
    {
        _c.Settings.FanChannels.TryGetValue(ch.ToString(), out var info);
        return !string.IsNullOrWhiteSpace(info?.Name) ? info.Name : fallback;
    }

    private void SaveName()
    {
        if (_loading || _sel < 0) return;
        string name = _nameBox.Text.Trim();
        if (Info(_sel).Name == name) return;
        Info(_sel).Name = name;
        _c.FanSetupChanged();
    }

    /// <summary>Promjena postavke odabranog kanala u aktivnom profilu.</summary>
    private void Edit(Action<FanChannelSetup> change)
    {
        var prof = _c.ActiveFanProfile;
        if (prof == null || prof.Id == "bios") return;
        var setup = SettingsStore.Clone(prof.Get(_sel));
        change(setup);
        if (setup.Mode == FanMode.Curve && (setup.Curve == null || setup.Curve.Count < 2))
            setup.Curve = FanProfile.DefaultSetup(prof.Id == "quiet" ? "quiet" : "normal").Curve;
        prof.Channels[_sel.ToString()] = setup;
        _c.FanSetupChanged();
    }

    private void SetEnabled(bool on)
    {
        _demo = false;
        _c.Settings.FansEnabled = on;
        _c.FansSettingsChanged();
        Refresh();
    }

    private static void OpenReport()
    {
        try
        {
            string path = File.Exists(FanMonitor.ReportPath) ? FanMonitor.ReportPath : Log.FilePath;
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Write("Ventilatori: izvještaj se ne može otvoriti: " + ex.Message); }
    }

    // ================================================================= osvježavanje

    public new void Refresh()
    {
        if (IsDisposed) return;
        bool enabled = _c.Settings.FansEnabled || _demo;
        bool elevated = PawnIoHost.IsElevated || _demo;
        _snap = _demo ? Jitter(_snap) : _c.Fans.Snapshot;
        bool ready = enabled && elevated && _snap != null;
        _ready = ready;

        _enableBtn.Visible = !enabled;
        _adminBtn.Visible = enabled && !elevated;
        _reportBtn.Visible = ready && !_demo;
        _disableBtn.Visible = enabled && !_demo;
        _status.Text = _demo ? "" : _c.FansStatus;
        _emptyNote.Visible = !ready;
        _profileCard.Visible = ready;
        _fanCard.Visible = ready;
        _tempCard.Visible = ready && _snap.Temps.Count > 0;

        string profId = _c.Settings.ActiveFanProfile;
        _tProfile.Set(FanProfile.DisplayName(profId));
        _tProfile.ValueColor = _snap?.Critical == true ? Theme.Danger : profId == "bios" ? Theme.TextSoft : Theme.Accent;

        if (!ready)
        {
            _editCard.Visible = false;
            _tCpu.Set("—");
            _tGpu.Set("—");
            _tCount.Set("—");
            return;
        }

        _tCpu.Set(_snap.CpuTemp is float ct ? $"{ct:0} °C" : "—", _snap.CpuTemp);
        _tCpu.ValueColor = TempColor(_snap.CpuTemp);
        _tGpu.Set(_snap.GpuTemp is float gt ? $"{gt:0} °C" : "—", _snap.GpuTemp);
        _tGpu.ValueColor = TempColor(_snap.GpuTemp);
        int spinning = _snap.Fans.Count(f => f.Rpm > 0);
        _tCount.Set($"{spinning} / {_snap.Fans.Count}");
        _chip.Text = string.Join(" · ", new[] { _snap.Board, _snap.Chip }.Where(x => !string.IsNullOrEmpty(x)));

        _loading = true;
        try
        {
            _profileSeg.SelectedIndex = Array.IndexOf(FanProfile.Ids, profId);
            _profileNote.Text = _snap.Critical
                ? L.T("ZAŠTITA: temperatura je previsoka, svi ventilatori pod upravljanjem rade na 100 %.")
                : profId == "bios"
                    ? L.T("SVITAC ne dira ventilatore. Odaberi Tiho, Normalno ili Puna snaga, pa klikni ventilator za uređivanje njegove krivulje.")
                    : profId == "full"
                        ? L.T("Svi ventilatori i pumpa na 100 %, osim kanala kojima u ovom profilu zadaš drugačije.")
                        : L.T("U ovom profilu SVITAC upravlja samo kanalima kojima zadaš „Fiksno“ ili „Krivulja“; ostali ostaju na BIOS-u. Klikni ventilator, označi pumpu i odaberi način.");
            _profileNote.ForeColor = _snap.Critical ? Theme.Danger : Theme.TextSoft;
            if (!_critNum.Focused) _critNum.Value = Math.Clamp(_c.Settings.FanCriticalTemp, 60, 100);
            _hideIdleBox.Checked = _c.Settings.FansHideIdle;
        }
        finally { _loading = false; }

        // kartice ventilatora: broj se mijenja rijetko (samo pri prvom očitanju)
        if (_cards.Count != _snap.Fans.Count)
        {
            _fanRow.SuspendLayout();
            foreach (var old in _cards) old.Dispose();
            _cards.Clear();
            _fanRow.Controls.Clear();
            foreach (var _ in _snap.Fans)
            {
                var card = new FanCard();
                card.Click += (s, _) => { _sel = ((FanCard)s).Channel; LoadEditor(); };
                _cards.Add(card);
                _fanRow.Controls.Add(card);
            }
            _fanRow.ResumeLayout();
        }
        // skriveni ventilatori: ručno označeni ili (uz uključenu opciju) oni koji se od pokretanja nisu okrenuli
        foreach (var f in _snap.Fans)
            if (f.Rpm > 0) _everSpun.Add(f.Index);
        var hidden = _snap.Fans.Where(IsHidden).Select(f => f.Index).ToHashSet();
        bool Shown(FanReading f) => _showHidden || !hidden.Contains(f.Index);
        if (hidden.Count == 0) _showHidden = false;
        _showHiddenBtn.Visible = hidden.Count > 0;
        _showHiddenBtn.Text = _showHidden ? L.T("Ponovno sakrij") : L.F("Prikaži skrivene ({0})", hidden.Count);
        _allHiddenNote.Visible = !_showHidden && hidden.Count > 0 && hidden.Count == _snap.Fans.Count;

        if (_sel < 0 || !_snap.Fans.Any(f => f.Index == _sel && Shown(f)))
        {
            var visible = _snap.Fans.Where(Shown).ToList();
            _sel = visible.FirstOrDefault(f => f.Rpm > 0)?.Index ?? visible.FirstOrDefault()?.Index ?? -1;
        }
        _fanRow.SuspendLayout();
        for (int i = 0; i < _cards.Count; i++)
        {
            var f = _snap.Fans[i];
            string mode = f.Index == _snap.TestChannel ? "TEST"
                : _snap.Applied.TryGetValue(f.Index, out float a) ? $"SVITAC {a:0} %"
                : "BIOS";
            bool isHidden = hidden.Contains(f.Index);
            _cards[i].Visible = Shown(f);
            _cards[i].SetReading(f, ChannelName(f.Index, f.Name), mode, f.Index == _sel, _c.Settings.FanChannels.TryGetValue(f.Index.ToString(), out var inf) && inf.Pump, isHidden);
        }
        _fanRow.ResumeLayout();

        LoadEditor(updateOnly: true);

        var temps = _snap.Temps.Where(t => !Noise.IsMatch(t.Name)).Take(16).ToList();
        string key = string.Join("|", temps.Select(t => t.Group + t.Name));
        if (key != _tempKey)
        {
            _tempKey = key;
            _tempRow.SuspendLayout();
            foreach (Control old in _tempRow.Controls.Cast<Control>().ToList()) old.Dispose();
            _tempRow.Controls.Clear();
            _tempBoxes.Clear();
            foreach (var t in temps)
            {
                var box = new TeleBox($"{t.Group} · {t.Name}", 120) { Spark = true, SparkMax = 100, Template = "100 °C" };
                box.Margin = new Padding(0, 0, 6, 6);
                _tempBoxes[t.Group + t.Name] = box;
                _tempRow.Controls.Add(box);
            }
            _tempRow.ResumeLayout();
        }
        foreach (var t in temps)
            if (_tempBoxes.TryGetValue(t.Group + t.Name, out var box))
            {
                box.Set($"{t.Value:0} °C", t.Value);
                box.ValueColor = TempColor(t.Value);
            }
    }

    /// <summary>
    /// Ventilator je skriven ako ga je korisnik ručno sakrio ili, uz opciju „Sakrij ventilatore koji se ne okreću“,
    /// ako se od pokretanja nije okrenuo. Pumpa i kanal koji se upravo testira nikad se ne skrivaju sami.
    /// Skrivanje je samo prikaz: upravljanje kanalom (profil, krivulja, zaštita) ostaje isto.
    /// </summary>
    private bool IsHidden(FanReading f)
    {
        if (f.Index == _snap.TestChannel) return false;
        _c.Settings.FanChannels.TryGetValue(f.Index.ToString(), out var info);
        if (info?.Hidden == true) return true;
        return _c.Settings.FansHideIdle && info?.Pump != true && !_everSpun.Contains(f.Index);
    }

    /// <summary>Uređivač odabranog kanala. Kod osvježavanja (updateOnly) ne dira polja koja korisnik upravo mijenja.</summary>
    private void LoadEditor(bool updateOnly = false)
    {
        var fan = _snap?.Fans.FirstOrDefault(f => f.Index == _sel);
        _editCard.Visible = fan != null && _ready;
        if (fan == null) return;
        var prof = _c.ActiveFanProfile ?? new FanProfile { Id = "bios" };
        bool editable = prof.Id != "bios";
        var setup = prof.Get(_sel);
        bool pump = _c.Settings.FanChannels.TryGetValue(_sel.ToString(), out var info) && info.Pump;

        _loading = true;
        try
        {
            _editTitle.Text = ChannelName(_sel, fan.Name) + (fan.Rpm is float r ? $" · {r:0} " + L.T("o/min") : "");
            if (!updateOnly || !_nameBox.Focused) _nameBox.Text = info?.Name ?? "";
            _nameBox.PlaceholderText = fan.Name;
            _pumpBox.Checked = pump;
            _hiddenBox.Checked = info?.Hidden == true;
            _modeSeg.Enabled = editable;
            _modeSeg.SelectedIndex = (int)setup.Mode;
            _fixedRow.Visible = editable && setup.Mode == FanMode.Fixed;
            _curveRow.Visible = editable && setup.Mode == FanMode.Curve;
            if (!updateOnly || !_fixedBar.Capture) _fixedBar.Value = Math.Clamp(setup.Fixed, 0, 100);
            _fixedLbl.Text = $"{_fixedBar.Value} %";
            if (!_sourceCombo.DroppedDown) _sourceCombo.SelectedIndex = (int)setup.Source;
            if (!_curve.Dragging) _curve.SetCurve(setup.Curve.Select(p => (p.T, p.P)).ToList());
            float? temp = setup.Source switch
            {
                FanSource.Gpu => _snap.GpuTemp,
                FanSource.Max => _snap.CpuTemp is float a && _snap.GpuTemp is float b ? Math.Max(a, b) : _snap.CpuTemp ?? _snap.GpuTemp,
                _ => _snap.CpuTemp,
            };
            _curve.SetLive(temp, pump ? FanPlan.MinPump : FanPlan.MinFan, _c.Settings.FanCriticalTemp);
            if (_snap.TestChannel != _sel || !updateOnly)
                _editNote.Text = !editable
                    ? L.T("U profilu BIOS ovim ventilatorom upravlja BIOS. Naziv, pumpu i test možeš mijenjati i ovdje.")
                    : setup.Mode == FanMode.Bios
                        ? L.T("U ovom profilu ovim ventilatorom i dalje upravlja BIOS.")
                        : setup.Mode == FanMode.Fixed
                            ? L.F("Stalna snaga. Najmanje {0} %.", pump ? FanPlan.MinPump : FanPlan.MinFan)
                            : L.T("Povuci točke krivulje. Okomita crta je trenutna temperatura, a točka na njoj snaga koju ventilator sada dobiva.");
        }
        finally { _loading = false; }
    }

    private static Color TempColor(float? t) =>
        t is not float v ? Theme.Text : v >= 85 ? Theme.Danger : v >= 70 ? Theme.Warn : Theme.Text;

    /// <summary>Za snimke: male promjene da krivulje u poljima nisu ravne.</summary>
    private static FanSnapshot Jitter(FanSnapshot s)
    {
        var rnd = new Random();
        var n = FanMonitor.Demo();
        n.CpuTemp = Math.Clamp((s?.CpuTemp ?? 47) + rnd.Next(-2, 3), 40, 58);
        n.GpuTemp = Math.Clamp((s?.GpuTemp ?? 41) + rnd.Next(-1, 2), 36, 50);
        foreach (var t in n.Temps) t.Value += rnd.Next(-2, 3);
        n.Applied = new() { [0] = 42, [1] = 75, [2] = 38 };
        return n;
    }
}

/// <summary>Kartica jednog ventilatora: rotor koji se vrti prema okretajima, broj okretaja, snaga i tko upravlja.</summary>
internal sealed class FanCard : Control
{
    private FanReading _r = new();
    private float _angle;
    private string _name = "", _mode = "BIOS";
    private bool _selected, _pump, _hidden;

    public int Channel => _r.Index;

    public FanCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(250, 112);
        Margin = new Padding(0, 0, 10, 10);
        Cursor = Cursors.Hand;
    }

    public void SetReading(FanReading r, string name, string mode, bool selected, bool pump, bool hidden = false)
    {
        _hidden = hidden;
        _r = r ?? new FanReading();
        _name = name ?? _r.Name;
        _mode = mode;
        _selected = selected;
        _pump = pump;
        Invalidate();
    }

    /// <summary>Pomak rotora (poziva se svakih 40 ms). Brzina je prikazna, ne stvarna.</summary>
    public void Step()
    {
        float rpm = _r.Rpm ?? 0;
        if (rpm <= 0) return;
        _angle = (_angle + Math.Clamp(rpm / 100f, 2f, 40f)) % 360f;
        Invalidate(new Rectangle(0, 0, 96, Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        bool on = (_r.Rpm ?? 0) > 0;
        using (var shape = Theme.Hud ? new GraphicsPath() : Theme.SmallShape(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 0))
        {
            if (Theme.Hud) shape.AddRectangle(r);
            using (var b = new SolidBrush(_selected ? Theme.AccentBg : Theme.ControlBg)) g.FillPath(b, shape);
            using var p = new Pen(_selected ? Theme.Accent : on && Theme.Hud ? Theme.Border : Theme.BorderSoft, _selected ? 1.6f : 1f);
            if (_hidden) p.DashStyle = DashStyle.Dash;   // skriven, prikazan samo dok je uključeno „Prikaži skrivene“
            g.DrawPath(p, shape);
        }

        // rotor
        var c = new PointF(48, Height / 2f);
        float rad = 34;
        var tone = on ? Theme.Accent : Theme.Muted;
        using (var ring = new Pen(Color.FromArgb(on ? 120 : 60, tone), 1.5f)) g.DrawEllipse(ring, c.X - rad, c.Y - rad, rad * 2, rad * 2);
        var state = g.Save();
        g.TranslateTransform(c.X, c.Y);
        g.RotateTransform(_angle);
        using (var blade = new SolidBrush(Color.FromArgb(on ? 200 : 90, tone)))
        {
            for (int i = 0; i < 5; i++)
            {
                using var path = new GraphicsPath();
                path.AddBezier(0, -6, 10, -14, 26, -18, 29, -8);
                path.AddBezier(29, -8, 24, -2, 12, 2, 0, 6);
                path.CloseFigure();
                g.FillPath(blade, path);
                g.RotateTransform(72);
            }
        }
        g.Restore(state);
        using (var hub = new SolidBrush(Theme.Surface)) g.FillEllipse(hub, c.X - 8, c.Y - 8, 16, 16);
        using (var hp = new Pen(Color.FromArgb(on ? 200 : 90, tone), 1.5f)) g.DrawEllipse(hp, c.X - 8, c.Y - 8, 16, 16);

        // tekst
        int x = 96, w = Width - x - 10;
        using var nameFont = Theme.UiFont(9f);
        using var valueFont = Theme.Mono(17f);
        using var smallFont = Theme.Mono(7.5f);
        const TextFormatFlags F = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;
        const TextFormatFlags FR = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Right;
        var modeColor = _mode == "BIOS" ? Theme.Muted : _mode == "TEST" ? Theme.Warn : Theme.Accent;
        var ms = TextRenderer.MeasureText(g, _mode, smallFont, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _mode, smallFont, new Rectangle(Width - 10 - ms.Width, 12, ms.Width, 14), modeColor, FR);
        string pumpTag = L.T("pumpa");
        bool tag = _pump && !_name.Contains(pumpTag, StringComparison.OrdinalIgnoreCase);
        string title = _name + (tag ? " · " + pumpTag : "") + (_hidden ? " · " + L.T("skriven") : "");
        TextRenderer.DrawText(g, title, nameFont, new Rectangle(x, 10, w - ms.Width - 6, 18), Theme.TextSoft, F);
        string rpm = _r.Rpm is float v ? $"{v:0}" : "—";
        var vs = TextRenderer.MeasureText(g, rpm, valueFont, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, rpm, valueFont, new Rectangle(x, 30, w, vs.Height), on ? Theme.Text : Theme.Muted, F);
        TextRenderer.DrawText(g, on ? L.T("o/min") : L.T("stoji ili nije spojen"), smallFont,
            new Rectangle(x + (on ? vs.Width + 6 : 0), on ? 30 + vs.Height - 16 : 30 + vs.Height + 2, w, 14), Theme.Muted, F);
        if (!on) return;

        // snaga (PWM)
        if (_r.Percent is float pct)
        {
            int by = Height - 24;
            TextRenderer.DrawText(g, L.T("SNAGA") + $" {pct:0} %", smallFont, new Rectangle(x, by - 2, w, 14), Theme.Muted, F);
            var bar = new Rectangle(x, by + 13, w, 4);
            using (var bg = new SolidBrush(Theme.Input)) g.FillRectangle(bg, bar);
            using (var fg = new SolidBrush(Theme.Accent)) g.FillRectangle(fg, bar.X, bar.Y, (int)(bar.Width * Math.Clamp(pct / 100f, 0, 1)), bar.Height);
        }
    }
}

/// <summary>
/// Uređivač krivulje temperatura → snaga: 20–100 °C vodoravno, 0–100 % okomito. Točke se povlače mišem
/// (temperatura ostaje između susjednih točaka). Prikazuje trenutnu temperaturu, minimum i granicu zaštite.
/// </summary>
internal sealed class CurveEditor : Control
{
    private List<(int T, int P)> _pts = new();
    private int _drag = -1;
    private float? _temp;
    private int _min = 20, _crit = 90;
    private const int TMin = 20, TMax = 100;

    public event Action<List<(int T, int P)>> CurveChanged;
    public bool Dragging => _drag >= 0;

    public CurveEditor()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Cross;
    }

    public void SetCurve(List<(int T, int P)> pts)
    {
        _pts = pts.OrderBy(p => p.T).ToList();
        Invalidate();
    }

    public void SetLive(float? temp, int min, int crit)
    {
        _temp = temp;
        _min = min;
        _crit = crit;
        Invalidate();
    }

    private Rectangle Plot => new(44, 10, Width - 58, Height - 38);
    private PointF ToPx(float t, float p)
    {
        var r = Plot;
        return new PointF(r.Left + (t - TMin) / (TMax - TMin) * r.Width, r.Bottom - p / 100f * r.Height);
    }
    private (int T, int P) FromPx(Point pt)
    {
        var r = Plot;
        int t = (int)Math.Round(TMin + (pt.X - r.Left) / (float)r.Width * (TMax - TMin));
        int p = (int)Math.Round((r.Bottom - pt.Y) / (float)r.Height * 100);
        return (Math.Clamp(t, TMin, TMax), Math.Clamp(p, 0, 100));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled) return;
        _drag = -1;
        float best = 14;
        for (int i = 0; i < _pts.Count; i++)
        {
            var p = ToPx(_pts[i].T, _pts[i].P);
            float d = MathF.Sqrt((p.X - e.X) * (p.X - e.X) + (p.Y - e.Y) * (p.Y - e.Y));
            if (d < best) { best = d; _drag = i; }
        }
        if (_drag >= 0) Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag < 0) return;
        var (t, p) = FromPx(e.Location);
        int lo = _drag > 0 ? _pts[_drag - 1].T + 1 : TMin;
        int hi = _drag < _pts.Count - 1 ? _pts[_drag + 1].T - 1 : TMax;
        _pts[_drag] = (Math.Clamp(t, lo, hi), p);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag < 0) return;
        _drag = -1;
        Capture = false;
        CurveChanged?.Invoke(_pts.ToList());
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = Plot;
        using (var bg = new SolidBrush(Theme.Input)) g.FillRectangle(bg, r);
        using var small = Theme.Mono(7.5f);
        using (var grid = new Pen(Theme.BorderSoft))
        {
            for (int t = TMin; t <= TMax; t += 10)
            {
                var a = ToPx(t, 0);
                g.DrawLine(grid, a.X, r.Top, a.X, r.Bottom);
                TextRenderer.DrawText(g, $"{t}°", small, new Point((int)a.X - 10, r.Bottom + 4), Theme.Muted);
            }
            for (int p = 0; p <= 100; p += 20)
            {
                var a = ToPx(TMin, p);
                g.DrawLine(grid, r.Left, a.Y, r.Right, a.Y);
                TextRenderer.DrawText(g, $"{p}%", small, new Point(4, (int)a.Y - 6), Theme.Muted);
            }
        }

        // minimum i zaštita
        using (var minPen = new Pen(Color.FromArgb(140, Theme.Warn)) { DashStyle = DashStyle.Dash })
        {
            var m = ToPx(TMin, _min);
            g.DrawLine(minPen, r.Left, m.Y, r.Right, m.Y);
        }
        using (var critPen = new Pen(Color.FromArgb(160, Theme.Danger)) { DashStyle = DashStyle.Dash })
        {
            var c = ToPx(Math.Clamp(_crit, TMin, TMax), 0);
            g.DrawLine(critPen, c.X, r.Top, c.X, r.Bottom);
        }

        if (_pts.Count >= 2)
        {
            var line = new List<PointF> { ToPx(TMin, _pts[0].P) };
            line.AddRange(_pts.Select(p => ToPx(p.T, p.P)));
            line.Add(ToPx(TMax, _pts[^1].P));
            using (var fill = new GraphicsPath())
            {
                fill.AddLines(line.ToArray());
                fill.AddLine(line[^1], new PointF(r.Right, r.Bottom));
                fill.AddLine(new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom));
                fill.CloseFigure();
                using var fb = new SolidBrush(Color.FromArgb(40, Theme.Accent));
                g.FillPath(fb, fill);
            }
            using (var pen = new Pen(Theme.Accent, 2f)) g.DrawLines(pen, line.ToArray());
            for (int i = 0; i < _pts.Count; i++)
            {
                var p = ToPx(_pts[i].T, _pts[i].P);
                using var dot = new SolidBrush(i == _drag ? Theme.Text : Theme.Accent);
                g.FillEllipse(dot, p.X - 5, p.Y - 5, 10, 10);
                using var ring = new Pen(Theme.Ground, 1.5f);
                g.DrawEllipse(ring, p.X - 5, p.Y - 5, 10, 10);
                if (i == _drag)
                    TextRenderer.DrawText(g, $"{_pts[i].T} °C · {_pts[i].P} %", small, new Point((int)p.X + 8, (int)p.Y - 16), Theme.Text);
            }
        }

        // trenutna temperatura i snaga
        if (_temp is float t0)
        {
            float tt = Math.Clamp(t0, TMin, TMax);
            float pct = Math.Max(_min, FanPlan.Interpolate(_pts.Select(p => new FanPoint(p.T, p.P)).ToList(), tt));
            var a = ToPx(tt, 0);
            using (var now = new Pen(Color.FromArgb(180, Theme.Plasma), 1.2f)) g.DrawLine(now, a.X, r.Top, a.X, r.Bottom);
            var dotP = ToPx(tt, pct);
            using (var nb = new SolidBrush(Theme.Plasma)) g.FillEllipse(nb, dotP.X - 4, dotP.Y - 4, 8, 8);
            TextRenderer.DrawText(g, $"{t0:0} °C → {pct:0} %", small, new Point(Math.Min((int)a.X + 6, r.Right - 90), r.Top + 4), Theme.Plasma);
        }
        using (var border = new Pen(Theme.Border)) g.DrawRectangle(border, r);
    }
}

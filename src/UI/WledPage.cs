using System.Diagnostics;

namespace Svitac;

/// <summary>
/// Stranica „WLED“: otkrivanje WLED kontrolera na mreži (mDNS, sken podmreže, ručna adresa) i kartica za
/// svaki uređaj: prati efekte SVITCA ili vrti vlastiti efekt, uključeno, svjetlina, boja, efekt, paleta, brzina.
/// </summary>
internal sealed class WledPage : Panel
{
    private readonly AppController _c;
    private bool _loading;
    private TeleBox _tCount, _tLeds;
    private Button _findBtn, _scanBtn, _addBtn;
    private TextBox _addrBox;
    private Label _status, _emptyNote;
    private CheckBox _enableChk, _discoverChk;
    private FlowLayoutPanel _list;
    private string _listKey = "";
    private readonly List<DeviceCard> _cards = new();
    private bool _demo;

    public WledPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _c.WledChanged += RefreshAll;
        RefreshAll();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _c.WledChanged -= RefreshAll;
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: dva izmišljena uređaja (nisu spojeni, samo se crtaju).</summary>
    public void ShowDemo()
    {
        _demo = true;
        var a = new WledDevice(new WledDeviceConfig { Id = "a1b2c3d4e5f6", Host = "192.168.1.48", Name = "Stol", Leds = 120, UseSections = true,
            Sections = { new() { Side = "top", Count = 40 }, new() { Side = "right", Count = 20 }, new() { Side = "bottom", Count = 40 }, new() { Side = "left", Count = 20 } } })
        {
            Online = true, Version = "0.15.0", Arch = "esp32",
            State = new WledState { On = true, Bri = 180, Fx = 9, Pal = 6, Color = Color.FromArgb(0, 200, 255) },
            Effects = new[] { "Solid", "Blink", "Breathe", "Wipe", "Wipe Random", "Random Colors", "Sweep", "Dynamic", "Colorloop", "Rainbow" },
            Palettes = new[] { "Default", "* Random Cycle", "* Color 1", "* Colors 1&2", "* Color Gradient", "* Colors Only", "Party", "Cloud", "Lava", "Ocean" }
        };
        var b = new WledDevice(new WledDeviceConfig { Id = "0a1b2c3d4e5f", Host = "192.168.1.52", Name = "Police", Leds = 60, Follow = false })
        {
            Online = true, Version = "0.14.4", Arch = "esp8266",
            State = new WledState { On = true, Bri = 120, Fx = 9, Pal = 7, Sx = 90, Ix = 160 },
            Effects = a.Effects, Palettes = a.Palettes
        };
        RebuildCards(new List<WledDevice> { a, b });
        _tCount.Set("2 / 2");
        _tLeds.Set("180");
        _status.Text = L.F("Pronađeno WLED uređaja: {0}", 2);
        _emptyNote.Visible = false;
    }

    // ================================================================= izgled

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tCount = new TeleBox(L.T("Uređaji"), 96) { Template = "00 / 00" };
        _tLeds = new TeleBox(L.T("LED-ica"), 96) { Template = "0000" };
        foreach (var t in new[] { _tCount, _tLeds }) { t.Fit(); top.Controls.Add(t); }

        _findBtn = Ui.Btn(L.T("Traži uređaje"), async (_, _) =>
        {
            _findBtn.Enabled = false;
            try { await Task.Run(() => _c.Wled.DiscoverAsync()); } finally { _findBtn.Enabled = true; RefreshAll(); }
        }, 160);
        _findBtn.Tag = "primary";
        _findBtn.Margin = new Padding(16, 4, 3, 3);
        _scanBtn = Ui.Btn(L.T("Skeniraj mrežu"), async (_, _) =>
        {
            _scanBtn.Enabled = false;
            try { await Task.Run(() => _c.Wled.ScanAsync()); } finally { _scanBtn.Enabled = true; RefreshAll(); }
        }, 150);
        _scanBtn.Margin = new Padding(6, 4, 3, 3);
        _addrBox = new TextBox { Width = 150, Margin = new Padding(16, 7, 3, 3), PlaceholderText = "192.168.1.50" };
        _addrBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddAddress(); } };
        _addBtn = Ui.Btn(L.T("Dodaj"), (_, _) => AddAddress(), 90);
        _addBtn.Margin = new Padding(3, 4, 3, 3);
        _status = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.AddRange(new Control[] { _findBtn, _scanBtn, _addrBox, _addBtn, _status });

        var flow = Ui.Flow(FlowDirection.TopDown);
        flow.BackColor = Theme.Ground;
        CardLayout.Attach(flow);

        var opts = Ui.Flow(FlowDirection.TopDown);
        _enableChk = new CheckBox { AutoSize = true, Text = L.T("Upravljaj WLED uređajima na mreži") };
        _enableChk.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.WledEnabled = _enableChk.Checked;
            _c.WledSettingsChanged();
        };
        _discoverChk = new CheckBox { AutoSize = true, Text = L.T("Sam traži nove uređaje (mDNS) pri pokretanju i kad neki uređaj nestane"), Margin = new Padding(3, 6, 3, 3) };
        _discoverChk.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.WledAutoDiscover = _discoverChk.Checked;
            _c.WledSettingsChanged();
        };
        opts.Controls.Add(_enableChk);
        opts.Controls.Add(_discoverChk);
        flow.Controls.Add(Ui.Group("WLED", opts));

        _emptyNote = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Theme.TextSoft, Margin = new Padding(6, 6, 3, 10),
            Text = L.T("Još nema WLED uređaja. Uređaj mora biti na istoj mreži kao računalo. „Traži uređaje“ ih pronalazi preko mDNS-a, „Skeniraj mrežu“ provjerava svaku adresu lokalne mreže, a adresu možeš upisati i sam.")
        };
        flow.Controls.Add(_emptyNote);

        _list = Ui.Flow(FlowDirection.TopDown);
        _list.BackColor = Theme.Ground;
        flow.Controls.Add(_list);

        flow.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(6, 10, 3, 3),
            Text = L.T("Kad uređaj prati efekte, SVITAC mu šalje boje u stvarnom vremenu (UDP, port 21324), a na slici na stranici Osvjetljenje dobiva svoju traku koju možeš premjestiti kao i ostale uređaje. U WLED-u mora biti uključeno „Receive UDP realtime“ (zadano jest). Kad SVITAC prestane slati, WLED se za 2 s vrati na svoj efekt. Pri izlazu se uređaj gasi ako su uključeni „Ugasi pri izlazu SVITCA“ i „Pri izlazu ugasi LED-ice miša, računala i memorije“ (Postavke → Općenito).")
        });

        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    private async void AddAddress()
    {
        string addr = _addrBox.Text.Trim();
        if (addr.Length == 0) return;
        _addBtn.Enabled = false;
        _status.Text = L.F("Provjeravam {0}…", addr);
        try
        {
            string msg = await Task.Run(() => _c.Wled.AddByAddressAsync(addr));
            _status.Text = msg;
            _addrBox.Text = "";
        }
        finally
        {
            _addBtn.Enabled = true;
            RefreshAll();
        }
    }

    // ================================================================= osvježavanje

    public void RefreshAll()
    {
        if (IsDisposed || _demo) return;
        _loading = true;
        try
        {
            _enableChk.Checked = _c.Settings.WledEnabled;
            _discoverChk.Checked = _c.Settings.WledAutoDiscover;
        }
        finally { _loading = false; }

        bool en = _c.Settings.WledEnabled;
        _findBtn.Enabled = en && !_c.Wled.Busy;
        _scanBtn.Enabled = en && !_c.Wled.Busy;
        _addBtn.Enabled = en;
        _discoverChk.Enabled = en;
        if (!string.IsNullOrEmpty(_c.Wled.Status)) _status.Text = en ? _c.Wled.Status : L.T("Isključeno.");
        else if (!en) _status.Text = L.T("Isključeno.");

        var devs = _c.Wled.Devices.ToList();
        int online = devs.Count(d => d.Online);
        _tCount.Set($"{online} / {devs.Count}");
        _tLeds.Set(devs.Where(d => d.Online).Sum(d => d.LedCount).ToString());
        _tCount.ValueColor = devs.Count > 0 && online == devs.Count ? Theme.Good : devs.Count > 0 ? Theme.Warn : Theme.Text;
        _emptyNote.Visible = devs.Count == 0;

        string key = string.Join("|", devs.Select(d => d.Id + ":" + d.DisplayName));
        if (key != _listKey) RebuildCards(devs);
        _listKey = key;
        foreach (var card in _cards) card.Update(en);
    }

    private void RebuildCards(List<WledDevice> devs)
    {
        _list.SuspendLayout();
        foreach (Control ctl in _list.Controls) ctl.Dispose();
        _list.Controls.Clear();
        _cards.Clear();
        foreach (var d in devs)
        {
            var card = new DeviceCard(this, d);
            _cards.Add(card);
            _list.Controls.Add(card.Root);
            card.Update(true);
        }
        Theme.Apply(_list);
        _list.ResumeLayout();
    }

    // ================================================================= kartica uređaja

    private sealed class DeviceCard
    {
        private readonly WledPage _page;
        private readonly WledDevice _d;
        private readonly AppController _c;
        public Control Root { get; }
        private readonly Label _info, _note;
        private readonly CheckBox _enabled, _on, _offOnExit, _sectionsChk;
        private readonly Button _sectionsBtn;
        private readonly RadioButton _follow, _own;
        private readonly TrackBar _bri, _sx, _ix;
        private readonly Label _briLbl, _sxLbl, _ixLbl;
        private readonly ComboBox _fx, _pal;
        private readonly Button _colorBtn;
        private readonly NumericUpDown _points;
        private readonly FlowLayoutPanel _ownRow, _ownRow2;
        private bool _loading;
        private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 120 };
        private Action _pending;

        private WledManager W => _c.Wled;

        public DeviceCard(WledPage page, WledDevice d)
        {
            _page = page;
            _d = d;
            _c = page._c;
            _debounce.Tick += (_, _) => { _debounce.Stop(); var a = _pending; _pending = null; a?.Invoke(); };

            var body = Ui.Flow(FlowDirection.TopDown);

            // podaci i radnje
            var r1 = Ui.Flow();
            _info = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Font = Theme.Mono(9f), Margin = new Padding(3, 8, 16, 3) };
            r1.Controls.Add(_info);
            r1.Controls.Add(Ui.Btn(L.T("Otvori u pregledniku"), (_, _) => Open(), 170));
            r1.Controls.Add(Ui.Btn(L.T("Osvježi"), (_, _) => Task.Run(() => W.RefreshAsync(_d)), 100));
            r1.Controls.Add(Ui.Btn(L.T("Ukloni"), (_, _) => W.Remove(_d), 90));
            body.Controls.Add(r1);

            // način
            var r2 = Ui.Flow();
            _enabled = new CheckBox { AutoSize = true, Text = L.T("Upravlja SVITAC"), Margin = new Padding(3, 9, 18, 3) };
            _enabled.CheckedChanged += (_, _) => { if (!_loading) W.SetEnabled(_d, _enabled.Checked); };
            _follow = new RadioButton { AutoSize = true, Text = L.T("Prati efekte SVITCA"), Margin = new Padding(3, 9, 12, 3) };
            _own = new RadioButton { AutoSize = true, Text = L.T("Vlastiti efekt WLED-a"), Margin = new Padding(3, 9, 18, 3) };
            _follow.CheckedChanged += (_, _) => { if (!_loading && _follow.Checked) W.SetFollow(_d, true); };
            _own.CheckedChanged += (_, _) => { if (!_loading && _own.Checked) W.SetFollow(_d, false); };
            _on = new CheckBox { AutoSize = true, Text = L.T("Uključen"), Margin = new Padding(3, 9, 12, 3) };
            _on.CheckedChanged += (_, _) => { if (!_loading) W.SetOn(_d, _on.Checked); };
            r2.Controls.AddRange(new Control[] { _enabled, _follow, _own, _on });
            body.Controls.Add(r2);

            // svjetlina (vrijedi i za efekte SVITCA)
            var r3 = Ui.Flow();
            r3.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 12, 6, 3), Text = L.T("Svjetlina") });
            _bri = Slider(1, 255, 360);
            _briLbl = ValueLabel();
            _bri.ValueChanged += (_, _) =>
            {
                _briLbl.Text = $"{Math.Round(_bri.Value * 100 / 255.0)} %";
                if (!_loading) Later(() => W.SetBrightness(_d, _bri.Value));
            };
            r3.Controls.Add(_bri);
            r3.Controls.Add(_briLbl);
            body.Controls.Add(r3);

            // vlastiti efekt
            _ownRow = Ui.Flow();
            _ownRow.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 9, 6, 3), Text = L.T("Efekt") });
            _fx = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(3, 5, 14, 3), MaxDropDownItems = 20 };
            _fx.SelectedIndexChanged += (_, _) => { if (!_loading && _fx.SelectedIndex >= 0) W.SetEffect(_d, _fx.SelectedIndex); };
            _ownRow.Controls.Add(_fx);
            _ownRow.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 9, 6, 3), Text = L.T("Paleta") });
            _pal = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180, Margin = new Padding(3, 5, 14, 3), MaxDropDownItems = 20 };
            _pal.SelectedIndexChanged += (_, _) => { if (!_loading && _pal.SelectedIndex >= 0) W.SetPalette(_d, _pal.SelectedIndex); };
            _ownRow.Controls.Add(_pal);
            _colorBtn = Ui.Btn(L.T("Boja"), (_, _) =>
            {
                var col = Ui.PickColor(_page, _d.State.Color);
                if (!col.HasValue) return;
                W.SetColor(_d, col.Value);
                Ui.PaintSwatch(_colorBtn, col.Value);
            }, 110);
            _ownRow.Controls.Add(_colorBtn);
            body.Controls.Add(_ownRow);

            _ownRow2 = Ui.Flow();
            _ownRow2.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 12, 6, 3), Text = L.T("Brzina") });
            _sx = Slider(0, 255, 200);
            _sxLbl = ValueLabel();
            _sx.ValueChanged += (_, _) => { _sxLbl.Text = _sx.Value.ToString(); if (!_loading) Later(() => W.SetSpeed(_d, _sx.Value)); };
            _ownRow2.Controls.Add(_sx);
            _ownRow2.Controls.Add(_sxLbl);
            _ownRow2.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(12, 12, 6, 3), Text = L.T("Jačina") });
            _ix = Slider(0, 255, 200);
            _ixLbl = ValueLabel();
            _ix.ValueChanged += (_, _) => { _ixLbl.Text = _ix.Value.ToString(); if (!_loading) Later(() => W.SetIntensity(_d, _ix.Value)); };
            _ownRow2.Controls.Add(_ix);
            _ownRow2.Controls.Add(_ixLbl);
            body.Controls.Add(_ownRow2);

            // izlaz i broj zona
            var r5 = Ui.Flow();
            _offOnExit = new CheckBox { AutoSize = true, Text = L.T("Ugasi pri izlazu SVITCA"), Margin = new Padding(3, 9, 18, 3) };
            _offOnExit.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                _d.Config.OffOnExit = _offOnExit.Checked;
                _c.SaveSoon();
            };
            r5.Controls.Add(_offOnExit);
            r5.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 9, 6, 3), Text = L.T("Zona u efektima (0 = sam):") });
            _points = new NumericUpDown { Minimum = 0, Maximum = 300, Width = 70, Margin = new Padding(3, 6, 3, 3) };
            _points.ValueChanged += (_, _) =>
            {
                if (_loading) return;
                _d.Config.Points = (int)_points.Value;
                _c.WledSettingsChanged();
            };
            r5.Controls.Add(_points);
            body.Controls.Add(r5);

            // traka položena u pravokutnik (oko stola): sekcije po stranama
            var r6 = Ui.Flow();
            _sectionsChk = new CheckBox { AutoSize = true, Text = L.T("Traka je položena u pravokutnik (npr. oko stola) – podijeli je u sekcije"), Margin = new Padding(3, 9, 12, 3) };
            _sectionsChk.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                if (_sectionsChk.Checked && (_d.Config.Sections == null || _d.Config.Sections.Count == 0))
                {
                    // prvi put: odmah otvori dijalog; bez sekcija traka ostaje ravna
                    if (!EditSections()) { _loading = true; _sectionsChk.Checked = false; _loading = false; }
                    return;
                }
                _d.Config.UseSections = _sectionsChk.Checked;
                Log.Write($"WLED: \"{_d.DisplayName}\" sekcije {(_d.Config.UseSections ? "uključene" : "isključene")}.");
                _c.WledSettingsChanged();
            };
            _sectionsBtn = Ui.Btn(L.T("Sekcije…"), (_, _) => EditSections(), 120);
            _sectionsBtn.Margin = new Padding(3, 4, 3, 3);
            r6.Controls.Add(_sectionsChk);
            r6.Controls.Add(_sectionsBtn);
            body.Controls.Add(r6);

            _note = new Label { AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3) };
            body.Controls.Add(_note);

            Root = Ui.Group(d.DisplayName, body);
            Root.Disposed += (_, _) => _debounce.Dispose();
        }

        /// <summary>Otvori dijalog sekcija. Vraća true ako je spremljeno.</summary>
        private bool EditSections()
        {
            if (_d.LedCount <= 0) return false;
            using var dlg = new WledSectionsDialog(W, _d);
            if (dlg.ShowDialog(_page) != DialogResult.OK || dlg.Result == null) return false;
            // novi popis (ne mijenjati stari na mjestu: nit „WLED“ ga može upravo čitati)
            _d.Config.Sections = dlg.Result;
            _d.Config.UseSections = dlg.Result.Count > 0;
            Log.Write($"WLED: \"{_d.DisplayName}\" sekcije: " + string.Join(", ", dlg.Result.Select(x => $"{x.Side} {x.Count}{(x.Reverse ? " obrnuto" : "")}")));
            _c.WledSettingsChanged();
            return true;
        }

        private static TrackBar Slider(int min, int max, int width) =>
            new() { Minimum = min, Maximum = max, TickFrequency = (max - min) / 10, Width = width, AutoSize = false, Height = 34, Margin = new Padding(3, 4, 3, 3) };

        private static Label ValueLabel() =>
            new() { AutoSize = true, ForeColor = Theme.Text, Font = Theme.Mono(10f), Margin = new Padding(3, 11, 3, 3), MinimumSize = new Size(52, 0) };

        /// <summary>Klizači šalju tek kad se smire (~120 ms), da se WLED ne zatrpa zahtjevima.</summary>
        private void Later(Action a)
        {
            _pending = a;
            _debounce.Stop();
            _debounce.Start();
        }

        private void Open()
        {
            try { Process.Start(new ProcessStartInfo("http://" + _d.Config.Host + "/") { UseShellExecute = true }); }
            catch { }
        }

        private static void Fill(ComboBox cb, string[] items, int sel)
        {
            if (cb.Items.Count != items.Length || (items.Length > 0 && (string)cb.Items[0] != items[0]))
            {
                cb.BeginUpdate();
                cb.Items.Clear();
                cb.Items.AddRange(items.Select(s => (object)s).ToArray());
                cb.EndUpdate();
            }
            int i = sel >= 0 && sel < cb.Items.Count ? sel : -1;
            if (cb.SelectedIndex != i && !cb.DroppedDown) cb.SelectedIndex = i;
        }

        public void Update(bool managerEnabled)
        {
            var s = _d.State;
            var cfg = _d.Config;
            _loading = true;
            try
            {
                string online = _d.Online ? L.T("spojen") : L.T("ne odgovara");
                _info.Text = $"{cfg.Host}  ·  {L.F("{0} LED-ica", _d.LedCount)}  ·  WLED {_d.Version}  ·  {online}";
                _info.ForeColor = _d.Online ? Theme.TextSoft : Theme.Warn;
                _enabled.Checked = cfg.Enabled;
                _follow.Checked = cfg.Follow;
                _own.Checked = !cfg.Follow;
                _on.Checked = s.On;
                if (_bri.Value != Math.Clamp(s.Bri, 1, 255) && _pending == null) _bri.Value = Math.Clamp(s.Bri, 1, 255);
                _briLbl.Text = $"{Math.Round(_bri.Value * 100 / 255.0)} %";
                if (_pending == null)
                {
                    _sx.Value = Math.Clamp(s.Sx, 0, 255);
                    _ix.Value = Math.Clamp(s.Ix, 0, 255);
                }
                _sxLbl.Text = _sx.Value.ToString();
                _ixLbl.Text = _ix.Value.ToString();
                Fill(_fx, _d.Effects, s.Fx);
                Fill(_pal, _d.Palettes, s.Pal);
                Ui.PaintSwatch(_colorBtn, s.Color);
                _offOnExit.Checked = cfg.OffOnExit;
                _points.Value = Math.Clamp(cfg.Points, 0, 300);
                _sectionsChk.Checked = cfg.UseSections && cfg.Sections?.Count > 0;

                bool usable = managerEnabled && cfg.Enabled && _d.Online;
                foreach (Control ctl in new Control[] { _follow, _own, _on, _bri, _fx, _pal, _colorBtn, _sx, _ix, _points, _sectionsChk, _sectionsBtn }) ctl.Enabled = usable;
                _ownRow.Visible = !cfg.Follow;
                _ownRow2.Visible = !cfg.Follow;

                _note.Text = !managerEnabled ? L.T("WLED je isključen u SVITCU.")
                    : !cfg.Enabled ? L.T("SVITAC ne dira ovaj uređaj.")
                    : !_d.Online ? L.T("Uređaj ne odgovara. SVITAC ga traži svakih 30 s (i preko mDNS-a, ako mu se promijenila adresa).")
                    : s.LiveOverride != 0 ? L.T("U WLED-u je uključeno „live override“, pa uređaj ne prikazuje efekte SVITCA dok se to ne isključi.")
                    : cfg.Follow && _d.Rect != null ? L.F("Prati efekte SVITCA: {0} sekcija, {1} zona na {2} LED-ica. Na stranici Osvjetljenje uređaj je pravokutnik „{3}“, pa efekti prate oblik stola.", _d.Rect.Sections.Count(x => x.Lit), _d.Zones, _d.LedCount, _d.DisplayName)
                    : cfg.Follow ? L.F("Prati efekte SVITCA: {0} zona prelijeva se na {1} LED-ica. Na stranici Osvjetljenje uređaj je traka „{2}“.", _d.Points, _d.LedCount, _d.DisplayName)
                    : L.T("WLED vrti svoj efekt. SVITAC ga gasi kad se ugase monitori ili sve osvjetljenje, i ponovno pali.");
            }
            finally { _loading = false; }
        }
    }
}

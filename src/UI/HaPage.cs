using System.Diagnostics;

namespace Svitac;

/// <summary>
/// Stranica „Lampe“: veza s Home Assistantom (adresa i dugotrajni pristupni token), popis svih <c>light.*</c>
/// entiteta i izbor lampi koje prate boje teme SVITCA (statične boje, bez animacija).
/// </summary>
internal sealed class HaPage : Panel
{
    private readonly AppController _c;
    private bool _loading;
    private TeleBox _tLamps, _tFollow;
    private TextBox _urlBox, _tokenBox;
    private Button _connectBtn, _reloadBtn;
    private Label _status, _emptyNote;
    private CheckBox _enableChk, _spreadChk, _darkChk, _showToken;
    private ComboBox _exitCombo;
    private FlowLayoutPanel _list;
    private string _listKey = "";
    private readonly List<LampRow> _rows = new();
    private bool _demo;

    private static readonly string[] ExitIds = { "restore", "warm", "off", "keep" };
    private NumericUpDown _warmK, _warmBri;
    private Label _warmLbl, _warmBriLbl;

    public HaPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _c.HaChanged += RefreshAll;
        _c.HaTargetsChanged += RefreshSwatches;
        RefreshAll();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _c.HaChanged -= RefreshAll;
            _c.HaTargetsChanged -= RefreshSwatches;
        }
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: izmišljene lampe (nisu spojene, samo se crtaju).</summary>
    public void ShowDemo()
    {
        _demo = true;
        _urlBox.Text = "http://homeassistant.local:8123";
        _tokenBox.Text = new string('x', 40);
        _loading = true;
        _enableChk.Checked = true;
        _loading = false;
        var lights = new List<HaLight>
        {
            new() { EntityId = "light.dnevni_boravak", Name = "Dnevni boravak", State = "on", SupportsColor = true, Dimmable = true },
            new() { EntityId = "light.radni_stol", Name = "Radni stol", State = "on", SupportsColor = true, Dimmable = true },
            new() { EntityId = "light.polica", Name = "Polica", State = "on", SupportsColor = true, Dimmable = true },
            new() { EntityId = "light.hodnik", Name = "Hodnik", State = "off", SupportsColor = false, Dimmable = true },
        };
        var cfg = new Dictionary<string, HaLampConfig>
        {
            ["light.dnevni_boravak"] = new() { EntityId = "light.dnevni_boravak", Follow = true },
            ["light.radni_stol"] = new() { EntityId = "light.radni_stol", Follow = true, Brightness = 70 },
            ["light.polica"] = new() { EntityId = "light.polica", Follow = true, Slot = 3 },
        };
        var cols = new[] { Color.FromArgb(0, 200, 255), Color.FromArgb(176, 0, 255), Color.FromArgb(255, 42, 109) };
        RebuildRows(lights, cfg);
        for (int i = 0; i < _rows.Count; i++) _rows[i].Update(true, true, i < 3 ? new HaTarget(true, cols[i], 100) : null);
        _tLamps.Set("4");
        _tFollow.Set("3");
        _status.Text = L.F("Spojeno na Home Assistant {0}: {1} lampi.", "2026.11", 4);
        _emptyNote.Visible = false;
    }

    // ================================================================= izgled

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tLamps = new TeleBox(L.T("Lampe"), 96) { Template = "000" };
        _tFollow = new TeleBox(L.T("Prate temu"), 96) { Template = "000" };
        foreach (var t in new[] { _tLamps, _tFollow }) { t.Fit(); top.Controls.Add(t); }
        _reloadBtn = Ui.Btn(L.T("Osvježi popis"), async (_, _) =>
        {
            _reloadBtn.Enabled = false;
            try { await Task.Run(_c.Ha.LoadAsync); } finally { _reloadBtn.Enabled = true; RefreshAll(); }
        }, 150);
        _reloadBtn.Margin = new Padding(16, 4, 3, 3);
        _status = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.AddRange(new Control[] { _reloadBtn, _status });

        // stranica se pomiče (HUD traka desno), pa se na manjem prozoru vide sve lampe;
        // HudScrollHost treba panel s AutoScroll, a ne AutoSize (koji bi samo rastao)
        var flow = new ScrollFlow
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Theme.Ground, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 12)
        };
        CardLayout.Attach(flow);

        // veza
        var conn = Ui.Flow(FlowDirection.TopDown);
        _enableChk = new CheckBox { AutoSize = true, Text = L.T("Upravljaj lampama iz Home Assistanta") };
        _enableChk.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.HaEnabled = _enableChk.Checked;
            _c.HaSettingsChanged();
            if (_enableChk.Checked) Task.Run(_c.Ha.LoadAsync);
        };
        conn.Controls.Add(_enableChk);
        var r1 = Ui.Flow();
        r1.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 6, 3), Text = L.T("Adresa") });
        _urlBox = new TextBox { Width = 260, Margin = new Padding(3, 7, 14, 3), PlaceholderText = "http://192.168.8.170:8123" };
        r1.Controls.Add(_urlBox);
        r1.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 6, 3), Text = L.T("Token") });
        _tokenBox = new TextBox { Width = 300, Margin = new Padding(3, 7, 6, 3), UseSystemPasswordChar = true, PlaceholderText = L.T("dugotrajni pristupni token") };
        r1.Controls.Add(_tokenBox);
        _showToken = new CheckBox { AutoSize = true, Text = L.T("Prikaži"), Margin = new Padding(3, 9, 12, 3) };
        _showToken.CheckedChanged += (_, _) => _tokenBox.UseSystemPasswordChar = !_showToken.Checked;
        r1.Controls.Add(_showToken);
        _connectBtn = Ui.Btn(L.T("Spoji"), (_, _) => Connect(), 110);
        _connectBtn.Tag = "primary";
        // gumbi u svom retku, da pločica ne bude preširoka u uskom prozoru
        var rBtns = Ui.Flow();
        rBtns.Margin = new Padding(0, 4, 0, 0);
        rBtns.Controls.Add(_connectBtn);
        rBtns.Controls.Add(Ui.Btn(L.T("Napravi token u HA"), (_, _) => OpenProfile(), 180));
        foreach (var tb in new[] { _urlBox, _tokenBox })
            tb.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
        conn.Controls.Add(r1);
        conn.Controls.Add(rBtns);
        // u uskom prozoru polja adrese i tokena prelaze u novi red umjesto da se pločica odreže
        Resize += (_, _) => r1.MaximumSize = new Size(Math.Max(320, ClientSize.Width - 90), 0);
        conn.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3),
            Text = L.T("Token napraviš u Home Assistantu: Profil (dolje lijevo) → Sigurnost → Dugotrajni pristupni tokeni → Napravi token. U HA ne treba ništa instalirati. Token se sprema šifriran za tvog korisnika Windowsa.")
        });
        flow.Controls.Add(Ui.Group("Home Assistant", conn));

        // boje
        var opts = Ui.Flow(FlowDirection.TopDown);
        _spreadChk = new CheckBox { AutoSize = true, Text = L.T("Svaka lampa druga boja iz efekta (inače sve dobiju Boju 1)") };
        _spreadChk.CheckedChanged += (_, _) => { if (!_loading) { _c.Settings.HaSpread = _spreadChk.Checked; _c.HaSettingsChanged(); } };
        _darkChk = new CheckBox { AutoSize = true, Text = L.T("Ugasi lampe kad se ugase monitori ili sva rasvjeta, i poslije ih vrati"), Margin = new Padding(3, 6, 3, 3) };
        _darkChk.CheckedChanged += (_, _) => { if (!_loading) { _c.Settings.HaOffWhenDark = _darkChk.Checked; _c.HaSettingsChanged(); } };
        var r2 = Ui.Flow();
        r2.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 6, 3), Text = L.T("Pri izlazu SVITCA") });
        _exitCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Margin = new Padding(3, 6, 3, 10) };
        // HUD padajući izbornik dobije pravu visinu tek kad se nacrta, pa se pločica tada ponovno složi
        _exitCombo.SizeChanged += (_, _) => { r2.PerformLayout(); opts.PerformLayout(); opts.Parent?.PerformLayout(); };
        _exitCombo.Items.AddRange(new object[] { L.T("vrati lampe kakve su bile prije SVITCA"), L.T("topla bijela"), L.T("ugasi lampe"), L.T("ostavi zadnje boje") });
        _exitCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _exitCombo.SelectedIndex < 0) return;
            _c.Settings.HaExit = ExitIds[_exitCombo.SelectedIndex];
            ShowWarm();
            _c.HaSettingsChanged();
        };
        r2.Controls.Add(_exitCombo);
        // topla bijela: temperatura i svjetlina (vrijedi i kad lampa prestane pratiti temu)
        _warmLbl = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(12, 10, 4, 3), Text = "K" };
        _warmK = new NumericUpDown { Minimum = 2000, Maximum = 6500, Increment = 100, Width = 76, Margin = new Padding(3, 7, 3, 3) };
        _warmK.ValueChanged += (_, _) => { if (!_loading) { _c.Settings.HaExitKelvin = (int)_warmK.Value; _c.HaSettingsChanged(); } };
        _warmBriLbl = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(10, 10, 4, 3), Text = L.T("Svjetlina %") };
        _warmBri = new NumericUpDown { Minimum = 1, Maximum = 100, Width = 62, Margin = new Padding(3, 7, 3, 3) };
        _warmBri.ValueChanged += (_, _) => { if (!_loading) { _c.Settings.HaExitBrightness = (int)_warmBri.Value; _c.HaSettingsChanged(); } };
        r2.Controls.AddRange(new Control[] { _warmK, _warmLbl, _warmBriLbl, _warmBri });
        opts.Controls.AddRange(new Control[] { _spreadChk, _darkChk, r2 });
        flow.Controls.Add(Ui.Group(L.T("Boje teme"), opts));

        _emptyNote = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Theme.TextSoft, Margin = new Padding(6, 6, 3, 10),
            Text = L.T("Još nema lampi. Upiši adresu i token pa klikni „Spoji“: SVITAC povuče sve lampe (light.*) iz Home Assistanta, a ti označiš koje prate temu.")
        };
        flow.Controls.Add(_emptyNote);

        _list = Ui.Flow(FlowDirection.TopDown);
        _list.BackColor = Theme.Surface;
        flow.Controls.Add(Ui.Group(L.T("Lampe"), _list));

        flow.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(6, 10, 3, 3),
            Text = L.T("Označene lampe dobivaju boje trenutnog efekta i profila (statično: Boja 1, efekti s prijelazom: sve boje u upotrebi redom) i svjetlinu profila. Šalju se samo statične boje: kad se promijeni efekt, paleta, boja ili profil, SVITAC pričeka da se boje smire i svakoj lampi pošalje jedan poziv light.turn_on, najviše jedan svakih 1,5 s. Lampe preko Tuya oblaka odgovaraju za oko 1 s. Lampa koju odznačiš vraća se u stanje od prije SVITCA. Sve što SVITAC pošalje zapisuje se u log.txt s oznakom „HA:“.")
        });

        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    private void ShowWarm()
    {
        bool w = _c.Settings.HaExit == "warm";
        foreach (Control ctl in new Control[] { _warmK, _warmLbl, _warmBriLbl, _warmBri }) ctl.Visible = w;
    }

    private void Connect()
    {
        if (_demo) return;
        _c.SetHaConnection(_urlBox.Text, _tokenBox.Text);
        _urlBox.Text = _c.Settings.HaUrl;
        if (!_c.Settings.HaEnabled)
        {
            _loading = true;
            _enableChk.Checked = true;
            _loading = false;
            _c.Settings.HaEnabled = true;
            _c.HaSettingsChanged();
            Task.Run(_c.Ha.LoadAsync);
        }
        RefreshAll();
    }

    private void OpenProfile()
    {
        string url = HomeAssistantManager.NormalizeUrl(_urlBox.Text);
        if (url.Length == 0) url = "http://homeassistant.local:8123";
        try { Process.Start(new ProcessStartInfo(url + "/profile/security") { UseShellExecute = true }); } catch { }
    }

    // ================================================================= osvježavanje

    public void RefreshAll()
    {
        if (IsDisposed || _demo) return;
        var s = _c.Settings;
        _loading = true;
        try
        {
            _enableChk.Checked = s.HaEnabled;
            _spreadChk.Checked = s.HaSpread;
            _darkChk.Checked = s.HaOffWhenDark;
            _exitCombo.SelectedIndex = Math.Max(0, Array.IndexOf(ExitIds, s.HaExit));
            _warmK.Value = Math.Clamp(s.HaExitKelvin, 2000, 6500);
            _warmBri.Value = Math.Clamp(s.HaExitBrightness, 1, 100);
            ShowWarm();
            if (!_urlBox.Focused && _urlBox.Text.Length == 0) _urlBox.Text = s.HaUrl;
            if (!_tokenBox.Focused && _tokenBox.Text.Length == 0) _tokenBox.Text = _c.HaPlainToken;
        }
        finally { _loading = false; }

        var ha = _c.Ha;
        _status.Text = !s.HaEnabled ? L.T("Isključeno.") : ha.Status;
        _status.ForeColor = s.HaEnabled && !ha.Connected && !ha.Loading && ha.Status.Length > 0 ? Theme.Warn : SystemColors.GrayText;
        _reloadBtn.Enabled = s.HaEnabled && !ha.Loading;
        _connectBtn.Enabled = !ha.Loading;

        // lampe iz HA, plus spremljene koje HA trenutno ne javlja
        var lights = ha.Lights.ToList();
        foreach (var l in s.HaLamps.Where(l => lights.All(x => x.EntityId != l.EntityId)))
            lights.Add(new HaLight { EntityId = l.EntityId, Name = string.IsNullOrEmpty(l.Name) ? l.EntityId : l.Name, State = "?", SupportsColor = true });
        // ime iz HA pamti se uz lampu (za prikaz kad HA ne odgovara)
        foreach (var l in s.HaLamps)
        {
            var hl = ha.Lights.FirstOrDefault(x => x.EntityId == l.EntityId);
            if (hl != null) l.Name = hl.Name;
        }

        _tLamps.Set(lights.Count.ToString());
        _tFollow.Set(s.HaLamps.Count(l => l.Follow).ToString());
        _emptyNote.Visible = lights.Count == 0;

        string key = string.Join("|", lights.Select(l => l.EntityId + ":" + l.Name + ":" + l.SupportsColor + ":" + string.Join("/", l.Effects)));
        if (key != _listKey) RebuildRows(lights, null);
        _listKey = key;
        foreach (var row in _rows)
        {
            var hl = lights.FirstOrDefault(x => x.EntityId == row.EntityId);
            if (hl != null) row.Light = hl;
            row.Update(s.HaEnabled, ha.Connected, _c.HaTargets.TryGetValue(row.EntityId, out var t) ? t : null);
        }
    }

    private void RefreshSwatches()
    {
        if (IsDisposed || _demo) return;
        foreach (var row in _rows)
            row.Update(_c.Settings.HaEnabled, _c.Ha.Connected, _c.HaTargets.TryGetValue(row.EntityId, out var t) ? t : null);
        _tFollow.Set(_c.Settings.HaLamps.Count(l => l.Follow).ToString());
    }

    private void RebuildRows(List<HaLight> lights, Dictionary<string, HaLampConfig> demoCfg)
    {
        _list.SuspendLayout();
        foreach (Control ctl in _list.Controls) ctl.Dispose();
        _list.Controls.Clear();
        _rows.Clear();
        if (lights.Count == 0)
            _list.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 6, 3, 6), Text = "—" });
        foreach (var l in lights)
        {
            var row = new LampRow(this, l, demoCfg != null && demoCfg.TryGetValue(l.EntityId, out var dc) ? dc : null);
            _rows.Add(row);
            _list.Controls.Add(row.Root);
        }
        Theme.Apply(_list);
        _list.ResumeLayout();
    }

    // ================================================================= redak lampe

    private sealed class LampRow
    {
        private readonly HaPage _page;
        private readonly HaLampConfig _demo;
        public HaLight Light;
        public string EntityId => Light.EntityId;
        public Control Root { get; }
        private readonly CheckBox _follow;
        private readonly Label _info;
        private readonly Panel _swatch;
        private readonly ComboBox _slot;
        private readonly NumericUpDown _bri, _secs;
        private readonly ComboBox _mode, _fx;
        private readonly Label _secsLbl;
        private readonly FlowLayoutPanel _line2;
        private bool _loading;
        private static readonly string[] Modes = { "static", "cycle", "effect" };

        private AppController C => _page._c;

        public LampRow(HaPage page, HaLight light, HaLampConfig demo)
        {
            _page = page;
            _demo = demo;
            Light = light;
            var row = Ui.Flow();
            row.Margin = new Padding(0, 0, 0, 2);
            _swatch = new Panel { Size = new Size(22, 22), Margin = new Padding(3, 8, 8, 3), BackColor = Theme.Surface, BorderStyle = BorderStyle.FixedSingle };
            _follow = new CheckBox { AutoSize = false, Width = 230, Height = 26, Text = light.Name, Margin = new Padding(3, 6, 6, 3), AutoEllipsis = true };
            _follow.CheckedChanged += (_, _) =>
            {
                if (_loading || _demo != null) return;
                Cfg(true).Follow = _follow.Checked;
                Log.Write($"HA: {EntityId} {(_follow.Checked ? "prati temu" : "više ne prati temu")}");
                C.HaSettingsChanged();
            };
            _info = new Label { AutoSize = false, Width = 270, Height = 22, ForeColor = Theme.TextSoft, Font = Theme.Mono(8.5f), Margin = new Padding(3, 10, 6, 3), AutoEllipsis = true };
            _slot = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(3, 6, 10, 8) };
            _slot.Items.Add(L.T("boja: sama"));
            for (int i = 1; i <= 8; i++) _slot.Items.Add(L.F("boja: Boja {0}", i));
            _slot.SelectedIndexChanged += (_, _) =>
            {
                if (_loading || _demo != null || _slot.SelectedIndex < 0) return;
                Cfg(true).Slot = _slot.SelectedIndex;
                C.HaSettingsChanged();
            };
            var briLbl = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 4, 3), Text = L.T("Svjetlina %") };
            _bri = new NumericUpDown { Minimum = 1, Maximum = 100, Width = 62, Margin = new Padding(3, 7, 3, 3) };
            _bri.ValueChanged += (_, _) =>
            {
                if (_loading || _demo != null) return;
                Cfg(true).Brightness = (int)_bri.Value;
                C.HaSettingsChanged();
            };
            row.Controls.AddRange(new Control[] { _swatch, _follow, _info, _slot, briLbl, _bri });

            // drugi redak: način (statična boja, izmjena boja, ugrađeni efekt lampe)
            _line2 = Ui.Flow();
            _line2.Margin = new Padding(36, 0, 0, 6);
            _mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(3, 3, 10, 8) };
            _mode.Items.AddRange(new object[] { L.T("statična boja"), L.T("izmjena boja teme") });
            if (light.Effects.Length > 0) _mode.Items.Add(L.T("ugrađeni efekt lampe"));
            _mode.SelectedIndexChanged += (_, _) =>
            {
                if (_loading || _demo != null || _mode.SelectedIndex < 0) return;
                var c = Cfg(true);
                c.Mode = Modes[_mode.SelectedIndex];
                if (c.Mode == "effect" && string.IsNullOrEmpty(c.Effect) && Light.Effects.Length > 0) c.Effect = Light.Effects[0];
                Log.Write($"HA: {EntityId} način {c.Mode}" + (c.Mode == "effect" ? $" ({c.Effect})" : c.Mode == "cycle" ? $" ({c.CycleSeconds} s)" : ""));
                C.HaSettingsChanged();
            };
            _secsLbl = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 7, 4, 3), Text = L.T("svaka boja (s)") };
            _secs = new NumericUpDown { Minimum = 3, Maximum = 120, Width = 62, Margin = new Padding(3, 4, 10, 3) };
            _secs.ValueChanged += (_, _) =>
            {
                if (_loading || _demo != null) return;
                Cfg(true).CycleSeconds = (int)_secs.Value;
                C.HaSettingsChanged();
            };
            _fx = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = new Padding(3, 3, 10, 8), MaxDropDownItems = 20 };
            _fx.Items.AddRange(light.Effects.Select(e => (object)e).ToArray());
            _fx.SelectedIndexChanged += (_, _) =>
            {
                if (_loading || _demo != null || _fx.SelectedIndex < 0) return;
                Cfg(true).Effect = (string)_fx.SelectedItem;
                Log.Write($"HA: {EntityId} efekt {_fx.SelectedItem}");
                C.HaSettingsChanged();
            };
            _line2.Controls.AddRange(new Control[] { _mode, _secsLbl, _secs, _fx });

            var root = Ui.Flow(FlowDirection.TopDown);
            root.Controls.Add(row);
            root.Controls.Add(_line2);
            Root = root;
            // HUD padajući izbornici dobiju pravu (veću) visinu tek kad se nacrtaju, pa se redak tada ponovno složi
            foreach (var cb in new[] { _slot, _mode, _fx })
                cb.SizeChanged += (_, _) => { row.PerformLayout(); _line2.PerformLayout(); root.PerformLayout(); root.Parent?.PerformLayout(); };
        }

        private HaLampConfig Cfg(bool create) =>
            _demo ?? (create ? C.HaLamp(EntityId, Light.Name) : C.Settings.HaLamps.FirstOrDefault(x => x.EntityId == EntityId));

        public void Update(bool enabled, bool connected, HaTarget? target)
        {
            var cfg = Cfg(false);
            _loading = true;
            try
            {
                _follow.Text = Light.Name;
                _follow.Checked = cfg?.Follow == true;
                if (!_slot.DroppedDown) _slot.SelectedIndex = Math.Clamp(cfg?.Slot ?? 0, 0, 8);
                if (!_bri.Focused) _bri.Value = Math.Clamp(cfg?.Brightness ?? 100, 1, 100);
                string state = Light.State switch
                {
                    "on" => L.T("upaljena"), "off" => L.T("ugašena"), "unavailable" => L.T("nedostupna"), "?" => L.T("HA je ne javlja"), _ => Light.State
                };
                _info.Text = $"{Light.EntityId} · {state}" + (Light.SupportsColor ? "" : " · " + L.T("bez boje, samo se pali"));
                _info.ForeColor = Light.State is "unavailable" or "?" ? Theme.Warn : Theme.TextSoft;
                bool usable = enabled && (connected || _demo != null);
                _follow.Enabled = usable;
                _slot.Enabled = usable && cfg?.Follow == true && Light.SupportsColor;
                _bri.Enabled = usable && cfg?.Follow == true && Light.SupportsColor;
                _swatch.BackColor = target is { On: true } t ? t.Color : Theme.Surface;

                string mode = cfg?.Mode ?? "static";
                int mi = Array.IndexOf(Modes, mode);
                if (mi >= _mode.Items.Count || mi < 0) mi = 0;
                if (!_mode.DroppedDown) _mode.SelectedIndex = mi;
                if (!_secs.Focused) _secs.Value = Math.Clamp(cfg?.CycleSeconds ?? 4, 3, 120);
                int fi = Array.IndexOf(Light.Effects, cfg?.Effect ?? "");
                if (!_fx.DroppedDown && fi >= 0) _fx.SelectedIndex = fi;
                _line2.Visible = Light.SupportsColor && cfg?.Follow == true;
                _line2.Enabled = usable;
                _secsLbl.Visible = _secs.Visible = mi == 1;
                _fx.Visible = mi == 2;
                _slot.Enabled &= mi != 2;
            }
            finally { _loading = false; }
        }
    }
}

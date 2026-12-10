using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace Svitac;

/// <summary>
/// Stranica „Google Home“ (2.14.0+): SVITAC kao Matter most. Uključivanje, QR kod i ručni kod za uparivanje,
/// ime svjetla i popis efekata koji su u Google Homeu zasebni prekidači.
/// </summary>
internal sealed class MatterPage : Panel
{
    private readonly AppController _c;
    private bool _loading, _demo, _dirty;
    private TeleBox _tState, _tPaired, _tFx;
    private Label _status, _manual, _pairHint, _colorLbl, _fwMsg;
    private CheckBox _enable, _debug;
    private TextBox _lightName;
    private ComboBox _iface;
    private string _ifaceKey = "";
    private QrBox _qr;
    private Panel _colorSwatch;
    private Button _applyBtn, _clearColorBtn, _resetBtn, _fwBtn;
    private FlowLayoutPanel _fxList, _palList, _colorRow;
    private readonly List<(ComboBox Effect, ComboBox Palette, TextBox Name, Control Row)> _fxRows = new();
    private readonly List<(ComboBox Palette, TextBox Name, Control Row)> _palRows = new();
    private static (EffectType Type, string Name)[] EffectChoices => MainForm.EffectList.Where(e => e.Type != EffectType.Off).ToArray();
    /// <summary>Palete za izbor: ugrađene pa vlastite (Id, naziv).</summary>
    private (string Id, string Name)[] PaletteChoices =>
        Palettes.All.Select(p => (p.Id, L.T(p.Name)))
            .Concat(_c.Settings.CustomPalettes.Select(p => (p.Id, p.Name ?? p.Id))).ToArray();

    public MatterPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _c.MatterChanged += RefreshAll;
        RefreshAll();
        LoadEffects();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _c.MatterChanged -= RefreshAll;
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: izmišljeni kod (most se ne pokreće).</summary>
    public void ShowDemo()
    {
        _demo = true;
        _loading = true;
        _enable.Checked = true;
        _loading = false;
        _tState.Set(L.T("radi"));
        _tPaired.Set(L.T("ne"));
        _tFx.Set((_c.Settings.MatterEffects.Count + _c.Settings.MatterPalettes.Count).ToString());
        _status.Text = L.T("Most radi.");
        _qr.Matrix = DemoMatrix;
        _manual.Text = "3497-011-2332";
        _pairHint.Visible = true;
        _colorRow.Visible = false;
    }

    private static readonly string[] DemoMatrix =
    {
        "111111100101010111111", "100000100101001000001", "101110101010101011101", "101110100101001011101",
        "101110100100101011101", "100000100111001000001", "111111101010101111111", "000000001011000000000",
        "111011111010111000100", "010001001110110100101", "010001110101011001000", "010111000101100001101",
        "110000111010100011010", "000000000101110000101", "111111101110101101101", "100000101100000000101",
        "101110101000111001100", "101110100110010110110", "101110101100101001101", "100000101110001101111",
        "111111101010100100101",
    };

    // ================================================================= izgled

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tState = new TeleBox(L.T("Most"), 96) { Template = "isključen" };
        _tPaired = new TeleBox(L.T("Uparen"), 96) { Template = "000" };
        _tFx = new TeleBox(L.T("Efekti"), 96) { Template = "000" };
        foreach (var t in new[] { _tState, _tPaired, _tFx }) { t.Fit(); top.Controls.Add(t); }
        _status = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.Add(_status);

        var flow = new ScrollFlow
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Theme.Ground, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 12)
        };
        CardLayout.Attach(flow);

        // uključivanje
        var main = Ui.Flow(FlowDirection.TopDown);
        _enable = new CheckBox { AutoSize = true, Text = L.T("Prikaži SVITAC u Google Homeu (Matter most)") };
        _enable.CheckedChanged += (_, _) =>
        {
            if (_loading || _demo) return;
            _c.Settings.MatterEnabled = _enable.Checked;
            Log.Write("Matter: most " + (_enable.Checked ? "uključen" : "isključen") + " na stranici Google Home");
            _c.MatterSettingsChanged();
            RefreshAll();
        };
        main.Controls.Add(_enable);
        var r1 = Ui.Flow();
        r1.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 6, 3), Text = L.T("Ime svjetla u Google Homeu") });
        _lightName = new TextBox { Width = 200, Margin = new Padding(3, 7, 14, 3), PlaceholderText = "Svitac" };
        _lightName.TextChanged += (_, _) => { if (!_loading) MarkDirty(); };
        r1.Controls.Add(_lightName);
        r1.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 10, 6, 3), Text = L.T("Mrežni adapter") });
        _iface = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Margin = new Padding(3, 6, 3, 3) };
        _iface.SizeChanged += (_, _) => { r1.PerformLayout(); main.PerformLayout(); main.Parent?.PerformLayout(); };
        _iface.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _demo || _iface.SelectedIndex < 0) return;
            string name = _iface.SelectedIndex == 0 ? "" : (string)((ComboItem)_iface.SelectedItem).Value;
            if (name == _c.Settings.MatterInterface) return;
            _c.Settings.MatterInterface = name;
            Log.Write("Matter: adapter " + (name.Length == 0 ? "svi" : "„" + name + "“") + " (odabrano na stranici)");
            _c.MatterSettingsChanged();
        };
        r1.Controls.Add(_iface);
        main.Controls.Add(r1);
        main.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3),
            Text = L.T("Google Home vidi jedno svjetlo u boji (paljenje i gašenje sve rasvjete, svjetlina profila, boja) i po jedan prekidač za svaki efekt s popisa ispod. Primjeri: „Hey Google, turn on Svitac“, „set Svitac to red“, „turn on Vatra“. Google Assistant ne govori hrvatski, ali imena uređaja mogu biti hrvatska. Most je zaseban mali program (svitac-matter.exe) koji SVITAC sam pokreće i gasi.")
        });
        flow.Controls.Add(Ui.Group("Google Home", main));

        // uparivanje
        var pair = Ui.Flow();
        _qr = new QrBox { Size = new Size(220, 220), Margin = new Padding(3, 3, 18, 3) };
        pair.Controls.Add(_qr);
        var pairText = Ui.Flow(FlowDirection.TopDown);
        pairText.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 3, 3, 0), Text = L.T("Ručni kod za uparivanje") });
        _manual = new Label { AutoSize = true, Font = Theme.UiFont(20f, FontStyle.Bold), ForeColor = Theme.Text, Margin = new Padding(3, 2, 3, 8), Text = "—" };
        pairText.Controls.Add(_manual);
        _pairHint = new Label
        {
            AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = Theme.TextSoft, Margin = new Padding(3, 3, 3, 6),
            Text = L.T("U aplikaciji Google Home na mobitelu: + → Uređaj → Novi uređaj → odaberi dom → Matter uređaj (ili „Postavi drugi uređaj“), pa skeniraj QR kod ili upiši ručni kod. Mobitel i računalo moraju biti na istoj mreži. Prije toga u Google Home Developer Consoleu napravi Matter integraciju s Vendor ID 0xFFF1 i Product ID 0x8000, istim Google računom.")
        };
        pairText.Controls.Add(_pairHint);
        var pairBtns = Ui.Flow();
        _fwBtn = Ui.Btn(L.T("Dopusti u vatrozidu"), (_, _) => AllowFirewall(), 180);
        _resetBtn = Ui.Btn(L.T("Novo uparivanje…"), (_, _) => ResetPairing(), 170);
        pairBtns.Controls.AddRange(new Control[] { _fwBtn, _resetBtn, Ui.Btn("Developer Console", (_, _) => Open("https://console.home.google.com/"), 170) });
        pairText.Controls.Add(pairBtns);
        _fwMsg = new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 4, 3, 3), Text = "" };
        pairText.Controls.Add(_fwMsg);
        pair.Controls.Add(pairText);
        flow.Controls.Add(Ui.Group(L.T("Uparivanje"), pair));

        // efekti
        var fx = Ui.Flow(FlowDirection.TopDown);
        _fxList = Ui.Flow(FlowDirection.TopDown);
        _fxList.BackColor = Theme.Surface;
        fx.Controls.Add(_fxList);
        fx.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(3, 10, 3, 2), Text = L.T("Palete boja") });
        _palList = Ui.Flow(FlowDirection.TopDown);
        _palList.BackColor = Theme.Surface;
        fx.Controls.Add(_palList);
        var fxBtns = Ui.Flow();
        fxBtns.Margin = new Padding(0, 6, 0, 0);
        fxBtns.Controls.Add(Ui.Btn(L.T("Dodaj efekt"), (_, _) => { AddFxRow(EffectType.Wave, "", ""); MarkDirty(); }, 140));
        fxBtns.Controls.Add(Ui.Btn(L.T("Dodaj paletu"), (_, _) => { AddPalRow("suma", ""); MarkDirty(); }, 140));
        _applyBtn = Ui.Btn(L.T("Spremi i ponovno pokreni most"), (_, _) => Apply(), 260);
        _applyBtn.Tag = "primary";
        fxBtns.Controls.Add(_applyBtn);
        fx.Controls.Add(fxBtns);
        fx.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3),
            Text = L.T("Svaki efekt je u Google Homeu zaseban prekidač s ovim imenom. Upaljen prekidač prebaci profil na taj efekt (ostali se sami ugase), a ugašen vraća efekt od prije. Nakon promjene popisa ili imena klikni „Spremi i ponovno pokreni most“; Google Home novi popis pokupi za nekoliko sekundi.")
        });
        fx.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 4, 3, 3),
            Text = L.T("Efektu možeš odabrati i paletu: prekidač tada upali efekt u toj paleti (npr. „Matrix šuma“). Svaka paleta s popisa Palete boja je također prekidač: upaljena oboji efekt koji upravo svijetli, pa „upali Matrix“ i zatim „upali Šuma“ daje Matrix u paleti Šuma. Imena neka budu različita od imena efekata.")
        });
        flow.Controls.Add(Ui.Group(L.T("Efekti u Google Homeu"), fx));

        // boja iz Google Homea
        var col = Ui.Flow(FlowDirection.TopDown);
        _colorRow = Ui.Flow();
        _colorSwatch = new Panel { Size = new Size(28, 28), Margin = new Padding(3, 4, 10, 3) };
        _colorLbl = new Label { AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(3, 10, 10, 3), Text = "" };
        _clearColorBtn = Ui.Btn(L.T("Vrati efekt profila"), (_, _) => _c.ClearMatterColor(), 180);
        _colorRow.Controls.AddRange(new Control[] { _colorSwatch, _colorLbl, _clearColorBtn });
        col.Controls.Add(_colorRow);
        _debug = new CheckBox { AutoSize = true, Text = L.T("Detaljan log mosta (za traženje grešaka)"), Margin = new Padding(3, 8, 3, 3) };
        _debug.CheckedChanged += (_, _) => { if (!_loading && !_demo) { _c.Settings.MatterDebugLog = _debug.Checked; MarkDirty(); } };
        col.Controls.Add(_debug);
        col.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3),
            Text = L.T("Boja iz Google Homea oboji svu rasvjetu jednom bojom, a profil ostaje kakav je bio: čim promijeniš efekt, boju ili profil u SVITCU (ili upališ efekt u Google Homeu), vraća se efekt profila. Sve što most primi i pošalje zapisuje se u log.txt s oznakom „Matter:“.")
        });
        flow.Controls.Add(Ui.Group(L.T("Boja i dijagnostika"), col));

        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    // ================================================================= efekti

    private void LoadEffects()
    {
        _loading = true;
        try
        {
            _fxList.SuspendLayout();
            _palList.SuspendLayout();
            foreach (var r in _fxRows) r.Row.Dispose();
            _fxRows.Clear();
            _fxList.Controls.Clear();
            foreach (var r in _palRows) r.Row.Dispose();
            _palRows.Clear();
            _palList.Controls.Clear();
            foreach (var e in _c.Settings.MatterEffects)
                if (Enum.TryParse<EffectType>(e.Effect, out var t)) AddFxRow(t, e.Palette, e.Name);
            foreach (var p in _c.Settings.MatterPalettes) AddPalRow(p.Palette, p.Name);
            _lightName.Text = _c.Settings.MatterLightName;
            _fxList.ResumeLayout();
            _palList.ResumeLayout();
            _dirty = false;
            UpdateApply();
        }
        finally { _loading = false; }
    }

    private void AddFxRow(EffectType type, string palette, string name)
    {
        var row = Ui.Flow();
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(3, 4, 8, 3) };
        var choices = EffectChoices;
        foreach (var ch in choices) combo.Items.Add(ch.Name);
        combo.SelectedIndex = Math.Max(0, Array.FindIndex(choices, ch => ch.Type == type));
        // paleta uz efekt: prva stavka = efekt u svojim bojama
        var pals = PaletteChoices;
        var palCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new Padding(3, 4, 8, 3) };
        palCombo.Items.Add(L.T("— svoje boje —"));
        foreach (var p in pals) palCombo.Items.Add(p.Name);
        palCombo.SelectedIndex = string.IsNullOrEmpty(palette) ? 0 : Array.FindIndex(pals, p => p.Id == palette) + 1;
        var box = new TextBox { Width = 200, Margin = new Padding(3, 5, 8, 3), Text = name, PlaceholderText = L.T("ime u Google Homeu") };
        string AutoName()
        {
            string n = ShortName(EffectChoices[combo.SelectedIndex].Name);
            return palCombo.SelectedIndex > 0 ? n + " " + ShortName(pals[palCombo.SelectedIndex - 1].Name).ToLowerInvariant() : n;
        }
        if (string.IsNullOrEmpty(name)) box.Text = AutoName();
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            box.Text = AutoName();
            MarkDirty();
        };
        palCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            box.Text = AutoName();
            MarkDirty();
        };
        combo.SizeChanged += (_, _) => { row.PerformLayout(); _fxList.PerformLayout(); };
        box.TextChanged += (_, _) => { if (!_loading) MarkDirty(); };
        var del = Ui.Btn("✕", (_, _) =>
        {
            int i = _fxRows.FindIndex(r => r.Row == row);
            if (i >= 0) _fxRows.RemoveAt(i);
            row.Dispose();
            MarkDirty();
        }, 36);
        row.Controls.AddRange(new Control[] { combo, palCombo, box, del });
        _fxRows.Add((combo, palCombo, box, row));
        _fxList.Controls.Add(row);
        Theme.Apply(row);
    }

    private void AddPalRow(string palette, string name)
    {
        var row = Ui.Flow();
        var pals = PaletteChoices;
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(3, 4, 8, 3) };
        foreach (var p in pals) combo.Items.Add(p.Name);
        combo.SelectedIndex = Math.Max(0, Array.FindIndex(pals, p => p.Id == palette));
        var box = new TextBox { Width = 200, Margin = new Padding(3, 5, 8, 3), Text = name, PlaceholderText = L.T("ime u Google Homeu") };
        if (string.IsNullOrEmpty(name)) box.Text = ShortName(pals[combo.SelectedIndex].Name);
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            box.Text = ShortName(pals[combo.SelectedIndex].Name);
            MarkDirty();
        };
        box.TextChanged += (_, _) => { if (!_loading) MarkDirty(); };
        var del = Ui.Btn("✕", (_, _) =>
        {
            int i = _palRows.FindIndex(r => r.Row == row);
            if (i >= 0) _palRows.RemoveAt(i);
            row.Dispose();
            MarkDirty();
        }, 36);
        row.Controls.AddRange(new Control[] { combo, box, del });
        _palRows.Add((combo, box, row));
        _palList.Controls.Add(row);
        Theme.Apply(row);
    }

    /// <summary>Ime za glas: bez dodatnog opisa iza crtice ili u zagradi („Duga – val“ → „Duga“).</summary>
    private static string ShortName(string n)
    {
        foreach (var sep in new[] { " – ", " (", " / " })
        {
            int i = n.IndexOf(sep, StringComparison.Ordinal);
            if (i > 0) n = n[..i];
        }
        return n.Trim();
    }

    private void MarkDirty()
    {
        _dirty = true;
        UpdateApply();
    }

    private void UpdateApply()
    {
        _applyBtn.Enabled = _dirty;
        _tFx.Set((_fxRows.Count + _palRows.Count).ToString());
    }

    private void Apply()
    {
        if (_demo) return;
        var s = _c.Settings;
        s.MatterLightName = string.IsNullOrWhiteSpace(_lightName.Text) ? "Svitac" : _lightName.Text.Trim();
        var choices = EffectChoices;
        var pals = PaletteChoices;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<MatterEffectConfig>();
        foreach (var r in _fxRows)
        {
            if (r.Effect.SelectedIndex < 0) continue;
            var e = new MatterEffectConfig
            {
                Effect = choices[r.Effect.SelectedIndex].Type.ToString(),
                Palette = r.Palette.SelectedIndex > 0 ? pals[r.Palette.SelectedIndex - 1].Id : "",
                Name = r.Name.Text.Trim(),
            };
            if (e.Name.Length == 0 || list.Any(x => x.Key == e.Key) || !names.Add(e.Name)) continue;
            list.Add(e);
        }
        var palList = new List<MatterPaletteConfig>();
        foreach (var r in _palRows)
        {
            if (r.Palette.SelectedIndex < 0) continue;
            var p = new MatterPaletteConfig { Palette = pals[r.Palette.SelectedIndex].Id, Name = r.Name.Text.Trim() };
            if (p.Name.Length == 0 || palList.Any(x => x.Palette == p.Palette) || !names.Add(p.Name)) continue;
            palList.Add(p);
        }
        s.MatterEffects = list;
        s.MatterPalettes = palList;
        Log.Write($"Matter: postavke spremljene (svjetlo „{s.MatterLightName}“, efekti: {string.Join(", ", list.Select(e => e.Key + "=" + e.Name))}; palete: {string.Join(", ", palList.Select(p => p.Palette + "=" + p.Name))})");
        _c.MatterSettingsChanged();
        LoadEffects();
        RefreshAll();
    }

    // ================================================================= radnje

    private void ResetPairing()
    {
        if (_demo) return;
        var r = MessageBox.Show(FindForm(),
            L.T("SVITAC će zaboraviti sva uparivanja i dobiti novi kod za uparivanje. U aplikaciji Google Home zatim ukloni stari SVITAC (Postavke uređaja → Ukloni uređaj) i dodaj ga ponovno novim kodom. Nastaviti?"),
            L.T("Novo uparivanje"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;
        _c.ResetMatterPairing();
    }

    private async void AllowFirewall()
    {
        if (_demo) return;
        _fwBtn.Enabled = false;
        try
        {
            _fwMsg.Text = await Task.Run(_c.Matter.AllowFirewall);
        }
        finally { _fwBtn.Enabled = true; }
    }

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // ================================================================= osvježavanje

    public void RefreshAll()
    {
        if (IsDisposed || _demo) return;
        var s = _c.Settings;
        var m = _c.Matter;
        _loading = true;
        try
        {
            _enable.Checked = s.MatterEnabled;
            _debug.Checked = s.MatterDebugLog;
        }
        finally { _loading = false; }

        _tState.Set(!s.MatterEnabled ? L.T("isključen") : m.Running ? L.T("radi") : L.T("čeka"));
        var p = m.Pairing;
        _tPaired.Set(p == null || !s.MatterEnabled ? "—" : p.Commissioned ? (p.Fabrics > 1 ? p.Fabrics.ToString() + "×" : L.T("da")) : L.T("ne"));
        _status.Text = !s.MatterEnabled ? L.T("Isključeno.") : m.Status;
        _status.ForeColor = s.MatterEnabled && m.StatusIsError ? Theme.Warn : SystemColors.GrayText;
        if (s.MatterEnabled && m.Ipv6Missing != null)
        {
            _status.Text = L.F("Adapter {0} nema IPv6. Google Home zvučnici Matter uređaje dohvaćaju samo preko IPv6, pa će SVITAC biti „izvanmrežno“. Uključi Internet Protocol Version 6 (TCP/IPv6) u svojstvima adaptera i ponovno pokreni SVITAC.", m.Ipv6Missing);
            _status.ForeColor = Theme.Warn;
        }

        bool show = s.MatterEnabled && p != null;
        _qr.Matrix = show ? p.QrMatrix : null;
        _manual.Text = show ? MatterBridge.FormatManual(p.Manual) : "—";
        _pairHint.Text = show && p.Commissioned
            ? L.T("SVITAC je uparen. Za drugi kontroler (npr. Apple Home ili Home Assistant) u aplikaciji Google Home otvori SVITAC → Postavke → Povezane Matter aplikacije i usluge → Poveži aplikaciju ili uslugu. Za ponovno uparivanje s Google Homeom klikni „Novo uparivanje…“.")
            : L.T("U aplikaciji Google Home na mobitelu: + → Uređaj → Novi uređaj → odaberi dom → Matter uređaj (ili „Postavi drugi uređaj“), pa skeniraj QR kod ili upiši ručni kod. Mobitel i računalo moraju biti na istoj mreži. Prije toga u Google Home Developer Consoleu napravi Matter integraciju s Vendor ID 0xFFF1 i Product ID 0x8000, istim Google računom.");
        _qr.Faded = show && p.Commissioned;
        _resetBtn.Enabled = s.MatterEnabled;
        _fwBtn.Enabled = s.MatterEnabled;

        RefreshInterfaces();

        var mc = _c.MatterColor;
        _colorRow.Visible = mc != null;
        if (mc is Color c)
        {
            _colorSwatch.BackColor = c;
            _colorLbl.Text = L.F("Boja iz Google Homea: {0}", ColorUtil.ToHex(c));
        }
    }

    private sealed record ComboItem(string Text, object Value)
    {
        public override string ToString() => Text;
    }

    private void RefreshInterfaces()
    {
        var list = _c.Matter.Interfaces;
        string cur = _c.Settings.MatterInterface ?? "";
        string key = cur + "|" + string.Join("|", list.Select(i => i.Name + ":" + string.Join(",", i.Ipv4)));
        if (key == _ifaceKey) return;
        _ifaceKey = key;
        _loading = true;
        try
        {
            _iface.Items.Clear();
            _iface.Items.Add(new ComboItem(L.T("Automatski (svi adapteri)"), ""));
            foreach (var i in list)
                _iface.Items.Add(new ComboItem(i.Ipv4.Length > 0 ? $"{i.Name} ({i.Ipv4[0]})" : i.Name, i.Name));
            if (cur.Length > 0 && list.All(i => i.Name != cur)) _iface.Items.Add(new ComboItem(cur, cur));
            int idx = 0;
            for (int k = 1; k < _iface.Items.Count; k++)
                if ((string)((ComboItem)_iface.Items[k]).Value == cur) idx = k;
            _iface.SelectedIndex = idx;
        }
        finally { _loading = false; }
    }

    // ================================================================= QR

    /// <summary>QR kod iz matrice koju javi most (21×21, „1“ = tamni modul), s bijelim rubom.</summary>
    private sealed class QrBox : Control
    {
        private string[] _m;
        private bool _faded;

        public QrBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public string[] Matrix
        {
            get => _m;
            set { _m = value; Invalidate(); }
        }

        /// <summary>Već uparen: kod je i dalje ispravan, ali se crta blijedo.</summary>
        public bool Faded
        {
            get => _faded;
            set { if (_faded != value) { _faded = value; Invalidate(); } }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int n = _m?.Length ?? 0;
            var bounds = new Rectangle(0, 0, Width, Height);
            if (n == 0)
            {
                using var pen = new Pen(Theme.Border) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(g, "QR", Theme.UiFont(14f, FontStyle.Bold), bounds, Theme.TextSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            int quiet = 2;
            int cell = Math.Max(1, Math.Min(Width, Height) / (n + quiet * 2));
            int size = cell * (n + quiet * 2);
            int ox = (Width - size) / 2, oy = (Height - size) / 2;
            using (var white = new SolidBrush(Color.White)) g.FillRectangle(white, ox, oy, size, size);
            using var dark = new SolidBrush(_faded ? Color.FromArgb(160, 160, 160) : Color.Black);
            for (int y = 0; y < n; y++)
            {
                string row = _m[y];
                for (int x = 0; x < row.Length; x++)
                    if (row[x] == '1') g.FillRectangle(dark, ox + (x + quiet) * cell, oy + (y + quiet) * cell, cell, cell);
            }
        }
    }
}

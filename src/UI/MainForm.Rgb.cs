namespace Svitac;

/// <summary>Postavke: RGB uređaji drugih proizvođača (ASUS, MSI, Corsair, Razer) i modul „Skeniranje novih uređaja“.</summary>
public sealed partial class MainForm
{
    private readonly Dictionary<string, CheckBox> _rgbBrandChecks = new();
    private readonly Dictionary<string, CheckBox> _scanChecks = new();
    private FlowLayoutPanel _rgbList;
    private readonly Dictionary<string, Label> _rgbRowStatus = new();
    private string _rgbListKey;
    private Label _scanStatus;
    private Button _scanBtn;
    private CheckBox _rgbScanWhenEmpty;

    private static Label Note(string text) => new()
    {
        AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3), Text = text
    };

    private void BuildRgbCards(FlowLayoutPanel flow)
    {
        // ---- podrške za druge marke (po zadanom isključene)
        var rgb = Ui.Flow(FlowDirection.TopDown);
        rgb.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0),
            Text = L.T("Podrška za RGB uređaje drugih proizvođača. Svaka je po zadanom isključena; uključi samo marku koju imaš.")
        });
        var brands = Ui.Flow();
        foreach (var (id, name) in RgbDeviceManager.Brands)
        {
            var chk = new CheckBox { Text = name, AutoSize = true, Margin = new Padding(3, 7, 16, 3) };
            chk.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                _c.Settings.RgbBrands.Remove(id);
                if (chk.Checked) _c.Settings.RgbBrands.Add(id);
                _c.RgbSettingsChanged();
                UpdateScanChecks();
            };
            _rgbBrandChecks[id] = chk;
            brands.Controls.Add(chk);
        }
        rgb.Controls.Add(brands);
        _rgbList = Ui.Flow(FlowDirection.TopDown);
        _rgbList.Margin = new Padding(0, 4, 0, 4);
        rgb.Controls.Add(_rgbList);
        rgb.Controls.Add(Note(L.T("Uređaji se pojavljuju na kartici Osvjetljenje kao trake i prate efekte; položaj, oblik i smjer namještaju se u Rasporedu uređaja. Broj LED-ica namješta se samo za ARGB izlaze koji ga ne javljaju sami. Dok SVITAC upravlja uređajima, Armoury Crate, MSI Center, iCUE i Razer Synapse moraju biti zatvoreni. ASUS Aura na SMBus-u treba PawnIO i administratorska prava.")));
        rgb.Controls.Add(Note(L.T("Napomena: ove podrške napravljene su prema javnim opisima protokola (OpenRGB, OpenRazer) i nisu isprobane na stvarnim uređajima. Ako nešto ne radi, pošalji retke iz log.txt koji počinju s „ASUS:“, „MSI:“, „Corsair:“, „Razer:“ ili „RGB:“.")));
        flow.Controls.Add(Ui.Group(L.T("Ostali RGB uređaji (ASUS, MSI, Corsair, Razer)"), rgb));

        // ---- skeniranje novih uređaja
        var scan = Ui.Flow(FlowDirection.TopDown);
        scan.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0),
            Text = L.T("Pri pokretanju programa ne skenira se ništa ako su uređaji već od prije konfigurirani: spajaju se samo spremljeni uređaji. Nove uređaje potraži ovdje i odaberi što se skenira.")
        });
        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 4, 0, 0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var all = AppController.BuiltinScanSources.Select(s => (s.Id, s.Name))
            .Concat(RgbDeviceManager.Sources.Select(s => (s.Id, s.Name))).ToList();
        int n = 0;
        foreach (var (id, name) in all)
        {
            var chk = new CheckBox { Text = L.T(name), AutoSize = true, Margin = new Padding(3, 5, 20, 3) };
            chk.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                _c.Settings.ScanSources.Remove(id);
                if (chk.Checked) _c.Settings.ScanSources.Add(id);
                _c.SaveSoon();
            };
            _scanChecks[id] = chk;
            grid.Controls.Add(chk, n % 2, n / 2);
            n++;
        }
        scan.Controls.Add(grid);
        var sr = Ui.Flow();
        _scanBtn = Ui.Btn(L.T("Skeniraj odabrano"), async (_, _) =>
        {
            var sel = _scanChecks.Where(kv => kv.Value.Checked && kv.Value.Enabled).Select(kv => kv.Key).ToList();
            if (sel.Count == 0) { _scanStatus.Text = L.T("Ništa nije odabrano."); return; }
            _scanBtn.Enabled = false;
            _scanStatus.Text = L.T("Skeniram…");
            try { _scanStatus.Text = await _c.ScanNewDevicesAsync(sel) + L.T("  Detalji su u log.txt."); }
            catch (Exception ex) { _scanStatus.Text = L.T("Greška: ") + ex.Message; }
            finally { _scanBtn.Enabled = true; }
        }, 200);
        _scanBtn.Tag = "primary";
        sr.Controls.Add(_scanBtn);
        sr.Controls.Add(Ui.Btn(L.T("Odaberi sve"), (_, _) =>
        {
            foreach (var c in _scanChecks.Values) if (c.Enabled) c.Checked = true;
        }));
        sr.Controls.Add(Ui.Btn(L.T("Poništi odabir"), (_, _) =>
        {
            foreach (var c in _scanChecks.Values) c.Checked = false;
        }));
        scan.Controls.Add(sr);
        _scanStatus = Note(L.T("Nije skenirano."));
        scan.Controls.Add(_scanStatus);
        _rgbScanWhenEmpty = new CheckBox
        {
            Text = L.T("Ako uključena marka nema nijedan spremljen uređaj, pri pokretanju jednom potraži njene USB uređaje"),
            AutoSize = true, MaximumSize = new Size(900, 0), Margin = new Padding(3, 6, 3, 3)
        };
        _rgbScanWhenEmpty.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.RgbScanWhenEmpty = _rgbScanWhenEmpty.Checked;
            _c.SaveSoon();
        };
        scan.Controls.Add(_rgbScanWhenEmpty);
        scan.Controls.Add(Note(L.T("SMBus (ASUS Aura na ploči i memoriji) skenira se samo kad ga ovdje odabereš. Pritom se čitaju jedino adrese 0x40, 0x4E, 0x4F i 0x70–0x77; adrese Kingston Fury memorije (0x58–0x67) i SPD (0x50–0x57) se ne diraju, a u SPD se nikad ništa ne upisuje. Izvori marki kojima je podrška isključena ne mogu se odabrati.")));
        flow.Controls.Add(Ui.Group(L.T("Skeniranje novih uređaja"), scan));

        LoadRgbSettings();
    }

    /// <summary>Kvačice iz postavki (poziva se i iz ReloadAll preko RefreshRgbStatus).</summary>
    private void LoadRgbSettings()
    {
        bool was = _loading;
        _loading = true;
        try
        {
            foreach (var (id, chk) in _rgbBrandChecks) chk.Checked = _c.Settings.RgbBrands.Contains(id);
            foreach (var (id, chk) in _scanChecks) chk.Checked = _c.Settings.ScanSources.Contains(id);
            _rgbScanWhenEmpty.Checked = _c.Settings.RgbScanWhenEmpty;
        }
        finally { _loading = was; }
        UpdateScanChecks();
        RebuildRgbList();
    }

    private void UpdateScanChecks()
    {
        foreach (var s in RgbDeviceManager.Sources)
            if (_scanChecks.TryGetValue(s.Id, out var chk)) chk.Enabled = _c.Settings.RgbBrands.Contains(s.Brand);
        if (_scanChecks.TryGetValue("asrock", out var a)) a.Enabled = _c.Settings.PcEnabled;
        if (_scanChecks.TryGetValue("fury", out var f)) f.Enabled = _c.Settings.RamEnabled;
        if (_scanChecks.TryGetValue("wled", out var w)) w.Enabled = _c.Settings.WledEnabled;
    }

    private void OnRgbChanged()
    {
        if (IsDisposed) return;
        RebuildRgbList();
        RefreshRgbStatus();
    }

    private string RowStatus(RgbDevice d) =>
        !_c.Rgb.BrandEnabled(d.Config.Brand) ? L.T("podrška isključena") : !d.Config.Enabled ? L.T("isključen") : d.Status;

    /// <summary>Popis spremljenih uređaja; složi se iznova samo kad se popis promijeni.</summary>
    private void RebuildRgbList()
    {
        if (_rgbList == null) return;
        var devs = _c.Rgb.Devices;
        string key = string.Join("|", devs.Select(d => $"{d.Config.Id},{d.Config.Enabled},{d.Config.LedsPerChannel},{d.AdjustableLeds}"));
        if (key == _rgbListKey) return;
        _rgbListKey = key;
        _rgbList.SuspendLayout();
        foreach (Control c in _rgbList.Controls.Cast<Control>().ToList()) { _rgbList.Controls.Remove(c); c.Dispose(); }
        _rgbRowStatus.Clear();
        if (devs.Count == 0)
            _rgbList.Controls.Add(Note(L.T("Nema spremljenih uređaja. Potraži ih u modulu „Skeniranje novih uređaja“.")));
        foreach (var d in devs)
        {
            string id = d.Config.Id;
            var row = Ui.Flow();
            var chk = new CheckBox
            {
                Text = $"{d.BrandName} · {d.DisplayName}", AutoSize = true, Checked = d.Config.Enabled, Margin = new Padding(3, 7, 10, 3)
            };
            chk.CheckedChanged += (_, _) => { if (!_loading) _c.Rgb.SetEnabled(id, chk.Checked); };
            row.Controls.Add(chk);
            if (d.AdjustableLeds)
            {
                row.Controls.Add(new Label { Text = L.T("LED-ica po kanalu:"), AutoSize = true, Margin = new Padding(3, 9, 4, 3) });
                var num = new NumericUpDown { Minimum = 0, Maximum = 204, Width = 70, Margin = new Padding(3, 5, 4, 3), Value = Math.Clamp(d.Config.LedsPerChannel, 0, 204) };
                row.Controls.Add(num);
                row.Controls.Add(Ui.Btn(L.T("Primijeni"), (_, _) => _c.Rgb.SetLeds(id, (int)num.Value)));
            }
            row.Controls.Add(Ui.Btn(L.T("Zaboravi"), (_, _) => _c.Rgb.Forget(id)));
            var st = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(6, 9, 3, 3), Text = RowStatus(d) };
            _rgbRowStatus[id] = st;
            row.Controls.Add(st);
            _rgbList.Controls.Add(row);
        }
        Theme.Apply(_rgbList);
        _rgbList.ResumeLayout();
    }

    private void RefreshRgbStatus()
    {
        if (_rgbList == null) return;
        foreach (var d in _c.Rgb.Devices)
            if (_rgbRowStatus.TryGetValue(d.Config.Id, out var l))
            {
                string t = RowStatus(d);
                if (l.Text != t) l.Text = t;
            }
        UpdateScanChecks();
    }
}

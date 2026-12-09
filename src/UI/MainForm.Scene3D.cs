namespace Svitac;

/// <summary>Osvjetljenje → Raspored uređaja: izbor 2D/3D prikaza platna i uređivanje 3D scene.</summary>
public sealed partial class MainForm
{
    private Panel _canvasHost;
    private LayoutView3D _view3d;
    private RadioButton _view2dRadio, _view3dRadio;
    private FlowLayoutPanel _lay2d, _lay3d;
    private NumericUpDown _caseW, _caseH, _caseD, _caseRot, _deskW, _deskD;
    private ComboBox _faceCombo, _addType, _itemDev;
    private NumericUpDown _itemStart, _itemCount, _itemLen;
    private CheckBox _itemReverse;
    private Button _itemRotate, _itemRemove;
    private Label _itemInfo;
    private FlowLayoutPanel _itemBox;

    private bool Is3D => _c.Settings.LayoutView3D;

    /// <summary>Platno: 2D slika i 3D prikaz u istoj ćeliji, vidi se jedno.</summary>
    private Control BuildCanvasHost()
    {
        _canvasHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8), BackColor = Theme.Stage };
        _kbView.Dock = DockStyle.Fill;
        _kbView.Margin = new Padding(0);
        _view3d = new LayoutView3D
        {
            Dock = DockStyle.Fill, Visible = false, Scene = _c.Settings.Scene, ColorOf = k => _snapshot[k.Zone]
        };
        _view3d.SelectionChanged += Load3DSelection;
        _view3d.SceneEdited += () => _c.SceneChanged();
        _canvasHost.Controls.Add(_view3d);
        _canvasHost.Controls.Add(_kbView);
        return _canvasHost;
    }

    /// <summary>Prekidač 2D/3D na vrhu kartice Raspored uređaja.</summary>
    private Control BuildCanvasModeRow()
    {
        var row = Ui.Flow();
        row.Controls.Add(new Label { Text = L.T("Prikaz platna:"), AutoSize = true, Margin = new Padding(3, 6, 8, 3) });
        _view2dRadio = new RadioButton { Text = "2D", AutoSize = true, Margin = new Padding(3, 4, 12, 3) };
        _view3dRadio = new RadioButton { Text = "3D", AutoSize = true, Margin = new Padding(3, 4, 3, 3) };
        _view2dRadio.Checked = !Is3D;
        _view3dRadio.Checked = Is3D;
        _view3dRadio.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.SetLayoutView3D(_view3dRadio.Checked);
            ApplyCanvasMode();
        };
        row.Controls.Add(_view2dRadio);
        row.Controls.Add(_view3dRadio);
        return row;
    }

    private static NumericUpDown Num(decimal min, decimal max, int width = 64) =>
        new() { Minimum = min, Maximum = max, Width = width, Margin = new Padding(3, 3, 8, 3) };

    private static Label NumLbl(string text, int width = 52) =>
        new() { Text = text, AutoSize = false, Width = width, Height = 22, Margin = new Padding(3, 6, 0, 3) };

    /// <summary>Kontrole 3D scene: mjere kućišta i stola, stranica, dodavanje i odabrani uređaj.</summary>
    private FlowLayoutPanel Build3DControls()
    {
        var lay = Ui.Flow(FlowDirection.TopDown);
        lay.Controls.Add(Ui.Lbl(L.T("Kućište (mm)"), true));
        _caseW = Num((decimal)Scene3D.CaseMinW, (decimal)Scene3D.CaseMaxW);
        _caseH = Num((decimal)Scene3D.CaseMinH, (decimal)Scene3D.CaseMaxH);
        _caseD = Num((decimal)Scene3D.CaseMinD, (decimal)Scene3D.CaseMaxD);
        _caseRot = Num(-180, 180);
        _caseRot.Increment = 15;
        var r1 = Ui.Flow(); r1.WrapContents = false;
        r1.Controls.Add(NumLbl(L.T("Širina"))); r1.Controls.Add(_caseW);
        r1.Controls.Add(NumLbl(L.T("Visina"))); r1.Controls.Add(_caseH);
        lay.Controls.Add(r1);
        var r2 = Ui.Flow(); r2.WrapContents = false;
        r2.Controls.Add(NumLbl(L.T("Dubina"))); r2.Controls.Add(_caseD);
        r2.Controls.Add(NumLbl(L.T("Okret °"))); r2.Controls.Add(_caseRot);
        lay.Controls.Add(r2);

        lay.Controls.Add(Ui.Lbl(L.T("Stol (mm)"), true));
        _deskW = Num((decimal)Scene3D.DeskMinW, (decimal)Scene3D.DeskMaxW);
        _deskD = Num((decimal)Scene3D.DeskMinD, (decimal)Scene3D.DeskMaxD);
        _deskW.Increment = _deskD.Increment = 50;
        _caseW.Increment = _caseH.Increment = _caseD.Increment = 10;
        var r3 = Ui.Flow(); r3.WrapContents = false;
        r3.Controls.Add(NumLbl(L.T("Širina"))); r3.Controls.Add(_deskW);
        r3.Controls.Add(NumLbl(L.T("Dubina"))); r3.Controls.Add(_deskD);
        lay.Controls.Add(r3);
        foreach (var n in new[] { _caseW, _caseH, _caseD, _caseRot, _deskW, _deskD })
        {
            var nn = n;
            nn.ValueChanged += (_, _) => SceneSizeChanged(nn == _deskW || nn == _deskD);
        }

        var faceRow = Ui.Flow(); faceRow.WrapContents = false;
        faceRow.Controls.Add(new Label { Text = L.T("Stranica:"), AutoSize = true, Margin = new Padding(3, 8, 6, 3) });
        _faceCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        foreach (var f in SceneGeo.Faces) _faceCombo.Items.Add(new DeviceItem(f, SceneGeo.FaceName(f)));
        _faceCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _faceCombo.SelectedItem is not DeviceItem fi) return;
            _view3d.SelectFace(fi.Id);
        };
        faceRow.Controls.Add(_faceCombo);
        lay.Controls.Add(faceRow);

        var addRow = Ui.Flow(); addRow.WrapContents = false;
        _addType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        foreach (var t in SceneGeo.Types) _addType.Items.Add(new DeviceItem(t, SceneGeo.TypeName(t)));
        _addType.SelectedIndex = 0;
        addRow.Controls.Add(_addType);
        addRow.Controls.Add(Ui.Btn(L.T("+ Dodaj"), (_, _) => AddSceneItem(), 90));
        lay.Controls.Add(addRow);
        lay.Controls.Add(Ui.Btn(L.T("Dodaj uređaje koji nisu na sceni"), (_, _) =>
        {
            int n = _c.AddMissingToScene();
            _view3d.Invalidate();
            if (n == 0) _itemInfo.Text = L.T("Svi uređaji već su na sceni.");
        }, 250));

        // odabrani predmet
        _itemBox = Ui.Flow(FlowDirection.TopDown);
        _itemInfo = new Label { AutoSize = true, MaximumSize = new Size(250, 0), Margin = new Padding(3, 10, 3, 3), Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold) };
        lay.Controls.Add(_itemInfo);
        _itemBox.Controls.Add(new Label { Text = L.T("Uređaj (njegove LED-ice):"), AutoSize = true, Margin = new Padding(3, 4, 3, 0) });
        _itemDev = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
        _itemDev.SelectedIndexChanged += (_, _) => SaveSceneItem();
        _itemBox.Controls.Add(_itemDev);
        _itemStart = Num(1, 2000, 60);
        _itemCount = Num(0, 2000, 60);
        _itemLen = Num(20, 2000, 64);
        _itemLen.Increment = 10;
        var r4 = Ui.Flow(); r4.WrapContents = false;
        r4.Controls.Add(NumLbl(L.T("Od LED"))); r4.Controls.Add(_itemStart);
        r4.Controls.Add(NumLbl(L.T("Broj"), 40)); r4.Controls.Add(_itemCount);
        _itemBox.Controls.Add(r4);
        _itemBox.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(250, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 3),
            Text = L.T("Broj 0 = sve LED-ice do kraja. Više ventilatora na jednom izlazu: svaki dobije svoj dio (npr. 1–12, 13–24).")
        });
        var r5 = Ui.Flow(); r5.WrapContents = false;
        r5.Controls.Add(NumLbl(L.T("Duljina"))); r5.Controls.Add(_itemLen);
        r5.Controls.Add(new Label { Text = "mm", AutoSize = true, Margin = new Padding(0, 6, 3, 3) });
        _itemBox.Controls.Add(r5);
        _itemReverse = new CheckBox { Text = L.T("Obrnuti smjer LED-ica"), AutoSize = true };
        _itemReverse.CheckedChanged += (_, _) => SaveSceneItem();
        _itemBox.Controls.Add(_itemReverse);
        foreach (var n in new[] { _itemStart, _itemCount, _itemLen }) n.ValueChanged += (_, _) => SaveSceneItem();
        var r6 = Ui.Flow(); r6.WrapContents = false;
        _itemRotate = Ui.Btn(L.T("Okreni 90°"), (_, _) =>
        {
            var it = _view3d.SelectedItem;
            if (it == null) return;
            it.Rot = it.Rot == 90 ? 0 : 90;
            _c.SceneChanged();
            _view3d.Invalidate();
        }, 120);
        _itemRemove = Ui.Btn(L.T("Ukloni"), (_, _) =>
        {
            var it = _view3d.SelectedItem;
            if (it == null) return;
            _c.Settings.Scene.Items.Remove(it);
            _view3d.SelectItem(null);
            _c.SceneChanged();
        }, 120);
        r6.Controls.Add(_itemRotate);
        r6.Controls.Add(_itemRemove);
        _itemBox.Controls.Add(r6);
        lay.Controls.Add(_itemBox);

        lay.Controls.Add(Ui.Btn(L.T("Vrati pogled"), (_, _) => _view3d.FitView(), 250));
        lay.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(260, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Klik na stranicu kućišta odabire je, a povlačenje pomiče kućište po stolu. Uređaj se povlači po svojoj stranici; tipkovnica i miš po stolu. WLED traka ide oko ruba stola.") + "\n" +
                   L.T("Efekti prate stvarni prostor: val prelazi preko kućišta, stola, tipkovnice i miša redom kojim stoje.")
        });
        Load3DScene();
        return lay;
    }

    private void SceneSizeChanged(bool desk)
    {
        if (_loading) return;
        var s = _c.Settings.Scene;
        s.CaseW = (float)_caseW.Value;
        s.CaseH = (float)_caseH.Value;
        s.CaseD = (float)_caseD.Value;
        s.CaseRot = (float)_caseRot.Value;
        s.DeskW = (float)_deskW.Value;
        s.DeskD = (float)_deskD.Value;
        _c.SceneChanged();
        if (desk) _view3d.FitView();
        _view3d.Invalidate();
    }

    private void AddSceneItem()
    {
        if (_addType.SelectedItem is not DeviceItem t) return;
        var it = new Scene3DItem
        {
            Type = t.Id, Face = _view3d.SelectedFace, Len = SceneGeo.DefaultLen(t.Id), Rot = SceneGeo.DefaultRot(t.Id)
        };
        _c.Settings.Scene.Items.Add(it);
        _view3d.SelectItem(it);
        _c.SceneChanged();
    }

    /// <summary>Mjere scene u kontrole (pri otvaranju i nakon promjene postavki).</summary>
    private void Load3DScene()
    {
        if (_caseW == null) return;
        var s = _c.Settings.Scene;
        bool was = _loading;
        _loading = true;
        try
        {
            static decimal C(NumericUpDown n, float v) => Math.Clamp((decimal)Math.Round(v), n.Minimum, n.Maximum);
            _caseW.Value = C(_caseW, s.CaseW);
            _caseH.Value = C(_caseH, s.CaseH);
            _caseD.Value = C(_caseD, s.CaseD);
            _caseRot.Value = C(_caseRot, s.CaseRot);
            _deskW.Value = C(_deskW, s.DeskW);
            _deskD.Value = C(_deskD, s.DeskD);
        }
        finally { _loading = was; }
        _view3d.Scene = s;
        Refresh3DDevices();
        Load3DSelection();
    }

    /// <summary>Popis stvarnih uređaja za vezanje predmeta (bez tipkovnice i miša, koji su na stolu).</summary>
    private void Refresh3DDevices()
    {
        if (_itemDev == null) return;
        var items = new List<DeviceItem> { new("", L.T("(bez uređaja – samo ukras)")) };
        items.AddRange(_c.Keys.Where(k => k.Device != null && k.Device != "mouse").GroupBy(k => k.Device)
            .Select(g => new DeviceItem(g.Key, $"{g.First().DeviceName ?? g.Key} ({g.Count()} LED)")));
        // uređaj na koji je predmet vezan, a trenutno nije spojen, ostaje na popisu
        foreach (var it in _c.Settings.Scene.Items)
            if (it.Device != null && items.All(d => d.Id != it.Device))
                items.Add(new DeviceItem(it.Device, it.Device + " – " + L.T("nije spojen")));
        bool was = _loading;
        _loading = true;
        try
        {
            if (!items.SequenceEqual(_itemDev.Items.OfType<DeviceItem>()))
            {
                _itemDev.Items.Clear();
                foreach (var d in items) _itemDev.Items.Add(d);
            }
        }
        finally { _loading = was; }
    }

    /// <summary>Odabrana stranica i predmet iz 3D prikaza u kontrole.</summary>
    private void Load3DSelection()
    {
        if (_faceCombo == null) return;
        var it = _view3d.SelectedItem;
        bool was = _loading;
        _loading = true;
        try
        {
            _faceCombo.SelectedItem = _faceCombo.Items.OfType<DeviceItem>().FirstOrDefault(f => f.Id == _view3d.SelectedFace);
            _itemBox.Enabled = it != null;
            if (it == null)
            {
                _itemInfo.Text = L.T("Odabrani uređaj: klikni uređaj na kućištu");
                return;
            }
            _itemInfo.Text = L.T("Odabrani") + ": " + SceneGeo.TypeName(it.Type) + " · " + SceneGeo.FaceName(it.Face);
            Refresh3DDevices();
            _itemDev.SelectedItem = _itemDev.Items.OfType<DeviceItem>().FirstOrDefault(d => d.Id == (it.Device ?? ""));
            _itemStart.Value = Math.Clamp(it.Start + 1, _itemStart.Minimum, _itemStart.Maximum);
            _itemCount.Value = Math.Clamp(it.Count, _itemCount.Minimum, _itemCount.Maximum);
            _itemLen.Value = Math.Clamp((decimal)Math.Round(it.Len), _itemLen.Minimum, _itemLen.Maximum);
            _itemReverse.Checked = it.Reverse;
            _itemRotate.Enabled = it.Type != "fan";
            _itemLen.Enabled = true;
        }
        finally { _loading = was; }
    }

    private void SaveSceneItem()
    {
        if (_loading) return;
        var it = _view3d.SelectedItem;
        if (it == null) return;
        string dev = (_itemDev.SelectedItem as DeviceItem)?.Id;
        it.Device = string.IsNullOrEmpty(dev) ? null : dev;
        it.Start = (int)_itemStart.Value - 1;
        it.Count = (int)_itemCount.Value;
        it.Len = (float)_itemLen.Value;
        it.Reverse = _itemReverse.Checked;
        _c.SceneChanged();
        _view3d.Invalidate();
    }

    /// <summary>Samo za snimke zaslona: uključi 3D prikaz, odaberi prvi ventilator i po želji pomakni kontrole do kartice.</summary>
    internal void SetCanvas3DForScreenshots(bool on, bool showControls = false)
    {
        _c.SetLayoutView3D(on);
        ApplyCanvasMode();
        if (!on) return;
        _view3d.SelectItem(_c.Settings.Scene.Items.FirstOrDefault(i => i.Type == "fan" && i.Device != null) ?? _c.Settings.Scene.Items.FirstOrDefault());
        if (showControls)
            for (Control p = _lay3d.Parent; p != null; p = p.Parent)
                if (p is ScrollableControl { AutoScroll: true } sc) { sc.ScrollControlIntoView(_lay3d); break; }
    }

    /// <summary>Prikaži 2D ili 3D platno i pripadne kontrole.</summary>
    private void ApplyCanvasMode()
    {
        if (_view3d == null) return;
        bool on = Is3D;
        bool was = _loading;
        _loading = true;
        _view2dRadio.Checked = !on;
        _view3dRadio.Checked = on;
        _loading = was;
        _kbView.Visible = !on;
        _view3d.Visible = on;
        _lay2d.Visible = !on;
        _lay3d.Visible = on;
        if (on && _arrangeChk.Checked) _arrangeChk.Checked = false;
        if (on) Load3DScene();
        FitLightingSplit();
    }
}

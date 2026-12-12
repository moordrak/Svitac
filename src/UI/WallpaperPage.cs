namespace Svitac;

/// <summary>
/// Stranica „Pozadina“: video kao pozadina radne površine (iza ikona), preko svih ekrana ili na svakom zasebno,
/// s nijansom, zasićenjem, svjetlinom, kontrastom i obojenjem koji prate efekt SVITCA.
/// </summary>
internal sealed class WallpaperPage : Panel
{
    private readonly AppController _c;
    private bool _loading;
    private TeleBox _tState, _tScreens, _tHue;
    private CheckBox _enable, _sceneMain, _follow, _fHue, _fSat, _fBri, _fCon, _autoHue, _pauseFull, _pauseMax, _pauseDark;
    private Label _videoLbl, _status, _detected;
    private RadioButton _span, _each, _srcVideo, _srcScene;
    private ComboBox _fit, _embed, _scene, _sceneFps, _sceneQuality, _sceneRender;
    private FlowLayoutPanel _videoRows, _sceneRows, _sceneOpts;
    private string _sceneOptsFor;
    private FlowLayoutPanel _manualRows, _screenList, _followRows;
    private TrackBar _sceneSpeed, _sceneShift, _sceneZoom;
    private Label _sceneSpeedLbl, _sceneShiftLbl, _sceneZoomLbl;
    private TrackBar _zoom, _offX, _offY, _strength, _videoHue, _tint, _hue, _sat, _bri, _con;
    private Label _zoomLbl, _offXLbl, _offYLbl, _strengthLbl, _videoHueLbl, _tintLbl, _hueLbl, _satLbl, _briLbl, _conLbl;
    private Panel _videoHueSwatch, _tintSwatch;
    private string _screensKey = "";
    private readonly System.Windows.Forms.Timer _live = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 150 };
    private bool _demo;

    private static readonly (string Id, string Text)[] Fits =
    {
        ("fill", "Popuni (reže rubove)"),
        ("stretch", "Rastegni"),
        ("fit", "Cijeli video (crni rubovi)"),
        ("manual", "Ručno (povećanje i pomak)")
    };

    private static readonly (string Id, string Text)[] Embeds =
    {
        ("auto", "Automatski"),
        ("workerw", "Iza ikona (WorkerW)"),
        ("progman", "Sloj u Progmanu (Windows 11 24H2)")
    };

    private static readonly int[] FpsChoices = { 30, 60 };
    /// <summary>Stavke izbornika „Razlučivost“: (postotak zaslona, razlučivost 3D rendera); 0 = prema zaslonu.</summary>
    private static readonly (int q, int res, string label)[] ResChoices =
        { (100, 0, "100 %"), (75, 0, "75 %"), (50, 0, "50 %"), (100, 1080, "1080p"), (100, 1440, "2K (1440p)"), (100, 2160, "4K (2160p)") };
    private static readonly (string Id, string Text)[] SceneRenders =
    {
        ("auto", "Izravno na grafičkoj kartici"),
        ("wpf", "Kompatibilno (ako se scena ne vidi)")
    };

    private WallpaperSettings S => _c.Settings.Wallpaper;

    public WallpaperPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _debounce.Tick += (_, _) => { _debounce.Stop(); _c.WallpaperSettingsChanged(); };
        _live.Tick += (_, _) => { if (Visible) RefreshLive(); };
        _live.Start();
        _c.WallpaperChanged += RefreshAll;
        RefreshAll();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _c.WallpaperChanged -= RefreshAll;
            _live.Dispose();
            _debounce.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: izgleda kao da pozadina radi preko dva ekrana.</summary>
    public void ShowDemo()
    {
        _demo = true;
        _loading = true;
        try
        {
            _enable.Checked = true;
            _videoLbl.Text = @"C:\Users\Korisnik\Videos\Pozadine\neon-grad.mp4";
            _tState.Set(L.T("Radi"));
            _tState.ValueColor = Theme.Good;
            _tScreens.Set("2");
            _tHue.Set("+142°");
            _status.Text = L.T("Pozadina radi iza ikona (workerw-24h2), jedan video preko 2 ekrana.");
            _detected.Text = L.F("Prepoznata boja videa: {0}°", 214);
            _tintSwatch.BackColor = Color.FromArgb(255, 40, 160);
            _videoHueSwatch.BackColor = ColorUtil.Hsv(214 / 360.0, 1, 1);
        }
        finally { _loading = false; }
    }

    // ================================================================= izgled

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tState = new TeleBox(L.T("Stanje"), 110) { Template = "Isključeno" };
        _tScreens = new TeleBox(L.T("Ekrani"), 80) { Template = "00" };
        _tHue = new TeleBox(L.T("Pomak nijanse"), 110) { Template = "+000°" };
        foreach (var t in new[] { _tState, _tScreens, _tHue }) { t.Fit(); top.Controls.Add(t); }
        _status = new Label { AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.Add(_status);

        // stranica se pomiče (traka desno u stilu teme), pa se i na manjem prozoru vide sve pločice;
        // HudScrollHost treba panel s AutoScroll, a ne AutoSize (koji bi samo rastao)
        var flow = new ScrollFlow
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Theme.Ground, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 12)
        };
        CardLayout.Attach(flow);

        // ---- video
        var v = Ui.Flow(FlowDirection.TopDown);
        _enable = new CheckBox { AutoSize = true, Text = L.T("Pozadina radne površine (iza ikona)") };
        _enable.CheckedChanged += (_, _) => { if (!_loading) { S.Enabled = _enable.Checked; Changed(true); } };
        v.Controls.Add(_enable);
        var sr = Ui.Flow();
        _srcVideo = new RadioButton { AutoSize = true, Text = L.T("Video ili animirani GIF"), Margin = new Padding(3, 6, 18, 3) };
        _srcScene = new RadioButton { AutoSize = true, Text = L.T("Generirana 3D scena"), Margin = new Padding(3, 6, 18, 3) };
        _srcVideo.CheckedChanged += (_, _) => { if (!_loading && _srcVideo.Checked) { S.Source = "video"; ShowSource(); Changed(true); } };
        _srcScene.CheckedChanged += (_, _) => { if (!_loading && _srcScene.Checked) { S.Source = "scene"; ShowSource(); Changed(true); } };
        sr.Controls.AddRange(new Control[] { _srcVideo, _srcScene });
        v.Controls.Add(sr);

        _videoRows = Ui.Flow(FlowDirection.TopDown);
        var vr = Ui.Flow();
        vr.Controls.Add(Ui.Btn(L.T("Odaberi video ili GIF…"), (_, _) => PickVideo(null), 190));
        _videoLbl = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = Theme.TextSoft, Font = Theme.Mono(9f), Margin = new Padding(8, 9, 3, 3) };
        vr.Controls.Add(_videoLbl);
        _videoRows.Controls.Add(vr);
        _videoRows.Controls.Add(Note(L.T("Najbolje radi MP4 (H.264 ili H.265) bez zvuka; zvuk se ionako ne pušta. Animirani GIF se također vrti u krug, s vremenima okvira iz datoteke.")));
        v.Controls.Add(_videoRows);

        _sceneRows = Ui.Flow(FlowDirection.TopDown);
        var scr = Ui.Flow();
        scr.Controls.Add(Caption(L.T("Scena")));
        _scene = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, MaxDropDownItems = 24, Margin = new Padding(3, 5, 14, 3) };
        foreach (var x in Scenes.SceneCatalog.All) _scene.Items.Add(L.T(x.Name));
        _scene.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _scene.SelectedIndex < 0) return;
            S.Scene = Scenes.SceneCatalog.All[_scene.SelectedIndex].Id;
            RebuildSceneOptions();
            if (!S.Enabled) S.Enabled = true;   // odabir scene je i namjera da se upali
            _enable.Checked = true;
            Changed(true);
        };
        scr.Controls.Add(_scene);
        _sceneRows.Controls.Add(scr);
        var sq = Ui.Flow();
        sq.Controls.Add(Caption(L.T("Slika u sekundi")));
        _sceneFps = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70, Margin = new Padding(3, 5, 14, 3) };
        foreach (var x in FpsChoices) _sceneFps.Items.Add(x.ToString());
        _sceneFps.SelectedIndexChanged += (_, _) => { if (!_loading && _sceneFps.SelectedIndex >= 0) { S.SceneFps = FpsChoices[_sceneFps.SelectedIndex]; Changed(true); } };
        sq.Controls.Add(_sceneFps);
        sq.Controls.Add(Caption(L.T("Razlučivost")));
        _sceneQuality = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Margin = new Padding(3, 5, 14, 3) };
        foreach (var x in ResChoices) _sceneQuality.Items.Add(x.label);
        _sceneQuality.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _sceneQuality.SelectedIndex < 0) return;
            var x = ResChoices[_sceneQuality.SelectedIndex];
            S.SceneQuality = x.q; S.SceneResolution = x.res;
            Changed(true);
        };
        sq.Controls.Add(_sceneQuality);
        _sceneRows.Controls.Add(sq);
        _sceneRows.Controls.Add(SliderRow(L.T("Brzina scene"), 25, 300, out _sceneSpeed, out _sceneSpeedLbl, x => S.SceneSpeed = x, x => $"{x} %"));
        _sceneOpts = Ui.Flow(FlowDirection.TopDown);
        _sceneRows.Controls.Add(_sceneOpts);
        _sceneRows.Controls.Add(SliderRow(L.T("Pomak lijevo–desno"), -100, 100, out _sceneShift, out _sceneShiftLbl, x => S.SceneShift = x, x => $"{x:+0;-0;0} %"));
        _sceneRows.Controls.Add(SliderRow(L.T("Veličina scene"), 25, 200, out _sceneZoom, out _sceneZoomLbl, x => S.SceneZoom = x, x => $"{x} %"));
        _sceneMain = Check(L.T("Scena prema glavnom ekranu, ostali ekrani je produžuju do pune visine"), x => { S.SceneMainScreen = x; Changed(true); });
        _sceneRows.Controls.Add(_sceneMain);
        var sm = Ui.Flow();
        sm.Controls.Add(Caption(L.T("Prikaz scene")));
        _sceneRender = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Margin = new Padding(3, 5, 14, 3) };
        foreach (var x in SceneRenders) _sceneRender.Items.Add(L.T(x.Text));
        _sceneRender.SelectedIndexChanged += (_, _) => { if (!_loading && _sceneRender.SelectedIndex >= 0) { S.SceneRender = SceneRenders[_sceneRender.SelectedIndex].Id; Changed(true); } };
        sm.Controls.Add(_sceneRender);
        _sceneRows.Controls.Add(sm);
        _sceneRows.Controls.Add(Note(L.T("Scenu crta grafička kartica uživo (Direct3D 11), u punoj razlučivosti ekrana i preko svih ekrana; boje prate efekt kao i kod videa. Manja razlučivost ili 30 slika u sekundi štede grafičku karticu. „Pomak lijevo–desno“ pomiče cijelu scenu, pa glavni lik (mačka, lav, pauk…) na pozadini preko dva ekrana može stajati na uspravnom ekranu, a „Veličina scene“ ga umanji ako izlazi iz ekrana. Ako ostane crno, odaberi „Kompatibilno“ i pošalji retke „Pozadina:“ iz log.txt.")));
        v.Controls.Add(_sceneRows);
        flow.Controls.Add(Ui.Group(L.T("Izvor"), v));

        // ---- ekrani
        var e = Ui.Flow(FlowDirection.TopDown);
        var er = Ui.Flow();
        _span = new RadioButton { AutoSize = true, Text = L.T("Jedan video preko svih ekrana"), Margin = new Padding(3, 6, 18, 3) };
        _each = new RadioButton { AutoSize = true, Text = L.T("Svaki ekran zasebno"), Margin = new Padding(3, 6, 18, 3) };
        _span.CheckedChanged += (_, _) => { if (!_loading && _span.Checked) { S.Layout = "span"; Changed(true); } };
        _each.CheckedChanged += (_, _) => { if (!_loading && _each.Checked) { S.Layout = "each"; Changed(true); } };
        er.Controls.AddRange(new Control[] { _span, _each });
        e.Controls.Add(er);
        var fr = Ui.Flow();
        fr.Controls.Add(Caption(L.T("Prikaz videa")));
        fr.Tag = "video";
        _fit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(3, 5, 14, 3) };
        foreach (var f in Fits) _fit.Items.Add(L.T(f.Text));
        _fit.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _fit.SelectedIndex < 0) return;
            S.Fit = Fits[_fit.SelectedIndex].Id;
            _manualRows.Visible = S.Fit == "manual";
            Changed(true);
        };
        fr.Controls.Add(_fit);
        e.Controls.Add(fr);
        _manualRows = Ui.Flow(FlowDirection.TopDown);
        _manualRows.Controls.Add(SliderRow(L.T("Povećanje"), 100, 400, out _zoom, out _zoomLbl, x => S.Zoom = x, x => $"{x} %"));
        _manualRows.Controls.Add(SliderRow(L.T("Pomak lijevo–desno"), -100, 100, out _offX, out _offXLbl, x => S.OffsetX = x, x => $"{x:+0;-0;0} %"));
        _manualRows.Controls.Add(SliderRow(L.T("Pomak gore–dolje"), -100, 100, out _offY, out _offYLbl, x => S.OffsetY = x, x => $"{x:+0;-0;0} %"));
        e.Controls.Add(_manualRows);
        _screenList = Ui.Flow(FlowDirection.TopDown);
        e.Controls.Add(_screenList);
        e.Controls.Add(Note(L.T("„Preko svih ekrana“ je jedan prozor preko cijele radne površine, pa se video i efekt protežu s jednog ekrana na drugi. Ako ekrani nisu iste veličine ili nisu poravnati, „Popuni“ reže rubove, „Rastegni“ ne reže ništa, a „Ručno“ dopušta povećanje i pomak.")));
        flow.Controls.Add(Ui.Group(L.T("Ekrani"), e));

        // ---- boje prema efektu
        var b = Ui.Flow(FlowDirection.TopDown);
        _follow = new CheckBox { AutoSize = true, Text = L.T("Boje videa prate odabrani efekt (uživo)") };
        _follow.CheckedChanged += (_, _) => { if (!_loading) { S.Follow = _follow.Checked; _followRows.Enabled = S.Follow; Changed(false); } };
        b.Controls.Add(_follow);
        _followRows = Ui.Flow(FlowDirection.TopDown);
        _followRows.Controls.Add(SliderRow(L.T("Jačina praćenja"), 0, 100, out _strength, out _strengthLbl, x => S.FollowStrength = x, x => $"{x} %"));
        var fc = Ui.Flow();
        _fHue = Check(L.T("Nijansa"), x => S.FollowHue = x);
        _fSat = Check(L.T("Zasićenje"), x => S.FollowSaturation = x);
        _fBri = Check(L.T("Svjetlina"), x => S.FollowBrightness = x);
        _fCon = Check(L.T("Kontrast"), x => S.FollowContrast = x);
        fc.Controls.AddRange(new Control[] { _fHue, _fSat, _fBri, _fCon });
        _followRows.Controls.Add(fc);
        var hr = Ui.Flow();
        _autoHue = Check(L.T("Glavnu boju videa prepoznaj sam"), x => { S.AutoVideoHue = x; _videoHue.Enabled = !x; });
        hr.Controls.Add(_autoHue);
        _detected = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(8, 9, 3, 3) };
        hr.Controls.Add(_detected);
        _followRows.Controls.Add(hr);
        var vh = SliderRow(L.T("Glavna boja videa"), 0, 359, out _videoHue, out _videoHueLbl, x => S.VideoHue = x, x => $"{x}°");
        _videoHueSwatch = Swatch();
        vh.Controls.Add(_videoHueSwatch);
        _videoHue.ValueChanged += (_, _) => _videoHueSwatch.BackColor = ColorUtil.Hsv(_videoHue.Value / 360.0, 1, 1);
        _followRows.Controls.Add(vh);
        b.Controls.Add(_followRows);
        var tr = SliderRow(L.T("Obojenje bojom efekta"), 0, 100, out _tint, out _tintLbl, x => S.Tint = x, x => $"{x} %");
        _tintSwatch = Swatch();
        tr.Controls.Add(_tintSwatch);
        b.Controls.Add(tr);
        b.Controls.Add(Note(L.T("Nijansa videa okreće se tako da njegova glavna boja postane boja efekta; zasićenje prati koliko je efekt šaren, svjetlina prati svjetlinu efekta (npr. disanje), a kontrast njegovu raznolikost. Obojenje cijeli video oboji bojom efekta. Sve se računa na grafičkoj kartici, video se ne kodira iznova.")));
        flow.Controls.Add(Ui.Group(L.T("Boje prema efektu"), b));

        // ---- ručne korekcije
        var m = Ui.Flow(FlowDirection.TopDown);
        m.Controls.Add(SliderRow(L.T("Nijansa"), -180, 180, out _hue, out _hueLbl, x => S.Hue = x, x => $"{x:+0;-0;0}°"));
        m.Controls.Add(SliderRow(L.T("Zasićenje"), 0, 200, out _sat, out _satLbl, x => S.Saturation = x, x => $"{x} %"));
        m.Controls.Add(SliderRow(L.T("Svjetlina"), 0, 200, out _bri, out _briLbl, x => S.Brightness = x, x => $"{x} %"));
        m.Controls.Add(SliderRow(L.T("Kontrast"), 0, 200, out _con, out _conLbl, x => S.Contrast = x, x => $"{x} %"));
        m.Controls.Add(Ui.Btn(L.T("Vrati zadano"), (_, _) =>
        {
            S.Hue = 0; S.Saturation = 100; S.Brightness = 100; S.Contrast = 100;
            RefreshAll();
            Changed(false);
        }, 130));
        flow.Controls.Add(Ui.Group(L.T("Ručne korekcije"), m));

        // ---- štednja i ugradnja
        var p = Ui.Flow(FlowDirection.TopDown);
        _pauseFull = Check(L.T("Pauziraj kad je igra ili aplikacija preko cijelog zaslona"), x => S.PauseFullscreen = x);
        _pauseMax = Check(L.T("Pauziraj i kad je prozor maksimiziran"), x => S.PauseMaximized = x);
        _pauseDark = Check(L.T("Pauziraj kad se ugase monitori ili sva rasvjeta"), x => S.PauseWhenDark = x);
        p.Controls.AddRange(new Control[] { _pauseFull, _pauseMax, _pauseDark });
        var emr = Ui.Flow();
        emr.Controls.Add(Caption(L.T("Ugradnja u radnu površinu")));
        _embed = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Margin = new Padding(3, 5, 14, 3) };
        foreach (var x in Embeds) _embed.Items.Add(L.T(x.Text));
        _embed.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _embed.SelectedIndex < 0) return;
            S.Embed = Embeds[_embed.SelectedIndex].Id;
            Changed(true);
        };
        emr.Controls.Add(_embed);
        p.Controls.Add(emr);
        p.Controls.Add(Note(L.T("Kad je jedan video preko svih ekrana, pauzira se cijeli video čim je na bilo kojem ekranu igra preko cijelog zaslona; kad je svaki ekran zaseban, pauzira se samo taj ekran. Ako se video ne vidi, promijeni način ugradnje i pošalji retke „Pozadina:“ iz log.txt.")));
        flow.Controls.Add(Ui.Group(L.T("Štednja i ugradnja"), p));

        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    /// <summary>Klizači koje ima samo odabrana scena (npr. Matrix: veličina slova i gustoća).</summary>
    private void RebuildSceneOptions()
    {
        if (_sceneOptsFor == S.Scene) return;
        _sceneOptsFor = S.Scene;
        _sceneOpts.SuspendLayout();
        foreach (Control ctl in _sceneOpts.Controls) ctl.Dispose();
        _sceneOpts.Controls.Clear();
        var scene = Scenes.SceneCatalog.Create(S.Scene);
        bool was = _loading;
        _loading = true;
        try
        {
            foreach (var o in scene?.Options ?? Array.Empty<Scenes.SceneOption>())
            {
                string key = S.Scene + "." + o.Key;
                var row = SliderRow(L.T(o.Name), o.Min, o.Max, out var tb, out _, x => S.SceneOptions[key] = x, x => $"{x} %");
                Set(tb, S.SceneOptions.TryGetValue(key, out var v) ? v : o.Default);
                _sceneOpts.Controls.Add(row);
            }
        }
        finally { _loading = was; }
        Theme.Apply(_sceneOpts);
        _sceneOpts.ResumeLayout();
    }

    private void ShowSource()
    {
        bool scene = S.Source == "scene";
        _videoRows.Visible = !scene;
        _sceneRows.Visible = scene;
        _screensKey = "";
        RebuildScreens();
    }

    private static Label Caption(string text) =>
        new() { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 9, 6, 3), Text = text };

    private static Label Note(string text) =>
        new() { AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 3), Text = text };

    private static Panel Swatch() =>
        new() { Width = 22, Height = 22, Margin = new Padding(8, 10, 3, 3), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

    private CheckBox Check(string text, Action<bool> set)
    {
        var cb = new CheckBox { AutoSize = true, Text = text, Margin = new Padding(3, 6, 14, 3) };
        cb.CheckedChanged += (_, _) => { if (!_loading) { set(cb.Checked); Changed(false); } };
        return cb;
    }

    private FlowLayoutPanel SliderRow(string caption, int min, int max, out TrackBar bar, out Label value, Action<int> set, Func<int, string> fmt)
    {
        var row = Ui.Flow();
        row.WrapContents = false;
        row.Controls.Add(new Label { AutoSize = false, Width = 170, Height = 22, ForeColor = Theme.TextSoft, Margin = new Padding(3, 12, 6, 3), Text = caption });
        var tb = new TrackBar { Minimum = min, Maximum = max, TickFrequency = Math.Max(1, (max - min) / 10), Width = 360, AutoSize = false, Height = 34, Margin = new Padding(3, 4, 3, 3) };
        var lbl = new Label { AutoSize = true, ForeColor = Theme.Text, Font = Theme.Mono(10f), Margin = new Padding(3, 11, 3, 3), MinimumSize = new Size(62, 0) };
        tb.ValueChanged += (_, _) =>
        {
            lbl.Text = fmt(tb.Value);
            if (_loading) return;
            set(tb.Value);
            Changed(false);
        };
        tb.Tag = (lbl, fmt);
        lbl.Text = fmt(tb.Value);
        row.Controls.Add(tb);
        row.Controls.Add(lbl);
        bar = tb;
        value = lbl;
        return row;
    }

    /// <summary>Spremi i primijeni; klizači se primjenjuju kad se smire.</summary>
    private void Changed(bool now)
    {
        if (_demo) return;
        if (now)
        {
            _debounce.Stop();
            _c.WallpaperSettingsChanged();
        }
        else
        {
            _debounce.Stop();
            _debounce.Start();
        }
    }

    private void PickVideo(string device)
    {
        using var dlg = new OpenFileDialog
        {
            Title = device == null ? L.T("Video za pozadinu") : L.F("Video za ekran {0}", ScreenName(device)),
            Filter = L.T("Video ili GIF") + "|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm;*.gif|" + L.T("Animirani GIF") + "|*.gif|" + L.T("Sve datoteke") + "|*.*"
        };
        string cur = device == null ? S.Video : S.ScreenVideos.GetValueOrDefault(device);
        if (!string.IsNullOrEmpty(cur))
        {
            try { dlg.InitialDirectory = Path.GetDirectoryName(cur); } catch { }
        }
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (device == null)
        {
            S.Video = dlg.FileName;
            if (!S.Enabled) S.Enabled = true;   // odabir videa je i namjera da se upali
        }
        else S.ScreenVideos[device] = dlg.FileName;
        _screensKey = "";
        RefreshAll();
        Changed(true);
    }

    private static string ScreenName(string device)
    {
        var all = Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToList();
        int i = all.FindIndex(s => s.DeviceName == device);
        return i >= 0 ? (i + 1).ToString() : device;
    }

    // ================================================================= osvježavanje

    private void RebuildScreens()
    {
        var screens = Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToList();
        string key = S.Layout + "|" + S.Source + "|" + string.Join(";", screens.Select(s => s.DeviceName + s.Bounds + S.ScreenVideos.GetValueOrDefault(s.DeviceName) + S.OffScreens.Contains(s.DeviceName)));
        if (key == _screensKey) return;
        _screensKey = key;
        _screenList.SuspendLayout();
        foreach (Control ctl in _screenList.Controls) ctl.Dispose();
        _screenList.Controls.Clear();
        if (S.Layout == "each")
        {
            for (int i = 0; i < screens.Count; i++)
            {
                var sc = screens[i];
                string dev = sc.DeviceName;
                var row = Ui.Flow();
                var on = new CheckBox
                {
                    AutoSize = true, Margin = new Padding(3, 9, 10, 3), Checked = !S.OffScreens.Contains(dev),
                    Text = L.F("Ekran {0}", i + 1) + $"  ({sc.Bounds.Width}×{sc.Bounds.Height}{(sc.Primary ? ", " + L.T("glavni") : "")})"
                };
                on.CheckedChanged += (_, _) =>
                {
                    if (on.Checked) S.OffScreens.Remove(dev); else if (!S.OffScreens.Contains(dev)) S.OffScreens.Add(dev);
                    _screensKey = "";
                    Changed(true);
                };
                row.Controls.Add(on);
                _screenList.Controls.Add(row);
                if (S.Source == "scene") continue;   // scena je ista na svim ekranima
                row.Controls.Add(Ui.Btn(L.T("Video…"), (_, _) => PickVideo(dev), 90));
                string own = S.ScreenVideos.GetValueOrDefault(dev);
                if (!string.IsNullOrEmpty(own))
                    row.Controls.Add(Ui.Btn(L.T("Isti kao glavni"), (_, _) =>
                    {
                        S.ScreenVideos.Remove(dev);
                        _screensKey = "";
                        RefreshAll();
                        Changed(true);
                    }, 130));
                row.Controls.Add(new Label
                {
                    AutoSize = true, ForeColor = Theme.TextSoft, Font = Theme.Mono(9f), Margin = new Padding(8, 9, 3, 3),
                    Text = string.IsNullOrEmpty(own) ? L.T("glavni video") : Path.GetFileName(own)
                });
            }
        }
        Theme.Apply(_screenList);
        _screenList.ResumeLayout();
    }

    public void RefreshAll()
    {
        if (IsDisposed || _demo) return;
        _loading = true;
        try
        {
            var s = S;
            _enable.Checked = s.Enabled;
            _videoLbl.Text = string.IsNullOrEmpty(s.Video) ? L.T("Video nije odabran.") : s.Video;
            _srcVideo.Checked = s.Source != "scene";
            _srcScene.Checked = s.Source == "scene";
            var all = Scenes.SceneCatalog.All;
            int si = -1;
            for (int i = 0; i < all.Count; i++) if (all[i].Id == s.Scene) si = i;
            _scene.SelectedIndex = Math.Max(0, si);
            _sceneFps.SelectedIndex = Math.Max(0, Array.IndexOf(FpsChoices, s.SceneFps));
            _sceneQuality.SelectedIndex = Math.Max(0, Array.FindIndex(ResChoices, x => s.SceneResolution > 0 ? x.res == s.SceneResolution : x.res == 0 && x.q == s.SceneQuality));
            _sceneRender.SelectedIndex = s.SceneRender == "wpf" ? 1 : 0;
            Set(_sceneSpeed, s.SceneSpeed); Set(_sceneShift, s.SceneShift); Set(_sceneZoom, s.SceneZoom);
            _sceneMain.Checked = s.SceneMainScreen;
            RebuildSceneOptions();
            ShowSource();
            _span.Checked = s.Layout != "each";
            _each.Checked = s.Layout == "each";
            _fit.SelectedIndex = Math.Max(0, Array.FindIndex(Fits, f => f.Id == s.Fit));
            _manualRows.Visible = s.Fit == "manual";
            Set(_zoom, s.Zoom); Set(_offX, s.OffsetX); Set(_offY, s.OffsetY);
            _follow.Checked = s.Follow;
            _followRows.Enabled = s.Follow;
            Set(_strength, s.FollowStrength);
            _fHue.Checked = s.FollowHue; _fSat.Checked = s.FollowSaturation; _fBri.Checked = s.FollowBrightness; _fCon.Checked = s.FollowContrast;
            _autoHue.Checked = s.AutoVideoHue;
            _videoHue.Enabled = !s.AutoVideoHue;
            Set(_videoHue, s.VideoHue);
            _videoHueSwatch.BackColor = ColorUtil.Hsv(_videoHue.Value / 360.0, 1, 1);
            Set(_tint, s.Tint);
            Set(_hue, s.Hue); Set(_sat, s.Saturation); Set(_bri, s.Brightness); Set(_con, s.Contrast);
            _pauseFull.Checked = s.PauseFullscreen; _pauseMax.Checked = s.PauseMaximized; _pauseDark.Checked = s.PauseWhenDark;
            _embed.SelectedIndex = Math.Max(0, Array.FindIndex(Embeds, x => x.Id == s.Embed));
            RebuildScreens();
        }
        finally { _loading = false; }
        RefreshLive();
    }

    private static void Set(TrackBar tb, int v)
    {
        v = Math.Clamp(v, tb.Minimum, tb.Maximum);
        if (tb.Value != v) tb.Value = v;
        if (tb.Tag is ValueTuple<Label, Func<int, string>> t) t.Item1.Text = t.Item2(v);
    }

    private void RefreshLive()
    {
        if (_demo || IsDisposed) return;
        var w = _c.Wallpaper;
        var s = S;
        string state = !s.Enabled ? L.T("Isključeno") : w.Running ? (w.Paused ? L.T("Pauza") : L.T("Radi")) : L.T("Ne radi");
        _tState.Set(state);
        _tState.ValueColor = !s.Enabled ? Theme.Text : w.Running ? (w.Paused ? Theme.Warn : Theme.Good) : Theme.Warn;
        _tScreens.Set(s.Enabled && w.Running ? w.Screens.ToString() : Screen.AllScreens.Length.ToString());
        _tHue.Set(s.Enabled && w.Running ? $"{w.CurrentHueShift:+0;-0;0}°" : "—");
        _tintSwatch.BackColor = s.Enabled && w.Running ? w.CurrentTint : _c.Engine.Mood.Valid ? _c.Engine.Mood.Dominant : Color.White;
        _detected.Text = w.DetectedVideoHue is double d ? L.F("Prepoznata boja videa: {0}°", Math.Round(d)) : "";
        _status.Text = !s.Enabled ? L.T("Pozadina je isključena.")
            : !string.IsNullOrEmpty(w.LastError) ? w.LastError
            : w.Running ? L.F("Pozadina radi ({0}){1}.", w.EmbedInfo, w.ShaderOk ? "" : ", " + L.T("bez korekcija boja (shader nije preveden)"))
            : L.T("Pokrećem…");
        _status.ForeColor = s.Enabled && !string.IsNullOrEmpty(w.LastError) ? Theme.Warn : SystemColors.GrayText;
        RebuildScreens();
    }
}

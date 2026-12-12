using System.Runtime.InteropServices;
using System.Text;
using W = System.Windows;
using WC = System.Windows.Controls;
using WM = System.Windows.Media;
using WE = System.Windows.Media.Effects;
using WI = System.Windows.Interop;
using WT = System.Windows.Threading;
using M3 = System.Windows.Media.Media3D;

namespace Svitac;

/// <summary>Postavke video pozadine radne površine (2.13.0+).</summary>
public sealed class WallpaperSettings
{
    public bool Enabled;
    /// <summary>"video" = video ili animirani GIF iz datoteke, "scene" = generirana 3D scena (crta je grafička kartica).</summary>
    public string Source = "video";
    /// <summary>Id generirane scene (vidi SceneCatalog).</summary>
    public string Scene = "neonski-oblici";
    /// <summary>Najviše slika u sekundi za scenu (30 ili 60).</summary>
    public int SceneFps = 60;
    /// <summary>Razlučivost crtanja scene u % zaslona (50, 75, 100).</summary>
    public int SceneQuality = 100;
    /// <summary>Razlučivost 3D rendera kao visina glavnog ekrana u pikselima crtanja: 1080, 1440 (2K) ili 2160 (4K);
    /// 0 = prema zaslonu (vidi <see cref="SceneQuality"/>). Ostali ekrani crtaju se u istom omjeru.</summary>
    public int SceneResolution;
    /// <summary>"auto"/"swapchain" = izravno na grafičkoj kartici, "wpf" = kompatibilni prikaz (kopija preko WPF-a).</summary>
    public string SceneRender = "auto";
    /// <summary>Brzina scene u % (25..300).</summary>
    public int SceneSpeed = 100;
    /// <summary>Pomak scene lijevo–desno u % pola širine pozadine (-100..100); na rastegnutoj pozadini lik se tako premjesti na drugi ekran.</summary>
    public int SceneShift;
    /// <summary>Veličina scene u % (25..200): manje umanji cijelu scenu (npr. da pauk stane na ekran), više je poveća.</summary>
    public int SceneZoom = 100;
    /// <summary>Preko više ekrana: scena se smjesti na glavni ekran, a ostali (npr. uspravni) dobiju produžetak scene do pune visine.
    /// false = scena prema cijelom pravokutniku svih ekrana (kao prije 2.25.0).</summary>
    public bool SceneMainScreen = true;
    /// <summary>Klizači pojedinih scena: "id.ključ" → vrijednost u % (npr. "matrix.velicina").</summary>
    public Dictionary<string, int> SceneOptions = new();
    /// <summary>Glavni video ili animirani GIF (puna putanja).</summary>
    public string Video = "";
    /// <summary>"span" = jedan video preko svih ekrana, "each" = svaki ekran svoj prozor (i po želji svoj video).</summary>
    public string Layout = "span";
    /// <summary>"fill" = popuni (reže rubove), "stretch" = rastegni, "fit" = cijeli video (crni rubovi), "manual" = ručno.</summary>
    public string Fit = "fill";
    /// <summary>Ručno: povećanje u % (100..400) i pomak u % pola širine/visine (-100..100).</summary>
    public int Zoom = 100;
    public int OffsetX, OffsetY;
    /// <summary>"each": uređaj zaslona (npr. \\.\DISPLAY2) → vlastiti video (prazno = glavni video).</summary>
    public Dictionary<string, string> ScreenVideos = new();
    /// <summary>"each": ekrani na kojima nema video pozadine.</summary>
    public List<string> OffScreens = new();

    /// <summary>Boje videa prate efekt SVITCA.</summary>
    public bool Follow = true;
    public int FollowStrength = 70;          // 0..100 %
    public bool FollowHue = true, FollowSaturation = true, FollowBrightness = true, FollowContrast = true;
    /// <summary>Glavnu nijansu videa SVITAC prepoznaje sam (inače vrijedi VideoHue).</summary>
    public bool AutoVideoHue = true;
    public int VideoHue = 200;               // 0..359
    /// <summary>Obojenje videa bojom efekta, 0..100 %.</summary>
    public int Tint;

    // ručne korekcije (vrijede uvijek, efekt ih dodatno pomiče)
    public int Hue;                          // -180..180 °
    public int Saturation = 100;             // 0..200 %
    public int Brightness = 100;             // 0..200 %
    public int Contrast = 100;               // 0..200 %

    public bool PauseFullscreen = true;
    public bool PauseMaximized;
    public bool PauseWhenDark = true;
    /// <summary>"auto", "workerw" (prozor iza ikona) ili "progman" (sloj unutar Progmana, za Windows 11 24H2+).</summary>
    public string Embed = "auto";
}

/// <summary>
/// Video pozadina radne površine: prozor iza ikona (isti trik kao Lively i Wallpaper Engine), video preko WPF-a
/// (MediaElement), a nijansa, zasićenje, svjetlina, kontrast i obojenje rade se u GPU shaderu prema efektu SVITCA.
/// Sve živi na vlastitoj STA niti, da zastoj sučelja ne zaustavi radnu površinu i obrnuto.
/// </summary>
public sealed class VideoWallpaper : IDisposable
{
    private readonly LightingEngine _engine;
    private readonly object _lock = new();
    private Thread _thread;
    private WT.Dispatcher _dispatcher;
    private WallpaperSettings _cfg = new();
    private readonly List<Surface> _surfaces = new();
    private WT.DispatcherTimer _colorTimer, _watchTimer;
    private IntPtr _parent, _insertAfter;
    private string _embedUsed = "";
    private string _builtKey = "";
    private bool _paused;
    private bool _disposed;
    private DateTime _lastColor = DateTime.UtcNow;
    private bool _displayEventHooked;

    // zaglađene vrijednosti (efekti poput munje ne smiju treperiti cijelom radnom površinom)
    private double _hx = 1, _hy, _sat = 1, _bri = 1, _con = 1;
    private double _vhx = Math.Cos(200 * Math.PI / 180), _vhy = Math.Sin(200 * Math.PI / 180);
    private bool _videoHueKnown;
    // glavna nijansa videa po vremenu (izračunata jednom po videu na zasebnoj niti, da se video ne trza)
    private readonly object _hueLock = new();
    private string _hueVideo;
    private double[] _hueX, _hueY;          // jednoliko raspoređeni okviri; NaN = siv/crn okvir
    private double _hueDur;
    private int _hueGen;
    private DateTime _lastHueLookup;
    private double _hueTx = double.NaN, _hueTy;
    private double _tr = 1, _tg = 1, _tb = 1;

    public VideoWallpaper(LightingEngine engine)
    {
        _engine = engine;
    }

    // ------------------------------------------------------------------ stanje za sučelje

    /// <summary>Promijenilo se stanje (s niti pozadine; sučelje neka se prebaci na svoju nit).</summary>
    public event Action Changed;
    public bool Running { get; private set; }
    public bool Paused => _paused;
    public int Screens { get; private set; }
    public string LastError { get; private set; }
    public string EmbedInfo => _embedUsed;
    public bool ShaderOk { get; private set; } = true;
    /// <summary>Trenutni pomak nijanse u stupnjevima (za prikaz).</summary>
    public double CurrentHueShift { get; private set; }
    public Color CurrentTint { get; private set; } = Color.White;
    public double? DetectedVideoHue { get; private set; }

    /// <summary>Primijeni postavke (kopija); po potrebi pokrene ili ugasi pozadinu.</summary>
    public void Apply(WallpaperSettings s)
    {
        if (_disposed) return;
        var copy = SettingsStore.Clone(s ?? new WallpaperSettings());
        lock (_lock) _cfg = copy;
        _engine.MoodWanted = copy.Enabled && copy.Follow || copy.Enabled && copy.Tint > 0;
        if (!copy.Enabled)
        {
            if (_dispatcher != null) Post(Teardown);
            return;
        }
        EnsureThread();
        Post(Rebuild);
    }

    private void EnsureThread()
    {
        if (_thread != null) return;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _dispatcher = WT.Dispatcher.CurrentDispatcher;
            _dispatcher.UnhandledException += (_, e) =>
            {
                Log.Write("Pozadina: greška – " + e.Exception);
                LastError = e.Exception.Message;
                e.Handled = true;
            };
            ready.Set();
            WT.Dispatcher.Run();
        }) { IsBackground = true, Name = "Video pozadina" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait(5000);
    }

    private void Post(Action a)
    {
        var d = _dispatcher;
        if (d == null || d.HasShutdownStarted) return;
        d.BeginInvoke(a);
    }

    private WallpaperSettings Cfg
    {
        get { lock (_lock) return _cfg; }
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); } catch { }
    }

    // ------------------------------------------------------------------ izgradnja prozora

    private sealed class Surface
    {
        public string Device;
        public Rectangle Bounds;          // zaslonske koordinate (fizički pikseli)
        public string Video;
        public WI.HwndSource Source;
        /// <summary>Sloj (layered) u Progmanu za Windows 11 24H2; WPF prozor je njegovo dijete.</summary>
        public HostWindow Host;
        public IntPtr Top => Host != null ? Host.Handle : Source?.Handle ?? IntPtr.Zero;
        /// <summary>Video koji se trenutno vidi (gornji).</summary>
        public WC.MediaElement Media;
        /// <summary>Drugi primjerak istog videa, zaustavljen na prvom okviru: na kraju petlje preuzima bez premotavanja (bez treptaja).</summary>
        public WC.MediaElement Spare;
        public bool SpareReady;
        public bool PauseFlag;
        public int Loops;
        public ColorShaderEffect Effect;
        /// <summary>Animirani GIF umjesto videa.</summary>
        public GifPlayer Gif;
        /// <summary>Generirana scena (Direct3D 11) umjesto videa.</summary>
        public ScenePlayer Scene;
        /// <summary>Glavni ekran unutar površine (od njezina gornjeg lijevog kuta), za scenu preko više ekrana.</summary>
        public Rectangle? Main;
        public bool HasContent => Media != null || Gif != null || Scene != null;
        public WM.ScaleTransform Scale;
        public WM.TranslateTransform Shift;
        public bool Failed;
    }

    private static string Key(WallpaperSettings c)
    {
        var sb = new StringBuilder();
        sb.Append(c.Layout).Append('|').Append(c.Embed).Append('|');
        if (IsScene(c)) sb.Append("scena:").Append(c.Scene).Append('|').Append(c.SceneFps).Append('|').Append(c.SceneQuality).Append('|').Append(c.SceneResolution).Append('|').Append(c.SceneRender).Append(c.SceneMainScreen ? "|glavni" : "").Append('|');
        else sb.Append(c.Video).Append('|');
        foreach (var s in Screen.AllScreens.OrderBy(x => x.DeviceName))
        {
            sb.Append(s.DeviceName).Append('@').Append(s.Bounds).Append(';');
            if (c.Layout == "each" && !IsScene(c))
            {
                c.ScreenVideos.TryGetValue(s.DeviceName, out var v);
                sb.Append(v).Append(c.OffScreens.Contains(s.DeviceName) ? "-off" : "").Append(';');
            }
        }
        return sb.ToString();
    }

    private static bool IsScene(WallpaperSettings c) => c.Source == "scene";
    internal static bool IsGif(string path) => path != null && path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);

    private void Rebuild()
    {
        if (_disposed) return;
        var c = Cfg;
        if (!c.Enabled) { Teardown(); return; }
        string key = Key(c);
        bool parentOk = _parent != IntPtr.Zero && IsWindow(_parent) && _surfaces.All(s => s.Top == IntPtr.Zero || GetParent(s.Top) == _parent);
        if (key == _builtKey && parentOk && _surfaces.Count > 0)
        {
            ApplyLayout();
            UpdateColors(true);
            EnsureHueAnalysis();
            return;
        }
        Teardown(keepTimers: true);

        if (IsScene(c))
        {
            if (Scenes.SceneCatalog.All.All(x => x.Id != c.Scene))
            {
                LastError = L.T("Odaberi scenu.");
                Running = false;
                RaiseChanged();
                return;
            }
        }
        else if (string.IsNullOrWhiteSpace(c.Video) || !File.Exists(c.Video))
        {
            LastError = string.IsNullOrWhiteSpace(c.Video) ? L.T("Odaberi video.") : L.F("Video ne postoji: {0}", c.Video);
            Running = false;
            RaiseChanged();
            return;
        }

        _parent = DesktopHost.Find(c.Embed, out _embedUsed, out var insertAfter);
        _insertAfter = insertAfter;
        if (_parent == IntPtr.Zero)
        {
            LastError = L.T("Radna površina nije pronađena (Explorer ne radi?). Pokušavam ponovno.");
            Log.Write("Pozadina: prozor radne površine nije pronađen.");
            Running = false;
            StartTimers();
            RaiseChanged();
            return;
        }

        var screens = Screen.AllScreens;
        if (c.Layout == "each")
        {
            foreach (var s in screens.OrderBy(x => x.Bounds.X).ThenBy(x => x.Bounds.Y))
            {
                if (c.OffScreens.Contains(s.DeviceName)) continue;
                c.ScreenVideos.TryGetValue(s.DeviceName, out var v);
                if (string.IsNullOrWhiteSpace(v) || !File.Exists(v)) v = c.Video;
                if (IsScene(c)) v = null;
                _surfaces.Add(new Surface { Device = s.DeviceName, Bounds = s.Bounds, Video = v });
            }
        }
        else
        {
            var all = screens.Select(s => s.Bounds).Aggregate(Rectangle.Union);
            _surfaces.Add(new Surface { Device = "*", Bounds = all, Video = IsScene(c) ? null : c.Video, Main = MainScreenIn(screens, all, c) });
        }

        string shaderErr = null;
        var shader = IsScene(c) ? null : ColorShaderEffect.LoadShader(out shaderErr);
        ShaderOk = IsScene(c) || shader != null;
        if (shader == null && !IsScene(c)) Log.Write("Pozadina: shader nije preveden, video ide bez korekcija boja – " + shaderErr);

        foreach (var s in _surfaces)
        {
            try { CreateSurface(s, shader, insertAfter); }
            catch (Exception ex)
            {
                s.Failed = true;
                LastError = ex.Message;
                Log.Write($"Pozadina: prozor za {s.Device} nije stvoren – {ex}");
            }
        }
        _builtKey = key;
        Running = _surfaces.Any(s => !s.Failed);
        Screens = c.Layout == "each" ? _surfaces.Count(s => !s.Failed) : screens.Length;
        if (Running) LastError = null;
        Log.Write($"Pozadina: pokrenuta ({_embedUsed}, {(c.Layout == "each" ? "svaki ekran zasebno" : "preko svih ekrana")}, {_surfaces.Count} prozor(a), " +
                  $"ekrani: {string.Join(", ", screens.Select(x => x.DeviceName + " " + x.Bounds))}, shader: {(ShaderOk ? "da" : "ne")}).");
        ApplyLayout();
        _paused = false;
        UpdateColors(true);
        StartTimers();
        EnsureHueAnalysis();
        RaiseChanged();
    }

    /// <summary>
    /// Scena preko svih ekrana: glavni (vodoravni) ekran dobije scenu kao na jednom ekranu, a ostali ekrani njezin produžetak
    /// (uspravni ekran do pune visine, bez crnih traka). Glavni = Windowsov glavni ekran ako je vodoravan, inače najveći vodoravni.
    /// </summary>
    private static Rectangle? MainScreenIn(Screen[] screens, Rectangle all, WallpaperSettings c)
    {
        if (!IsScene(c) || !c.SceneMainScreen || screens.Length < 2) return null;
        var land = screens.Where(x => x.Bounds.Width >= x.Bounds.Height).ToList();
        var m = land.FirstOrDefault(x => x.Primary) ?? land.OrderByDescending(x => x.Bounds.Width * x.Bounds.Height).FirstOrDefault()
                ?? screens.FirstOrDefault(x => x.Primary) ?? screens[0];
        var r = m.Bounds;
        if (r == all) return null;
        return new Rectangle(r.X - all.X, r.Y - all.Y, r.Width, r.Height);
    }

    private void CreateSurface(Surface s, WE.PixelShader shader, IntPtr insertAfter)
    {
        var pt = new POINT { X = s.Bounds.X, Y = s.Bounds.Y };
        ScreenToClient(_parent, ref pt);
        bool layer = _embedUsed == "progman";
        if (layer)
        {
            // Windows 11 24H2: Progman nema svoju sliku prozora (WS_EX_NOREDIRECTIONBITMAP), pa se obično dijete ne vidi.
            // Sloj (WS_EX_LAYERED + puna neprozirnost) ima vlastitu površinu; WPF crta u njegovo dijete.
            s.Host = new HostWindow(_parent, pt.X, pt.Y, s.Bounds.Width, s.Bounds.Height);
        }
        var p = new WI.HwndSourceParameters("SVITAC pozadina")
        {
            ParentWindow = layer ? s.Host.Handle : _parent,
            WindowStyle = WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN | WS_DISABLED,
            ExtendedWindowStyle = WS_EX_NOACTIVATE,
        };
        p.PositionX = layer ? 0 : pt.X;
        p.PositionY = layer ? 0 : pt.Y;
        p.Width = s.Bounds.Width;
        p.Height = s.Bounds.Height;
        s.Source = new WI.HwndSource(p) { SizeToContent = W.SizeToContent.Manual };

        s.Scale = new WM.ScaleTransform(1, 1);
        s.Shift = new WM.TranslateTransform(0, 0);
        var tg = new WM.TransformGroup();
        tg.Children.Add(s.Scale);
        tg.Children.Add(s.Shift);

        if (IsScene(Cfg))
        {
            var c = Cfg;
            var sroot = new WC.Grid { Background = WM.Brushes.Black, ClipToBounds = true };
            s.Source.RootVisual = sroot;
            PlaceWindows(s, pt, layer, insertAfter);
            string mode = c.SceneRender == "wpf" ? "wpf" : "swapchain";
            var sp = new ScenePlayer(c.Scene, s.Device, s.Bounds.Width, s.Bounds.Height, c.SceneFps, c.SceneQuality, _dispatcher, s.Main, c.SceneResolution);
            try { sp.Start(s.Source.Handle, sroot, mode); }
            catch (Exception ex) when (mode == "swapchain")
            {
                Log.Write("Pozadina: izravni prikaz scene nije uspio, prelazim na kompatibilni – " + ex.Message);
                sp.Dispose();
                sp = new ScenePlayer(c.Scene, s.Device, s.Bounds.Width, s.Bounds.Height, c.SceneFps, c.SceneQuality, _dispatcher, s.Main, c.SceneResolution);
                sp.Start(s.Source.Handle, sroot, "wpf");
            }
            s.Scene = sp;
            return;
        }

        if (IsGif(s.Video))
        {
            var gif = new GifPlayer(s.Video, px => HueOf(px, out var hx, out var hy) ? (hx, hy) : ((double x, double y)?)null);
            gif.Image.HorizontalAlignment = W.HorizontalAlignment.Center;
            gif.Image.VerticalAlignment = W.VerticalAlignment.Center;
            gif.Image.RenderTransformOrigin = new W.Point(0.5, 0.5);
            gif.Image.RenderTransform = tg;
            s.Gif = gif;
            var gholder = new WC.Border { Child = gif.Image, ClipToBounds = true };
            if (shader != null)
            {
                s.Effect = new ColorShaderEffect(shader);
                gholder.Effect = s.Effect;
            }
            var groot = new WC.Grid { Background = WM.Brushes.Black, ClipToBounds = true };
            groot.Children.Add(gholder);
            s.Source.RootVisual = groot;
            PlaceWindows(s, pt, layer, insertAfter);
            Log.Write($"Pozadina: GIF otvoren na {s.Device} – {gif.Width}×{gif.Height}, {gif.FrameCount} okvira, {gif.Duration:0.0} s, {Path.GetFileName(s.Video)}.");
            gif.Play();
            return;
        }

        WC.MediaElement NewMedia() => new WC.MediaElement
        {
            LoadedBehavior = WC.MediaState.Manual,
            UnloadedBehavior = WC.MediaState.Manual,
            ScrubbingEnabled = true,
            IsMuted = true,
            Volume = 0,
            HorizontalAlignment = W.HorizontalAlignment.Center,
            VerticalAlignment = W.VerticalAlignment.Center,
            RenderTransformOrigin = new W.Point(0.5, 0.5),
            RenderTransform = tg,
            Source = new Uri(s.Video, UriKind.Absolute)
        };
        var media = s.Media = NewMedia();
        var spare = s.Spare = NewMedia();
        WC.Panel.SetZIndex(media, 1);
        WC.Panel.SetZIndex(spare, 0);
        foreach (var m in new[] { media, spare })
        {
            var me = m;
            me.MediaEnded += (_, _) => { if (s.Media == me) LoopSurface(s); };
            me.MediaFailed += (_, e) =>
            {
                if (me == s.Spare) { s.SpareReady = false; s.Spare = null; Log.Write("Pozadina: drugi primjerak videa se ne može otvoriti, petlja ide premotavanjem – " + e.ErrorException?.Message); return; }
                LastError = L.F("Video se ne može pustiti: {0}", e.ErrorException?.Message);
                Log.Write($"Pozadina: video se ne može pustiti ({s.Video}) – {e.ErrorException}");
                RaiseChanged();
            };
        }
        media.MediaOpened += (_, _) =>
        {
            Log.Write($"Pozadina: video otvoren na {s.Device} – {media.NaturalVideoWidth}×{media.NaturalVideoHeight}, {Path.GetFileName(s.Video)}.");
        };
        spare.MediaOpened += (_, _) => s.SpareReady = true;

        var stack = new WC.Grid();
        stack.Children.Add(spare);
        stack.Children.Add(media);
        var holder = new WC.Border { Child = stack, ClipToBounds = true };
        if (shader != null)
        {
            s.Effect = new ColorShaderEffect(shader);
            holder.Effect = s.Effect;
        }
        var root = new WC.Grid { Background = WM.Brushes.Black, ClipToBounds = true };
        root.Children.Add(holder);
        s.Source.RootVisual = root;
        PlaceWindows(s, pt, layer, insertAfter);
        media.Play();
        spare.Pause();   // otvori i pokaži prvi okvir, čeka kraj petlje
    }

    /// <summary>Smjesti prozor pozadine (i sloj na 24H2) odmah ispod ikona radne površine.</summary>
    private void PlaceWindows(Surface s, POINT pt, bool layer, IntPtr insertAfter)
    {
        IntPtr h = s.Source.Handle;
        if (layer)
        {
            SetWindowPos(h, IntPtr.Zero, 0, 0, s.Bounds.Width, s.Bounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOZORDER);
            // odmah ispod ikona (SHELLDLL_DefView), iznad Explorerove slike (WorkerW)
            SetWindowPos(s.Host.Handle, insertAfter != IntPtr.Zero ? insertAfter : HWND_BOTTOM, pt.X, pt.Y, s.Bounds.Width, s.Bounds.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
        else
            SetWindowPos(h, insertAfter != IntPtr.Zero ? insertAfter : HWND_BOTTOM, pt.X, pt.Y, s.Bounds.Width, s.Bounds.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);
        IntPtr top = s.Top;
        GetWindowRect(top, out var wr);
        Log.Write($"Pozadina: prozor {s.Device} 0x{top.ToInt64():X} (ex 0x{GetWindowLongPtr(top, GWL_EXSTYLE).ToInt64():X}) u 0x{_parent.ToInt64():X} na " +
                  $"{wr.Left},{wr.Top}–{wr.Right},{wr.Bottom}, vidljiv: {(IsWindowVisible(top) ? "da" : "ne")}, ispod ikona: {(insertAfter == IntPtr.Zero ? "—" : GetWindow(insertAfter, GW_HWNDNEXT) == top ? "da" : "ne")}.");
    }

    /// <summary>
    /// Kraj videa: umjesto premotavanja (koje na trenutak zatitra/pocrni) preuzima drugi primjerak
    /// koji već stoji na prvom okviru; stari se u miru premota na početak za sljedeći krug.
    /// </summary>
    private void LoopSurface(Surface s)
    {
        var old = s.Media;
        var next = s.Spare;
        if (old == null) return;
        s.Loops++;
        if (next == null || !s.SpareReady)
        {
            if (s.Loops <= 3) Log.Write($"Pozadina: petlja {s.Device} premotavanjem (drugi primjerak nije spreman).");
            old.Position = TimeSpan.Zero;
            if (!s.PauseFlag) old.Play();
            return;
        }
        if (!s.PauseFlag) next.Play();
        WC.Panel.SetZIndex(next, 1);
        WC.Panel.SetZIndex(old, 0);
        s.Media = next;
        s.Spare = old;
        old.Pause();
        old.Position = TimeSpan.Zero;
        if (s.Loops <= 3) Log.Write($"Pozadina: petlja {s.Device} – preuzeo drugi primjerak videa.");
    }

    /// <summary>Zamjena malo prije samog kraja (MediaEnded zna kasniti), provjerava se svakih 33 ms.</summary>
    private void CheckLoops()
    {
        foreach (var s in _surfaces)
        {
            var m = s.Media;
            if (m == null || s.PauseFlag || !s.SpareReady || !m.NaturalDuration.HasTimeSpan) continue;
            var d = m.NaturalDuration.TimeSpan;
            if (d.TotalSeconds < 1) continue;
            if (m.Position >= d - TimeSpan.FromMilliseconds(50)) LoopSurface(s);
        }
    }

    /// <summary>Način prikaza videa u prozoru (rastegni, popuni, cijeli, ručno).</summary>
    private void ApplyLayout()
    {
        var c = Cfg;
        foreach (var s in _surfaces)
        {
            if (s.Media == null && s.Gif == null) continue;
            var st = c.Fit switch
            {
                "stretch" => WM.Stretch.Fill,
                "fit" => WM.Stretch.Uniform,
                _ => WM.Stretch.UniformToFill
            };
            if (s.Media != null) s.Media.Stretch = st;
            if (s.Spare != null) s.Spare.Stretch = st;
            if (s.Gif != null) s.Gif.Image.Stretch = st;
            bool manual = c.Fit == "manual";
            double z = manual ? Math.Clamp(c.Zoom, 100, 400) / 100.0 : 1;
            s.Scale.ScaleX = z;
            s.Scale.ScaleY = z;
            var root = s.Source?.RootVisual as W.FrameworkElement;
            double w = root?.ActualWidth > 0 ? root.ActualWidth : s.Bounds.Width;
            double hh = root?.ActualHeight > 0 ? root.ActualHeight : s.Bounds.Height;
            s.Shift.X = manual ? Math.Clamp(c.OffsetX, -100, 100) / 100.0 * w / 2 : 0;
            s.Shift.Y = manual ? Math.Clamp(c.OffsetY, -100, 100) / 100.0 * hh / 2 : 0;
        }
    }

    private void StartTimers()
    {
        if (_colorTimer == null)
        {
            _colorTimer = new WT.DispatcherTimer(WT.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _colorTimer.Tick += (_, _) => { CheckLoops(); UpdateColors(false); };
            _watchTimer = new WT.DispatcherTimer(WT.DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _watchTimer.Tick += (_, _) => Watch();
        }
        _colorTimer.Start();
        _watchTimer.Start();
        if (!_displayEventHooked)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            _displayEventHooked = true;
        }
    }

    private void OnDisplayChanged(object sender, EventArgs e)
    {
        // raspored ili rezolucija ekrana se promijenila: složi prozore iznova
        Post(() => { _builtKey = ""; Rebuild(); });
    }

    private void Teardown() => Teardown(false);

    private void Teardown(bool keepTimers)
    {
        bool had = _surfaces.Count > 0;
        foreach (var s in _surfaces)
        {
            try
            {
                s.Media?.Stop();
                s.Media?.Close();
                s.Spare?.Stop();
                s.Spare?.Close();
                s.Gif?.Stop();
                s.Scene?.Dispose();
                s.Source?.Dispose();
                s.Host?.DestroyHandle();
            }
            catch (Exception ex)
            {
                Log.Write("Pozadina: zatvaranje prozora – " + ex.Message);
            }
        }
        _surfaces.Clear();
        _builtKey = "";
        if (!keepTimers)
        {
            _colorTimer?.Stop();
            _watchTimer?.Stop();
            lock (_hueLock) { _hueVideo = null; _hueX = _hueY = null; }
            Interlocked.Increment(ref _hueGen);   // prekida očitavanje u tijeku
            if (_displayEventHooked)
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
                _displayEventHooked = false;
            }
        }
        if (had)
        {
            DesktopHost.RefreshWallpaper();
            Log.Write("Pozadina: ugašena, vraćena slika radne površine.");
        }
        Running = false;
        Screens = 0;
        RaiseChanged();
    }

    // ------------------------------------------------------------------ nadzor (Explorer, cijeli zaslon)

    private void Watch()
    {
        var c = Cfg;
        if (!c.Enabled) return;
        // Explorer se ponovno pokrenuo ili je nestao prozor: izgradi iznova
        if (_parent == IntPtr.Zero || !IsWindow(_parent) || _surfaces.Any(s => s.Top != IntPtr.Zero && GetParent(s.Top) != _parent))
        {
            Log.Write("Pozadina: radna površina se promijenila (Explorer ponovno pokrenut?) – ponovno ugrađujem.");
            _builtKey = "";
            Rebuild();
            return;
        }
        // Explorer zna prerasporediti prozore: sloj mora ostati odmah ispod ikona
        if (_embedUsed == "progman" && _insertAfter != IntPtr.Zero && IsWindow(_insertAfter))
            foreach (var s in _surfaces.Where(x => x.Host != null))
                if (GetWindow(_insertAfter, GW_HWNDNEXT) != s.Host.Handle && _surfaces.Count(x => x.Host != null) == 1)
                    SetWindowPos(s.Host.Handle, _insertAfter, 0, 0, 0, 0, SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE);
        bool dark = c.PauseWhenDark && _engine.LightsOff;
        var covered = c.PauseFullscreen || c.PauseMaximized ? CoveredScreens(c.PauseMaximized) : new HashSet<string>();
        bool anyChange = false;
        foreach (var s in _surfaces)
        {
            if (!s.HasContent) continue;
            bool pause = dark || (s.Device == "*" ? covered.Count > 0 : covered.Contains(s.Device));
            if (pause == s.PauseFlag) continue;
            s.PauseFlag = pause;
            if (s.Media != null) { if (pause) s.Media.Pause(); else s.Media.Play(); }
            if (s.Gif != null) { if (pause) s.Gif.Pause(); else s.Gif.Play(); }
            if (s.Scene != null) s.Scene.Paused = pause;
            anyChange = true;
        }
        bool p = _surfaces.Count > 0 && _surfaces.All(s => !s.HasContent || s.PauseFlag);
        if (p != _paused || anyChange)
        {
            if (p != _paused) Log.Write(p ? "Pozadina: pauza (" + (dark ? "rasvjeta ugašena" : "aplikacija preko cijelog zaslona") + ")." : "Pozadina: nastavlja.");
            _paused = p;
            RaiseChanged();
        }
    }

    /// <summary>Ekrani (DeviceName) koje prekriva prozor u prvom planu preko cijelog zaslona (ili maksimiziran).</summary>
    private static HashSet<string> CoveredScreens(bool maximizedToo)
    {
        var set = new HashSet<string>();
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !IsWindowVisible(fg) || IsIconic(fg)) return set;
        string cls = ClassOf(fg);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "SHELLDLL_DefView") return set;
        if (!GetWindowRect(fg, out var r)) return set;
        IntPtr mon = MonitorFromWindow(fg, 2 /* MONITOR_DEFAULTTONEAREST */);
        var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        if (!GetMonitorInfo(mon, ref mi)) return set;
        var m = mi.rcMonitor;
        bool full = r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
        if (full || (maximizedToo && IsZoomed(fg))) set.Add(mi.szDevice);
        return set;
    }

    private static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(128);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    // ------------------------------------------------------------------ boje

    private static double AngleDiff(double a, double b)
    {
        double d = (a - b) % 360;
        if (d > 180) d -= 360;
        if (d < -180) d += 360;
        return d;
    }

    private void UpdateColors(bool snap)
    {
        if (_surfaces.Count == 0) return;
        var c = Cfg;
        var now = DateTime.UtcNow;
        double dt = Math.Clamp((now - _lastColor).TotalSeconds, 0, 1);
        _lastColor = now;
        double k = snap ? 1 : 1 - Math.Exp(-dt / 0.25);

        var mood = _engine.Mood;
        double f = c.Follow && mood.Valid ? Math.Clamp(c.FollowStrength, 0, 100) / 100.0 : 0;

        // ciljevi
        double satT = 1, briT = 1, conT = 1;
        if (f > 0)
        {
            if (c.FollowSaturation)
            {
                double q = mood.Saturation * (0.4 + 0.6 * mood.Coherence);
                satT = 1 + f * (0.35 + 1.0 * Math.Clamp(q, 0, 1) - 1);
            }
            if (c.FollowBrightness)
            {
                double v = 0.25 + 0.75 * Math.Sqrt(Math.Clamp(mood.Value * 1.25, 0, 1));
                briT = 1 + f * (v - 1);
            }
            if (c.FollowContrast)
                conT = 1 + f * (0.85 + 1.2 * Math.Min(0.4, mood.Spread) - 1);
        }
        // nijansa: zaglađuje se kao vektor, da prijelaz preko 0°/360° ne skače
        double effHue = mood.Valid ? mood.Hue : 0;
        double hxT = Math.Cos(effHue * Math.PI / 180), hyT = Math.Sin(effHue * Math.PI / 180);
        _hx += (hxT - _hx) * k;
        _hy += (hyT - _hy) * k;
        _sat += (satT - _sat) * k;
        _bri += (briT - _bri) * k;
        _con += (conT - _con) * k;
        var dom = mood.Valid ? mood.Dominant : Color.White;
        _tr += (dom.R / 255.0 - _tr) * k;
        _tg += (dom.G / 255.0 - _tg) * k;
        _tb += (dom.B / 255.0 - _tb) * k;

        if (c.AutoVideoHue && c.Follow && c.FollowHue) TrackVideoHue(now, dt, snap);

        var scn = _surfaces.FirstOrDefault(x => x.Scene != null)?.Scene;
        if (scn != null) DetectedVideoHue = scn.BaseHue;
        double hueShift = Math.Clamp(c.Hue, -180, 180);
        if (f > 0 && c.FollowHue && mood.Coherence > 0.05)
        {
            double videoHue = scn != null ? (c.AutoVideoHue ? scn.BaseHue : c.VideoHue)
                : c.AutoVideoHue && _videoHueKnown ? Math.Atan2(_vhy, _vhx) * 180 / Math.PI : c.VideoHue;
            double smoothedEff = Math.Atan2(_hy, _hx) * 180 / Math.PI;
            hueShift += f * AngleDiff(smoothedEff, videoHue);
        }
        CurrentHueShift = hueShift;
        CurrentTint = Color.FromArgb((int)Math.Round(Math.Clamp(_tr, 0, 1) * 255), (int)Math.Round(Math.Clamp(_tg, 0, 1) * 255), (int)Math.Round(Math.Clamp(_tb, 0, 1) * 255));

        var m = ColorMatrix.Build(hueShift,
            Math.Clamp(c.Saturation, 0, 200) / 100.0 * _sat,
            Math.Clamp(c.Brightness, 0, 200) / 100.0 * _bri,
            Math.Clamp(c.Contrast, 0, 200) / 100.0 * _con);
        double tint = Math.Clamp(c.Tint, 0, 100) / 100.0;
        float bass = _engine.Bass;
        foreach (var s in _surfaces)
        {
            s.Effect?.Set(m, _tr, _tg, _tb, tint);
            if (s.Scene != null)
            {
                s.Scene.SetColors(m, _tr, _tg, _tb, tint, bass);
                s.Scene.Speed = Math.Clamp(c.SceneSpeed, 25, 300) / 100f;
                s.Scene.Shift = Math.Clamp(c.SceneShift, -100, 100);
                s.Scene.Zoom = Math.Clamp(c.SceneZoom, 25, 200) / 100f;
                var opts = s.Scene.Options;
                if (opts.Length > 0)
                {
                    var a = new float[opts.Length];
                    for (int i = 0; i < a.Length; i++)
                    {
                        var o = opts[i];
                        int val = c.SceneOptions != null && c.SceneOptions.TryGetValue(c.Scene + "." + o.Key, out var v) ? v : o.Default;
                        a[i] = Math.Clamp(val, o.Min, o.Max) / 100f;
                    }
                    s.Scene.Opt = a;
                }
            }
        }
    }

    /// <summary>
    /// Glavna nijansa videa računa se JEDNOM po videu, na zasebnoj niti s vlastitim MediaPlayerom:
    /// okviri jednoliko po cijelom trajanju, umanjeni na 48×27. Prije (do 2.20.1) se svakih 1,5 s
    /// RenderTargetBitmapom (softverski) crtao okvir vidljivog videa na niti pozadine, i to je
    /// svaki put na trenutak zaustavilo sliku.
    /// </summary>
    private void EnsureHueAnalysis()
    {
        var c = Cfg;
        if (!c.AutoVideoHue || !(c.Follow && c.FollowHue)) return;
        var s = _surfaces.FirstOrDefault(x => x.Media != null && !x.Failed);
        var g = _surfaces.FirstOrDefault(x => x.Gif != null && !x.Failed);
        if (s == null && g != null)
        {
            // GIF: nijanse okvira izračunate su pri učitavanju
            lock (_hueLock)
            {
                if (_hueVideo == g.Video) return;
                _hueVideo = g.Video;
                _hueX = g.Gif.HueX; _hueY = g.Gif.HueY; _hueDur = g.Gif.Duration;
                if (_hueX.All(double.IsNaN)) _hueX = _hueY = null;
                ++_hueGen;
            }
            _hueTx = double.NaN;
            return;
        }
        if (s == null) return;
        int gen;
        lock (_hueLock)
        {
            if (_hueVideo == s.Video) return;
            _hueVideo = s.Video;
            _hueX = _hueY = null;
            gen = ++_hueGen;
        }
        _hueTx = double.NaN;
        string video = s.Video;
        var t = new Thread(() => AnalyzeVideoHue(video, gen))
        {
            IsBackground = true,
            Name = "Nijansa videa",
            Priority = ThreadPriority.BelowNormal
        };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    private bool HueCancelled(int gen) => Volatile.Read(ref _hueGen) != gen || _disposed;

    private void AnalyzeVideoHue(string video, int gen)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        WM.MediaPlayer player = null;
        try
        {
            player = new WM.MediaPlayer { ScrubbingEnabled = true, IsMuted = true, Volume = 0 };
            bool opened = false, failed = false;
            player.MediaOpened += (_, _) => opened = true;
            player.MediaFailed += (_, _) => failed = true;
            player.Open(new Uri(video, UriKind.Absolute));
            Pump(() => opened || failed || HueCancelled(gen), 15000);
            if (HueCancelled(gen)) return;
            if (!opened)
            {
                Log.Write("Pozadina: boja videa se ne može očitati (video se nije otvorio za analizu).");
                return;
            }
            double dur = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : 0;
            // okvir otprilike svake 2 s, od 4 do 90 okvira
            int n = dur > 0 ? (int)Math.Clamp(Math.Ceiling(dur / 2), 4, 90) : 1;
            player.Pause();
            const int w = 48, h = 27;
            var rtb = new WM.Imaging.RenderTargetBitmap(w, h, 96, 96, WM.PixelFormats.Pbgra32);
            var px = new byte[w * h * 4];
            var xs = new double[n];
            var ys = new double[n];
            int valid = 0;
            for (int i = 0; i < n; i++)
            {
                if (HueCancelled(gen)) return;
                player.Position = TimeSpan.FromSeconds(dur * (i + 0.5) / n);
                Pump(() => HueCancelled(gen), 300);   // da se okvir nakon premotavanja dekodira
                var dv = new WM.DrawingVisual();
                using (var dc = dv.RenderOpen())
                    dc.DrawVideo(player, new W.Rect(0, 0, w, h));
                rtb.Clear();
                rtb.Render(dv);
                rtb.CopyPixels(px, w * 4, 0);
                if (HueOf(px, out xs[i], out ys[i])) valid++;
                else xs[i] = ys[i] = double.NaN;
            }
            lock (_hueLock)
            {
                if (HueCancelled(gen)) return;
                if (valid > 0) { _hueX = xs; _hueY = ys; _hueDur = dur; }
            }
            Log.Write(valid > 0
                ? $"Pozadina: boja videa očitana iz {valid}/{n} okvira za {sw.Elapsed.TotalSeconds:0.0} s ({Path.GetFileName(video)})."
                : $"Pozadina: video je siv ili crn, koristi se ručna boja videa ({Path.GetFileName(video)}).");
        }
        catch (Exception ex)
        {
            Log.Write("Pozadina: boja videa se ne može očitati – " + ex.Message);
        }
        finally
        {
            try { player?.Close(); } catch { }
            try { WT.Dispatcher.CurrentDispatcher.InvokeShutdown(); } catch { }
        }
    }

    /// <summary>Pusti poruke ove niti dok uvjet ne bude ispunjen ili ne istekne vrijeme.</summary>
    private static void Pump(Func<bool> done, int ms)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var d = WT.Dispatcher.CurrentDispatcher;
        while (!done() && sw.ElapsedMilliseconds < ms)
        {
            var frame = new WT.DispatcherFrame();
            var t = new WT.DispatcherTimer(TimeSpan.FromMilliseconds(20), WT.DispatcherPriority.Background,
                (_, _) => frame.Continue = false, d);
            WT.Dispatcher.PushFrame(frame);
            t.Stop();
        }
    }

    /// <summary>Glavna nijansa umanjene slike (jedinični vektor); false ako je slika siva ili crna.</summary>
    private static bool HueOf(byte[] px, out double x, out double y)
    {
        double sx = 0, sy = 0, sw = 0;
        for (int i = 0; i < px.Length; i += 4)
        {
            double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            if (max <= min) continue;
            double hue = max == r ? (g - b) / (max - min) : max == g ? 2 + (b - r) / (max - min) : 4 + (r - g) / (max - min);
            hue *= Math.PI / 3;
            double wgt = (max - min) * max;
            sx += Math.Cos(hue) * wgt;
            sy += Math.Sin(hue) * wgt;
            sw += wgt;
        }
        x = y = 0;
        if (sw < 2) return false;
        double len = Math.Sqrt(sx * sx + sy * sy);
        if (len < 1e-6) return false;
        x = sx / len;
        y = sy / len;
        return true;
    }

    /// <summary>Nijansa videa na trenutnom mjestu (iz izračunate tablice), polako zaglađena.</summary>
    private void TrackVideoHue(DateTime now, double dt, bool snap)
    {
        if ((now - _lastHueLookup).TotalMilliseconds >= 250 || snap)
        {
            _lastHueLookup = now;
            double[] xs, ys;
            double dur;
            lock (_hueLock) { xs = _hueX; ys = _hueY; dur = _hueDur; }
            var s = _surfaces.FirstOrDefault(x => (x.Media != null || x.Gif != null) && !x.Failed);
            if (xs != null && s != null)
            {
                int n = xs.Length;
                double fi = 0;
                double pos = s.Media != null ? s.Media.Position.TotalSeconds : s.Gif.Position;
                if (n > 1 && dur > 0) fi = pos / dur * n - 0.5;
                int i0 = (int)Math.Floor(fi);
                double t = fi - i0;
                i0 = ((i0 % n) + n) % n;
                int i1 = (i0 + 1) % n;
                double x, y;
                if (double.IsNaN(xs[i0]) && double.IsNaN(xs[i1])) x = y = double.NaN;
                else if (double.IsNaN(xs[i0])) { x = xs[i1]; y = ys[i1]; }
                else if (double.IsNaN(xs[i1])) { x = xs[i0]; y = ys[i0]; }
                else { x = xs[i0] + (xs[i1] - xs[i0]) * t; y = ys[i0] + (ys[i1] - ys[i0]) * t; }
                if (!double.IsNaN(x))
                {
                    double len = Math.Sqrt(x * x + y * y);
                    if (len > 1e-6) { _hueTx = x / len; _hueTy = y / len; }
                }
            }
        }
        if (double.IsNaN(_hueTx)) return;
        if (!_videoHueKnown || snap) { _vhx = _hueTx; _vhy = _hueTy; _videoHueKnown = true; }
        else
        {
            double kv = 1 - Math.Exp(-dt / 1.5);
            _vhx += (_hueTx - _vhx) * kv;
            _vhy += (_hueTy - _vhy) * kv;
        }
        double deg = Math.Atan2(_vhy, _vhx) * 180 / Math.PI;
        DetectedVideoHue = deg < 0 ? deg + 360 : deg;
    }

    // ------------------------------------------------------------------ gašenje

    public void Dispose()
    {
        if (_disposed) return;
        var d = _dispatcher;
        if (d != null && !d.HasShutdownStarted)
        {
            try { d.Invoke(() => Teardown(false), WT.DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromSeconds(5)); }
            catch (Exception ex) { Log.Write("Pozadina: gašenje – " + ex.Message); }
            try { d.InvokeShutdown(); } catch { }
        }
        _disposed = true;
        _engine.MoodWanted = false;
    }

    // ------------------------------------------------------------------ Win32

    private const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPSIBLINGS = 0x04000000, WS_CLIPCHILDREN = 0x02000000, WS_DISABLED = 0x08000000;
    private const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x00080000;
    private const int GWL_EXSTYLE = -20;
    private const uint LWA_ALPHA = 0x2;
    private const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040, SWP_NOZORDER = 0x0004, SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001;
    private const uint GW_HWNDNEXT = 2;
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor, rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFOEX mi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
}

/// <summary>Prazan sloj (WS_EX_LAYERED, potpuno neproziran) u Progmanu; u njemu je WPF prozor s videom.</summary>
internal sealed class HostWindow : NativeWindow
{
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);

    public HostWindow(IntPtr parent, int x, int y, int w, int h)
    {
        CreateHandle(new CreateParams
        {
            Caption = "SVITAC pozadina (sloj)",
            ClassName = null,
            Parent = parent,
            X = x, Y = y, Width = w, Height = h,
            Style = 0x40000000 /* WS_CHILD */ | 0x10000000 /* WS_VISIBLE */ | 0x04000000 /* WS_CLIPSIBLINGS */ | 0x02000000 /* WS_CLIPCHILDREN */ | 0x08000000 /* WS_DISABLED */,
            ExStyle = 0x00080000 /* WS_EX_LAYERED */ | 0x08000000 /* WS_EX_NOACTIVATE */
        });
        SetLayeredWindowAttributes(Handle, 0, 255, 0x2 /* LWA_ALPHA */);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_ERASEBKGND = 0x0014, WM_NCHITTEST = 0x0084;
        if (m.Msg == WM_ERASEBKGND) { m.Result = new IntPtr(1); return; }
        if (m.Msg == WM_NCHITTEST) { m.Result = new IntPtr(-1); return; }   // HTTRANSPARENT
        base.WndProc(ref m);
    }
}

/// <summary>Traženje prozora iza ikona radne površine (WorkerW / Progman).</summary>
internal static class DesktopHost
{
    /// <summary>
    /// Pronađe roditelja za video pozadinu. Progmanu se pošalje 0x052C, pa Explorer stvori WorkerW iza ikona:
    /// do Windowsa 11 23H2 to je zaseban prozor iza onoga s ikonama (SHELLDLL_DefView), a od 24H2 je dijete Progmana.
    /// </summary>
    public static IntPtr Find(string mode, out string used, out IntPtr insertAfter)
    {
        used = "";
        insertAfter = IntPtr.Zero;
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), 0x0002 /* SMTO_ABORTIFHUNG */, 1000, out _);
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0x0002, 1000, out _);

        IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        IntPtr childWorker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        IntPtr topWorker = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                IntPtr w = FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                if (w != IntPtr.Zero) topWorker = w;
            }
            return true;
        }, IntPtr.Zero);

        Log.Write($"Pozadina: Progman 0x{progman.ToInt64():X} (ex 0x{ExStyle(progman):X}), DefView u Progmanu: {(defView != IntPtr.Zero ? "da" : "ne")}, " +
                  $"WorkerW dijete Progmana: {Hex(childWorker)} (ex 0x{ExStyle(childWorker):X}), WorkerW iza ikona: {Hex(topWorker)}, način: {mode}.");

        if (mode != "progman" && topWorker != IntPtr.Zero)
        {
            // do Windowsa 11 23H2: zaseban WorkerW iza prozora s ikonama
            used = "workerw";
            return topWorker;
        }
        if (mode == "workerw" && childWorker != IntPtr.Zero)
        {
            // ručno odabrano: dijete WorkerW-a u Progmanu (na 24H2 se obično ne vidi)
            used = "workerw-24h2";
            return childWorker;
        }
        // Windows 11 24H2+: sloj u Progmanu, odmah ispod ikona (SHELLDLL_DefView), iznad Explorerove slike (WorkerW)
        used = "progman";
        insertAfter = defView;
        return progman;
    }

    /// <summary>Nakon gašenja pozadine Windows ponovno nacrta svoju sliku radne površine.</summary>
    public static void RefreshWallpaper()
    {
        try
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x0073 /* SPI_GETDESKWALLPAPER */, (uint)sb.Capacity, sb, 0);
            SystemParametersInfo(0x0014 /* SPI_SETDESKWALLPAPER */, 0, sb, 0);
        }
        catch
        {
        }
    }

    private static string Hex(IntPtr h) => h == IntPtr.Zero ? "nema" : "0x" + h.ToInt64().ToString("X");
    private static long ExStyle(IntPtr h) => h == IntPtr.Zero ? 0 : GetWindowLongPtr(h, -20).ToInt64();

    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SystemParametersInfo(uint action, uint param, StringBuilder v, uint flags);
}

/// <summary>Afina matrica boja 3×4 (redovi R, G, B; zadnji stupac je pomak).</summary>
internal readonly struct ColorMatrix
{
    public readonly double[] M;   // 12 vrijednosti, red po red: m0 m1 m2 t
    private ColorMatrix(double[] m) { M = m; }

    private static ColorMatrix Rows(double a, double b, double c, double d, double e, double f, double g, double h, double i) =>
        new(new[] { a, b, c, 0, d, e, f, 0, g, h, i, 0 });

    /// <summary>(A∘B)(x) = A(Bx + tB) + tA</summary>
    private static ColorMatrix Mul(ColorMatrix a, ColorMatrix b)
    {
        var r = new double[12];
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                double s = 0;
                for (int k = 0; k < 3; k++) s += a.M[row * 4 + k] * b.M[k * 4 + col];
                r[row * 4 + col] = s;
            }
            double t = a.M[row * 4 + 3];
            for (int k = 0; k < 3; k++) t += a.M[row * 4 + k] * b.M[k * 4 + 3];
            r[row * 4 + 3] = t;
        }
        return new ColorMatrix(r);
    }

    /// <summary>Okret nijanse oko osi svjetline (kao feColorMatrix hueRotate), zasićenje, svjetlina, kontrast oko sive 0,5.</summary>
    public static ColorMatrix Build(double hueDeg, double saturation, double brightness, double contrast)
    {
        double a = Math.Cos(hueDeg * Math.PI / 180), b = Math.Sin(hueDeg * Math.PI / 180);
        var hue = Rows(
            0.213 + a * 0.787 - b * 0.213, 0.715 - a * 0.715 - b * 0.715, 0.072 - a * 0.072 + b * 0.928,
            0.213 - a * 0.213 + b * 0.143, 0.715 + a * 0.285 + b * 0.140, 0.072 - a * 0.072 - b * 0.283,
            0.213 - a * 0.213 - b * 0.787, 0.715 - a * 0.715 + b * 0.715, 0.072 + a * 0.928 + b * 0.072);
        double s = saturation;
        var sat = Rows(
            0.213 + 0.787 * s, 0.715 - 0.715 * s, 0.072 - 0.072 * s,
            0.213 - 0.213 * s, 0.715 + 0.285 * s, 0.072 - 0.072 * s,
            0.213 - 0.213 * s, 0.715 - 0.715 * s, 0.072 + 0.928 * s);
        var bri = Rows(brightness, 0, 0, 0, brightness, 0, 0, 0, brightness);
        double c = contrast, o = 0.5 - 0.5 * c;
        var con = new ColorMatrix(new[] { c, 0, 0, o, 0, c, 0, o, 0, 0, c, o });
        return Mul(con, Mul(bri, Mul(sat, hue)));
    }
}

/// <summary>WPF pixel shader (GPU): matrica boja + obojenje bojom efekta. HLSL se prevodi pri pokretanju (d3dcompiler_47.dll iz Windowsa).</summary>
internal sealed class ColorShaderEffect : WE.ShaderEffect
{
    private const string Hlsl = @"
sampler2D input : register(s0);
float4 r0 : register(c0);
float4 r1 : register(c1);
float4 r2 : register(c2);
float4 tint : register(c3);
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 c = tex2D(input, uv);
    float a = max(c.a, 0.0001);
    float3 x = c.rgb / a;
    float3 o = saturate(float3(dot(r0.xyz, x) + r0.w, dot(r1.xyz, x) + r1.w, dot(r2.xyz, x) + r2.w));
    float l = dot(o, float3(0.2126, 0.7152, 0.0722));
    float3 lo = 2.0 * l * tint.rgb;
    float3 hi = 1.0 - 2.0 * (1.0 - l) * (1.0 - tint.rgb);
    float3 t = lerp(lo, hi, step(0.5, l));
    o = lerp(o, t, tint.a);
    return float4(o * c.a, c.a);
}";

    private static WE.PixelShader _shader;
    private static string _shaderError;
    private static bool _tried;

    /// <summary>Prevedeni shader (dijeli se među prozorima iste niti) ili null ako prevođenje nije uspjelo.</summary>
    public static WE.PixelShader LoadShader(out string error)
    {
        if (!_tried)
        {
            _tried = true;
            try
            {
                byte[] code = ShaderCompiler.Compile(Hlsl, "main", "ps_2_0");
                var ps = new WE.PixelShader();
                ps.SetStreamSource(new MemoryStream(code));
                _shader = ps;
            }
            catch (Exception ex)
            {
                _shaderError = ex.Message;
            }
        }
        error = _shaderError;
        return _shader;
    }

    public static readonly W.DependencyProperty InputProperty =
        RegisterPixelShaderSamplerProperty("Input", typeof(ColorShaderEffect), 0);
    public static readonly W.DependencyProperty Row0Property = Reg("Row0", 0, new M3.Point4D(1, 0, 0, 0));
    public static readonly W.DependencyProperty Row1Property = Reg("Row1", 1, new M3.Point4D(0, 1, 0, 0));
    public static readonly W.DependencyProperty Row2Property = Reg("Row2", 2, new M3.Point4D(0, 0, 1, 0));
    public static readonly W.DependencyProperty TintProperty = Reg("Tint", 3, new M3.Point4D(1, 1, 1, 0));

    private static W.DependencyProperty Reg(string name, int reg, M3.Point4D def) =>
        W.DependencyProperty.Register(name, typeof(M3.Point4D), typeof(ColorShaderEffect),
            new W.UIPropertyMetadata(def, PixelShaderConstantCallback(reg)));

    public ColorShaderEffect(WE.PixelShader shader)
    {
        PixelShader = shader;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(Row0Property);
        UpdateShaderValue(Row1Property);
        UpdateShaderValue(Row2Property);
        UpdateShaderValue(TintProperty);
    }

    public WM.Brush Input
    {
        get => (WM.Brush)GetValue(InputProperty);
        set => SetValue(InputProperty, value);
    }

    private static bool Near(M3.Point4D a, M3.Point4D b) =>
        Math.Abs(a.X - b.X) < 0.002 && Math.Abs(a.Y - b.Y) < 0.002 && Math.Abs(a.Z - b.Z) < 0.002 && Math.Abs(a.W - b.W) < 0.002;

    private void SetIfChanged(W.DependencyProperty p, M3.Point4D v)
    {
        if (!Near((M3.Point4D)GetValue(p), v)) SetValue(p, v);
    }

    public void Set(ColorMatrix m, double tr, double tg, double tb, double tint)
    {
        var a = m.M;
        SetIfChanged(Row0Property, new M3.Point4D(a[0], a[1], a[2], a[3]));
        SetIfChanged(Row1Property, new M3.Point4D(a[4], a[5], a[6], a[7]));
        SetIfChanged(Row2Property, new M3.Point4D(a[8], a[9], a[10], a[11]));
        SetIfChanged(TintProperty, new M3.Point4D(tr, tg, tb, tint));
    }
}

/// <summary>Prevođenje HLSL-a preko d3dcompiler_47.dll (dio Windowsa 10 i 11).</summary>
internal static class ShaderCompiler
{
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ID3DBlob
    {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] IntPtr GetBufferSize();
    }

    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(
        [MarshalAs(UnmanagedType.LPStr)] string src, IntPtr srcLen,
        [MarshalAs(UnmanagedType.LPStr)] string sourceName, IntPtr defines, IntPtr include,
        [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags1, uint flags2, out ID3DBlob code, out ID3DBlob errors);

    public static byte[] Compile(string hlsl, string entry, string target)
    {
        int hr = D3DCompile(hlsl, new IntPtr(Encoding.ASCII.GetByteCount(hlsl)), "svitac", IntPtr.Zero, IntPtr.Zero, entry, target,
            1u << 15 /* D3DCOMPILE_OPTIMIZATION_LEVEL3 */, 0, out var code, out var errors);
        try
        {
            if (hr < 0 || code == null)
            {
                string msg = errors != null ? Marshal.PtrToStringAnsi(errors.GetBufferPointer(), (int)errors.GetBufferSize()) : "";
                throw new InvalidOperationException($"D3DCompile 0x{hr:X8}: {msg}");
            }
            var bytes = new byte[(int)code.GetBufferSize()];
            Marshal.Copy(code.GetBufferPointer(), bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            if (code != null) Marshal.ReleaseComObject(code);
            if (errors != null) Marshal.ReleaseComObject(errors);
        }
    }
}

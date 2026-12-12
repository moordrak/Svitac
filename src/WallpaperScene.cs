using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Svitac.Scenes;
using Vortice.Direct3D11;
using Vortice.DXGI;
using W = System.Windows;
using WC = System.Windows.Controls;
using WM = System.Windows.Media;
using WMI = System.Windows.Media.Imaging;
using WT = System.Windows.Threading;

namespace Svitac;

/// <summary>
/// Generirana 3D scena kao pozadina: crta je grafička kartica (Direct3D 11) na zasebnoj niti.
/// "swapchain": vlastiti prozor-dijete unutar prozora pozadine i DXGI swap chain (izravno, najbrže).
/// "wpf" (kompatibilno): okvir se kopira u WPF sliku – sporije, ali radi i gdje izravni prikaz ostane nevidljiv.
/// </summary>
internal sealed class ScenePlayer : IDisposable
{
    private readonly string _sceneId;
    private readonly string _device;
    private readonly int _w, _h;          // veličina prikaza (pikseli zaslona)
    private readonly int _rw, _rh;        // veličina crtanja (kvaliteta)
    private readonly int _fps;
    private readonly RectangleF? _main;   // glavni ekran u pikselima crtanja (pozadina preko više ekrana)
    private readonly WT.Dispatcher _ui;
    private ChildWindow _child;
    private WC.Image _image;
    private WMI.WriteableBitmap _bitmap;
    private Thread _thread;
    private volatile bool _stop, _paused;
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _colLock = new();
    private SceneColors _colors = SceneColors.Identity;
    private volatile float _bass;
    /// <summary>Brzina scene (1 = normalno), pomak slike lijevo–desno u % pola širine (-100..100) i veličina (1 = normalno).</summary>
    public volatile float Speed = 1, Shift, Zoom = 1;
    private int _pendingUi;

    public string Mode { get; private set; }
    public float BaseHue { get; }
    public SceneOption[] Options { get; }
    /// <summary>Vrijednosti klizača scene (1 = 100 %), null = zadano.</summary>
    public volatile float[] Opt;
    public bool Failed { get; private set; }

    /// <param name="main">Glavni ekran unutar površine (pikseli zaslona, od gornjeg lijevog kuta površine); scena se
    /// smjesti na njega, a ostali ekrani dobiju produžetak scene. Null = scena prema cijeloj površini.</param>
    /// <param name="resolution">Razlučivost 3D rendera: visina glavnog ekrana (ili cijele površine) u pikselima crtanja
    /// (1080, 1440, 2160); 0 = prema zaslonu umanjeno za <paramref name="quality"/> %. Slika se rasteže na ekran.</param>
    public ScenePlayer(string sceneId, string device, int w, int h, int fps, int quality, WT.Dispatcher ui, Rectangle? main = null, int resolution = 0)
    {
        _sceneId = sceneId;
        _device = device;
        _w = Math.Max(1, w); _h = Math.Max(1, h);
        double q = Math.Clamp(quality, 25, 100) / 100.0;
        if (resolution > 0)
        {
            int refH = main is { Height: > 0 } mh ? mh.Height : _h;
            q = Math.Clamp(resolution / (double)refH, 0.25, 2.0);
        }
        // najveća tekstura u D3D11 je 16384 piksela
        q = Math.Min(q, Math.Min(16384.0 / _w, 16384.0 / _h));
        _rw = Math.Max(16, (int)Math.Round(_w * q));
        _rh = Math.Max(16, (int)Math.Round(_h * q));
        _fps = Math.Clamp(fps, 10, 144);
        _ui = ui;
        if (main is { Width: > 0, Height: > 0 } m)
        {
            float kx = _rw / (float)_w, ky = _rh / (float)_h;
            _main = new RectangleF(m.X * kx, m.Y * ky, m.Width * kx, m.Height * ky);
        }
        var sc = SceneCatalog.Create(sceneId);
        BaseHue = sc?.BaseHue ?? 200;
        Options = sc?.Options ?? Array.Empty<SceneOption>();
    }

    /// <summary>Pokreni na niti pozadine. parent = WPF prozor pozadine (HwndSource), root = njegov sadržaj (za kompatibilni način).</summary>
    public void Start(IntPtr parent, WC.Grid root, string mode)
    {
        Mode = mode == "wpf" ? "wpf" : "swapchain";
        if (Mode == "swapchain")
        {
            _child = new ChildWindow(parent, _w, _h);
        }
        else
        {
            _bitmap = new WMI.WriteableBitmap(_rw, _rh, 96, 96, WM.PixelFormats.Bgr32, null);
            _image = new WC.Image { Source = _bitmap, Stretch = WM.Stretch.Fill };
            WM.RenderOptions.SetBitmapScalingMode(_image, WM.BitmapScalingMode.Linear);
            root.Children.Add(_image);
        }
        IntPtr hwnd = _child?.Handle ?? IntPtr.Zero;
        _thread = new Thread(() => Run(hwnd)) { IsBackground = true, Name = "Scena pozadine", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void SetColors(ColorMatrix m, double tr, double tg, double tb, double tint, float bass)
    {
        var a = new float[12];
        for (int i = 0; i < 12; i++) a[i] = (float)m.M[i];
        lock (_colLock)
            _colors = new SceneColors { Matrix = a, TintR = (float)tr, TintG = (float)tg, TintB = (float)tb, TintAmount = (float)tint, Bass = bass };
        _bass = bass;
    }

    public bool Paused
    {
        get => _paused;
        set { _paused = value; if (!value) _wake.Set(); }
    }

    private void Run(IntPtr hwnd)
    {
        SceneGpu gpu = null;
        IDXGISwapChain1 swap = null;
        ID3D11RenderTargetView rtv = null;
        Scene scene = null;
        int errors = 0;
        double time = 0;
        var clock = Stopwatch.StartNew();
        double last = 0, interval = 1000.0 / _fps;
        long frames = 0;
        var statClock = Stopwatch.StartNew();
        byte[] px = Mode == "wpf" ? new byte[_rw * _rh * 4] : null;

        void Release()
        {
            try { rtv?.Dispose(); } catch { }
            try { swap?.Dispose(); } catch { }
            try { gpu?.Dispose(); } catch { }
            rtv = null; swap = null; gpu = null;
        }

        while (!_stop)
        {
            try
            {
                if (gpu == null)
                {
                    try { gpu = new SceneGpu(false); }
                    catch (Exception hx) { Log.Write("Pozadina: grafička kartica nedostupna za scenu, crtam procesorom (WARP) – " + hx.Message); gpu = new SceneGpu(true); }
                    scene = SceneCatalog.Create(_sceneId) ?? SceneCatalog.Create(SceneCatalog.DefaultId);
                    gpu.LoadScene(scene);
                    if (Mode == "swapchain")
                    {
                        using var dxgiDev = gpu.Device.QueryInterface<IDXGIDevice>();
                        using var adapter = dxgiDev.GetAdapter();
                        using var factory = adapter.GetParent<IDXGIFactory2>();
                        var desc = new SwapChainDescription1
                        {
                            Width = (uint)_rw, Height = (uint)_rh, Format = Format.B8G8R8A8_UNorm,
                            SampleDescription = new SampleDescription(1, 0), BufferUsage = Usage.RenderTargetOutput,
                            BufferCount = 1, Scaling = Scaling.Stretch, SwapEffect = SwapEffect.Discard, AlphaMode = AlphaMode.Unspecified
                        };
                        swap = factory.CreateSwapChainForHwnd(gpu.Device, hwnd, desc);
                        factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAll);
                        using var bb = swap.GetBuffer<ID3D11Texture2D>(0);
                        rtv = gpu.Device.CreateRenderTargetView(bb);
                    }
                    Log.Write($"Pozadina: scena \"{scene.Name}\" na {_device} – {gpu.AdapterName}, {(Mode == "swapchain" ? "izravni prikaz" : "kompatibilni prikaz")}, " +
                              $"crtanje {_rw}×{_rh} za zaslon {_w}×{_h}, do {_fps} sl/s" +
                              (_main is { } mm ? $", scena smještena na glavni ekran {mm.X:0},{mm.Y:0} {mm.Width:0}×{mm.Height:0} (ostali ekrani = produžetak)." : "."));
                }

                if (_paused)
                {
                    _wake.WaitOne(250);
                    last = clock.Elapsed.TotalMilliseconds;
                    continue;
                }

                double now = clock.Elapsed.TotalMilliseconds;
                double wait = last + interval - now;
                if (wait > 1) { Timing.Sleep(wait); now = clock.Elapsed.TotalMilliseconds; }
                time += Math.Min(0.25, Math.Max(0, now - last) / 1000.0) * Math.Clamp(Speed, 0.1f, 4f);
                last = now;

                SceneColors col;
                lock (_colLock) col = _colors;
                col.Opt = Opt;
                var f = SceneFrame.For(scene, time, _rw, _rh, Math.Clamp(Shift, -100, 100) / 100f * _rw / 2, Zoom, _main);
                if (Mode == "swapchain")
                {
                    gpu.Render(scene, f, rtv, _rw, _rh, col);
                    var hr = swap.Present(1, PresentFlags.None);
                    if (hr.Failure) throw new COMException("Present", hr.Code);
                }
                else
                {
                    if (Interlocked.CompareExchange(ref _pendingUi, 0, 0) != 0) { continue; }   // sučelje još nije preuzelo prošli okvir
                    gpu.RenderInto(scene, f, _rw, _rh, col, px);
                    Interlocked.Exchange(ref _pendingUi, 1);
                    _ui.BeginInvoke(() =>
                    {
                        try
                        {
                            if (_bitmap != null && !_stop)
                                _bitmap.WritePixels(new W.Int32Rect(0, 0, _rw, _rh), px, _rw * 4, 0);
                        }
                        finally { Interlocked.Exchange(ref _pendingUi, 0); }
                    }, WT.DispatcherPriority.Render);
                }
                frames++;
                errors = 0;
                if (statClock.Elapsed.TotalSeconds >= 60 && frames > 0)
                {
                    if (frames < _fps * 60 * 0.6)
                        Log.Write($"Pozadina: scena {_device} – {frames / statClock.Elapsed.TotalSeconds:0} sl/s (cilj {_fps}).");
                    frames = 0;
                    statClock.Restart();
                }
            }
            catch (Exception ex)
            {
                errors++;
                Log.Write($"Pozadina: scena {_device} – greška pri crtanju ({errors}.): {ex.Message}");
                Release();
                if (errors >= 5)
                {
                    Failed = true;
                    Log.Write("Pozadina: scena se ne može crtati, odustajem. Probaj \"Kompatibilni prikaz\" ili drugu scenu.");
                    break;
                }
                for (int i = 0; i < 20 && !_stop; i++) Thread.Sleep(100);   // uređaj resetiran (npr. novi upravljački program): pričekaj
            }
        }
        Release();
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        _thread?.Join(3000);
        _child?.DestroyHandle();
        _child = null;
        _bitmap = null;
    }

    /// <summary>Obični Win32 prozor-dijete u koji crta swap chain.</summary>
    private sealed class ChildWindow : NativeWindow
    {
        private const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_DISABLED = 0x08000000, WS_CLIPSIBLINGS = 0x04000000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        public ChildWindow(IntPtr parent, int w, int h)
        {
            CreateHandle(new CreateParams
            {
                Caption = "SVITAC scena",
                Parent = parent,
                Style = WS_CHILD | WS_VISIBLE | WS_DISABLED | WS_CLIPSIBLINGS,
                ExStyle = WS_EX_NOACTIVATE,
                X = 0, Y = 0, Width = w, Height = h
            });
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_ERASEBKGND = 0x14, WM_NCHITTEST = 0x84;
            if (m.Msg == WM_ERASEBKGND) { m.Result = (IntPtr)1; return; }
            if (m.Msg == WM_NCHITTEST) { m.Result = (IntPtr)(-1); return; }   // HTTRANSPARENT: klikovi idu radnoj površini
            base.WndProc(ref m);
        }
    }
}

/// <summary>
/// Animirani GIF kao pozadina: okviri se jednom dekodiraju (GDI+ ih ispravno slaže), drže kao zamrznute
/// WPF slike i izmjenjuju po vremenima iz datoteke, u petlji. Boje i dalje mijenja GPU shader kao kod videa.
/// </summary>
internal sealed class GifPlayer
{
    private const long MemoryCap = 768L * 1024 * 1024;
    private readonly List<WMI.BitmapSource> _frames = new();
    private readonly List<int> _delays = new();   // ms
    private readonly WT.DispatcherTimer _timer;
    private int _index;
    private readonly Stopwatch _clock = new();
    private double _due;

    public WC.Image Image { get; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int FrameCount => _frames.Count;
    public double Duration => _delays.Sum() / 1000.0;
    /// <summary>Glavna nijansa svakog okvira (jedinični vektor, NaN = siv okvir) – za praćenje boje efekta.</summary>
    public double[] HueX, HueY;

    public GifPlayer(string path, Func<byte[], (double x, double y)?> hueOf)
    {
        using (var img = Image_FromFile(path))
        {
            Width = img.Width; Height = img.Height;
            var dim = new FrameDimension(img.FrameDimensionsList[0]);
            int n = Math.Max(1, img.GetFrameCount(dim));
            int[] delays = ReadDelays(img, n);
            long frameBytes = (long)Width * Height * 4;
            int step = 1;
            while (frameBytes * ((n + step - 1) / step) > MemoryCap && step < n) step++;
            var hx = new List<double>(); var hy = new List<double>();
            for (int i = 0; i < n; i += step)
            {
                img.SelectActiveFrame(dim, i);
                using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp)) g.DrawImageUnscaled(img, 0, 0);
                var d = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                WMI.BitmapSource src;
                try
                {
                    src = WMI.BitmapSource.Create(Width, Height, 96, 96, WM.PixelFormats.Pbgra32, null, d.Scan0, d.Stride * Height, d.Stride);
                }
                finally { bmp.UnlockBits(d); }
                src.Freeze();
                _frames.Add(src);
                int delay = 0;
                for (int k = i; k < Math.Min(n, i + step); k++) delay += delays[k];
                _delays.Add(delay);
                // nijansa okvira iz umanjene slike
                using var small = new Bitmap(48, 27, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(bmp, 0, 0, 48, 27); }
                var sd = small.LockBits(new Rectangle(0, 0, 48, 27), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var px = new byte[48 * 27 * 4];
                for (int y = 0; y < 27; y++) Marshal.Copy(sd.Scan0 + y * sd.Stride, px, y * 48 * 4, 48 * 4);
                small.UnlockBits(sd);
                var h = hueOf(px);
                hx.Add(h?.x ?? double.NaN); hy.Add(h?.y ?? double.NaN);
            }
            HueX = hx.ToArray(); HueY = hy.ToArray();
            if (step > 1) Log.Write($"Pozadina: GIF je velik ({n} okvira {Width}×{Height}), koristi se svaki {step}. okvir.");
        }
        Image = new WC.Image { Source = _frames[0], Stretch = WM.Stretch.UniformToFill };
        WM.RenderOptions.SetBitmapScalingMode(Image, WM.BitmapScalingMode.HighQuality);
        _timer = new WT.DispatcherTimer(WT.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) };
        _timer.Tick += (_, _) => Tick();
    }

    private static System.Drawing.Image Image_FromFile(string path)
    {
        // kopija u memoriji, da datoteka ne ostane zaključana
        var ms = new MemoryStream(File.ReadAllBytes(path));
        return System.Drawing.Image.FromStream(ms);
    }

    private static int[] ReadDelays(System.Drawing.Image img, int n)
    {
        var r = new int[n];
        try
        {
            var item = img.GetPropertyItem(0x5100);   // PropertyTagFrameDelay, u stotinkama sekunde
            for (int i = 0; i < n && i * 4 + 3 < item.Value.Length; i++)
                r[i] = BitConverter.ToInt32(item.Value, i * 4) * 10;
        }
        catch { }
        for (int i = 0; i < n; i++) if (r[i] < 20) r[i] = 100;   // kao preglednici: premalo ili nula = 100 ms
        return r;
    }

    public void Play()
    {
        if (_frames.Count < 2) return;
        if (!_clock.IsRunning) { _clock.Start(); if (_due == 0) _due = _delays[_index]; }
        _timer.Start();
    }

    public void Pause()
    {
        _timer.Stop();
        _clock.Stop();
    }

    public void Stop() { Pause(); }

    /// <summary>Trenutni položaj u petlji (s) – za nijansu.</summary>
    public double Position
    {
        get
        {
            double t = 0;
            for (int i = 0; i < _index; i++) t += _delays[i] / 1000.0;
            return t;
        }
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalMilliseconds;
        if (now < _due) return;
        int guard = 0;
        while (now >= _due && guard++ < _frames.Count)
        {
            _index = (_index + 1) % _frames.Count;
            _due += _delays[_index];
        }
        if (now - _due > 1000) _due = now + _delays[_index];   // nakon dugog zastoja ne sustiži
        Image.Source = _frames[_index];
    }
}

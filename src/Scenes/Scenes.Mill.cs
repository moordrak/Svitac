using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Svitac.Scenes;

/// <summary>
/// Mlin na jezeru: fotorealističan jesenski krajolik izrađen 3D renderom (praćenje zraka) i spremljen u slojeve
/// (daljina, tlo, stabla, mlin, trava, zrcalna slika za odraz) za x −760..2040, y −430..1130, pa se nastavlja i na
/// drugom ekranu. Uživo se računaju oblaci, sunce, maglica, valići s odrazom, pjena, vjetar u krošnjama i travi te
/// lišće; kolo i potok su 40 položaja na osminu okreta, međusobno pretopljenih. Zimska inačica ima svoje slojeve (snijeg,
/// led, inje) i u shaderu (ZIMA) dim iz dimnjaka i pahulje umjesto lišća, bijelog jelena i tri srne (MillAnimals) te doba
/// dana od podneva do ponoći (MillDay); oblaci, dno i šum su zajednički.
/// </summary>
internal sealed class MillScene : Scene, IGpuPrepass
{
    private readonly bool _winter;
    public MillScene(bool winter) => _winter = winter;

    public override string Id => _winter ? "mlin-na-jezeru-zima" : "mlin-na-jezeru";
    public override string Name => _winter ? "Mlin na jezeru zimi" : "Mlin na jezeru";
    public override string Shader => "mlin-na-jezeru";
    public override string Defines => _winter ? "#define ZIMA\n" : "";
    public override SceneOption[] Options => _winter ? new[]
    {
        new SceneOption("snijeg", "Količina snijega", 0, 100, 75),
        new SceneOption("doba", "Doba dana", 12 * 60, 24 * 60, 15 * 60, true)
    } : base.Options;
    public override double Period => 0;
    public override float BaseHue => _winter ? 215 : 30;
    public override bool BloomMain => true;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
    public override float SmallSigma => 13;
    public override float BigSigma => 45;

    internal const float Hor = 409.664f, Foc = 1066.667f, Eye = 5.2f, Tau = MathF.Tau;
    /// <summary>Prosječna boja i svjetlina neba (iz rendera, linearno).</summary>
    private static readonly Vector3 Sky = new(0.3584337f, 0.4215300f, 0.4716074f);
    private static readonly float Lum = (Sky.X + Sky.Y + Sky.Z) / 3;
    private const float TileM = 24, WheelX = -10.43124f, WheelY = 65.08360f;

    // ---------------------------------------------------------------- GPU
    private MillGpu _gpu;

    public void PrepareGpu(ID3D11Device dev, ID3D11DeviceContext ctx, SceneFrame f, int w, int h)
    {
        if (_gpu != null && _gpu.Device != dev) ReleaseGpu();
        _gpu ??= new MillGpu(dev, ctx, _winter, Defines);
        _gpu.Prepare(ctx, f, w);
    }

    public void DrawGpu(ID3D11Device dev, ID3D11DeviceContext ctx, SceneFrame f, int w, int h) => _gpu.Draw(ctx);

    public void ReleaseGpu() { _gpu?.Dispose(); _gpu = null; }

    // ---------------------------------------------------------------- valići
    private readonly record struct Wave(int Kx, int Ky, float Amp, double Omega, double Phase);
    private Wave[] _waves;

    private static Wave[] MakeWaves()
    {
        // vjetar puše slijeva i malo prema dalje; valovi duljine 0,15–3,5 m na pločici 24 × 24 m
        var r = new Random(3);
        double N() => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(Math.Tau * r.NextDouble());
        var o = new Wave[74];
        for (int i = 0; i < o.Length; i++)
        {
            int n = 4 + r.Next(17);
            double w = Math.Tau * n / 6, k = w * w / 9.81, a = 0.35 + 0.75 * N();
            if (r.NextDouble() < 0.25) a += Math.PI;
            if (r.NextDouble() < 0.3) a += 1.2 * N();
            int kx = (int)Math.Round(k * Math.Cos(a) * TileM / Math.Tau), ky = (int)Math.Round(k * Math.Sin(a) * TileM / Math.Tau);
            if (kx == 0 && ky == 0) ky = 1;
            double kk = Math.Sqrt(kx * kx + ky * ky) * Math.Tau / TileM;
            o[i] = new Wave(kx, ky, (float)(0.0016 * Math.Pow(8.0 / n, 0.30)), Math.Sqrt(9.81 * kk), r.NextDouble() * Math.Tau);
        }
        return o;
    }

    // ---------------------------------------------------------------- lišće
    private readonly record struct Floating(float X, float Y, Vector3 Col, float Size, float P0, float P1, float P2);
    private readonly record struct Falling(float X, float Y, float Z, float Life, float Ph, int Spin, float P1, float P2, float P3);
    private static Floating[] _floating;
    private readonly List<Falling> _falling = new();

    private static readonly Vector3[] LeafCols = { new(.55f, .12f, .015f), new(.62f, .34f, .035f), new(.55f, .22f, .02f) };

    private static Floating[] LoadFloating()
    {
        if (_floating != null) return _floating;
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene.mlin-lisce.txt");
        using var rd = new StreamReader(st!);
        var v = rd.ReadToEnd().Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var r = new Random(5);
        var o = new Floating[v.Length / 6];
        for (int i = 0; i < o.Length; i++)
            o[i] = new Floating(v[i * 6], v[i * 6 + 1], new Vector3(v[i * 6 + 2], v[i * 6 + 3], v[i * 6 + 4]), v[i * 6 + 5],
                r.NextSingle() * Tau, r.NextSingle() * Tau, r.NextSingle() * Tau);
        return _floating = o;
    }

    protected override void Init()
    {
        _waves ??= MakeWaves();
        _falling.Clear();
        if (_winter) return;
        var r = new Random(17);
        for (int i = 0; i < 90; i++)
        {
            float y = 17 + r.NextSingle() * 23, half = 1.35f * y;
            _falling.Add(new Falling(-half + r.NextSingle() * 2 * half, y, 4.5f + r.NextSingle() * 7.5f, 5.4f + r.NextSingle() * 1.8f, r.NextSingle(),
                2 + r.Next(3), r.NextSingle() * Tau, r.NextSingle() * Tau, r.NextSingle() * Tau));
        }
    }

    private static float Frac(double x) => (float)(x - Math.Floor(x));
    private static float Hash(int a, int b)
    {
        uint h = unchecked((uint)(a * 374761393 + b * 668265263));
        h = unchecked((h ^ (h >> 13)) * 1274126177);
        return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
    }

    protected override void Draw(SceneFrame f)
    {
        double t = f.Time;
        float t6 = Frac(t / 6) * Tau;
        var sun = Vector3.Normalize(new Vector3(MathF.Sin(-0.345575f) * MathF.Cos(0.218166f), MathF.Cos(-0.345575f) * MathF.Cos(0.218166f), MathF.Sin(0.218166f)));
        Data.Set(0, Hor, Foc, Eye, t6);
        Data.Set(1, sun.X, sun.Y, sun.Z, Math.Max(0, MathF.Log2(2 / f.Scale) - 0.25f));
        Data.Set(2, Sky.X, Sky.Y, Sky.Z, Lum);
        // oblaci plove udesno (puni krug 23 min), maglica i pjena teku u dvije pretopljene faze, kolo: osmina okreta = 1,2 s
        Data.Set(3, (float)(t * 2.56 % 3600), Frac(t / 12), Frac(t / 2), Frac(t / 1.2) * 40);
        // zapusi: tri vala različitih perioda i polagana promjena jačine, pa se vjetar ne ponavlja
        double env = 0.92 + 0.22 * Math.Sin(t * Math.Tau / 47) + 0.13 * Math.Sin(t * Math.Tau / 19.3 + 1);
        Data.Set(4, Frac(t / 6.7) * Tau, Frac(t / 3.9) * Tau + 1.3f, Frac(t / 2.3) * Tau + 0.4f, (float)env);
        // zapusi na vodi, dizanje dima (64 ćelije šuma = puni krug), pločica valića, sekunde za pahulje
        Data.Set(5, (float)(t * 0.5 % (16 * 64)), (float)(t * 1.15 % 64), TileM, (float)(t % 3600));
        Data.Set(8, WheelX, WheelY, 0, 0);
        for (int i = 0; i < _waves.Length; i++)
        {
            var w = _waves[i];
            Data.Set(10 + i, w.Kx, w.Ky, w.Amp, (float)((w.Phase - w.Omega * t) % Math.Tau));
        }
        if (_winter)
        {
            MillDay.Set(Data, Hour(t), Sky, Math.Max(0, MathF.Log2(2 / f.Scale) - 0.25f), Lum);
            (_animals ??= new MillAnimals()).Set(Data, t);
        }
        MillGpu.SetReflection(Data, f);
        if (!_winter) DrawLeaves(t, t6);
    }

    // ---------------------------------------------------------------- zima: doba dana i životinje
    private MillAnimals _animals;
    private float _hour = -1;
    private double _hourAt;

    /// <summary>Sat s klizača; dok se klizač mijenja, svjetlo se prelijeva umjesto da skoči.</summary>
    private float Hour(double t)
    {
        float want = CurrentOptions is { Length: > 1 } o ? o[1] * 100 / 60 : 15;
        double dt = t - _hourAt;
        _hourAt = t;
        if (_hour < 0 || dt < 0 || dt > 1) return _hour = want;
        _hour += (want - _hour) * (1 - MathF.Exp(-(float)dt * 4));
        return Math.Abs(want - _hour) < 0.002f ? _hour = want : _hour;
    }

    private void DrawLeaves(double t, float t6)
    {
        var dl = BaseList;
        // lišće na vodi: pluta u mjestu i lagano se ljulja
        foreach (var l in LoadFloating())
        {
            float x = l.X + 0.05f * MathF.Sin(t6 + l.P0), y = l.Y + 0.10f * MathF.Sin(t6 + l.P1), e = Eye / y, k = Foc / y;
            var c = new Vector2(640 + x * k, Hor + e * Foc + 0.012f * k * MathF.Sin(3 * t6 + l.P2));
            if (c.X < VisX0 - 20 || c.X > VisX1 + 20 || c.Y > VisY1 + 20) continue;
            Leaf(dl, c, l.Size * k, l.Size * k * (e * 0.75f + 0.12f), 0.25f * MathF.Sin(l.P0 * 3), l.Col * Lum * 3.2f, 1);
        }
        // lišće koje pada; svaki pad kreće s drugog mjesta
        for (int i = 0; i < _falling.Count; i++)
        {
            var p = _falling[i];
            double u = t / p.Life + p.Ph;
            int cyc = (int)(Math.Floor(u) % 100000);
            float s = Frac(u), half = 1.35f * p.Y;
            float x0 = -half + Frac((p.X + half) / (2 * half) + Hash(i, cyc)) * 2 * half;
            float z = p.Z - s * 6.6f, x = x0 + s * 4.2f + 0.45f * MathF.Sin(Tau * s * 2 + p.P1), y = p.Y - s * 1.2f;
            if (z < 0.03f) continue;
            float k = Foc / y, a = Tau * s * p.Spin + p.P2, al = Math.Min(1, s * 12) * Math.Min(1, (1 - s) * 12);
            float br = 3.2f + 5 * MathF.Pow(Math.Max(0, MathF.Sin(a * 2 + 1)), 3);
            Leaf(dl, new Vector2(640 + x * k, Hor + (Eye - z) * k), 0.055f * k, 0.055f * k * (0.25f + 0.6f * MathF.Abs(MathF.Sin(a * 1.5f + p.P3))), a,
                LeafCols[i % 3] * Lum * br, al);
        }
    }

    /// <summary>List: šiljata elipsa s malo svjetlijom polovicom (linearne HDR boje).</summary>
    private static void Leaf(VecList dl, Vector2 c, float rx, float ry, float rot, Vector3 col, float al)
    {
        float cr = MathF.Cos(rot), sr = MathF.Sin(rot);
        Vector2 P(float u, float v) => new(c.X + u * rx * cr - v * ry * sr, c.Y + u * rx * sr + v * ry * cr);
        ReadOnlySpan<float> us = stackalloc float[] { -1f, -0.62f, -0.1f, 0.45f, 1.08f }, vs = stackalloc float[] { 0f, 0.62f, 0.86f, 0.58f, 0f };
        for (int side = -1; side <= 1; side += 2)
        {
            var q = new Vector4(col * al * (side < 0 ? 1.12f : 0.86f), al);
            for (int i = 0; i + 1 < us.Length; i++)
                dl.Quad(P(us[i], 0), P(us[i + 1], 0), P(us[i + 1], vs[i + 1] * side), P(us[i], vs[i] * side), q);
        }
    }
}

/// <summary>Grafički dio mlina na jezeru: slike slojeva, pločica valića, odraz i glavni prolaz (mlin-gpu.hlsl).</summary>
internal sealed class MillGpu : IDisposable
{
    private const int WaveSize = 512;
    private readonly ID3D11Device _dev;
    private readonly ID3D11VertexShader _vs;
    private readonly ID3D11PixelShader _psWaves, _psReflect, _psMain;
    private readonly ID3D11SamplerState _aniso;
    private readonly ID3D11BlendState _opaque;
    private readonly ID3D11ShaderResourceView[] _tex = new ID3D11ShaderResourceView[18];
    /// <summary>Zima: nebo kroz dan, udjeli sunca, svjetlo iz prozora i kadrovi životinja (t20..t27).</summary>
    private readonly ID3D11ShaderResourceView[] _winterTex;
    private readonly ID3D11RenderTargetView _waveRtv;
    private readonly ID3D11ShaderResourceView _waveSrv;
    private ID3D11RenderTargetView _reflRtv;
    private ID3D11ShaderResourceView _reflSrv;
    private int _rw, _rh;

    public ID3D11Device Device => _dev;

    public MillGpu(ID3D11Device dev, ID3D11DeviceContext ctx, bool winter, string defines)
    {
        _dev = dev;
        string src = defines + SceneShaders.Common + "\n#line 1 \"mlin-gpu\"\n" + SceneShaders.Load("mlin-gpu");
        _vs = dev.CreateVertexShader(ShaderCompiler.Compile(src, "VSFull", "vs_4_0"));
        _psWaves = dev.CreatePixelShader(ShaderCompiler.Compile(src, "PSVal", "ps_4_0"));
        _psReflect = dev.CreatePixelShader(ShaderCompiler.Compile(src, "PSOdraz", "ps_4_0"));
        _psMain = dev.CreatePixelShader(ShaderCompiler.Compile(src, "PSMlin", "ps_4_0"));
        _aniso = dev.CreateSamplerState(SamplerDescription.AnisotropicWrap);
        _opaque = dev.CreateBlendState(BlendDescription.Opaque);
        // redoslijed = registri t0..t17 u mlin-gpu.hlsl; "+a" = alfa iz zasebne slike
        string[] names =
        {
            "nebo", "oblaci", "cirusi", "daljina+a", "tlo+a", "stabla+a", "mlin+a", "trava+a", "dubina", "magla",
            "odraz", "odraz-d", "potok+a", "kolo+a", "kolo-odraz", "kolo-odraz-d", "dno", "sum"
        };
        for (int i = 0; i < names.Length; i++)
            _tex[i] = names[i] == "nebo" ? LoadHalf(dev, "mlin-nebo.bin") : LoadImage(dev, ctx, names[i], winter);
        if (winter)
        {
            string[] extra = { "sunce", "sunce2", "sjaj", "jelen+a", "jelen-s", "srna+a", "srna-s" };
            _winterTex = new ID3D11ShaderResourceView[extra.Length + 1];
            _winterTex[0] = LoadHalf(dev, "mlinz-nebo-doba.bin");
            for (int i = 0; i < extra.Length; i++) _winterTex[i + 1] = LoadImage(dev, ctx, extra[i], true);
        }
        (_waveRtv, _waveSrv) = Target(WaveSize, WaveSize, true);
    }

    private static Stream Res(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream("scene." + name)
        ?? throw new FileNotFoundException("Nema slike scene: " + name);

    private static Bitmap Load(string name)
    {
        using var st = Res(name);
        using var img = Image.FromStream(st);
        // bez skaliranja prema DPI-ju: točno piksel u piksel
        var b = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(b);
        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(img, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
        return b;
    }

    private static unsafe ID3D11ShaderResourceView LoadImage(ID3D11Device dev, ID3D11DeviceContext ctx, string name, bool winter)
    {
        bool alpha = name.EndsWith("+a");
        bool shared = name is "oblaci" or "cirusi" or "dno" or "sum";        // iste slike za jesen i zimu
        string file = (winter && !shared ? "mlinz-" : "mlin-") + (alpha ? name[..^2] : name);
        bool png = name is "dubina" or "magla" or "odraz-d" or "kolo-odraz-d" or "sum";
        using var col = Load(file + (png ? ".png" : ".jpg"));
        int w = col.Width, h = col.Height;
        var cd = col.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
        try
        {
            if (alpha)
            {
                using var a = Load(file + "-a.jpg");
                var ad = a.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                for (int y = 0; y < h; y++)
                {
                    byte* c = (byte*)cd.Scan0 + y * cd.Stride, s = (byte*)ad.Scan0 + y * ad.Stride;
                    for (int x = 0; x < w; x++) c[x * 4 + 3] = s[x * 4 + 1];
                }
                a.UnlockBits(ad);
            }
            // slojevi s alfom trebaju mipmape (kad je ekran manji od slike), a ponavljajuće i male slike ne
            var d = new Texture2DDescription
            {
                Width = (uint)w, Height = (uint)h, MipLevels = alpha ? 0u : 1u, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ShaderResource | (alpha ? BindFlags.RenderTarget : BindFlags.None),
                MiscFlags = alpha ? ResourceOptionFlags.GenerateMips : ResourceOptionFlags.None
            };
            using var tex = dev.CreateTexture2D(d);
            ctx.UpdateSubresource(tex, 0, null, cd.Scan0, (uint)cd.Stride, 0);
            var srv = dev.CreateShaderResourceView(tex);
            if (alpha) ctx.GenerateMips(srv);
            return srv;
        }
        finally { col.UnlockBits(cd); }
    }

    /// <summary>Slika s pomičnim zarezom (int širina, int visina, pa RGBA half).</summary>
    private static unsafe ID3D11ShaderResourceView LoadHalf(ID3D11Device dev, string name)
    {
        using var st = Res(name);
        using var ms = new MemoryStream();
        st.CopyTo(ms);
        var b = ms.ToArray();
        int w = BitConverter.ToInt32(b, 0), h = BitConverter.ToInt32(b, 4);
        fixed (byte* p = b)
        {
            var d = new Texture2DDescription
            {
                Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = Format.R16G16B16A16_Float,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource
            };
            using var tex = dev.CreateTexture2D(d, new[] { new SubresourceData((IntPtr)(p + 8), (uint)(w * 8)) });
            return dev.CreateShaderResourceView(tex);
        }
    }

    private (ID3D11RenderTargetView, ID3D11ShaderResourceView) Target(int w, int h, bool mips)
    {
        var d = new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = mips ? 0u : 1u, ArraySize = 1, Format = Format.R16G16B16A16_Float,
            SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default,
            BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget, MiscFlags = mips ? ResourceOptionFlags.GenerateMips : ResourceOptionFlags.None
        };
        using var t = _dev.CreateTexture2D(d);
        return (_dev.CreateRenderTargetView(t), _dev.CreateShaderResourceView(t));
    }

    /// <summary>Dio svijeta koji pokriva slika odraza: vidljiva širina, od obzora do dna ekrana (mjerilo ≤ 1,5 piksela po jedinici).</summary>
    private static (float X0, float Y0, float S, int W, int H) Reflection(SceneFrame f)
    {
        float s = Math.Min(1.5f, f.Scale), x0 = f.X0 - 20;
        float y0 = MillScene.Hor, y1 = Math.Max(y0 + 60, f.Y1 + 4);
        int w = Math.Clamp((int)((f.DesignW + 40) * s), 16, 8192), h = Math.Clamp((int)((y1 - y0) * s), 16, 8192);
        return (x0, y0, s, w, h);
    }

    public static void SetReflection(SceneData d, SceneFrame f)
    {
        var r = Reflection(f);
        d.Set(6, r.X0, r.Y0, r.S, r.S);
        // redci slike neba: 0 = izmaglica, ostalo 0,25 piksela po jedinici od y = -430
        const float rows = 391;
        d.Set(7, 0.5f / rows, 1 / rows, 0.25f / rows, 1.5f / rows);
        d.Set(9, 0, r.H / r.S, r.W, r.H);
    }

    private void Pass(ID3D11DeviceContext ctx, ID3D11PixelShader ps)
    {
        ctx.OMSetBlendState(_opaque);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.IASetInputLayout(null);
        ctx.VSSetShader(_vs);
        ctx.PSSetShader(ps);
        ctx.PSSetSampler(2, _aniso);
        ctx.Draw(3, 0);
    }

    /// <summary>Pomoćni prolazi prije glavne slike: nagibi valića i odraz.</summary>
    public void Prepare(ID3D11DeviceContext ctx, SceneFrame f, int w)
    {
        var r = Reflection(f);
        if (_reflRtv == null || _rw != r.W || _rh != r.H)
        {
            _reflRtv?.Dispose(); _reflSrv?.Dispose();
            (_reflRtv, _reflSrv) = Target(r.W, r.H, false);
            _rw = r.W; _rh = r.H;
        }
        ctx.OMSetRenderTargets(_waveRtv);
        ctx.RSSetViewport(new Viewport(0, 0, WaveSize, WaveSize, 0, 1));
        Pass(ctx, _psWaves);
        ctx.OMSetRenderTargets(_reflRtv);
        ctx.GenerateMips(_waveSrv);
        ctx.RSSetViewport(new Viewport(0, 0, _rw, _rh, 0, 1));
        ctx.PSSetShaderResources(0, _tex);
        if (_winterTex != null) ctx.PSSetShaderResources(20, _winterTex);
        Pass(ctx, _psReflect);
        ctx.PSSetShaderResources(0, new ID3D11ShaderResourceView[28]);
    }

    /// <summary>Glavni prolaz u već postavljeni cilj.</summary>
    public void Draw(ID3D11DeviceContext ctx)
    {
        ctx.PSSetShaderResources(0, _tex);
        ctx.PSSetShaderResource(18, _waveSrv);
        ctx.PSSetShaderResource(19, _reflSrv);
        if (_winterTex != null) ctx.PSSetShaderResources(20, _winterTex);
        Pass(ctx, _psMain);
        ctx.PSSetShaderResources(0, new ID3D11ShaderResourceView[28]);
    }

    public void Dispose()
    {
        foreach (var t in _tex) t?.Dispose();
        foreach (var t in _winterTex ?? Array.Empty<ID3D11ShaderResourceView>()) t?.Dispose();
        foreach (var x in new IDisposable[] { _vs, _psWaves, _psReflect, _psMain, _aniso, _opaque, _waveRtv, _waveSrv, _reflRtv, _reflSrv }) x?.Dispose();
    }
}

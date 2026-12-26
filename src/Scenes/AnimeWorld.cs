using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Svitac.Scenes;

/// <summary>Scena koja između pozadine i vektorskog sloja crta sama (vlastiti shaderi i spremnici).</summary>
public interface IGpuScene
{
    void DrawGpu(ID3D11Device dev, ID3D11DeviceContext ctx, SceneFrame f, int w, int h);
    /// <summary>Oslobodi sve što je scena napravila na grafičkoj kartici (promjena scene ili uređaja).</summary>
    void ReleaseGpu();
}

/// <summary>Scena koja prije glavne slike crta i u vlastite ciljeve (konstante okvira i podaci već su postavljeni).</summary>
public interface IGpuPrepass : IGpuScene
{
    void PrepareGpu(ID3D11Device dev, ID3D11DeviceContext ctx, SceneFrame f, int w, int h);
}

/// <summary>
/// Izvoz anime-scenes enginea za jednu scenu (res/scenes/anime-&lt;id&gt;-podaci.bin, tools: aetools/pack.py):
/// svijet, oblaci, zrake, post-obrada, slojevi stabala (stablo → dijelovi s pivotima) i vlati trave. Sve u jedinicama dizajna.
/// </summary>
internal sealed class AnimeWorldData
{
    public sealed class Piece { public int K, N; public int X0, Y0, X1, Y1; public float Px, Py, Ph, Rim, Top, H; }
    public sealed class Tree
    {
        public int Ti, Cls, Slot; public int X0, Y0, X1, Y1; public int[] Cols;
        public float X, Y, M, Ph, Lean, Amp, Top, Ccx, Cr;
        public readonly List<Piece> Pieces = new();
    }
    public sealed class Layer { public int Li, W, H; public float X, Y, Scale; public readonly List<Tree> Trees = new(); }

    public Vector4 World;
    public bool Clouds; public float CloudX, CloudY, CloudScale, CloudSpeed; public int CloudW, CloudH;
    public bool Rays; public float RaysX, RaysY, RaysScale; public int RaysW, RaysH;
    public int FitNX, FitNY; public float[] Fit;
    public readonly List<Layer> Layers = new();
    public int BladeCount; public float[] Blades;   // 12 po vlati: x, y, h, w, nagib, savitljivost, vrsta, faza, boja0, boja1, glava, sloj
    public readonly List<Tree> AllTrees = new();

    public static AnimeWorldData Load(string name)
    {
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene." + name)
            ?? throw new FileNotFoundException("Nema podataka scene: " + name);
        using var r = new BinaryReader(st);
        var d = new AnimeWorldData();
        if (r.ReadInt32() != 0x41534e31) throw new InvalidDataException(name);
        r.ReadInt32();
        d.World = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        d.Clouds = r.ReadInt32() != 0;
        d.CloudX = r.ReadSingle(); d.CloudY = r.ReadSingle(); d.CloudScale = r.ReadSingle(); d.CloudSpeed = r.ReadSingle();
        d.CloudW = (int)r.ReadSingle(); d.CloudH = (int)r.ReadSingle();
        d.Rays = r.ReadInt32() != 0;
        d.RaysX = r.ReadSingle(); d.RaysY = r.ReadSingle(); d.RaysScale = r.ReadSingle(); d.RaysW = (int)r.ReadSingle(); d.RaysH = (int)r.ReadSingle();
        d.FitNX = r.ReadInt32(); d.FitNY = r.ReadInt32();
        d.Fit = new float[d.FitNX * d.FitNY * 12];
        for (int i = 0; i < d.Fit.Length; i++) d.Fit[i] = r.ReadSingle();
        int nl = r.ReadInt32();
        int slot = 0;
        for (int l = 0; l < nl; l++)
        {
            var L = new Layer { Li = r.ReadInt32(), W = r.ReadInt32(), H = r.ReadInt32() };
            L.X = r.ReadSingle(); L.Y = r.ReadSingle(); L.Scale = r.ReadSingle();
            int nt = r.ReadInt32();
            for (int t = 0; t < nt; t++)
            {
                var T = new Tree { Ti = r.ReadInt32(), Cls = r.ReadInt32(), X0 = r.ReadInt32(), Y0 = r.ReadInt32(), X1 = r.ReadInt32(), Y1 = r.ReadInt32() };
                T.Cols = new int[8];
                for (int k = 0; k < 8; k++) T.Cols[k] = r.ReadInt32();
                T.X = r.ReadSingle(); T.Y = r.ReadSingle(); T.M = r.ReadSingle(); T.Ph = r.ReadSingle(); T.Lean = r.ReadSingle();
                T.Amp = r.ReadSingle(); T.Top = r.ReadSingle(); T.Ccx = r.ReadSingle(); T.Cr = r.ReadSingle();
                int np = r.ReadInt32();
                for (int p = 0; p < np; p++)
                {
                    var P = new Piece { K = r.ReadInt32(), N = r.ReadInt32(), X0 = r.ReadInt32(), Y0 = r.ReadInt32(), X1 = r.ReadInt32(), Y1 = r.ReadInt32() };
                    P.Px = r.ReadSingle(); P.Py = r.ReadSingle(); P.Ph = r.ReadSingle(); P.Rim = r.ReadSingle(); P.Top = r.ReadSingle(); P.H = r.ReadSingle();
                    T.Pieces.Add(P);
                }
                T.Slot = slot++;
                L.Trees.Add(T);
                d.AllTrees.Add(T);
            }
            d.Layers.Add(L);
        }
        d.BladeCount = r.ReadInt32();
        d.Blades = new float[d.BladeCount * 12];
        var bytes = r.ReadBytes(d.Blades.Length * 4);
        Buffer.BlockCopy(bytes, 0, d.Blades, 0, bytes.Length);
        return d;
    }
}

/// <summary>
/// Vjetar iz wind.ts: lagani dah + naleti koji putuju slijeva nadesno (točka x osjeti nalet u t − x/1920·0,8 s).
/// Umjesto 24-sekundnog luka filma: naleti se slažu u ciklusima različite jačine kroz 20 minuta (pa ponavljaju).
/// x je u pikselima filma (dizajn · 1,5).
/// </summary>
internal static class AnimeWind
{
    public const double Period = 1200;
    private static readonly float[,] Pattern =
    {
        { 1.6f, 0.08f, 0.6f, 1.2f }, { 4.1f, 0.75f, 0.45f, 1.3f }, { 5.7f, 1.05f, 0.4f, 1.4f }, { 7.5f, 1.2f, 0.35f, 1.5f },
        { 9.3f, 0.95f, 0.4f, 1.4f }, { 10.9f, 0.7f, 0.5f, 1.3f }, { 12.8f, 0.45f, 0.6f, 1.4f }, { 14.6f, 0.55f, 0.55f, 1.5f },
        { 16.6f, 0.45f, 0.6f, 1.5f }, { 18.8f, 0.26f, 0.7f, 1.6f }, { 21.0f, 0.1f, 0.8f, 1.6f },
    };
    public static readonly Vector4[] All = Build();

    private static Vector4[] Build()
    {
        var r = new Random(2024);
        var list = new List<Vector4>();
        double t = 0;
        while (t < Period - 40)
        {
            // ciklus: od mirnog (0,25) do olujnog (1,25); vremena i jačine pojedinih naleta malo se razlikuju
            float k = r.NextDouble() < 0.2 ? 0.25f + (float)r.NextDouble() * 0.2f : 0.55f + (float)r.NextDouble() * 0.7f;
            for (int i = 0; i < Pattern.GetLength(0); i++)
                list.Add(new Vector4((float)(t + Pattern[i, 0] + (r.NextDouble() - 0.5) * 0.6), Pattern[i, 1] * k * (0.8f + 0.4f * (float)r.NextDouble()),
                    Pattern[i, 2], Pattern[i, 3]));
            t += 22 + r.NextDouble() * 12;
        }
        return list.ToArray();
    }

    /// <summary>Naleti koji djeluju oko trenutka tm (0..Period): do 16, s vremenima pomaknutima preko ruba perioda.</summary>
    public static int Active(double tm, Vector4[] dst)
    {
        int n = 0;
        foreach (var g in All)
            for (int o = -1; o <= 1 && n < dst.Length; o++)
            {
                float t0 = g.X + (float)(o * Period);
                if (t0 > tm - 16 && t0 < tm + 2) dst[n++] = new Vector4(t0, g.Y, g.Z, g.W);
            }
        return n;
    }

    private static float Hash(float n) { float s = MathF.Sin(n * 127.1f + 311.7f) * 43758.5453f; return (s - MathF.Floor(s)) * 2 - 1; }
    public static float Noise1(float x) { float i = MathF.Floor(x), f = x - i, u = f * f * (3 - 2 * f); return Hash(i) * (1 - u) + Hash(i + 1) * u; }

    public static float Gust(Vector4[] g, int n, float x, float t, float lagA, float lagD)
    {
        float tt = t - x / 1920f * 0.8f, s = 0;
        for (int k = 0; k < n; k++)
        {
            float u = tt - g[k].X, at = g[k].Z + lagA, dc = g[k].W + lagD;
            if (u < 0 || u > at + dc * 6) continue;
            float q = u / at;
            s += g[k].Y * (u < at ? q * q * (3 - 2 * q) : MathF.Exp(-(u - at) / dc));
        }
        return s;
    }
    public static float Base(float x, float t) => 0.22f + 0.04f * MathF.Sin(t * 0.7f - x * 0.002f);
    public static float Wind(Vector4[] g, int n, float x, float t) => (Base(x, t) + Gust(g, n, x, t, 0, 0)) * (1 + 0.12f * Noise1(t * 2.2f + x * 0.006f));
    public static float Lag(Vector4[] g, int n, float x, float t, float a, float d) => Base(x, t) + Gust(g, n, x, t, a, d);

    // koliko je zrak odnio nešto od početka perioda (lišće): tablica 10 Hz
    private static float[] _int;
    public static double Carry(double t)
    {
        if (_int == null)
        {
            var a = new float[(int)(Period * 10) + 2];
            var buf = new Vector4[16];
            double acc = 0;
            for (int i = 0; i < a.Length; i++)
            {
                double tt = i / 10.0;
                int n = Active(tt % Period, buf);
                a[i] = (float)acc;
                acc += (0.3 + Wind(buf, n, 1440, (float)(tt % Period))) / 10.0;
            }
            _int = a;
        }
        double laps = Math.Floor(t / Period), tm = t - laps * Period;
        double fi = tm * 10;
        int k = Math.Min(_int.Length - 2, (int)fi);
        return laps * _int[^2] + _int[k] + (_int[k + 1] - _int[k]) * (fi - k);
    }

    // odaziv vrste na vjetar (WRESP): amp, lagA, lagD, fq, limb, slow
    public static readonly (float Amp, float LagA, float LagD, float Fq, float Limb, bool Slow)[] Resp =
    {
        (1.45f, 0.1f, 0.3f, 1.25f, 1.25f, false),   // tanka (topola, breza)
        (0.85f, 0.55f, 1.3f, 0.8f, 0.9f, false),    // teška (hrast, lipa...)
        (0.95f, 0.35f, 0.6f, 1.0f, 0.55f, false),   // četinjača
        (1f, 0.2f, 0.5f, 1f, 0f, false),            // grm
        (0f, 0.9f, 1.8f, 0.62f, 0.18f, true),       // glavno stablo
    };
}

/// <summary>Grafički dio anime svijeta: slojevi stabala (kostur + grozdovi), grmlje i vlati trave.</summary>
internal sealed class AnimeGpu : IDisposable
{
    private const int Stride = 24 * 4;
    private readonly ID3D11Device _dev;
    private ID3D11VertexShader _vsTree, _vsBlade;
    private ID3D11PixelShader _psTree, _psBlade;
    private ID3D11InputLayout _layout;
    private ID3D11Buffer _vb, _ib, _cb, _cbRun;
    private ID3D11BlendState _over;
    private ID3D11ShaderResourceView _blades;
    private readonly List<(ID3D11ShaderResourceView Col, ID3D11ShaderResourceView Id, int Start, int Count, int Li)> _layers = new();
    private readonly List<(int After, int Start, int Count)> _bladeRuns = new();
    private readonly AnimeWorldData _d;
    private readonly float _hor;
    private readonly float[] _dyn = new float[1024 * 4];
    private readonly Vector4[] _gusts = new Vector4[16];

    public ID3D11Device Device => _dev;

    public AnimeGpu(ID3D11Device dev, ID3D11DeviceContext ctx, AnimeWorldData d, string prefix, float horFilm)
    {
        _dev = dev; _d = d; _hor = horFilm;
        string src = SceneShaders.Common + "\n#line 1 \"anime-svijet-gpu\"\n" + SceneShaders.Load("anime-svijet-gpu");
        var vsT = ShaderCompiler.Compile(src, "VSTree", "vs_4_0");
        _vsTree = dev.CreateVertexShader(vsT);
        _psTree = dev.CreatePixelShader(ShaderCompiler.Compile(src, "PSTree", "ps_4_0"));
        _vsBlade = dev.CreateVertexShader(ShaderCompiler.Compile(src, "VSBlade", "vs_4_0"));
        _psBlade = dev.CreatePixelShader(ShaderCompiler.Compile(src, "PSBlade", "ps_4_0"));
        var el = new List<InputElementDescription>
        {
            new("POSITION", 0, Format.R32G32_Float, 0, 0),
            new("TEXCOORD", 0, Format.R32G32_Float, 8, 0),
        };
        for (int i = 1; i <= 5; i++) el.Add(new InputElementDescription("TEXCOORD", (uint)i, Format.R32G32B32A32_Float, (uint)(16 + (i - 1) * 16), 0));
        _layout = dev.CreateInputLayout(el.ToArray(), vsT);
        _cb = dev.CreateBuffer(new BufferDescription(1024 * 16, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        _cbRun = dev.CreateBuffer(new BufferDescription(16, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        var bd = new BlendDescription(Blend.One, Blend.InverseSourceAlpha);
        _over = dev.CreateBlendState(bd);

        // geometrija stabala
        var v = new List<float>(1 << 20);
        var idx = new List<uint>(1 << 20);
        foreach (var L in d.Layers)
        {
            int start = idx.Count;
            foreach (var T in L.Trees) BuildTree(L, T, v, idx);
            // nepomični pikseli sloja (sjene podnožja, cvat preko krošnje)
            Grid(L, null, null, 3, 0, 0, L.W, L.H, 1, 1, v, idx);
            var (col, id) = LoadLayer(dev, ctx, prefix + "-sloj" + L.Li);
            _layers.Add((col, id, start, idx.Count - start, L.Li));
        }
        if (v.Count == 0) { v.AddRange(new float[24]); idx.AddRange(new uint[] { 0, 0, 0 }); }
        _vb = MakeBuffer(dev, v.ToArray(), BindFlags.VertexBuffer);
        _ib = MakeBuffer(dev, idx.ToArray(), BindFlags.IndexBuffer);

        // vlati: tekstura 3072 × n (3 teksela po vlati)
        int n = Math.Max(1, d.BladeCount), texels = n * 3, rows = (texels + 3071) / 3072;
        var bt = new float[rows * 3072 * 4];
        Array.Copy(d.Blades, bt, d.Blades.Length);
        unsafe
        {
            fixed (float* p = bt)
            {
                var desc = new Texture2DDescription
                {
                    Width = 3072, Height = (uint)rows, MipLevels = 1, ArraySize = 1, Format = Format.R32G32B32A32_Float,
                    SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource
                };
                using var tex = dev.CreateTexture2D(desc, new[] { new SubresourceData((IntPtr)p, 3072 * 16) });
                _blades = dev.CreateShaderResourceView(tex);
            }
        }
        // nizovi vlati po sloju iza kojeg dolaze (redoslijed crtanja iz enginea)
        for (int i = 0; i < d.BladeCount;)
        {
            int after = (int)d.Blades[i * 12 + 11], j = i;
            while (j < d.BladeCount && (int)d.Blades[j * 12 + 11] == after) j++;
            _bladeRuns.Add((after, i, j - i));
            i = j;
        }
    }

    private static unsafe ID3D11Buffer MakeBuffer<T>(ID3D11Device dev, T[] data, BindFlags flags) where T : unmanaged
    {
        fixed (T* p = data)
            return dev.CreateBuffer(new BufferDescription((uint)(data.Length * sizeof(T)), flags, ResourceUsage.Immutable),
                new SubresourceData((IntPtr)p));
    }

    private static void Grid(AnimeWorldData.Layer L, AnimeWorldData.Tree T, AnimeWorldData.Piece P, int mode, float x0, float y0, float x1, float y1,
        int nx, int ny, List<float> v, List<uint> idx, float pieceId = 0)
    {
        if (x1 <= x0 || y1 <= y0) return;
        uint b = (uint)(v.Count / 24);
        float up = 0;
        if (P != null) up = P.Top + P.H * 0.5f < P.Py ? 1 : -1;
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float px = x0 + (x1 - x0) * i / nx, py = y0 + (y1 - y0) * j / ny;
                v.Add(L.X + px * L.Scale); v.Add(L.Y + py * L.Scale);
                v.Add(px / L.W); v.Add(py / L.H);
                v.Add(T?.Slot ?? 0); v.Add(mode); v.Add(pieceId); v.Add(T?.Ti ?? 0);
                v.Add(T?.X ?? 0); v.Add(T?.Y ?? 0); v.Add(T?.M ?? 1); v.Add(T?.Ph ?? 0);
                v.Add(T?.Top ?? 0); v.Add(T?.Ccx ?? 337); v.Add(T?.Cr ?? 100); v.Add(T?.Cls ?? 1);
                v.Add(P?.Px ?? 0); v.Add(P?.Py ?? 0); v.Add(P?.Ph ?? 0); v.Add(P?.Rim ?? 0);
                v.Add(up); v.Add(P?.N ?? 1); v.Add(0); v.Add(0);
            }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                uint a = b + (uint)(j * (nx + 1) + i), c = a + (uint)(nx + 1);
                idx.Add(a); idx.Add(a + 1); idx.Add(c); idx.Add(a + 1); idx.Add(c + 1); idx.Add(c);
            }
    }

    private static void BuildTree(AnimeWorldData.Layer L, AnimeWorldData.Tree T, List<float> v, List<uint> idx)
    {
        if (T.X1 <= T.X0) return;
        float w = T.X1 - T.X0, h = T.Y1 - T.Y0;
        if (T.Cls == 3)
        {
            Grid(L, T, null, 2, T.X0, T.Y0, T.X1, T.Y1, 3, Math.Clamp((int)(h / 12), 4, 24), v, idx);
            return;
        }
        // kostur (deblo, grane i unutrašnjost krošnje) savija polje pomaka
        Grid(L, T, null, 0, T.X0, T.Y0, T.X1, T.Y1, Math.Clamp((int)(w / 24), 4, 24), Math.Clamp((int)(h / 16), 6, 40), v, idx);
        // grozdovi lišća: vise na zglobu, njišu se i talasaju (trake)
        for (int i = 0; i < T.Pieces.Count; i++)
        {
            var P = T.Pieces[i];
            if (P.K != 1 || P.X1 <= P.X0) continue;
            Grid(L, T, P, 1, P.X0 - 1, P.Y0 - 1, P.X1 + 1, P.Y1 + 1, 1, Math.Max(1, P.N), v, idx, i + 1);
        }
    }

    private static unsafe (ID3D11ShaderResourceView, ID3D11ShaderResourceView) LoadLayer(ID3D11Device dev, ID3D11DeviceContext ctx, string name)
    {
        using var col = ResBitmap(name + ".jpg");
        using var id = ResBitmap(name + "-id.png");
        int w = id.Width, h = id.Height;
        var cd = col.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var idd = id.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            // boja: BGR iz JPG-a, alfa iz PNG-a (boja je već množena alfom). Rub krošnji se izoštri: meki prijelaz alfe
            // (blijedi listići i poluprozirni rub koji krošnju čine mutnom) suzi se na usku rampu 48..208, a boja se
            // preračuna za novu alfu.
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                byte* c = (byte*)cd.Scan0 + y * cd.Stride, s = (byte*)idd.Scan0 + y * idd.Stride;
                int o = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    int a0 = s[x * 4 + 3], a = a0;
                    // samo pikseli stabala i grmlja (id stabla u R kanalu); meke sjene podnožja ostaju meke
                    if (s[x * 4 + 2] != 0) a = a0 <= 48 ? 0 : a0 >= 208 ? 255 : (a0 - 48) * 255 / 160;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = a0 == 0 ? 0 : c[x * 4 + k] * a / a0;
                        px[o + x * 4 + k] = (byte)Math.Min(Math.Min(v, a), 255);
                    }
                    px[o + x * 4 + 3] = (byte)a;
                }
            }
            var desc = new Texture2DDescription
            {
                Width = (uint)w, Height = (uint)h, MipLevels = 0, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget, MiscFlags = ResourceOptionFlags.GenerateMips
            };
            var tex = dev.CreateTexture2D(desc);
            fixed (byte* p = px) ctx.UpdateSubresource(tex, 0, null, (IntPtr)p, (uint)(w * 4), 0);
            var srv = dev.CreateShaderResourceView(tex);
            ctx.GenerateMips(srv);
            tex.Dispose();
            var d2 = new Texture2DDescription
            {
                Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource
            };
            using var t2 = dev.CreateTexture2D(d2, new[] { new SubresourceData(idd.Scan0, (uint)idd.Stride) });
            return (srv, dev.CreateShaderResourceView(t2));
        }
        finally { col.UnlockBits(cd); id.UnlockBits(idd); }
    }

    private static Bitmap ResBitmap(string name)
    {
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene." + name)
            ?? throw new FileNotFoundException("Nema slike scene: " + name);
        using var img = Image.FromStream(st);
        return new Bitmap(img);
    }

    /// <summary>Vjetar za ovaj okvir: naleti i odaziv svakog stabla (konstante za shader).</summary>
    private void Dynamics(float t)
    {
        int n = AnimeWind.Active(t, _gusts);
        var D = _dyn;
        Array.Clear(D);
        D[0] = t; D[1] = n; D[2] = _hor;
        for (int k = 0; k < n; k++) { D[4 + k * 4] = _gusts[k].X; D[5 + k * 4] = _gusts[k].Y; D[6 + k * 4] = _gusts[k].Z; D[7 + k * 4] = _gusts[k].W; }
        foreach (var T in _d.AllTrees)
        {
            int o = (17 + T.Slot) * 4;
            if (o + 4 > D.Length) break;
            float xs = T.X * 1.5f;
            var R = AnimeWind.Resp[Math.Clamp(T.Cls, 0, 4)];
            float G = AnimeWind.Wind(_gusts, n, xs, t);
            if (T.Cls == 3)
            {
                float Gs3 = AnimeWind.Lag(_gusts, n, xs, t, 0.2f, 0.5f), wpx = T.Cr * 2 * T.M;
                D[o] = wpx * 0.035f * (Gs3 - 0.22f); D[o + 1] = wpx * 0.012f * (0.35f + G);
                continue;
            }
            float Gs = AnimeWind.Lag(_gusts, n, xs, t, R.LagA, R.LagD), hgt = 1066 - T.Top;
            D[o] = T.Lean * hgt + T.Amp * R.Amp * (Gs - 0.22f) + 2.2f * R.Amp * AnimeWind.Noise1(t * 0.4f * R.Fq + T.Ph);
            D[o + 1] = (0.45f + 0.55f * G) * Math.Min(1.4f, R.Limb);
            D[o + 2] = R.Limb * (Gs - 0.18f);
            D[o + 3] = R.Slow ? Gs * 0.85f : G;
        }
    }

    private unsafe void Upload(ID3D11DeviceContext ctx)
    {
        var m = ctx.Map(_cb, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
        try { fixed (float* p = _dyn) Buffer.MemoryCopy(p, (void*)m.DataPointer, _dyn.Length * 4, _dyn.Length * 4); }
        finally { ctx.Unmap(_cb, 0); }
    }

    public void Draw(ID3D11DeviceContext ctx, float windTime)
    {
        Dynamics(windTime);
        Upload(ctx);
        ctx.VSSetConstantBuffer(3, _cb);
        ctx.PSSetConstantBuffer(3, _cb);
        ctx.OMSetBlendState(_over);
        ctx.VSSetShaderResource(14, _blades);
        int run = 0;
        foreach (var L in _layers)
        {
            // vlati koje engine crta prije ovog sloja
            run = DrawBlades(ctx, run, L.Li);
            ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            ctx.IASetInputLayout(_layout);
            ctx.IASetVertexBuffer(0, _vb, Stride, 0);
            ctx.IASetIndexBuffer(_ib, Format.R32_UInt, 0);
            ctx.VSSetShader(_vsTree);
            ctx.PSSetShader(_psTree);
            ctx.PSSetShaderResource(12, L.Col);
            ctx.PSSetShaderResource(13, L.Id);
            ctx.DrawIndexed((uint)L.Count, (uint)L.Start, 0);
            ctx.PSSetShaderResource(12, null);
            ctx.PSSetShaderResource(13, null);
        }
        DrawBlades(ctx, run, int.MaxValue);
        ctx.VSSetShaderResource(14, null);
    }

    private int DrawBlades(ID3D11DeviceContext ctx, int run, int before)
    {
        for (; run < _bladeRuns.Count && _bladeRuns[run].After < before; run++)
        {
            var r = _bladeRuns[run];
            ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            ctx.IASetInputLayout(null);
            ctx.VSSetShader(_vsBlade);
            ctx.PSSetShader(_psBlade);
            var m = ctx.Map(_cbRun, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
            unsafe { float* p = (float*)m.DataPointer; p[0] = r.Start; p[1] = p[2] = p[3] = 0; }
            ctx.Unmap(_cbRun, 0);
            ctx.VSSetConstantBuffer(4, _cbRun);
            ctx.Draw((uint)(r.Count * 30), 0);
        }
        return run;
    }

    public void Dispose()
    {
        foreach (var L in _layers) { L.Col.Dispose(); L.Id.Dispose(); }
        _layers.Clear();
        foreach (var x in new IDisposable[] { _vsTree, _vsBlade, _psTree, _psBlade, _layout, _vb, _ib, _cb, _cbRun, _over, _blades }) x?.Dispose();
    }
}

using System.Drawing.Imaging;
using System.Numerics;
using System.Reflection;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Svitac.Scenes;

/// <summary>
/// Generirana pozadina. Koordinate su u jedinicama dizajna 1280×720 (kao u pregledima); na širim ekranima
/// vidi se i lijevo od 0 i desno od 1280 (<see cref="SceneFrame.X0"/>, <see cref="SceneFrame.X1"/>).
/// </summary>
public abstract class Scene
{
    public const int DesignWidth = 1280, DesignHeight = 720;

    public abstract string Id { get; }
    /// <summary>Hrvatski naziv (prevodi se kroz L.T).</summary>
    public abstract string Name { get; }
    /// <summary>Ime HLSL datoteke u res/scenes (bez nastavka).</summary>
    public virtual string Shader => Id;
    /// <summary>Redci ispred shadera (npr. "#define ZIMA") kad više scena dijeli istu datoteku.</summary>
    public virtual string Defines => "";
    /// <summary>Slike iz res/scenes (npr. "macka-grafiti.jpg").</summary>
    public virtual string[] Textures => Array.Empty<string>();
    /// <summary>Trajanje petlje u sekundama i broj okvira petlje (kao u pregledu).</summary>
    public virtual double Period => 3;
    public virtual int Frames => 72;
    /// <summary>Glavna nijansa scene u stupnjevima: okreće se prema boji efekta.</summary>
    public virtual float BaseHue => 280;
    /// <summary>Jačine sloja sjaja, malog i velikog zamućenja, tonemap (0 = bez).</summary>
    public virtual float GlowLayer => 1;
    public virtual float GlowSmall => 2;
    public virtual float GlowBig => 1;
    public virtual float ToneMap => 0;
    /// <summary>Sigma malog i velikog zamućenja u jedinicama dizajna.</summary>
    public virtual float SmallSigma => 8;
    public virtual float BigSigma => 28;
    public virtual float Param0 => 0;

    /// <summary>Klizači scene na stranici pozadine (do 4); vrijednost u % dolazi u shader kao Opt.x..w = %/100.</summary>
    public virtual SceneOption[] Options => Array.Empty<SceneOption>();
    /// <summary>Trenutne vrijednosti klizača (postavi ih SceneGpu prije svakog okvira).</summary>
    public float[] CurrentOptions;
    public float[] DefaultOptions() => Options.Select(x => x.Default / 100f).ToArray();
    /// <summary>Sloj sjaja se prekriva (alfa) umjesto zbraja.</summary>
    public virtual bool GlowOver => false;
    /// <summary>Sjaj se računa iz cijele slike (pozadinski shader), ne iz vektorskog sloja.</summary>
    public virtual bool BloomMain => false;
    /// <summary>Sjaj samo od dijelova svjetlijih od praga (0 = sve).</summary>
    public virtual float BloomThreshold => 0;

    public readonly VecList BaseList = new();
    public readonly VecList GlowList = new();
    public readonly SceneData Data = new();

    private bool _inited;
    protected float VisX0 = 0, VisX1 = DesignWidth;
    /// <summary>Vidljivi raspon y (dizajn); izvan 0..720 kad je pozadina preko uspravnog i vodoravnog ekrana.</summary>
    protected float VisY0 = 0, VisY1 = DesignHeight;

    /// <summary>Pripremi okvir: napuni BaseList, GlowList i Data.</summary>
    public void Frame(SceneFrame f)
    {
        BaseList.Scale = GlowList.Scale = f.Scale;
        if (!_inited || Math.Abs(VisX0 - f.X0) > 1 || Math.Abs(VisY0 - f.Y0) > 1 || Math.Abs(VisY1 - f.Y1) > 1)
        {
            VisX0 = f.X0;
            VisX1 = f.X1;
            VisY0 = f.Y0;
            VisY1 = f.Y1;
            Init();
            _inited = true;
        }
        Draw(f);
    }

    /// <summary>Jednokratna priprema (slučajni rasporedi); poziva se i kad se promijeni širina ekrana.</summary>
    protected virtual void Init() { }
    protected virtual void Draw(SceneFrame f) { }

    // ---------------------------------------------------------------- pomoćno
    protected static Vector4 Rgb(int r, int g, int b, float a = 1) => new(r / 255f * a, g / 255f * a, b / 255f * a, a);
    protected static Vector4 Rgb((int r, int g, int b) c, float k = 1, float a = 1) => new(c.r / 255f * k * a, c.g / 255f * k * a, c.b / 255f * k * a, a);
    protected static Vector4 Mul(Vector4 c, float k) => new(c.X * k, c.Y * k, c.Z * k, c.W);

    /// <summary>Neonska paleta pregleda.</summary>
    protected static readonly (int r, int g, int b)[] Neon = { (0, 229, 255), (255, 0, 200), (140, 40, 255), (30, 90, 255) };
    protected static Vector4 Pal(double x, float k = 1)
    {
        x = (x % 1.0 + 1.0) % 1.0 * 4;
        int i = (int)x;
        double f = x - i;
        var a = Neon[i % 4];
        var b = Neon[(i + 1) % 4];
        return new Vector4(
            (float)((a.r * (1 - f) + b.r * f) / 255 * k),
            (float)((a.g * (1 - f) + b.g * f) / 255 * k),
            (float)((a.b * (1 - f) + b.b * f) / 255 * k), 1);
    }

    protected static List<Vector2> Bez(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int n = 30)
    {
        var o = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, m = 1 - t;
            o.Add(m * m * m * p0 + 3 * m * m * t * p1 + 3 * m * t * t * p2 + t * t * t * p3);
        }
        return o;
    }

    protected static Vector2 V(double x, double y) => new((float)x, (float)y);
}

/// <summary>
/// Popis trokuta (x, y, r, g, b, a; boje predmnožene alfom) za vektorski sloj.
/// Linije imaju zaobljene spojeve kao PIL (joint="curve").
/// </summary>
/// <summary>Klizač scene: ključ (spremljen u postavkama), naziv, raspon i zadano u %; Clock = vrijednost su minute od ponoći (prikaz 15:30).</summary>
public sealed record SceneOption(string Key, string Name, int Min, int Max, int Default, bool Clock = false)
{
    public string Format(int x) => Clock ? $"{x / 60}:{x % 60:00}" : $"{x} %";
}

public sealed class VecList
{
    public const int Floats = 6;
    public const int Stride = Floats * 4;
    private float[] _v = new float[6 * 4096];
    private int _n;     // broj vrhova
    public float Scale = 1;

    public int Count => _n;
    public ReadOnlySpan<float> Span => new(_v, 0, _n * Floats);
    public void Clear() { _n = 0; Blends.Clear(); }

    /// <summary>Promjene načina miješanja unutar popisa: od vrha Start dalje zbraja (Add) ili prekriva (predmnoženo).</summary>
    public readonly List<(int Start, bool Add)> Blends = new();
    public void Blend(bool add)
    {
        if (Blends.Count > 0 && Blends[^1].Start == _n) Blends[^1] = (_n, add);
        else Blends.Add((_n, add));
    }

    private void Vert(float x, float y, Vector4 c)
    {
        int i = _n * Floats;
        if (i + Floats > _v.Length) Array.Resize(ref _v, _v.Length * 2);
        _v[i] = x; _v[i + 1] = y; _v[i + 2] = c.X; _v[i + 3] = c.Y; _v[i + 4] = c.Z; _v[i + 5] = c.W;
        _n++;
    }

    public void Tri(Vector2 a, Vector2 b, Vector2 c, Vector4 col)
    {
        Vert(a.X, a.Y, col); Vert(b.X, b.Y, col); Vert(c.X, c.Y, col);
    }

    public void Tri(Vector2 a, Vector2 b, Vector2 c, Vector4 ca, Vector4 cb, Vector4 cc)
    {
        Vert(a.X, a.Y, ca); Vert(b.X, b.Y, cb); Vert(c.X, c.Y, cc);
    }

    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector4 col)
    {
        Tri(a, b, c, col);
        Tri(a, c, d, col);
    }

    public void Rect(float x0, float y0, float x1, float y1, Vector4 col) =>
        Quad(new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1), col);

    public void RectGrad(float x0, float y0, float x1, float y1, Vector4 top, Vector4 bottom)
    {
        Tri(new(x0, y0), new(x1, y0), new(x1, y1), top, top, bottom);
        Tri(new(x0, y0), new(x1, y1), new(x0, y1), top, bottom, bottom);
    }

    private int Segs(float r) => Math.Clamp((int)(r * Scale * 0.9f), 8, 72);

    /// <summary>Ispunjeni krug.</summary>
    public void Dot(float x, float y, float r, Vector4 col)
    {
        if (r <= 0) return;
        Ellipse(x, y, r, r, col);
    }

    public void Ellipse(float cx, float cy, float rx, float ry, Vector4 col, float rot = 0)
    {
        int n = Segs(Math.Max(rx, ry));
        float cr = MathF.Cos(rot), sr = MathF.Sin(rot);
        var c = new Vector2(cx, cy);
        Vector2 P(int i)
        {
            float a = i * MathF.Tau / n, x = rx * MathF.Cos(a), y = ry * MathF.Sin(a);
            return new Vector2(cx + x * cr - y * sr, cy + x * sr + y * cr);
        }
        var prev = P(0);
        for (int i = 1; i <= n; i++)
        {
            var p = P(i);
            Tri(c, prev, p, col);
            prev = p;
        }
    }

    /// <summary>Obrub elipse (luk od a0 do a1), kao C.ell iz pregleda.</summary>
    public void EllipseLine(float cx, float cy, float rx, float ry, float width, Vector4 col, float rot = 0, float a0 = 0, float a1 = MathF.Tau, int n = 0)
    {
        if (n <= 0) n = Math.Clamp((int)(Segs(Math.Max(rx, ry)) * Math.Abs(a1 - a0) / MathF.Tau) + 4, 8, 96);
        var pts = new List<Vector2>(n + 1);
        float cr = MathF.Cos(rot), sr = MathF.Sin(rot);
        for (int i = 0; i <= n; i++)
        {
            float a = a0 + (a1 - a0) * i / n, x = rx * MathF.Cos(a), y = ry * MathF.Sin(a);
            pts.Add(new Vector2(cx + x * cr - y * sr, cy + x * sr + y * cr));
        }
        Line(pts, width, col);
    }

    /// <summary>Izlomljena linija širine width (jedinice dizajna) sa zaobljenim spojevima i krajevima.</summary>
    public void Line(IReadOnlyList<Vector2> pts, float width, Vector4 col, bool closed = false, bool roundEnds = true)
    {
        if (pts == null || pts.Count == 0) return;
        float h = Math.Max(width, 0.5f) / 2;
        int cnt = pts.Count;
        int segs = closed ? cnt : cnt - 1;
        for (int i = 0; i < segs; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % cnt];
            var d = b - a;
            float len = d.Length();
            if (len < 1e-4f) continue;
            var nrm = new Vector2(-d.Y, d.X) / len * h;
            Quad(a + nrm, b + nrm, b - nrm, a - nrm, col);
        }
        // spojevi (i krajevi) kao krugovi; tanke linije ne trebaju puno segmenata
        if (h * Scale < 0.8f) return;
        int n = Math.Clamp((int)(h * Scale * 1.2f), 6, 24);
        for (int i = 0; i < cnt; i++)
        {
            bool end = !closed && (i == 0 || i == cnt - 1);
            if (end && !roundEnds) continue;
            if (!end && cnt > 2 && IsStraight(pts[(i + cnt - 1) % cnt], pts[i], pts[(i + 1) % cnt])) continue;
            Fan(pts[i], h, col, n);
        }
    }

    private static bool IsStraight(Vector2 a, Vector2 b, Vector2 c)
    {
        var u = b - a; var v = c - b;
        float lu = u.Length(), lv = v.Length();
        if (lu < 1e-4f || lv < 1e-4f) return true;
        return Vector2.Dot(u, v) / (lu * lv) > 0.97f;
    }

    private void Fan(Vector2 c, float r, Vector4 col, int n)
    {
        var prev = c + new Vector2(r, 0);
        for (int i = 1; i <= n; i++)
        {
            float a = i * MathF.Tau / n;
            var p = c + new Vector2(r * MathF.Cos(a), r * MathF.Sin(a));
            Tri(c, prev, p, col);
            prev = p;
        }
    }

    public void Line(Vector2 a, Vector2 b, float width, Vector4 col) => Line(new[] { a, b }, width, col);
    public void Line(float x0, float y0, float x1, float y1, float width, Vector4 col) => Line(new[] { new Vector2(x0, y0), new Vector2(x1, y1) }, width, col);

    /// <summary>Dužina s različitom bojom na krajevima (bez zaobljenja).</summary>
    public void Segment(Vector2 a, Vector2 b, float width, Vector4 ca, Vector4 cb)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-4f) return;
        var nrm = new Vector2(-d.Y, d.X) / len * (width / 2);
        Tri(a + nrm, b + nrm, b - nrm, ca, cb, cb);
        Tri(a + nrm, b - nrm, a - nrm, ca, cb, ca);
    }

    /// <summary>Ispunjeni mnogokut (i udubljeni) – rezanje ušiju.</summary>
    public void Polygon(IReadOnlyList<Vector2> pts, Vector4 col)
    {
        int n = pts.Count;
        if (n < 3) return;
        var idx = new List<int>(n);
        // orijentacija
        double area = 0;
        for (int i = 0; i < n; i++) { var a = pts[i]; var b = pts[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
        for (int i = 0; i < n; i++) idx.Add(area > 0 ? i : n - 1 - i);
        int guard = 0;
        while (idx.Count > 3 && guard++ < n * n)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                Vector2 a = pts[ia], b = pts[ib], c = pts[ic];
                float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (cross <= 0) continue;
                bool inside = false;
                for (int j = 0; j < idx.Count && !inside; j++)
                {
                    int k = idx[j];
                    if (k == ia || k == ib || k == ic) continue;
                    inside = InTri(pts[k], a, b, c);
                }
                if (inside) continue;
                Tri(a, b, c, col);
                idx.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) break;
        }
        if (idx.Count >= 3)
        {
            // ostatak (npr. samopresijecanje): lepeza
            for (int i = 1; i + 1 < idx.Count; i++) Tri(pts[idx[0]], pts[idx[i]], pts[idx[i + 1]], col);
        }
    }

    private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
        float d2 = (p.X - c.X) * (b.Y - c.Y) - (b.X - c.X) * (p.Y - c.Y);
        float d3 = (p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }
}

/// <summary>HLSL izvori iz res/scenes (ugrađeni u exe).</summary>
public static class SceneShaders
{
    private static readonly Dictionary<string, string> Cache = new();

    public static string Load(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var s)) return s;
            using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene." + name + ".hlsl")
                ?? throw new FileNotFoundException("Nema shadera scene: " + name);
            using var r = new StreamReader(st);
            s = r.ReadToEnd();
            Cache[name] = s;
            return s;
        }
    }

    public static string Common => Load("common");
    public static string Tail => Load("tail");
}

/// <summary>Slike scena (JPG/PNG iz res/scenes) i slike koje scena nacrta sama (npr. znakovi za Matrix).</summary>
public static class SceneTextures
{
    public static ID3D11ShaderResourceView Load(ID3D11Device dev, string name, Scene scene)
    {
        Bitmap bmp;
        if (scene is ITextureMaker tm && tm.Makes(name)) bmp = tm.Make(name);
        else
        {
            using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene." + name)
                ?? throw new FileNotFoundException("Nema slike scene: " + name);
            using var img = Image.FromStream(st);
            bmp = new Bitmap(img);
        }
        using (bmp) return Upload(dev, bmp);
    }

    public static unsafe ID3D11ShaderResourceView Upload(ID3D11Device dev, Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var d = new Texture2DDescription
            {
                Width = (uint)bmp.Width, Height = (uint)bmp.Height, MipLevels = 1, ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm, SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource
            };
            var init = new SubresourceData(data.Scan0, (uint)data.Stride);
            using var tex = dev.CreateTexture2D(d, new[] { init });
            return dev.CreateShaderResourceView(tex);
        }
        finally { bmp.UnlockBits(data); }
    }
}

/// <summary>Scena koja neke slike crta sama (umjesto iz datoteke).</summary>
public interface ITextureMaker
{
    bool Makes(string name);
    Bitmap Make(string name);
}

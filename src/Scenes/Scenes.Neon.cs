using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Neonski crteži iz pregleda (gen2.py): crtež je u koordinatama 640×360 pa se množi s 2.
/// Sve linije idu u sloj sjaja (zbraja se, zamućuje i dodaje kao u pregledu).
/// </summary>
internal abstract class NeonDrawingScene : Scene
{
    protected const float S = 2;
    public override double Period => 3;
    public override int Frames => 72;
    public override string Shader => "gradijent";
    protected double K;      // okvir petlje (decimalno, 0..72)
    protected float T;       // 2π·petlja

    protected (int r, int g, int b) BgTop = (4, 0, 14), BgBottom = (10, 0, 24);

    protected override void Draw(SceneFrame f)
    {
        K = f.Loop * Frames;
        T = (float)(f.Loop * Math.PI * 2);
        Data.Set(0, BgTop.r / 255f, BgTop.g / 255f, BgTop.b / 255f, 0);
        Data.Set(1, BgBottom.r / 255f, BgBottom.g / 255f, BgBottom.b / 255f, 0);
        Picture(f);
    }

    protected abstract void Picture(SceneFrame f);

    protected static Vector2 P(double x, double y) => new((float)(x * S), (float)(y * S));
    protected static Vector4 C((int r, int g, int b) c, double k = 1) => new((float)(c.r / 255.0 * k), (float)(c.g / 255.0 * k), (float)(c.b / 255.0 * k), 1);
    protected static Vector4 Pc(double x, double k = 1) => Pal(x, (float)k);

    protected void Ln(IEnumerable<(double x, double y)> pts, Vector4 col, double w = 2, bool closed = false) =>
        GlowList.Line(pts.Select(p => P(p.x, p.y)).ToList(), (float)(w * S), col, closed);
    protected void Ln(IEnumerable<Vector2> pts, Vector4 col, double w = 2, bool closed = false) =>
        GlowList.Line(pts.Select(p => p * S).ToList(), (float)(w * S), col, closed);
    protected void Ell(double cx, double cy, double rx, double ry, Vector4 col, double w = 2, double rot = 0, int n = 60, double a0 = 0, double a1 = Math.PI * 2) =>
        GlowList.EllipseLine((float)(cx * S), (float)(cy * S), (float)(rx * S), (float)(ry * S), (float)(w * S), col, (float)rot, (float)a0, (float)a1, n);
    protected void Dot(double x, double y, double r, Vector4 col) => GlowList.Dot((float)(x * S), (float)(y * S), (float)(r * S), col);

    protected static List<Vector2> Bz((double, double) p0, (double, double) p1, (double, double) p2, (double, double) p3, int n = 30) =>
        Bez(V(p0.Item1, p0.Item2), V(p1.Item1, p1.Item2), V(p2.Item1, p2.Item2), V(p3.Item1, p3.Item2), n);

    protected void Ground(double y, (int r, int g, int b) col) =>
        Ln(new[] { (60.0, y), (580.0, y) }, C((col.r / 3, col.g / 3, col.b / 3)), 1.5);

    protected static (int r, int g, int b) PalI(double x)
    {
        var v = Pal(x);
        return ((int)(v.X * 255), (int)(v.Y * 255), (int)(v.Z * 255));
    }
}

internal sealed class NeonSpiderScene : NeonDrawingScene
{
    public override string Id => "pauk";
    public override string Name => "Pauk (neon)";
    public override float BaseHue => 290;

    protected override void Picture(SceneFrame f)
    {
        float t = T;
        double cx = 320, cy = 150;
        var web = C((30, 10, 60));
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6;
            Ln(new[] { (cx, cy), (cx + 400 * Math.Cos(a), cy + 400 * Math.Sin(a)) }, web, 1);
        }
        for (int r = 40; r < 400; r += 45)
            Ln(Enumerable.Range(0, 13).Select(i => (cx + r * Math.Cos(i * Math.PI / 6), cy + r * Math.Sin(i * Math.PI / 6))), web, 1);
        double by = 190 + 12 * Math.Sin(t);
        Ln(new[] { (320.0, 0.0), (320.0, by - 60) }, Pc(0.0), 1);
        Ell(320, by - 20, 30, 40, Pc(0.25), 3);
        Ell(320, by + 30, 18, 16, Pc(0.0), 3);
        Ln(new[] { (306.0, by - 35), (320.0, by - 25), (334.0, by - 35) }, Pc(0.5), 2);
        Ln(new[] { (306.0, by - 15), (320.0, by - 5), (334.0, by - 15) }, Pc(0.5), 2);
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 4; i++)
            {
                double w = Math.Sin(t * 2 + i * 1.3 + (side > 0 ? Math.PI : 0)) * 0.12;
                double a = (-50 + i * 33) * Math.PI / 180 + w;
                var b = (320.0 + side * 14, by + 26 + i * 3);
                var k1 = (b.Item1 + side * 55 * Math.Cos(a), b.Item2 - 55 * Math.Sin(a) - 25);
                var k2 = (k1.Item1 + side * 45 * Math.Cos(a - 1.1), k1.Item2 - 45 * Math.Sin(a - 1.1) + 20);
                Ln(new[] { b, k1, k2 }, Pc(i % 2 == 1 ? 0.0 : 0.15), 2.5);
            }
        foreach (int e in new[] { -6, 6 }) Dot(320 + e, by + 36, 2.5, Pc(0.25));
    }
}

internal sealed class NeonLionScene : NeonDrawingScene
{
    public override string Id => "lav";
    public override string Name => "Lav (neon)";
    public override float BaseHue => 280;

    protected override void Picture(SceneFrame f)
    {
        float t = T;
        double cx = 320, cy = 180;
        int n = 28;
        for (int i = 0; i < n; i++)
        {
            double a = i / (double)n * 2 * Math.PI, l = 95 + 18 * Math.Sin(t + a * 3), a2 = a + Math.PI / n, a3 = a + 2 * Math.PI / n;
            Ln(new[] { (cx + 62 * Math.Cos(a), cy + 62 * Math.Sin(a)), (cx + l * Math.Cos(a2), cy + l * Math.Sin(a2)), (cx + 62 * Math.Cos(a3), cy + 62 * Math.Sin(a3)) },
                Pc(i / (double)n * 0.5 + 0.5 * K / Frames + 0.1), 2);
        }
        Ell(cx, cy + 5, 50, 58, Pc(0.0), 3);
        int k = f.Frame;
        foreach (int e in new[] { -1, 1 })
        {
            Ln(new[] { (cx + e * 30, cy - 10), (cx + e * 18, cy - 14), (cx + e * 8, cy - 8) }, Pc(0.25), 2.5);
            double bl = (k % 36) > 2 ? 1 : 0.2;
            Dot(cx + e * 20, cy - 6, 3 * bl, Pc(0.0));
            Ell(cx + e * 38, cy - 48, 10, 10, Pc(0.15), 2.5, a0: Math.PI, a1: 2 * Math.PI);
        }
        Ln(new[] { (cx - 10, cy + 15), (cx + 10, cy + 15), (cx, cy + 27) }, Pc(0.25), 2.5, true);
        Ln(new[] { (cx, cy + 27), (cx, cy + 35) }, Pc(0.25), 2);
        Ell(cx - 9, cy + 35, 9, 6, Pc(0.25), 2, a0: 0, a1: Math.PI);
        Ell(cx + 9, cy + 35, 9, 6, Pc(0.25), 2, a0: 0, a1: Math.PI);
        foreach (int e in new[] { -1, 1 })
            for (int j = 0; j < 3; j++)
                Ln(new[] { (cx + e * 20, cy + 28 + j * 5), (cx + e * 52, cy + 20 + j * 9) }, Pc(0.6), 1);
    }
}

internal sealed class NeonCatScene : NeonDrawingScene
{
    public override string Id => "macka";
    public override string Name => "Mačka (neon)";
    public override float BaseHue => 280;

    protected override void Picture(SceneFrame f)
    {
        float t = T;
        double x0 = 320, y0 = 300;
        Ground(y0, PalI(0.75));
        var body = Bz((x0 - 55, y0), (x0 - 75, y0 - 90), (x0 - 30, y0 - 130), (x0, y0 - 130));
        body.AddRange(Bz((x0, y0 - 130), (x0 + 30, y0 - 130), (x0 + 75, y0 - 90), (x0 + 55, y0)).Skip(1));
        Ln(body, Pc(0.25), 3);
        double hx = x0, hy = y0 - 160 + 3 * Math.Sin(t);
        Ell(hx, hy, 40, 34, Pc(0.0), 3);
        int k = f.Frame;
        foreach (int e in new[] { -1, 1 })
        {
            double tw = e > 0 ? Math.Sin(t * 2) * 4 : 0;
            Ln(new[] { (hx + e * 34, hy - 18), (hx + e * 36, hy - 58 + tw), (hx + e * 12, hy - 32) }, Pc(0.0), 3);
            double bl = k >= 30 && k <= 33 ? 0.15 : 1;
            Ell(hx + e * 15, hy - 3, 7, 7 * bl, Pc(0.6), 2);
            Ln(new[] { (hx + e * 15, hy - 6 * bl), (hx + e * 15, hy + 6 * bl) }, Pc(0.25), 1);
            foreach (int j in new[] { -1, 0, 1 })
                Ln(new[] { (hx + e * 12, hy + 12 + j * 2), (hx + e * 55, hy + 10 + j * 10) }, Pc(0.5), 1);
        }
        Ln(new[] { (hx - 5, hy + 8), (hx + 5, hy + 8), (hx, hy + 13) }, Pc(0.25), 2, true);
        double sw = Math.Sin(t) * 0.6;
        var tail = Bz((x0 + 55, y0 - 5), (x0 + 120, y0), (x0 + 120 + 50 * Math.Sin(sw), y0 - 80), (x0 + 95 + 60 * Math.Sin(sw * 1.4), y0 - 140));
        Ln(tail, Pc(0.15), 3);
        Ln(new[] { (x0 - 25, y0), (x0 - 22, y0 - 50) }, Pc(0.25), 2);
        Ln(new[] { (x0 + 25, y0), (x0 + 22, y0 - 50) }, Pc(0.25), 2);
    }
}

/// <summary>Neonski grad (gen2.py: city) – obrisi zgrada, prozori, most s automobilima, odraz u vodi.</summary>
internal sealed class NeonCityScene : NeonDrawingScene
{
    public override string Id => "neonski-grad";
    public override string Name => "Neonski grad";
    public override string Shader => "grad-obrisi";
    public override float BaseHue => 290;
    private const double HZ = 250;
    private readonly List<(double x, double w, double h, double r)> _far = new(), _near = new();
    private readonly List<(double x, double y, double ph, int ci, double sp)> _wins = new();

    protected override void Init()
    {
        var rc = new Random(11);
        double x0 = VisX0 / S - 10, x1 = VisX1 / S + 10;
        List<(double, double, double, double)> Mk(int minw, int maxw, int minh, int maxh, double start)
        {
            var o = new List<(double, double, double, double)>();
            double x = start;
            while (x < x1) { double w = rc.Next(minw, maxw), h = rc.Next(minh, maxh); o.Add((x, w, h, rc.NextDouble())); x += w + rc.Next(0, 8); }
            return o;
        }
        _far.Clear(); _near.Clear(); _wins.Clear();
        _far.AddRange(Mk(25, 55, 60, 150, x0));
        _near.AddRange(Mk(40, 85, 90, 210, x0 + 5));
        foreach (var (x, w, h, r) in _near)
            for (double wy = 250 - h + 14; wy < 244; wy += 11)
                for (double wx = x + 6; wx < x + w - 8; wx += 9)
                    if (rc.NextDouble() < 0.45) _wins.Add((wx, wy, rc.NextDouble(), rc.Next(0, 3), rc.NextDouble()));
    }

    protected override void Picture(SceneFrame f)
    {
        double t = f.Loop;
        int k = f.Frame;
        Data.Set(2, (float)(HZ * S), 0, 0, 0);
        int mark = GlowList.Count;
        foreach (var (x, w, h, r) in _far)
        {
            BaseList.Rect((float)(x * S), (float)((HZ - h) * S), (float)((x + w) * S), (float)(HZ * S), Rgb(14, 0, 30));
            Ln(new[] { (x, HZ), (x, HZ - h), (x + w, HZ - h), (x + w, HZ) }, Pc(0.5 + r * 0.2, 0.35), 1);
        }
        foreach (var (x, w, h, r) in _near)
        {
            BaseList.Rect((float)(x * S), (float)((HZ - h) * S), (float)((x + w) * S), (float)(HZ * S), Rgb(6, 0, 14));
            Ln(new[] { (x, HZ), (x, HZ - h), (x + w, HZ - h), (x + w, HZ) }, Pc(r * 0.5), 2);
            if (r > 0.7)
            {
                Ln(new[] { (x + w / 2, HZ - h), (x + w / 2, HZ - h - 25) }, Pc(0.25), 1.5);
                Dot(x + w / 2, HZ - h - 25, 2.5, (k / 12) % 2 == 1 ? Rgb(255, 40, 60) : Rgb(80, 0, 10));
            }
        }
        foreach (var (wx, wy, ph, ci, sp) in _wins)
        {
            double on = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (t * (1 + ci) + ph));
            on = on > 0.25 ? 1 : 0.15;
            GlowList.Rect((float)(wx * S), (float)(wy * S), (float)((wx + 4) * S), (float)((wy + 5) * S), Pc(ci * 0.25, 0.8 * on));
        }
        // neonski natpis
        double sx = 470, sy = 110, fl = k is 20 or 21 or 50 ? 0.2 : 1;
        var box = new List<(double, double)>();
        for (int i = 0; i <= 40; i++)
        {
            // zaobljeni pravokutnik 70×26, polumjer 6
            double a = i / 40.0 * 4;
            int q = (int)Math.Min(3, Math.Floor(a));
            double u = (a - q) * Math.PI / 2;
            double ccx = q is 0 or 3 ? sx + 64 : sx + 6, ccy = q is 0 or 1 ? sy + 20 : sy + 6;
            double ang = q * Math.PI / 2 + u;
            box.Add((ccx + 6 * Math.Cos(ang), ccy + 6 * Math.Sin(ang)));
        }
        Ln(box, Pc(0.25, fl), 2, true);
        Ln(new[] { (sx + 12, sy + 19), (sx + 22, sy + 7), (sx + 32, sy + 19), (sx + 42, sy + 7), (sx + 58, sy + 19) }, Pc(0.0, fl), 2);
        // most i automobili
        double by = 232;
        double bx0 = VisX0 / S, bx1 = VisX1 / S;
        Ln(new[] { (bx0, by), (bx1, by) }, Pc(0.6), 1.5);
        double span = bx1 - bx0 + 40;
        int cars = (int)(span / 46) + 1;
        for (int i = 0; i < cars; i++)
        {
            double xx = Mod(i * 46 + t * 640, span) + bx0 - 20;
            Ln(new[] { (xx, by - 3), (xx + 14, by - 3) }, Rgb(255, 220, 120), 2);
            double xx2 = Mod(i * 46 + 23 - t * 640, span) + bx0 - 20;
            Ln(new[] { (xx2, by - 6), (xx2 + 12, by - 6) }, Rgb(255, 30, 60), 2);
        }
        // odraz: sloj sjaja i zgrade zrcaljeni oko obzora, valovito, sve tamnije prema dolje
        Mirror(GlowList, mark, t, 0.45f);
        int bc = BaseList.Count;
        Mirror(BaseList, 0, t, 0.35f, bc, false);
    }

    private static double Mod(double a, double m) => ((a % m) + m) % m;

    private void Mirror(VecList list, int from, double t, float gain, int to = -1, bool wave = true)
    {
        var src = list.Span.ToArray();
        int end = to < 0 ? list.Count : to;
        float hz = (float)(HZ * S);
        for (int v = from; v + 2 < end; v += 3)
        {
            var tri = new Vector2[3];
            var col = new Vector4[3];
            bool any = false;
            for (int j = 0; j < 3; j++)
            {
                int o = (v + j) * VecList.Floats;
                float x = src[o], y = src[o + 1];
                float dy = hz - y;
                if (dy < 0) dy = 0;
                any |= dy > 0.5f;
                float yy = hz + dy;
                float shift = wave ? (float)(3 * S * Math.Sin(dy / (6 * S) + t * 2 * Math.PI * 2)) : 0;
                float k = wave ? gain * MathF.Exp(-dy / (60 * S)) : gain;
                tri[j] = new Vector2(x + shift, yy);
                col[j] = new Vector4(src[o + 2] * k, src[o + 3] * k, src[o + 4] * k, list == BaseList ? src[o + 5] : src[o + 5] * k);
            }
            if (any) list.Tri(tri[0], tri[1], tri[2], col[0], col[1], col[2]);
        }
    }
}

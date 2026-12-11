using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Svitac.Scenes;

/// <summary>
/// Mačka u cvijeću (cat.py): naivna slika, crna mačka žutih očiju u šarenom cvjetnom polju.
/// Pozadina s potezima kista je slika; cvijeće (njiše se, latice se vrte), mačka i pelud su vektori.
/// </summary>
internal sealed class CatFlowersScene : Scene
{
    public override string Id => "macka-u-cvijecu";
    public override string Name => "Mačka u cvijeću";
    public override string Shader => "cvijece";
    public override string[] Textures => new[] { "cvijece.jpg" };
    public override float BaseHue => 50;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;

    private const float W = DesignWidth, H = DesignHeight;

    private sealed class Fl
    {
        public float X, Y, R, Ph, Sp; public int K, Np, Layer; public Vector4[] Cs = new Vector4[5];
    }
    private static List<Fl> _fl;
    private static List<float[]> _pollen;

    private static void LoadData()
    {
        if (_fl != null) return;
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene.cvijece.txt");
        using var r = new StreamReader(st!);
        var fl = new List<Fl>(); var po = new List<float[]>();
        string line;
        while ((line = r.ReadLine()) != null)
        {
            if (line.Length < 2) continue;
            var rows = line[2..].Split(';').Select(e => e.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToList();
            if (line[0] == 'P') po = rows;
            else if (line[0] == 'F')
                foreach (var a in rows)
                {
                    var f = new Fl { X = a[0], Y = a[1], R = a[2], K = (int)a[3], Ph = a[4], Np = (int)a[5], Layer = (int)a[6], Sp = a[7] };
                    for (int j = 0; j < 5; j++) f.Cs[j] = Rgb((int)a[8 + j * 3], (int)a[9 + j * 3], (int)a[10 + j * 3]);
                    fl.Add(f);
                }
        }
        _pollen = po; _fl = fl;
    }

    protected override void Init() => LoadData();

    /// <summary>Pomaci kopija (širina 1280) potrebni da se pokrije vidljivi dio širokog zaslona.</summary>
    private IEnumerable<float> Offsets(float x, float margin)
    {
        for (int n = -3; n <= 3; n++)
        {
            float xx = x + n * W;
            if (xx > VisX0 - margin && xx < VisX1 + margin) yield return n * W;
        }
    }

    private static void PilEllipse(VecList d, float x0, float y0, float x1, float y1, Vector4 c) =>
        d.Ellipse((x0 + x1) / 2, (y0 + y1) / 2, Math.Abs(x1 - x0) / 2, Math.Abs(y1 - y0) / 2, c);

    private static void Flower(VecList d, Fl f, double T, float ox, float oy = 0)
    {
        float x = f.X + ox, y = f.Y + oy, r = f.R, H = CatFlowersScene.H + oy;
        float sw = (float)Math.Sin(T + f.Ph) * r * 0.15f, hx = x + sw;
        d.Line(new[] { V(x, H + 20), V(x + sw * 0.3f, (y + H) / 2), V(hx, y) }, Math.Max(2, (int)(r / 9)), Rgb(50, 110, 50));
        float lx = x + sw * 0.4f, ly = y + (H - y) * 0.45f;
        foreach (var s in new[] { -1f, 1f })
            d.Polygon(new[] { V(lx, ly), V(lx + s * r * 0.8f, ly - r * 0.35f), V(lx + s * r * 1.1f, ly - r * 0.05f), V(lx + s * r * 0.5f, ly + r * 0.1f) }, Rgb(60, 135, 60));
        var cs = f.Cs; double rot = f.Sp * T / 6 + f.Ph;
        switch (f.K)
        {
            case 0:
                float[] rr0 = { 1, 0.75f, 0.5f, 0.28f };
                for (int j = 0; j < 4; j++) d.Dot(hx, y, r * rr0[j], cs[j]);
                for (int j = 0; j < f.Np * 2; j++)
                {
                    double a = rot + j / (f.Np * 2.0) * 6.28;
                    d.Dot(hx + r * 0.88f * (float)Math.Cos(a), y + r * 0.88f * (float)Math.Sin(a), 2.5f, cs[4]);
                }
                break;
            case 1:
                int n = f.Np;
                for (int j = 0; j < n; j++)
                {
                    double a = rot + j / (double)n * 6.28;
                    float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                    float px = hx + r * 0.6f * ca, py = y + r * 0.6f * sa;
                    var pts = new List<Vector2>(16);
                    for (int q = 0; q < 16; q++)
                    {
                        float b = 6.28f * q / 15, cb = MathF.Cos(b), sb = MathF.Sin(b);
                        pts.Add(V(px + r * 0.45f * ca * cb - r * 0.2f * sa * sb, py + r * 0.45f * sa * cb + r * 0.2f * ca * sb));
                    }
                    pts.RemoveAt(15);
                    d.Polygon(pts, cs[0]);
                    d.Line(pts, 1, cs[1], closed: true);
                }
                d.Dot(hx, y, r * 0.35f, cs[2]); d.Dot(hx, y, r * 0.15f, cs[3]);
                break;
            case 2:
                for (int j = 0; j < 7; j++)
                {
                    float yy = y + j * r * 0.28f - r, ww = r * 0.32f * (1 - j / 10f);
                    PilEllipse(d, hx - ww - r * 0.2f, yy - ww * 0.5f, hx - r * 0.2f + ww * 0.6f, yy + ww * 0.5f, cs[j % 2]);
                    PilEllipse(d, hx + r * 0.2f - ww * 0.6f, yy - ww * 0.5f, hx + r * 0.2f + ww, yy + ww * 0.5f, cs[j % 2]);
                }
                break;
            default:
                d.Dot(hx, y, r, cs[0]);
                for (int j = 0; j < 3; j++)
                {
                    float rr = r * (0.8f - j * 0.25f); int nn = (int)(8 + rr / 3);
                    for (int q = 0; q < nn; q++)
                    {
                        double a = rot * (1 + j) + q / (double)nn * 6.28;
                        d.Dot(hx + rr * (float)Math.Cos(a), y + rr * (float)Math.Sin(a), 3, cs[1 + j]);
                    }
                }
                d.Dot(hx, y, r * 0.2f, cs[4]);
                break;
        }
    }

    private static void Thick(VecList d, List<Vector2> pts, float w0, float w1, Vector4 c)
    {
        for (int i = 0; i < pts.Count; i++) d.Dot(pts[i].X, pts[i].Y, w0 + (w1 - w0) * i / (pts.Count - 1f), c);
    }

    private static void Cat(VecList d, double k, double T, float bottom)
    {
        var BLK = Rgb(18, 16, 26);
        float cx = 640, bob = 3 * (float)Math.Sin(T);
        float sw = (float)Math.Sin(T) * 25;
        var tail = Bez(V(560, 640), V(420, 640), V(400 + sw * 0.3f, 420), V(470 + sw, 330), 60);
        Thick(d, tail, 26, 16, BLK);
        var tp = tail[^1];
        var cur = new List<Vector2>();
        for (int j = 0; j < 30; j++)
        {
            double a = Math.PI + j * 0.22; float rr = 22 * (1 - j / 30f);
            cur.Add(V(tp.X + rr * Math.Cos(a) + 22, tp.Y + rr * Math.Sin(a)));
        }
        Thick(d, cur, 15, 8, BLK);
        var lft = Bez(V(cx - 55, 290), V(cx - 120, 330), V(cx - 185, 480), V(cx - 165, H + 10), 30);
        var body = new List<Vector2>(lft);
        for (int i = lft.Count - 1; i >= 0; i--) body.Add(V(2 * cx - lft[i].X, lft[i].Y));
        d.Polygon(body, BLK);
        PilEllipse(d, cx - 165, 460, cx + 170, H + 120, BLK);
        if (bottom > H + 100) d.Polygon(new[] { V(cx - 167, 640), V(cx + 172, 640), V(cx + 172, bottom), V(cx - 167, bottom) }, BLK);   // tijelo ide do dna uspravnog ekrana
        float hy = 215 + bob;
        d.Ellipse(cx, hy, 125, 95, BLK);
        float tw = 12 * (float)Math.Pow(Math.Max(0, Math.Sin(T * 2)), 6);
        d.Polygon(new[] { V(cx - 118, hy - 30), V(cx - 110, hy - 160), V(cx - 35, hy - 85) }, BLK);
        d.Polygon(new[] { V(cx + 118, hy - 30), V(cx + 110 + tw * 0.5f, hy - 160 + tw), V(cx + 35, hy - 85) }, BLK);
        // odsjaj (PIL arc: kutovi u stupnjevima, y prema dolje)
        d.EllipseLine(cx, hy, 110, 80, 4, Rgb(60, 55, 80), 0, 200 * MathF.PI / 180, 250 * MathF.PI / 180);
        d.EllipseLine(cx, 515, 140, 185, 5, Rgb(50, 46, 70), 0, 200 * MathF.PI / 180, 240 * MathF.PI / 180);
        float bl = 1;
        if (k >= 44 && k < 48) bl = new[] { 0.5f, 0.1f, 0.1f, 0.5f }[(int)k - 44];
        float look = 10 * (float)Math.Sin(T);
        foreach (var e in new[] { -1, 1 })
        {
            float ex = cx + e * 52, ey = hy - 5, rx = 40, ry = 26 * bl;
            var pts = new List<Vector2>(40);
            for (int q = 0; q < 40; q++)
            {
                float a = 6.28f * q / 39, s = MathF.Sin(a);
                pts.Add(V(ex + rx * MathF.Cos(a), ey - ry * s * (s > 0 ? 1.15f : 0.85f)));
            }
            pts.RemoveAt(39);
            d.Polygon(pts, Rgb(250, 215, 40));
            d.Line(pts, 1, Rgb(200, 160, 20), closed: true);
            if (bl > 0.3f)
            {
                float px = ex + look;
                PilEllipse(d, px - 7, ey - ry * 0.95f, px + 7, ey + ry * 0.85f, Rgb(15, 12, 10));
                PilEllipse(d, px - 12, ey - ry * 0.6f, px - 6, ey - ry * 0.6f + 6, Rgb(255, 255, 235));
            }
        }
        d.Polygon(new[] { V(cx - 9, hy + 30), V(cx + 9, hy + 30), V(cx, hy + 40) }, Rgb(60, 50, 70));
        d.Line(cx, hy + 40, cx - 12, hy + 52, 3, Rgb(70, 60, 80));
        d.Line(cx, hy + 40, cx + 12, hy + 52, 3, Rgb(70, 60, 80));
        foreach (var e in new[] { -1, 1 })
        {
            float[] dys = { -6, 4, 14 };
            for (int j = 0; j < 3; j++)
            {
                float dy = dys[j], w = 3 * (float)Math.Sin(T * 2 + j);
                d.Line(new[] { V(cx + e * 30, hy + 38 + dy * 0.3f), V(cx + e * 120, hy + 28 + dy * 1.6f + w), V(cx + e * 190, hy + 18 + dy * 2.6f + w * 1.5f) }, 2, Rgb(240, 235, 225));
            }
        }
    }

    protected override void Draw(SceneFrame f)
    {
        double k = f.Loop * 72, T = 2 * Math.PI * f.Loop;
        var d = BaseList;
        foreach (var fl in _fl) if (fl.Layer == 0) foreach (var o in Offsets(fl.X, fl.R * 1.4f)) Flower(d, fl, T, o);
        // ispod slike (uspravni ekran uz vodoravni): polje se nastavlja kopijama cvijeća pomaknutim prema dolje
        for (float oy = H * 0.5f; oy < VisY1 - H * 0.2f; oy += H * 0.5f)
            foreach (var fl in _fl)
                if (fl.Y + oy > H + fl.R && fl.Y + oy - fl.R * 1.5f < VisY1)
                    foreach (var o in Offsets(fl.X + oy * 0.37f, fl.R * 1.4f)) Flower(d, fl, T, o + oy * 0.37f, oy);
        Cat(d, k, T, VisY1 + 10);
        foreach (var fl in _fl) if (fl.Layer == 1) foreach (var o in Offsets(fl.X, fl.R * 1.4f)) Flower(d, fl, T, o);
        for (int i = 0; i < _pollen.Count; i++)
        {
            var p = _pollen[i];
            float yy = (float)(((p[1] - f.Loop * H * 0.3 * (1 + i % 2)) % H + H) % H);
            float xx = p[0] + 12 * (float)Math.Sin(T * (1 + i % 2) + p[2] * 6);
            for (float y = yy + MathF.Floor((VisY0 - yy) / H) * H; y < VisY1 + 4; y += H)
                foreach (var o in Offsets(xx, 4)) d.Dot(xx + o, y, 3, Rgb(255, 250, 220));
        }
    }
}

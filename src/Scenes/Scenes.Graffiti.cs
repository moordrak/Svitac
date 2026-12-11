using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Grafiti (graf.py, dog_graf.py): crno-crveno-žuti crtež na krem zidu, linije "kuhaju" (tri inačice
/// podrhtavanja koje se izmjenjuju 6× u sekundi), boja curi, zrno papira. Sve se crta vektorski na GPU-u.
/// </summary>
internal abstract class GraffitiScene : Scene
{
    public override string Shader => "grafiti";
    public override double Period => 4;
    public override int Frames => 48;
    public override float BaseHue => 0;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;

    protected static readonly Vector4 BLK = Rgb(17, 15, 15), RED = Rgb(214, 30, 30), YEL = Rgb(246, 205, 30), WHT = Rgb(245, 240, 230);
    protected int K;
    protected double T, Tl;
    protected Random R0;

    protected readonly List<(int kind, float x, float y, float s, int sd, Vector4 c)> Marks = new();
    protected readonly List<(float x, float y, float r, Vector4 c)> Spl = new();
    protected readonly List<(float x, float y, float L, double ph, Vector4 c, float w)> Dr = new();
    protected readonly List<(float x0, float y0, float x1, float y1, Vector4 c, int w)> Strokes = new();

    /// <summary>Područje bez šara u pozadini (životinja).</summary>
    protected abstract bool Keep(float x, float y);

    protected void InitMarks(bool dog)
    {
        R0 = new Random(dog ? 3 : 2);
        float x0 = VisX0 + 30, x1 = VisX1 - 30, wide = Math.Max(1f, (VisX1 - VisX0) / DesignWidth);
        Marks.Clear(); Spl.Clear(); Dr.Clear(); Strokes.Clear();
        var four = new[] { BLK, RED, BLK, YEL };
        var three = new[] { BLK, RED, BLK };
        for (int i = 0; i < (int)(70 * wide); i++)
        {
            float x = (float)R0.U(x0, x1), y = (float)R0.U(30, DesignHeight - 30);
            if (!Keep(x, y)) continue;
            Marks.Add((R0.Next(5), x, y, (float)R0.U(10, 40), R0.Next(1000), four[R0.Next(4)]));
        }
        for (int i = 0; i < (int)(160 * wide); i++)
            Spl.Add(((float)R0.U(VisX0, VisX1), (float)R0.U(0, DesignHeight), (float)R0.U(1.5, 7), three[R0.Next(3)]));
        {
            for (int i = 0; i < 14; i++) Dr.Add(((float)R0.U(470, 810), (float)R0.U(420, 520), (float)R0.U(60, 220), R0.NextDouble(), three[R0.Next(3)], (float)R0.U(2, 5)));
        }
        for (int i = 0; i < (int)(10 * wide); i++) Dr.Add(((float)R0.U(x0 + 30, x1 - 30), (float)R0.U(80, 400), (float)R0.U(40, 160), R0.NextDouble(), RED, (float)R0.U(2, 4)));
        for (int i = 0; i < (int)(9 * wide); i++)
        {
            float x = R0.NextDouble() < 0.5 ? (float)R0.U(Math.Min(30, x0), 330) : (float)R0.U(950, Math.Max(1250, x1));
            if (wide > 1.05f && R0.NextDouble() < 0.4) x = (float)R0.U(x0, x1);
            float y = (float)R0.U(40, 680), a = (float)R0.U(-0.6, 0.6), L = (float)R0.U(60, 170);
            if (!Keep(x, y)) continue;
            Strokes.Add((x, y, x + L * MathF.Cos(a), y + L * MathF.Sin(a), new[] { RED, BLK, RED, YEL }[R0.Next(4)], R0.Next(8, 18)));
        }
        for (int i = 0; i < (int)(8 * wide); i++) Dr.Add(((float)R0.U(x0, x1), -5, (float)R0.U(60, 200), R0.NextDouble(), new[] { RED, BLK }[R0.Next(2)], (float)R0.U(3, 6)));
        // iznad i ispod slike (uspravni ekran uz vodoravni): zid se nastavlja istom gustoćom šara; zaseban niz slučajnih
        // brojeva, da slika u sredini ostane ista
        var r2 = new Random(dog ? 13 : 12);
        foreach (var (ya, yb) in new[] { (VisY0, 0f), (DesignHeight, VisY1) })
        {
            float e = yb - ya;
            if (e < 20) continue;
            for (int i = 0; i < (int)(70 * wide * e / 660); i++)
            {
                float x = (float)r2.U(x0, x1), y = (float)r2.U(ya + 30, yb - 30);
                if (!Keep(x, y)) continue;
                Marks.Add((r2.Next(5), x, y, (float)r2.U(10, 40), r2.Next(1000), four[r2.Next(4)]));
            }
            for (int i = 0; i < (int)(160 * wide * e / DesignHeight); i++)
                Spl.Add(((float)r2.U(VisX0, VisX1), (float)r2.U(ya, yb), (float)r2.U(1.5, 7), three[r2.Next(3)]));
            for (int i = 0; i < (int)(9 * wide * e / 640); i++)
            {
                float x = (float)r2.U(x0, x1), y = (float)r2.U(ya + 10, yb - 10), a = (float)r2.U(-0.6, 0.6), L = (float)r2.U(60, 170);
                if (!Keep(x, y)) continue;
                Strokes.Add((x, y, x + L * MathF.Cos(a), y + L * MathF.Sin(a), new[] { RED, BLK, RED, YEL }[r2.Next(4)], r2.Next(8, 18)));
            }
        }
    }

    protected override void Draw(SceneFrame f)
    {
        K = f.Frame;
        Tl = f.Loop;
        T = 2 * Math.PI * f.Loop;
        Data.Set(0, (K / 2) % 3, 0, 0, 0);
        // pozadinske šare
        foreach (var (x, y, r, c) in Spl) Ell(x - r, y - r, x + r, y + r, c);
        foreach (var (kind, x, y, s, sd, c) in Marks)
        {
            switch (kind)
            {
                case 0: Ln(J(Scribble(x, y, s, 2, sd), 1.2, sd), c, 3); break;
                case 1: Ln(J(Enumerable.Range(0, 13).Select(j => V(x + s * 1.5 * (j / 12.0), y + 12 * Math.Sin(j * 1.3))).ToList(), 1.2, sd), c, 4); break;
                case 2:
                    Ln(J(new List<Vector2> { V(x - s, y - s), V(x + s, y + s) }, 1, sd), c, 4);
                    Ln(J(new List<Vector2> { V(x + s, y - s), V(x - s, y + s) }, 1, sd + 1), c, 4);
                    break;
                case 3: Ln(J(Enumerable.Range(0, 40).Select(j => V(x + s * (1 - j / 40.0) * Math.Cos(j * 0.4), y + s * (1 - j / 40.0) * Math.Sin(j * 0.4))).ToList(), 1, sd), c, 3); break;
                default: EllOut(x - s * 0.5f, y - s * 0.5f, x + s * 0.5f, y + s * 0.5f, c, 4); break;
            }
        }
        int si = 0;
        foreach (var (x0, y0, x1, y1, c, w) in Strokes)
        {
            int i = si++;
            var pts = Enumerable.Range(0, 9).Select(q => V(x0 + (x1 - x0) * q / 8.0, y0 + (y1 - y0) * q / 8.0 + 6 * Math.Sin(q * 1.7 + i))).ToList();
            Ln(J(pts, 1.5, 60 + i), c, w);
        }
        foreach (var (x, y, L, ph, c, w) in Dr) Drip(x, y, (float)(L * Math.Min(1, ((Tl + ph) % 1.0) * 1.4)), c, w);
        Picture();
    }

    protected abstract void Picture();

    // ---------------------------------------------------------------- crtanje kao PIL ImageDraw
    /// <summary>Podrhtavanje linija: tri inačice ((k/2) mod 3), svaka s vlastitim sjemenom.</summary>
    protected List<Vector2> J(IReadOnlyList<Vector2> pts, double amp = 1.6, int seed = 0)
    {
        var r = new Random(seed * 1000 + (K / 2) % 3);
        return pts.Select(p => new Vector2((float)(p.X + r.N() * amp), (float)(p.Y + r.N() * amp))).ToList();
    }
    protected List<Vector2> J(IEnumerable<(double, double)> pts, double amp = 1.6, int seed = 0) => J(pts.Select(p => V(p.Item1, p.Item2)).ToList(), amp, seed);

    protected static List<Vector2> Scribble(double cx, double cy, double r, int n, int seed)
    {
        var rr = new Random(seed);
        int cnt = n * 14;
        return Enumerable.Range(0, cnt).Select(i =>
        {
            double a = i * (n * 6.28) / (cnt - 1);
            return V(cx + r * Math.Cos(a) * rr.U(0.6, 1.2), cy + r * Math.Sin(a) * rr.U(0.6, 1.2));
        }).ToList();
    }

    protected void Ln(IReadOnlyList<Vector2> pts, Vector4 c, float w) => BaseList.Line(pts, w, c);
    protected void Poly(IReadOnlyList<Vector2> pts, Vector4 c) => BaseList.Polygon(pts, c);
    protected void PolyOut(IReadOnlyList<Vector2> pts, Vector4 fill, Vector4 outline)
    {
        BaseList.Polygon(pts, fill);
        BaseList.Line(pts, 1, outline, true);
    }
    protected void Ell(float x0, float y0, float x1, float y1, Vector4 c) => BaseList.Ellipse((x0 + x1) / 2, (y0 + y1) / 2, Math.Abs(x1 - x0) / 2, Math.Abs(y1 - y0) / 2, c);
    protected void EllOut(float x0, float y0, float x1, float y1, Vector4 c, float w)
    {
        float rx = Math.Abs(x1 - x0) / 2, ry = Math.Abs(y1 - y0) / 2;
        BaseList.EllipseLine((x0 + x1) / 2, (y0 + y1) / 2, rx - w / 2, ry - w / 2, w, c);
    }
    protected void Drip(float x, float y0, float l, Vector4 c, float w)
    {
        Ln(new[] { new Vector2(x, y0), new Vector2(x, y0 + l) }, c, (int)w);
        Ell(x - w * 0.9f, y0 + l - w * 0.9f, x + w * 0.9f, y0 + l + w * 0.9f, c);
    }
    protected static List<Vector2> Pts(params (double, double)[] p) => p.Select(q => V(q.Item1, q.Item2)).ToList();
}

/// <summary>Mačka – grafiti (v10, korisnik odobrio).</summary>
internal sealed class GraffitiCatScene : GraffitiScene
{
    public override string Id => "macka-grafiti";
    public override string Name => "Mačka – grafiti";
    protected override bool Keep(float x, float y) => !(x > 400 && x < 880 && y < 480);
    protected override void Init() => InitMarks(false);

    protected override void Picture()
    {
        const float H = DesignHeight;
        Poly(J(Pts((575, 450), (705, 450), (790, 560), (840, H + 10), (440, H + 10), (490, 560)), 2, 1), BLK);
        Poly(J(Pts((452, 200), (445, 10), (585, 150)), 2, 2), BLK);
        Poly(J(Pts((828, 200), (835, 10), (695, 150)), 2, 3), BLK);
        var ov = new List<Vector2>();
        var angs = Enumerable.Range(0, 60).Select(i => i * 6.28 / 59).ToArray();
        foreach (var a in angs)
        {
            double sx = 1 - 0.42 * Math.Pow(Math.Max(0, Math.Sin(a)), 1.6);
            ov.Add(V(640 + 235 * sx * Math.CopySign(Math.Pow(Math.Abs(Math.Cos(a)), 0.85), Math.Cos(a)),
                     318 + 165 * Math.CopySign(Math.Pow(Math.Abs(Math.Sin(a)), 0.9), Math.Sin(a))));
        }
        Poly(J(ov, 2.2, 2), BLK);
        var chin = ov.Where((_, i) => Math.Sin(angs[i]) > 0.35).ToList();
        Ln(J(chin, 1.6, 70), WHT, 5);
        Ln(J(chin.Skip(3).Take(Math.Max(0, chin.Count - 6)).Select(p => p + new Vector2(0, 7)).ToList(), 1.6, 71), WHT, 2);
        Poly(J(Pts((462, 45), (540, 160), (478, 180)), 2, 3), RED);
        Poly(J(Pts((818, 45), (740, 160), (802, 180)), 2, 4), RED);
        Ln(J(Pts((488, 70), (530, 150), (500, 160), (520, 120)), 1.5, 5), WHT, 2);
        Ln(J(Pts((600, 190), (600, 250), (615, 250), (615, 200)), 1.5, 6), RED, 5);
        Ln(J(Pts((650, 180), (680, 180), (680, 215), (650, 215), (650, 180)), 1.5, 7), WHT, 2);
        Ln(J(Pts((700, 200), (720, 240), (740, 200)), 1.5, 8), WHT, 3);
        Ln(J(Pts((530, 215), (560, 205), (575, 230)), 1.5, 9), WHT, 2);
        Ell(680, 240, 694, 254, WHT); Ell(566, 248, 578, 260, RED);
        double bl = K is >= 30 and <= 31 ? 0.12 : 1.0;
        double look = 12 * Math.Sin(T);
        foreach (var (e, ex, ey) in new[] { (-1, 527.0, 300.0), (1, 753.0, 300.0) })
        {
            double rx = 78, ry = 37 * bl;
            var pts = Enumerable.Range(0, 36).Select(i => i * 6.28 / 35).Select(a =>
                V(ex + rx * Math.Cos(a), ey - ry * Math.Sin(a) * Math.Pow(Math.Abs(Math.Sin(a)), 0.5) * (Math.Sin(a) > 0 ? 1.1 : 0.7) - e * Math.Cos(a) * 28)).ToList();
            PolyOut(J(pts, 1.5, 10 + e), YEL, BLK);
            Ln(J(pts.Append(pts[0]).ToList(), 1.5, 12 + e), WHT, 2);
            if (bl > 0.3)
            {
                float px = (float)(ex + look);
                Ell(px - 7, (float)(ey - ry * 0.9), px + 7, (float)(ey + ry * 0.7), BLK);
            }
        }
        Poly(J(Pts((607, 362), (673, 362), (640, 402)), 1.5, 14), RED);
        Poly(J(Pts((610, 428), (640, 418), (670, 428), (640, 446)), 1.5, 15), RED);
        Ln(J(Pts((640, 402), (640, 420)), 1, 16), BLK, 3);
        foreach (int e in new[] { -1, 1 })
            for (int j = 0; j < 4; j++)
            {
                double y0 = 395 + j * 12, w = 6 * Math.Sin(T * 2 + j);
                var pts = Pts((640 + e * 60, y0), (640 + e * 200, y0 - 8 + j * 6 + w * 0.5), (640 + e * 360, y0 - 14 + j * 14 + w));
                Ln(J(pts, 2, 20 + j + e * 5), j % 2 == 1 ? BLK : WHT, 3);
                if (j % 2 == 1) Ln(J(pts.Take(2).ToList(), 1.5, 50 + j + e * 5), WHT, 2);
            }
        Ln(J(Pts((560, 520), (560, 600), (600, 600), (600, 560), (640, 560), (640, 640)), 1.5, 30), WHT, 3);
        Ln(J(Pts((680, 520), (720, 520), (720, 580), (690, 580)), 1.5, 31), WHT, 3);
        Ln(J(Pts((530, 650), (570, 670), (610, 650), (650, 670), (690, 650), (730, 670)), 1.5, 32), WHT, 3);
        Ln(J(Pts((700, 620), (760, 620)), 1.5, 33), RED, 6);
        for (int q = 0; q < 5; q++) Ln(J(Pts((520 + q * 8, 470), (520 + q * 8, 500)), 1, 40 + q), WHT, 2);
        Ln(J(Scribble(470, 330, 16, 2, 81), 1.2, 81), WHT, 2);
        Ln(J(Scribble(810, 330, 14, 2, 82), 1.2, 82), RED, 3);
        Ln(J(Pts((760, 215), (775, 200), (790, 215), (805, 200)), 1.2, 83), WHT, 2);
        Ln(J(Pts((500, 260), (520, 250)), 1, 84), WHT, 2); Ln(J(Pts((505, 248), (515, 264)), 1, 85), WHT, 2);
        Ln(J(Enumerable.Range(0, 30).Select(j => V(740 + 14 * (1 - j / 30.0) * Math.Cos(j * 0.45), 540 + 14 * (1 - j / 30.0) * Math.Sin(j * 0.45))).ToList(), 1, 86), WHT, 2);
        Ln(J(Enumerable.Range(0, 12).Select(q => V(520 + q * 14 + (q % 2 == 1 ? 7 : 0), 700 - (q % 2 == 1 ? 10 : 0))).ToList(), 1.2, 87), YEL, 3);
        Ln(J(Pts((600, 690), (615, 672), (630, 690), (645, 672)), 1.2, 88), RED, 3);
        for (int q = 0; q < 4; q++) Ell(560 + q * 22 - 3, 612, 560 + q * 22 + 3, 618, WHT);
        Ln(J(Pts((770, 640), (790, 660)), 1, 89), WHT, 3); Ln(J(Pts((790, 640), (770, 660)), 1, 90), WHT, 3);
        Ln(J(Scribble(495, 600, 12, 3, 91), 1.2, 91), RED, 2);
        foreach (var (x, ph, L, y0) in new[] { (420f, 0.1, 160f, 330f), (480f, 0.5, 110f, 400f), (835f, 0.3, 190f, 350f), (870f, 0.8, 90f, 320f), (600f, 0.6, 60f, 480f) })
            Drip(x, y0, (float)(L * Math.Min(1, ((Tl + ph) % 1.0) * 1.3)), BLK, 5);
    }
}

/// <summary>Pas – grafiti (v3): sjedi u profilu, jezik van, odvojene prednje noge, kraća njuška.</summary>
internal sealed class GraffitiDogScene : GraffitiScene
{
    public override string Id => "pas-grafiti";
    public override string Name => "Pas – grafiti";
    protected override bool Keep(float x, float y) => !(x > 360 && x < 1000 && y > 60 && y < 700);
    protected override void Init() => InitMarks(true);

    protected override void Picture()
    {
        double sw = 10 * Math.Sin(T * 2);
        var tail = Pts((830, 470), (880, 430), (905 + sw * 0.3, 370), (915 + sw, 320), (950 + sw, 300), (975 + sw, 320), (965 + sw, 350), (940 + sw, 345));
        Ln(J(tail, 1.5, 100), BLK, 26);
        Ell((float)(940 + sw - 14), 331, (float)(940 + sw + 14), 359, RED);
        var hb = J(Pts((700, 465), (890, 655)), 1.5, 101);
        Ell(hb[0].X, hb[0].Y, hb[1].X, hb[1].Y, BLK);
        Poly(J(Pts((590, 180), (682, 200), (705, 330), (800, 420), (870, 540), (880, 690), (740, 690), (725, 600), (670, 525), (610, 495), (560, 480), (540, 400), (552, 300), (535, 240)), 2.2, 102), BLK);
        Poly(J(Enumerable.Range(0, 36).Select(i => i * 6.28 / 35).Select(a => V(578 + 85 * Math.Cos(a), 152 + 68 * Math.Sin(a))).ToList(), 2, 130), BLK);
        Poly(J(Pts((430, 180), (459, 170), (511, 157), (541, 175), (545, 236), (511, 256), (459, 256), (435, 245), (426, 221)), 2, 131), BLK);
        foreach (var (i, x0) in new[] { (0, 628.0), (1, 565.0) })
        {
            Poly(J(Pts((x0, 440), (x0 + 42, 440), (x0 + 40, 665), (x0 - 6, 665)), 1.5, 140 + i), BLK);
            Poly(J(Pts((x0 - 30, 668), (x0 + 42, 662), (x0 + 44, 690), (x0 - 34, 690)), 1.5, 142 + i), BLK);
            Ln(J(Pts((x0 - 2, 470), (x0 - 6, 665), (x0 - 32, 668), (x0 - 34, 690), (x0 + 44, 690), (x0 + 42, 662), (x0 + 40, 470)), 1.5, 144 + i), WHT, 3);
            for (int q = 0; q < 2; q++) Ln(J(Pts((x0 - 14 + q * 16, 676), (x0 - 14 + q * 16, 690)), 1, 146 + i * 2 + q), WHT, 2);
        }
        Ln(J(Pts((735, 688), (880, 688)), 1.5, 105), WHT, 3);
        double ea = 0.08 * Math.Sin(T * 2);
        var piv = V(610, 95);
        var ear = Pts((590, 92), (660, 100), (705, 215), (682, 262), (632, 240)).Select(p =>
            V(piv.X + (p.X - piv.X) * Math.Cos(ea) - (p.Y - piv.Y) * Math.Sin(ea), piv.Y + (p.X - piv.X) * Math.Sin(ea) + (p.Y - piv.Y) * Math.Cos(ea))).ToList();
        Poly(J(ear, 2, 106), RED);
        Ln(J(ear.Skip(1).Take(3).ToList(), 1.5, 107), WHT, 2);
        Ln(J(Pts((640, 140), (665, 195), (650, 225)), 1.5, 108), BLK, 3);
        double bl = K is >= 30 and <= 31 ? 0.12 : 1.0;
        double ex = 552, ey = 145, rx = 36, ry = 19 * bl, look = 5 * Math.Sin(T);
        var eye = Enumerable.Range(0, 30).Select(i => i * 6.28 / 29).Select(a =>
            V(ex + rx * Math.Cos(a), ey - ry * Math.Sin(a) * Math.Pow(Math.Abs(Math.Sin(a)), 0.5) * (Math.Sin(a) > 0 ? 1.1 : 0.7) - Math.Cos(a) * 10)).ToList();
        PolyOut(J(eye, 1.2, 109), YEL, BLK);
        Ln(J(eye.Append(eye[0]).ToList(), 1.2, 110), WHT, 2);
        if (bl > 0.3) Ell((float)(ex + look - 6), (float)(ey - ry * 0.9), (float)(ex + look + 6), (float)(ey + ry * 0.7), BLK);
        Ln(J(Pts((518, 112), (552, 104), (588, 116)), 1.2, 111), WHT, 3);
        Poly(J(Pts((420, 177), (444, 171), (450, 198), (424, 205)), 1.2, 112), RED);
        Ln(J(Pts((436, 233), (470, 242), (504, 238)), 1.2, 113), RED, 4);
        double pant = 8 * Math.Max(0, Math.Sin(T * 3));
        Poly(J(Pts((458, 250), (484, 250), (486, 278 + pant), (471, 290 + pant), (460, 278 + pant)), 1.2, 114), RED);
        for (int q = 0; q < 3; q++) Ell(460 + q * 12 - 3, 206 + q * 3 - 3, 460 + q * 12 + 3, 206 + q * 3 + 3, WHT);
        for (int j = 0; j < 3; j++)
        {
            double w = 4 * Math.Sin(T * 2 + j);
            Ln(J(Pts((455, 213 + j * 6), (395, 205 + j * 12 + w), (340, 200 + j * 18 + w)), 1.5, 115 + j), j % 2 == 0 ? WHT : BLK, 2);
        }
        Ln(J(Pts((436, 247), (459, 258), (511, 258), (545, 240)), 1.5, 118), WHT, 4);
        Ln(J(Enumerable.Range(0, 11).Select(q => V(560 + q * 12 + (q % 2 == 1 ? 6 : 0), 282 + q * 4 + (q % 2 == 1 ? -10 : 0))).ToList(), 1.2, 119), YEL, 5);
        Ln(J(Enumerable.Range(0, 40).Select(j => V(790 + 48 * (1 - j / 40.0) * Math.Cos(j * 0.45), 560 + 48 * (1 - j / 40.0) * Math.Sin(j * 0.45))).ToList(), 1.2, 120), WHT, 3);
        Ell(782, 552, 798, 568, RED);
        Ln(J(Pts((600, 340), (640, 340), (640, 390), (610, 390), (610, 365)), 1.5, 121), WHT, 3);
        Ln(J(Pts((660, 360), (680, 380), (700, 360), (720, 380)), 1.5, 122), RED, 4);
        Ln(J(Scribble(650, 440, 16, 2, 123), 1.2, 123), WHT, 2);
        for (int q = 0; q < 4; q++) Ell(585, 517 + q * 30, 591, 523 + q * 30, WHT);
        Ln(J(Pts((745, 450), (765, 470)), 1, 124), WHT, 3); Ln(J(Pts((765, 450), (745, 470)), 1, 125), WHT, 3);
        Ln(J(Pts((590, 150), (605, 170), (590, 190)), 1.2, 126), WHT, 2);
        Ln(J(Enumerable.Range(0, 8).Select(q => V(760 + q * 12 + (q % 2 == 1 ? 6 : 0), 640 - (q % 2 == 1 ? 10 : 0))).ToList(), 1.2, 127), YEL, 3);
        Ln(J(Scribble(840, 620, 10, 3, 128), 1.2, 128), RED, 2);
        Ln(J(Pts((700, 250), (690, 300), (715, 310)), 1.2, 129), WHT, 2);
        foreach (var (x, ph, L, y0) in new[] { (490f, 0.1, 120f, 262f), (515f, 0.5, 90f, 258f), (668f, 0.3, 150f, 265f), (640f, 0.7, 60f, 505f), (800f, 0.85, 80f, 430f) })
            Drip(x, y0, (float)(L * Math.Min(1, ((Tl + ph) % 1.0) * 1.3)), x == 668 ? RED : BLK, 5);
    }
}

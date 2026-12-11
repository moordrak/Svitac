using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Samuraj u stilu samurajskih filmova, tri inačice: 0 = pod Fujijem (crveno-crno, samuraj stoji iz profila),
/// 1 = i trešnja (žuto sunce, narančasto nebo, samuraj sjedi, bonsai trešnja s crvenim cvjetovima),
/// 2 = i lanac planina (kao 1, sunce zalazi između vrhova lanca). Nebo, sunce, oblaci i planine su pečena slika
/// (pregled svitac/samuraj, skripta samuraj.py); shader dodaje maglu i disanje sunca. Riža koja se njiše na vjetru,
/// samuraj, trešnja, latice i žar su vektori. Jedinice = dizajn 1280×720. Petlja 6 s, kompozicija po pravilu trećina.
/// </summary>
internal sealed class SamuraiScene : Scene
{
    private readonly int _v;
    public SamuraiScene(int variant) { _v = variant; }

    public override string Id => _v switch { 0 => "samuraj", 1 => "samuraj-tresnja", _ => "samuraj-lanac" };
    public override string Name => _v switch { 0 => "Samuraj pod Fujijem", 1 => "Samuraj i trešnja", _ => "Samuraj i lanac planina" };
    public override string Shader => "samuraj";
    public override string[] Textures => new[] { Id + ".jpg", Id + "-maska.png" };
    public override double Period => 6;
    public override int Frames => 150;
    public override float BaseHue => _v == 0 ? 2 : 32;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;

    private const float W = 1280, H = 720, Tau = MathF.Tau;
    private bool Yel => _v > 0;
    private bool Sit => _v > 0;

    // boje (iz pregleda)
    private Vector3 Fog => _v == 0 ? new(0.541f, 0.047f, 0.027f) : new(0.878f, 0.337f, 0.039f);
    private Vector3 GlowC => Hex(_v == 0 ? 0xff2a0a : 0xffb000);
    private Vector3 RimC => Hex(_v == 0 ? 0xff2a0c : 0xffa020);
    private Vector3 Emb0 => Hex(_v == 0 ? 0xffb070 : 0xfff0a0);
    private Vector3 Emb1 => Hex(_v == 0 ? 0xff3010 : 0xff8a10);
    private Vector3 Sun => _v == 2 ? new(426.67f, 287.84f, 151.2f) : new(426.67f, 223.62f, 180f);

    private static Vector3 Hex(int h) => new(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    private static Vector4 C(Vector3 c, float a = 1) => new(Math.Clamp(c.X, 0, 1) * a, Math.Clamp(c.Y, 0, 1) * a, Math.Clamp(c.Z, 0, 1) * a, a);
    private static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    private static double U(Random r, double a, double b) => a + r.NextDouble() * (b - a);
    private static double Normal(Random r)
    {
        double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }

    // ---------------------------------------------------------------- riža
    private sealed class Leaf { public float A0, L, Bend, Flex; public bool Head; }
    private sealed class Clump { public float X, Y, V, Ph, W0; public Vector3 Col; public Leaf[] Leaves; }
    private List<Clump> _clumps;

    private static readonly Vector3[] Reds = { Hex(0xff1a0a), Hex(0xe60c06), Hex(0xff3a14), Hex(0xc80804), Hex(0xff2210) };
    private static readonly Vector3[] Blacks = { Hex(0x050000), Hex(0x0c0101), Hex(0x120202) };

    private static float FieldTop(float x) => H * 2 / 3f + 1.5f * MathF.Sin(x / W * Tau * 1.3f);

    // ---------------------------------------------------------------- samuraj
    private float SX => W * 0.665f;
    private float SY => H * 0.875f;
    private float HS => H * 0.43f * (Sit ? 1.2f : 1f);

    // ---------------------------------------------------------------- trešnja (inačice 1 i 2)
    private static readonly (Vector2[] Pts, float W0, float W1)[] Branches =
    {
        (new Vector2[] { new(1066, 645), new(1092, 592), new(1040, 538), new(1078, 474), new(1024, 418), new(1006, 352) }, 46, 15),
        (new Vector2[] { new(1026, 410), new(970, 348), new(905, 322), new(840, 302), new(770, 308), new(735, 318) }, 16, 3),
        (new Vector2[] { new(1004, 360), new(1012, 312), new(1030, 284), new(1058, 264) }, 14, 5),
        (new Vector2[] { new(1075, 470), new(1110, 446), new(1138, 434), new(1168, 420) }, 13, 4),
        (new Vector2[] { new(1090, 575), new(1114, 558), new(1134, 552) }, 10, 4),
        (new Vector2[] { new(905, 318), new(880, 296), new(858, 286) }, 4, 1.5f),
        (new Vector2[] { new(980, 348), new(962, 322), new(948, 308) }, 4, 1.5f),
    };
    private static readonly (float X, float Y, float Rx, float Ry, int N)[] Pads =
    {
        (1040, 258, 84, 38, 750), (990, 288, 60, 26, 380), (1095, 285, 50, 24, 300), (1010, 236, 50, 22, 260), (1110, 252, 40, 18, 180),
        (1165, 408, 62, 27, 400), (1125, 428, 38, 17, 180), (1138, 540, 42, 18, 200),
        (905, 298, 50, 21, 300), (850, 285, 52, 20, 300), (785, 294, 50, 19, 280), (742, 306, 30, 13, 120), (952, 298, 34, 15, 150),
    };
    private static readonly Vector3[] Blossom = { Hex(0xff2a24), Hex(0xd40f1f), Hex(0xff4a3a), Hex(0xb00a18), Hex(0xff6650) };
    private record struct Bloom(float X, float Y, float R, Vector3 Col, float Ph, float PadX);
    private List<Bloom> _blooms;
    private List<List<Vector2>> _branchPts;
    private record struct Petal(int Pad, float Ph, float Life, float Dx, float Dy, float Wv, float Sz);
    private Petal[] _petals;

    // ---------------------------------------------------------------- žar
    private record struct Ember(float X0, float Y0, float Dx, float Dy, float Ph, float Life, float Sz, float Wb);
    private Ember[] _embers;

    protected override void Init()
    {
        var r = new Random(3 + _v);
        float xa = Math.Min(-40, VisX0 - 40), xb = Math.Max(W + 40, VisX1 + 40);
        int nc = (int)(1700 * (xb - xa) / 1360);
        var list = new List<Clump>(nc + 400);
        void Add(float x, float y, float v)
        {
            bool red = r.NextDouble() < 0.55 - 0.25 * Math.Min(v, 1);
            var col = red ? Reds[r.Next(5)] : Blacks[r.Next(3)];
            col = Vector3.Lerp(Fog * 0.9f, col, Smooth(0, 0.32f, v));
            float vv = Math.Min(v, 1);
            float L = (float)((10 + 150 * Math.Pow(vv, 1.7)) * U(r, 0.75, 1.15));
            int nl = 3 + r.Next(3);
            var leaves = new Leaf[nl];
            for (int j = 0; j < nl; j++)
                leaves[j] = new Leaf { A0 = (float)(0.05 + 0.32 * Normal(r)), L = L * (float)U(r, 0.6, 1.05), Bend = (float)(0.5 * Normal(r)),
                                       Flex = (float)U(r, 0.7, 1.3), Head = j == 0 && r.NextDouble() < 0.35 };
            list.Add(new Clump { X = x, Y = y, V = vv, Col = col, Leaves = leaves, Ph = (float)U(r, 0, Tau),
                                 W0 = (float)Math.Max(1.0, 1.2 + 6.0 * Math.Pow(vv, 1.5)) });
        }
        for (int i = 0; i < nc; i++)
        {
            float x = (float)U(r, xa, xb), v = (float)Math.Pow(r.NextDouble(), 1.35);
            float ft = FieldTop(x);
            Add(x, ft + v * (H + 30 - ft), v);
        }
        // ispod slike (uspravni ekran uz vodoravni): polje se nastavlja vlatima pune veličine
        float yb = VisY1 + 40;
        if (yb > 750)
        {
            int ne = (int)(3.2 * (yb - 750) * (xb - xa) / 1000);
            for (int i = 0; i < ne; i++) Add((float)U(r, xa, xb), (float)U(r, 750, yb), 1);
        }
        list.Sort((a, b) => a.Y.CompareTo(b.Y));
        _clumps = list;

        var er = new Random(17);
        int nEmb = (int)((_v == 2 ? 55 : 110) * (xb - xa) / 1360);
        float ey1 = Math.Max(H * 1.05f, VisY1);
        _embers = new Ember[nEmb];
        for (int i = 0; i < nEmb; i++)
            _embers[i] = new Ember((float)U(er, xa - 100, xb), (float)U(er, H * 0.35, ey1), (float)U(er, 160, 420), -(float)U(er, 60, 240),
                (float)er.NextDouble(), er.NextDouble() < 0.6 ? 1 : 0.5f, (float)Math.Pow(U(er, 0.6, 2.2), 1.3), (float)U(er, 0, Tau));

        if (Yel)
        {
            var tr = new Random(11);
            _branchPts = Branches.Select(b => CatmullRom(b.Pts, 90)).ToList();
            var bl = new List<Bloom>();
            foreach (var (px, py, rx, ry, n) in Pads)
                for (int i = 0; i < n; i++)
                {
                    double a = U(tr, 0, Tau), rr = Math.Sqrt(tr.NextDouble());
                    float bx = px + (float)(Math.Cos(a) * rr * rx), by = py + (float)(Math.Sin(a) * rr * ry - 0.25 * ry * (1 - rr));
                    float under = Math.Clamp((by - py) / ry, 0, 1);
                    bl.Add(new Bloom(bx, by, (float)U(tr, 1.6, 3.4), Blossom[tr.Next(5)] * (1 - 0.35f * under), (float)U(tr, 0, Tau), px));
                }
            bl.Sort((a, b) => (a.Col.X + a.Col.Y + a.Col.Z).CompareTo(b.Col.X + b.Col.Y + b.Col.Z));
            _blooms = bl;
            _petals = new Petal[46];
            for (int i = 0; i < 46; i++)
                _petals[i] = new Petal(tr.Next(Pads.Length), (float)tr.NextDouble(), tr.NextDouble() < 0.5 ? 1 : 0.5f, (float)U(tr, 120, 380),
                    (float)U(tr, 140, 330), (float)U(tr, 0, Tau), (float)U(tr, 2.2, 3.8));
        }
    }

    private static List<Vector2> CatmullRom(Vector2[] pts, int n)
    {
        var P = new List<Vector2> { 2 * pts[0] - pts[1] };
        P.AddRange(pts);
        P.Add(2 * pts[^1] - pts[^2]);
        int segs = P.Count - 3;
        var o = new List<Vector2>(n);
        for (int k = 0; k < n; k++)
        {
            float u = k / (float)(n - 1) * segs; int i = Math.Min((int)u, segs - 1); float t = u - i;
            Vector2 p0 = P[i], p1 = P[i + 1], p2 = P[i + 2], p3 = P[i + 3];
            o.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
        }
        return o;
    }

    // ---------------------------------------------------------------- okvir
    private static float Wind(float x, float p) =>
        0.22f * MathF.Sin(Tau * 2 * p - x / W * Tau * 1.6f) + 0.10f * MathF.Sin(Tau * 3 * p - x / W * Tau * 3.7f + 1.1f) + 0.18f;

    protected override void Draw(SceneFrame f)
    {
        float p = (float)f.Loop;
        var s = Sun;
        Data.Set(0, s.X, s.Y, s.Z, 0);
        Data.Set(1, Fog.X, Fog.Y, Fog.Z, 0);
        Data.Set(2, GlowC.X, GlowC.Y, GlowC.Z, 0);
        var d = BaseList;
        float feet = SY - 4;
        bool samDone = false;
        float zx0 = SX - 0.30f * HS, zx1 = SX + 0.45f * HS;
        foreach (var c in _clumps)
        {
            if (!samDone && c.Y >= feet)
            {
                DrawSamurai(d, p);
                if (Yel) DrawTree(d, p);
                samDone = true;
            }
            bool trampled = Sit && samDone && c.Y < H + 30 && c.X > zx0 && c.X < zx1;
            DrawClump(d, c, p, trampled);
        }
        if (!samDone) { DrawSamurai(d, p); if (Yel) DrawTree(d, p); }
        if (Yel) DrawPetals(d, p);
        DrawEmbers(d, p);
    }

    private void DrawClump(VecList d, Clump c, float p, bool trampled)
    {
        var col = C(c.Col);
        const int segs = 6;
        Span<Vector2> pts = stackalloc Vector2[segs + 1];
        foreach (var lf in c.Leaves)
        {
            float sw = Wind(c.X, p) + 0.05f * MathF.Sin(Tau * p * 4 + c.Ph);
            float L = trampled ? lf.L * 0.3f : lf.L;
            float dl = L / segs, x = c.X, y = c.Y, a = lf.A0;
            pts[0] = new Vector2(x, y);
            for (int k = 1; k <= segs; k++)
            {
                float t = k / (float)segs;
                a = lf.A0 + (lf.Bend + sw * lf.Flex * 1.6f) * MathF.Pow(t, 1.6f);
                x += MathF.Sin(a) * dl; y -= MathF.Cos(a) * dl;
                pts[k] = new Vector2(x, y);
            }
            for (int k = 0; k < segs; k++)
            {
                float w0 = c.W0 * (1 - 0.8f * k / segs) * 0.5f, w1 = c.W0 * (1 - 0.8f * (k + 1) / segs) * 0.5f;
                var dv = pts[k + 1] - pts[k];
                float len = dv.Length();
                if (len < 1e-3f) continue;
                var nrm = new Vector2(-dv.Y, dv.X) / len;
                d.Quad(pts[k] + nrm * w0, pts[k + 1] + nrm * w1, pts[k + 1] - nrm * w1, pts[k] - nrm * w0, col);
            }
            if (lf.Head && !trampled)
            {
                // klas: povijen, sa zrnima
                var h = pts[segs];
                float ha = a + 1.2f + 0.3f * sw, hl = L * 0.35f;
                float rr = Math.Max(0.45f, c.W0 * 0.32f);
                for (int k = 1; k <= 6; k++)
                {
                    float t = k / 6f, aa = ha * t + a * (1 - t);
                    float gx = h.X + MathF.Sin(aa) * hl * t, gy = h.Y - MathF.Cos(aa) * hl * t;
                    d.Ellipse(gx, gy, rr * 1.15f, rr * 2.0f, col, aa);
                }
            }
        }
    }

    private Vector2 P(float u, float v) => new(SX + u * HS, SY + v * HS);
    private Vector2[] Poly(params (float u, float v)[] pts) => pts.Select(q => P(q.u, q.v)).ToArray();

    private void DrawSamurai(VecList d, float p)
    {
        // rubno svjetlo sa strane sunca: cijela silueta u boji ruba, pa crna pomaknuta dolje-desno
        SamuraiShape(d, p, Vector2.Zero, C(RimC * 0.85f));
        SamuraiShape(d, p, new Vector2(1.5f, 1.0f), C(Hex(0x030000)));
    }

    private void SamuraiShape(VecList d, float p, Vector2 off, Vector4 col)
    {
        float fl = 0.006f * MathF.Sin(Tau * 2 * p);
        void Pg(params (float u, float v)[] q) => d.Polygon(Poly(q).Select(x => x + off).ToArray(), col);
        void El(float u, float v, float rx, float ry) { var c = P(u, v) + off; d.Ellipse(c.X, c.Y, rx * HS, ry * HS, col); }
        void Sword((float u, float v) a, (float u, float v) b, float w, (float u, float v) ts)
        {
            d.Line(P(a.u, a.v) + off, P(b.u, b.v) + off, w * HS, col);
            float r = w * 1.25f * HS; var c = P(ts.u, ts.v) + off;
            d.Ellipse(c.X, c.Y, r * 0.6f, r, col);
        }
        float kasaY;
        if (!Sit)
        {
            // stoji, profil prema suncu (lijevo); katana i wakizashi za pojasom
            Pg((-0.075f, -0.53f), (-0.11f, -0.30f), (-0.165f + fl, -0.05f), (-0.185f + fl * 1.5f, 0f), (-0.02f, 0f),
               (0f, -0.03f), (0.02f, 0f), (0.17f + fl * 1.5f, 0f), (0.15f + fl, -0.06f), (0.11f, -0.30f), (0.085f, -0.53f));
            Pg((0.085f, -0.53f), (0.095f, -0.65f), (0.09f, -0.77f), (0.06f, -0.805f), (0.022f, -0.83f),
               (-0.03f, -0.83f), (-0.06f, -0.805f), (-0.085f, -0.76f), (-0.09f, -0.69f), (-0.075f, -0.53f));
            Pg((-0.082f, -0.575f), (0.092f, -0.575f), (0.09f, -0.525f), (-0.08f, -0.525f));
            Pg((-0.04f, -0.795f), (0.07f, -0.80f), (0.125f, -0.67f), (0.12f, -0.60f), (0.02f, -0.585f), (-0.03f, -0.62f));
            Pg((-0.02f, -0.635f), (0.02f, -0.60f), (-0.105f, -0.565f), (-0.115f, -0.595f));
            El(-0.118f, -0.582f, 0.022f, 0.022f);
            El(0f, -0.862f, 0.044f, 0.044f);
            Pg((-0.03f, -0.875f), (-0.052f, -0.858f), (-0.044f, -0.852f), (-0.046f, -0.842f), (-0.036f, -0.828f),
               (-0.01f, -0.82f), (0.03f, -0.82f), (0.03f, -0.86f));
            kasaY = 0;
            Sword((-0.255f, -0.635f), (0.40f, -0.455f), 0.017f, (-0.10f, -0.592f));
            Sword((-0.20f, -0.60f), (0.26f, -0.44f), 0.014f, (-0.085f, -0.565f));
        }
        else
        {
            // sjedi (seiza), profil prema suncu; mačevi za pojasom
            Pg((-0.205f, 0f), (-0.215f, -0.055f), (-0.185f, -0.105f), (-0.06f, -0.125f), (0.07f, -0.15f),
               (0.11f, -0.12f), (0.135f, -0.05f), (0.14f + fl, 0f));
            Pg((0.08f, -0.15f), (0.092f, -0.27f), (0.082f, -0.385f), (0.05f, -0.415f), (0.02f, -0.435f),
               (-0.03f, -0.435f), (-0.06f, -0.41f), (-0.082f, -0.36f), (-0.085f, -0.29f), (-0.068f, -0.15f));
            Pg((-0.076f, -0.20f), (0.09f, -0.20f), (0.088f, -0.155f), (-0.07f, -0.155f));
            Pg((-0.04f, -0.405f), (0.07f, -0.405f), (0.12f, -0.29f), (0.11f, -0.215f), (0.02f, -0.195f), (-0.04f, -0.24f));
            Pg((-0.035f, -0.245f), (0f, -0.205f), (-0.12f, -0.12f), (-0.14f, -0.145f));
            El(-0.14f, -0.13f, 0.02f, 0.02f);
            El(0f, -0.468f, 0.044f, 0.044f);
            Pg((-0.03f, -0.481f), (-0.052f, -0.464f), (-0.044f, -0.458f), (-0.046f, -0.448f), (-0.036f, -0.434f),
               (-0.01f, -0.426f), (0.03f, -0.426f), (0.03f, -0.466f));
            kasaY = 0.394f;
            Sword((-0.25f, -0.265f), (0.39f, -0.07f), 0.017f, (-0.095f, -0.215f));
            Sword((-0.20f, -0.235f), (0.26f, -0.085f), 0.014f, (-0.082f, -0.192f));
        }
        // kasa (stožasti šešir), prednji rub niže
        var kasa = new List<(float, float)>();
        for (int k = 0; k <= 20; k++)
        {
            float u = -0.25f + 0.5f * k / 20;
            kasa.Add((u, -0.868f + kasaY - 0.125f * MathF.Pow(1 - MathF.Abs(u) / 0.25f, 1.2f) + 0.022f * u / 0.25f));
        }
        kasa.Add((0.25f, -0.842f + kasaY)); kasa.Add((0f, -0.85f + kasaY)); kasa.Add((-0.25f, -0.888f + kasaY));
        Pg(kasa.ToArray());
        // vrpce kase vijore na vjetru (udesno)
        for (int j = 0; j < 2; j++)
        {
            float ox = j == 0 ? 0.04f : 0.035f, oy = (j == 0 ? -0.855f : -0.85f) + kasaY, ln = j == 0 ? 0.20f : 0.15f;
            Vector2 prev = default;
            for (int k = 0; k < 16; k++)
            {
                float t = k / 15f;
                float u = ox + ln * t;
                float v = oy + 0.05f * t * t + 0.022f * t * MathF.Sin(Tau * 2 * p - 7 * t + j * 1.7f) + 0.01f * t * MathF.Sin(Tau * 3 * p - 11 * t);
                var q = P(u, v) + off;
                if (k > 0) d.Line(prev, q, Math.Max(1f, 0.010f * HS * (1 - 0.75f * (k - 1) / 15f)), col);
                prev = q;
            }
        }
    }

    private void DrawTree(VecList d, float p)
    {
        var ink = C(Hex(0x060202));
        var rim = C(RimC * 0.8f);
        for (int pass = 0; pass < 2; pass++)
        {
            var off = pass == 0 ? new Vector2(-1.6f, -1.2f) : Vector2.Zero;
            var col = pass == 0 ? rim : ink;
            for (int bi = 0; bi < Branches.Length; bi++)
            {
                var b = _branchPts[bi]; float w0 = Branches[bi].W0, w1 = Branches[bi].W1;
                int n = b.Count;
                for (int k = 0; k + 1 < n; k++)
                {
                    float ta = k / (float)(n - 1), tb = (k + 1) / (float)(n - 1);
                    float ha = (w0 + (w1 - w0) * ta) / 2, hb = (w0 + (w1 - w0) * tb) / 2;
                    var dv = b[k + 1] - b[k]; float len = dv.Length();
                    if (len < 1e-3f) continue;
                    var nr = new Vector2(-dv.Y, dv.X) / len;
                    d.Quad(b[k] + off + nr * ha, b[k + 1] + off + nr * hb, b[k + 1] + off - nr * hb, b[k] + off - nr * ha, col);
                    if (k % 6 == 0) { var c = b[k] + off; d.Dot(c.X, c.Y, ha, col); }
                }
                var e = b[n - 1] + off; d.Dot(e.X, e.Y, w1 / 2, col);
            }
            if (pass == 1) d.Polygon(new[] { new Vector2(1015, 655), new Vector2(1045, 615), new Vector2(1090, 615), new Vector2(1120, 655) }, ink);
        }
        foreach (var bl in _blooms)
        {
            float sw = 1.4f * MathF.Sin(Tau * 2 * p - bl.PadX / 180) + 0.4f * MathF.Sin(Tau * 3 * p + bl.Ph);
            d.Dot(bl.X + sw, bl.Y, bl.R, C(bl.Col));
        }
    }

    private void DrawPetals(VecList d, float p)
    {
        for (int i = 0; i < _petals.Length; i++)
        {
            var pt = _petals[i];
            float t = ((p + pt.Ph) % pt.Life + pt.Life) % pt.Life / pt.Life;
            var pad = Pads[pt.Pad];
            float x0 = pad.X + (pt.Wv / Tau - 0.5f) * pad.Rx * 1.6f;
            float x = x0 + pt.Dx * t + 14 * MathF.Sin(Tau * t * 3 + pt.Wv);
            float y = pad.Y + pt.Dy * t + 5 * MathF.Sin(Tau * t * 5 + pt.Wv);
            float a = MathF.Pow(MathF.Sin(MathF.PI * t), 0.6f);
            if (a < 0.05f) continue;
            float flip = MathF.Abs(MathF.Sin(Tau * t * 4 + pt.Wv));
            d.Ellipse(x, y, pt.Sz, pt.Sz * (0.35f + 0.65f * flip), C(Blossom[i % 5]));
        }
    }

    private void DrawEmbers(VecList d, float p)
    {
        d.Blend(true);
        foreach (var e in _embers)
        {
            float t = ((p + e.Ph) % e.Life + e.Life) % e.Life / e.Life;
            float x = e.X0 + e.Dx * t + 12 * MathF.Sin(Tau * t * 2 + e.Wb);
            float y = e.Y0 + e.Dy * t + 8 * MathF.Sin(Tau * t * 3 + e.Wb * 1.3f);
            float a = MathF.Pow(MathF.Sin(MathF.PI * t), 1.5f) * (0.7f + 0.3f * MathF.Sin(Tau * t * 6 + e.Wb));
            if (a < 0.02f) continue;
            float sz = e.Sz;
            d.Dot(x, y, 7.5f + sz, C(Emb1, 0.10f * a));
            d.Dot(x, y, 4.5f + sz, C(Emb1, 0.22f * a));
            d.Dot(x, y, sz * 1.5f + 0.6f, C(Emb0, 0.85f * a));
        }
        d.Blend(false);
    }
}

using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Neonski slap: zelene i limun-zelene laserske linije padaju niz zid u dubini, pri dnu se zakrive i jure po podu
/// prema gledatelju (prava 3D projekcija, kamera na visini 1 iznad poda, horizont na y = 504). Svaka staza je zid
/// na udaljenosti Z0, luk polumjera R i pod; staze na različitim udaljenostima daju paralaksu, a sredina je prazna.
/// Gustoća se mijenja kao kod vode: naleti putuju niz slap zajedno s vodom (gustoća ovisi o trenutku kad je dio toka
/// prešao vrh). Sve frekvencije u vremenu su cijeli brojevi po petlji, pa petlja od 20 s nema šava.
/// Jedinice = dizajn 1280×720.
/// </summary>
internal sealed class NeonFallsScene : Scene
{
    public override string Id => "neonski-slap";
    public override string Name => "Neonski slap";
    public override double Period => 20;
    public override int Frames => 600;
    public override float BaseHue => 115;
    public override float GlowLayer => 1;
    public override float GlowSmall => 2.0f;
    public override float GlowBig => 3.2f;
    public override float SmallSigma => 6.7f;
    public override float BigSigma => 32;

    private const float CX = 640, CY = 504, F = 666.67f, CamH = 1f, R = 3.2f;
    private const float La = R * MathF.PI / 2;
    private const int NS = 4, Seg = 18;
    private const float DotStep = 0.32f;
    private static readonly int[] Laps = { 2, 3, 3, 4, 5 };

    private sealed class Lane
    {
        public float X, Z0, Ytop, Lw, Stot, Fog, XN, LRand, Th, Dph;
        public Vector3 Col;
        public bool Dotted;
        public int Dk;
        public readonly int[] Sk = new int[NS];
        public readonly float[] Sph = new float[NS], SL = new float[NS];
    }

    private Lane[] _lanes = Array.Empty<Lane>();
    private float _zMin;
    private readonly float[] _ph = new float[6];

    protected override void Init()
    {
        var rng = new Random(11);
        float reach = Math.Max(CX - VisX0, VisX1 - CX) + 40;
        float umax = Math.Max(13.9f, reach * 12 / F * 1.05f);
        int count = (int)(300 * umax / 13.9f);
        _zMin = 0.45f;
        if (VisY1 > CY + 10) _zMin = Math.Min(_zMin, 0.8f * F * CamH / (VisY1 - CY));
        for (int i = 0; i < _ph.Length; i++) _ph[i] = (float)rng.NextDouble();

        var list = new List<Lane>(count);
        for (int i = 0; i < count; i++)
        {
            float side = rng.NextDouble() < 0.5 ? -1 : 1;
            float ax = MathF.Pow((float)rng.NextDouble(), 0.8f);
            float z0 = (float)rng.U(9, 18);
            float u = 0.9f + ax * (umax - 0.9f);              // prazna sredina
            if (rng.NextDouble() < 0.07) u = (float)rng.U(0.15, 0.9);
            float h = (float)rng.NextDouble();
            var l = new Lane
            {
                Z0 = z0,
                XN = side * u,
                X = side * u * (z0 / 12),
                Ytop = (CY - Math.Min(VisY0, 0) + 30) * z0 / F,   // vrh zida malo iznad ekrana
                Col = new Vector3((30 + 150 * MathF.Pow(h, 1.5f)) / 255f, (255 - 20 * h) / 255f, (50 - 30 * h) / 255f),
                Dotted = rng.NextDouble() < 0.32,
                Fog = Math.Clamp(1.5f - z0 / 18, 0.35f, 1f),
                LRand = (float)rng.U(-0.08, 0.08),
                Dk = rng.Next(60, 140),
                Dph = (float)rng.NextDouble(),
            };
            l.Lw = l.Ytop - (-CamH + R);
            l.Stot = l.Lw + La + (z0 - R - _zMin);
            l.Th = Math.Clamp(MathF.Round(18.7f / z0), 1, 3);
            for (int m = 0; m < NS; m++)
            {
                l.Sk[m] = Laps[rng.Next(Laps.Length)];
                l.Sph[m] = (float)rng.NextDouble();
                l.SL[m] = (float)rng.U(1.5, 4.5);
            }
            list.Add(l);
        }
        _lanes = list.OrderByDescending(l => l.Z0).ToArray();
    }

    /// <summary>Točka staze na duljini s (od vrha zida): zid, luk, pod.</summary>
    private Vector3 At(Lane l, float s, out float z)
    {
        float y;
        if (s < l.Lw) { y = l.Ytop - s; z = l.Z0; }
        else if (s < l.Lw + La)
        {
            float th = (s - l.Lw) / R;
            y = -CamH + R - R * MathF.Sin(th);
            z = l.Z0 - R + R * MathF.Cos(th);
        }
        else { y = -CamH; z = l.Z0 - R - (s - l.Lw - La); }
        z = Math.Max(z, _zMin);
        return new Vector3(CX + F * l.X / z, CY - F * y / z, z);
    }

    /// <summary>Visoko na zidu tamnije, na luku i podu puna svjetlina.</summary>
    private static float Bright(Lane l, float s)
    {
        float t = Math.Clamp((s - l.Lw * 0.25f) / (l.Lw * 0.75f + La * 0.5f), 0, 1);
        return l.Fog * (0.25f + 0.75f * t * t * (3 - 2 * t));
    }

    /// <summary>Gustoća vode za dio toka koji je vrh prešao u trenutku tau (0..1 petlje); naleti i praznine.</summary>
    private float Dens(Lane l, double tau)
    {
        const double T = Math.PI * 2;
        double x = l.XN;
        double d = 0.50 + l.LRand
            + 0.26 * Math.Sin(T * (1 * tau + _ph[0]))
            + 0.24 * Math.Sin(T * (3 * tau + 0.085 * x + _ph[1]))
            + 0.20 * Math.Sin(T * (5 * tau - 0.16 * x + _ph[2]))
            + 0.14 * Math.Sin(T * (8 * tau + 0.33 * x + _ph[3]))
            + 0.08 * Math.Sin(T * (13 * tau - 0.55 * x + _ph[4]));
        float u = (float)Math.Clamp((d - 0.32) / 0.5, 0, 1);
        return u * u * (3 - 2 * u);
    }

    private static Vector4 C(Vector3 c, float k) =>
        new(Math.Min(1, c.X * k), Math.Min(1, c.Y * k), Math.Min(1, c.Z * k), 1);

    private bool OnScreen(Vector3 p, float m) => p.X > VisX0 - m && p.X < VisX1 + m && p.Y > VisY0 - m && p.Y < VisY1 + m;

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop;
        var G = GlowList;
        var B = BaseList;
        Span<float> ss = stackalloc float[Seg + 1];
        Span<Vector3> pp = stackalloc Vector3[Seg + 1];
        Span<float> kk = stackalloc float[Seg + 1];
        Span<float> rs = stackalloc float[20];
        Span<Vector3> rp = stackalloc Vector3[20];

        foreach (var l in _lanes)
        {
            // tanka staza po kojoj teče voda (zid ravno, luk, pod ravno)
            int n = 0;
            for (int k = 0; k <= 3; k++) rs[n++] = l.Lw * k / 3f;
            for (int k = 1; k <= 14; k++) rs[n++] = l.Lw + La * k / 14f;
            rs[n++] = l.Stot;
            for (int k = 0; k < n; k++) rp[k] = At(l, rs[k], out _);
            for (int k = 0; k < n - 1; k++)
            {
                float b0 = Bright(l, rs[k]), b1 = Bright(l, rs[k + 1]);
                var c0 = C(l.Col, b0 * 0.2f); var c1 = C(l.Col, b1 * 0.2f);
                c0.W = c1.W = 0;                                  // zbraja se s pozadinom
                B.Segment(new(rp[k].X, rp[k].Y), new(rp[k + 1].X, rp[k + 1].Y), 0.5f, c0, c1);
            }

            // kapi s tragom
            for (int m = 0; m < NS; m++)
            {
                float span = l.Stot + l.SL[m];
                float head = (float)(((l.Sph[m] + l.Sk[m] * t) % 1.0) * span);
                float tail = head - l.SL[m];
                float a = Math.Max(tail, 0), b = Math.Min(head, l.Stot);
                if (b <= a) continue;
                float dmax = 0;
                for (int j = 0; j <= Seg; j++)
                {
                    float s = a + (b - a) * j / Seg;
                    ss[j] = s;
                    pp[j] = At(l, s, out _);
                    float dd = Dens(l, t - s / (l.Sk[m] * (double)span));
                    dmax = Math.Max(dmax, dd);
                    float fade = MathF.Pow(Math.Clamp((s - tail) / l.SL[m], 0, 1), 1.6f) * dd;
                    kk[j] = 1.3f * Bright(l, s) * (0.15f + 1.1f * fade);
                }
                if (dmax < 0.02f) continue;
                for (int j = 0; j < Seg; j++)
                {
                    if (!OnScreen(pp[j], 40) && !OnScreen(pp[j + 1], 40)) continue;
                    float z = pp[j].Z;
                    float th = l.Th + (z < 4 ? 1 : 0) + (z < 1.8f ? 1 : 0);
                    G.Segment(new(pp[j].X, pp[j].Y), new(pp[j + 1].X, pp[j + 1].Y), th * 0.5f, C(l.Col, kk[j]), C(l.Col, kk[j + 1]));
                }
                if (head <= l.Stot && OnScreen(pp[Seg], 10))
                {
                    float dd = Dens(l, t - head / (l.Sk[m] * (double)span));
                    float br = Bright(l, head);
                    var hc = new Vector4(Math.Min(1, (l.Col.X * 0.5f + 0.75f * br) * dd), Math.Min(1, (l.Col.Y * 0.5f + 0.75f * br) * dd),
                                         Math.Min(1, (l.Col.Z * 0.5f + 0.75f * br) * dd), 1);
                    G.Dot(pp[Seg].X, pp[Seg].Y, (l.Th + 1) * 0.5f, hc);
                }
            }

            // točke (podatkovne staze)
            if (l.Dotted)
            {
                float off = (float)(((l.Dph + l.Dk * t) % 1.0) * DotStep);
                for (float s = off; s < l.Stot; s += DotStep)
                {
                    var p = At(l, s, out float z);
                    if (!OnScreen(p, 6)) continue;
                    float br = Bright(l, s) * (0.15f + 0.85f * Dens(l, t - s / (l.Dk * (double)DotStep)));
                    float r = 0.667f * Math.Max(1.2f, Math.Min(5f, 12.6f / z));
                    var c = C(l.Col, br * 1.1f);
                    if (r < 1.1f) G.Rect(p.X - r, p.Y - r, p.X + r, p.Y + r, c);
                    else G.Dot(p.X, p.Y, r, c);
                }
            }
        }
    }
}

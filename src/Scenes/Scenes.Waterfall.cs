using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Zvjezdani vodopad (flow.py, v5 neon): kratke kapi polako padaju s vrha, ispod pjene (80 % visine)
/// lepezasto teku prema gledatelju; neki tokovi su od točkica koje trepere. Bez linija po kojima kapi teku.
/// </summary>
internal sealed class WaterfallScene : Scene
{
    public override string Id => "vodopad";
    public override string Name => "Zvjezdani vodopad";
    public override double Period => 8;
    public override int Frames => 120;
    public override float BaseHue => 250;
    public override float GlowLayer => 1;
    public override float GlowSmall => 0.9f;
    public override float GlowBig => 0.8f;
    public override float SmallSigma => 4;
    public override float BigSigma => 18;
    public override float ToneMap => 2;

    private const float W = DesignWidth, H = DesignHeight;
    private sealed class Stream
    {
        public Vector2[] Q;      // točke puta svaki 1 px
        public double C, Ph, Ls;
        public int Reps;
        public bool Dots;
        public int[] DotIdx;
        public double[] Dp;
        public int[] Dm;
    }
    private readonly List<Stream> _str = new();
    private readonly List<(float x, float y, double p)> _foam = new();

    protected override void Init()
    {
        var rng = new Random(7);
        float cx = W / 2;
        var vp = new Vector2(cx, -H * 0.25f);
        float wide = Math.Max(1f, (VisX1 - VisX0) / W);
        var cl = Enumerable.Range(0, (int)(9 * wide)).Select(_ => (c: rng.U(-1, 1), w: rng.U(0.04, 0.18) / wide, a: rng.U(0.5, 1.5))).ToList();
        double Dens(double u) => 0.3 + cl.Sum(k => k.a * Math.Exp(-Math.Pow((u - k.c) / k.w, 2)));
        double dmax = Enumerable.Range(0, 400).Select(i => Dens(-1 + 2 * i / 399.0)).Max();
        _str.Clear();
        int count = (int)(230 * wide);
        for (int i = 0; i < count; i++)
        {
            double u;
            do u = rng.U(-1, 1); while (rng.NextDouble() * dmax >= Dens(u));
            float xw = (float)(cx + u * W * 0.56 * wide);
            float yL = (float)(H * 0.80 + rng.U(-6, 6));
            var pts = new List<Vector2>();
            for (float y = -40; y < yL - 70; y += 4) pts.Add(new Vector2(xw, y));
            var ray = Vector2.Normalize(new Vector2(xw, yL) - vp);
            var P0 = new Vector2(xw, yL - 70); var C = new Vector2(xw, yL + 5); var Fp = new Vector2(xw, yL) + ray * 45;
            for (int s = 0; s <= 24; s++) { float q = s / 24f; pts.Add((1 - q) * (1 - q) * P0 + 2 * (1 - q) * q * C + q * q * Fp); }
            var E = Fp + ray * 700;
            for (int s = 1; s <= 70; s++) pts.Add(Fp + (E - Fp) * (s / 70f));
            var st = new Stream
            {
                Q = Resample(pts), C = rng.NextDouble(), Reps = rng.Next(1, 4), Ph = rng.NextDouble(),
                Dots = rng.NextDouble() < 0.35, Ls = rng.U(18, 70)
            };
            _ = rng.U(0.15, 0.5);   // širina iz pregleda (ne koristi se)
            if (st.Dots)
            {
                st.DotIdx = Enumerable.Range(0, (st.Q.Length + 8) / 9).Select(k => k * 9).ToArray();
                st.Dp = st.DotIdx.Select(_ => rng.NextDouble()).ToArray();
                st.Dm = st.DotIdx.Select(_ => rng.Next(1, 3)).ToArray();
            }
            _str.Add(st);
        }
        _foam.Clear();
        for (int i = 0; i < (int)(260 * wide); i++)
            _foam.Add(((float)rng.U(VisX0, VisX1), (float)(H * 0.8 + rng.U(-8, 18)), rng.NextDouble()));
    }

    private static Vector2[] Resample(List<Vector2> p)
    {
        var o = new List<Vector2> { p[0] };
        float carry = 0;
        for (int i = 1; i < p.Count; i++)
        {
            var a = p[i - 1]; var b = p[i];
            float len = Vector2.Distance(a, b);
            float pos = 1 - carry;
            while (pos <= len) { o.Add(a + (b - a) * (pos / len)); pos += 1; }
            carry = len - (pos - 1);
        }
        return o.ToArray();
    }

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop;
        var G = GlowList;
        foreach (var s in _str)
        {
            var Q = s.Q;
            int n = Q.Length;
            if (s.Dots)
            {
                var col = Pal(s.C);
                for (int k = 0; k < s.DotIdx.Length; k++)
                {
                    int idx = s.DotIdx[k];
                    double v = Math.Pow(Math.Max(0, Math.Sin(2 * Math.PI * (t * s.Dm[k] + s.Dp[k]))), 3) * 0.9 * Math.Clamp((n - idx) / 500.0, 0.15, 1);
                    if (v < 0.01) continue;
                    var p = Q[idx];
                    G.Rect(p.X - 0.5f, p.Y - 0.5f, p.X + 1.5f, p.Y + 1.5f, Mul(col, (float)v));
                }
            }
            var dc = Pal(s.C + 0.1);
            for (int rep = 0; rep < s.Reps; rep++)
            {
                double head = ((s.Ph + rep / (double)s.Reps + t) % 1.0) * (n + s.Ls);
                int i0 = (int)Math.Max(0, head - s.Ls), i1 = (int)Math.Min(n, head);
                if (i1 - i0 < 2) continue;
                int step = Math.Max(2, (i1 - i0) / 8);
                for (int a = i0; a < i1 - 1; a += step)
                {
                    int b = Math.Min(i1 - 1, a + step);
                    float va = Val(a, head, s.Ls, n), vb = Val(b, head, s.Ls, n);
                    G.Segment(Q[a], Q[b], 1.6f, Mul(dc, va), Mul(dc, vb));
                }
            }
        }
        foreach (var (fx, fy, fp) in _foam)
        {
            double p = (fp + t) % 1;
            float x = (float)(fx + (fx - W / 2) * 0.05 * p), y = (float)(fy - 30 * Math.Sin(Math.PI * p));
            float a = (float)Math.Sin(Math.PI * p);
            G.Rect(x, y, x + 3, y + 3, Mul(Pal(fp), a * 0.8f));
        }
    }

    private static float Val(int seg, double head, double ls, int n) =>
        (float)(Math.Pow((seg - (head - ls)) / ls, 2) * 1.6 * Math.Clamp((n - seg) / 500.0, 0.2, 1));
}

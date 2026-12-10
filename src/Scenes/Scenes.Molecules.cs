using System.Numerics;

namespace Svitac.Scenes;

internal static class Rnd
{
    public static double U(this Random r, double a, double b) => a + (b - a) * r.NextDouble();
    public static double N(this Random r)
    {
        double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }
    public static Vector3 N3(this Random r) => new((float)r.N(), (float)r.N(), (float)r.N());

    /// <summary>Rotacija oko osi (Rodrigues), kao rotm u pregledima.</summary>
    public static Matrix4x4 Rot(Vector3 ax, double a)
    {
        ax = Vector3.Normalize(ax);
        float x = ax.X, y = ax.Y, z = ax.Z, c = (float)Math.Cos(a), s = (float)Math.Sin(a), C = 1 - c;
        // reci matrice kao u numpy (v' = R·v); System.Numerics množi v·M, pa je M = Rᵀ
        return new Matrix4x4(
            c + x * x * C, y * x * C + z * s, z * x * C - y * s, 0,
            x * y * C - z * s, c + y * y * C, z * y * C + x * s, 0,
            x * z * C + y * s, y * z * C - x * s, c + z * z * C, 0,
            0, 0, 0, 1);
    }
    public static Vector3 Mul(this Matrix4x4 m, Vector3 v) => Vector3.Transform(v, m);
}

/// <summary>Molekule – mreža (plex.py, v5): točke povezane linijama + male molekule (prstenovi, lanci, kocke…).</summary>
internal sealed class MoleculesScene : Scene
{
    public override string Id => "molekule";
    public override string Name => "Molekule (mreža)";
    public override double Period => 8;
    public override int Frames => 120;
    public override float BaseHue => 220;
    public override bool GlowOver => true;
    public override float SmallSigma => 7;

    private const int NP = 180;
    private Vector3[] _p0, _amp, _ph;
    private readonly List<(Vector3[] pts, (int, int)[] bo, Vector3 pos, Vector3 ax, double ph, double amp, double sc)> _structs = new();
    private static readonly Vector3 C1 = new(0, 220, 255), C2 = new(255, 40, 200), C3 = new(140, 70, 255);

    private static (Vector3[], (int, int)[]) Ring(int n, float r = 0.9f) =>
        (Enumerable.Range(0, n).Select(i => new Vector3(r * MathF.Cos(i / (float)n * 6.28f), r * MathF.Sin(i / (float)n * 6.28f), 0)).ToArray(),
         Enumerable.Range(0, n).Select(i => (i, (i + 1) % n)).ToArray());
    private static (Vector3[], (int, int)[]) Fused()
    {
        var (p, b) = Ring(6);
        var pts = p.Concat(new[] { -1.047f, 0, 1.047f }.Select(a => new Vector3(1.56f + 0.9f * MathF.Cos(a), 0.9f * MathF.Sin(a), 0))).ToArray();
        return (pts, b.Concat(new[] { (5, 6), (6, 7), (7, 8), (8, 1) }).ToArray());
    }
    private static (Vector3[], (int, int)[]) Chain(int n = 7) =>
        (Enumerable.Range(0, n).Select(i => new Vector3(i * 0.8f - n * 0.4f, 0.45f * (i % 2), 0)).ToArray(),
         Enumerable.Range(0, n - 1).Select(i => (i, i + 1)).ToArray());
    private static (Vector3[], (int, int)[]) Tetra()
    {
        float k = 0.9f / MathF.Sqrt(3);
        var pts = new[] { Vector3.Zero, new Vector3(1, 1, 1) * k, new Vector3(1, -1, -1) * k, new Vector3(-1, 1, -1) * k, new Vector3(-1, -1, 1) * k };
        return (pts, Enumerable.Range(1, 4).Select(i => (0, i)).ToArray());
    }
    private static (Vector3[], (int, int)[]) Cube()
    {
        var pts = new List<Vector3>();
        foreach (var x in new[] { -1, 1 }) foreach (var y in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) pts.Add(new Vector3(x, y, z) * 0.6f);
        var b = new List<(int, int)>();
        for (int i = 0; i < 8; i++) for (int j = i + 1; j < 8; j++)
            {
                var d = Vector3.Abs(pts[i] - pts[j]);
                if ((d.X > 0.1f ? 1 : 0) + (d.Y > 0.1f ? 1 : 0) + (d.Z > 0.1f ? 1 : 0) == 1) b.Add((i, j));
            }
        return (pts.ToArray(), b.ToArray());
    }
    private static (Vector3[], (int, int)[]) Octa()
    {
        var pts = new[] { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) }.Select(v => v * 0.9f).ToArray();
        var b = new List<(int, int)>();
        for (int i = 0; i < 6; i++) for (int j = i + 1; j < 6; j++) if (MathF.Abs(Vector3.Dot(pts[i], pts[j])) < 0.1f) b.Add((i, j));
        return (pts, b.ToArray());
    }
    private static (Vector3[], (int, int)[]) HexSub()
    {
        var (p, b) = Ring(6);
        return (p.Concat(p.Select(x => x * 1.9f)).ToArray(), b.Concat(Enumerable.Range(0, 6).Select(i => (i, 6 + i))).ToArray());
    }

    protected override void Init()
    {
        var rng = new Random(8);
        float wide = Math.Max(1f, (VisX1 - VisX0) / DesignWidth);
        _p0 = new Vector3[NP]; _amp = new Vector3[NP]; _ph = new Vector3[NP];
        for (int i = 0; i < NP; i++)
        {
            _p0[i] = new Vector3((float)rng.U(-1, 1) * 7 * wide, (float)rng.U(-1, 1) * 4, (float)rng.U(-1, 1) * 4);
            _amp[i] = new Vector3((float)rng.U(0.2, 0.6), (float)rng.U(0.2, 0.6), (float)rng.U(0.2, 0.6));
            _ph[i] = new Vector3((float)rng.U(0, 6.28), (float)rng.U(0, 6.28), (float)rng.U(0, 6.28));
        }
        _structs.Clear();
        var shapes = new[] { Ring(6), Ring(5), Fused(), Chain(), Tetra(), Cube(), Octa(), HexSub(), Ring(6), Chain(5), Tetra(), HexSub() };
        int reps = (int)Math.Round(3 * wide);
        for (int r = 0; r < reps; r++)
            foreach (var (pts, bo) in shapes)
                _structs.Add((pts, bo, new Vector3((float)rng.U(-1, 1) * 6.5f * wide, (float)rng.U(-1, 1) * 3.6f, (float)rng.U(-1, 1) * 3.5f),
                    rng.N3(), rng.NextDouble(), rng.U(0.4, 0.9), rng.U(0.25, 0.33)));
    }

    private static Vector3 Col(double u)
    {
        u = ((u % 1) + 1) % 1;
        if (u < 0.5) { float f = (float)(u * 2); return C1 * (1 - f) + C3 * f; }
        float g = (float)((u - 0.5) * 2);
        return C3 * (1 - g) + C2 * g;
    }

    private static Vector4 Rgba(Vector3 c, float a, float add = 0) =>
        new(Math.Min(255, c.X + add) / 255f * a, Math.Min(255, c.Y + add) / 255f * a, Math.Min(255, c.Z + add) / 255f * a, a);

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop, T = 2 * Math.PI * t;
        var P = new List<Vector3>(NP + 400);
        for (int i = 0; i < NP; i++)
            P.Add(_p0[i] + _amp[i] * new Vector3((float)Math.Sin(T + _ph[i].X), (float)Math.Sin(T + _ph[i].Y), (float)Math.Sin(T + _ph[i].Z)));
        var SB = new List<(int, int)>();
        foreach (var st in _structs)
        {
            var R = Rnd.Rot(st.ax, st.amp * Math.Sin(T + st.ph * 6.28) + st.ph * 6.28);
            int b0 = P.Count;
            var wob = 0.3f * new Vector3((float)Math.Sin(T + st.ph * 5), (float)Math.Cos(T + st.ph * 7), 0);
            foreach (var q in st.pts) P.Add(R.Mul(q * (float)st.sc) + st.pos + wob);
            foreach (var (i, j) in st.bo) SB.Add((b0 + i, b0 + j));
        }
        int n = P.Count;
        double a = 0.2 * Math.Sin(T), ca = Math.Cos(a), sa = Math.Sin(a), bb = 0.35;
        var sx = new float[n]; var sy = new float[n]; var depth = new float[n];
        float cx = DesignWidth / 2f, cy = DesignHeight / 2f;
        for (int i = 0; i < n; i++)
        {
            var p = P[i];
            double X = p.X * ca + p.Z * sa, Z = -p.X * sa + p.Z * ca, Y = p.Y;
            double Y2 = Y * Math.Cos(bb) - Z * Math.Sin(bb), Z2 = Y * Math.Sin(bb) + Z * Math.Cos(bb);
            double zc = Z2 + 12;
            sx[i] = (float)(cx + X / zc * 850);
            sy[i] = (float)(cy + Y2 / zc * 850);
            depth[i] = (float)Math.Clamp((zc - 6) / 12, 0, 1);
        }
        const float th = 2.4f;
        float W = DesignWidth;
        var L = GlowList;
        // linije mreže (strukture se međusobno ne spajaju same)
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (i >= NP && j >= NP) continue;
                float d = Vector3.Distance(P[i], P[j]);
                if (d >= th) continue;
                float w = 1 - d / th, dd = (depth[i] + depth[j]) / 2;
                var cc = Col(((sx[i] + sx[j]) / 2 / W) * 0.8 + t * 0.3);
                float al = w * (1 - dd * 0.65f);
                L.Line(new Vector2(sx[i], sy[i]), new Vector2(sx[j], sy[j]), dd < 0.4f ? 2 : 1, Rgba(cc, al));
            }
        foreach (var (i, j) in SB)
        {
            float dd = (depth[i] + depth[j]) / 2;
            var cc = Col(((sx[i] + sx[j]) / 2 / W) * 0.8 + t * 0.3);
            L.Line(new Vector2(sx[i], sy[i]), new Vector2(sx[j], sy[j]), 2, Rgba(cc, 1 - dd * 0.5f, 40));
        }
        for (int i = 0; i < n; i++)
        {
            float r = Math.Max(1.5f, (i < NP ? 5.5f : 3.5f) * (1 - depth[i] * 0.7f));
            var cc = Col(sx[i] / W * 0.8 + t * 0.3);
            float tw = 0.7f + 0.3f * (float)Math.Sin(T * 3 + _ph[i % NP].X * 3);
            L.Dot(sx[i], sy[i], r, new Vector4(Math.Min(255, cc.X * tw + 80) / 255f, Math.Min(255, cc.Y * tw + 80) / 255f, Math.Min(255, cc.Z * tw + 80) / 255f, 1));
        }
    }
}

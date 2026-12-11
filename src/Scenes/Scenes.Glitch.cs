using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Glitch životinje (gen3.py): obris životinje (maska) se crta vektorski, a shader preko njega slaže
/// polutonske točkice, poteze kista, dvobojne pomaknute obrube, sprej oko obrisa i povremeni "glitch".
/// </summary>
internal abstract class GlitchScene : Scene
{
    public override string Shader => "glitch";
    public override double Period => 3;
    public override int Frames => 72;
    public override float BaseHue => 300;
    public override bool GlowOver => true;
    public override float SmallSigma => 4;
    public override float BigSigma => 32;
    protected abstract int Seed { get; }
    public override float Param0 => Seed;

    private static readonly Vector4 On = new(1, 1, 1, 1), Off = new(0, 0, 0, 1);
    protected float T;
    protected int K;

    protected override void Draw(SceneFrame f)
    {
        K = f.Frame;
        T = (float)(f.Loop * Math.PI * 2);
        // podloga maske (crno), pa životinja
        GlowList.Rect(VisX0 - 10, Math.Min(-10, VisY0 - 10), VisX1 + 10, Math.Max(DesignHeight + 10, VisY1 + 10), Off);
        Mask();
        // glitch: okviri 5, 6 i 17 od svaka 24; trake pomaknute lijevo-desno
        bool gl = (K % 24) is 5 or 6 or 17;
        var rng = new Random(Seed * 1000 + K / 2);
        Data.Set(0, gl ? 1 : 0, gl ? 12 : 2, K / 2, 0);
        for (int i = 0; i < 6; i++)
            Data.Set(1 + i, rng.Next(0, 340), rng.Next(4, 20), rng.Next(-40, 40), 0);
    }

    protected abstract void Mask();

    protected static double Mx(double x, int e) => 320 + (x - 320) * e;
    protected static Vector2 P(double x, double y) => new((float)x * 2, (float)y * 2);
    protected static Vector2 Rot(Vector2 p, Vector2 c, float a)
    {
        float x = p.X - c.X, y = p.Y - c.Y;
        return new Vector2(c.X + x * MathF.Cos(a) - y * MathF.Sin(a), c.Y + x * MathF.Sin(a) + y * MathF.Cos(a));
    }

    protected void Poly(IEnumerable<(double, double)> pts, bool on = true) =>
        GlowList.Polygon(pts.Select(p => P(p.Item1, p.Item2)).ToList(), on ? On : Off);

    /// <summary>Potez koji se sužava od w0 do w1 (u jedinicama 640×360).</summary>
    protected void Taper(IReadOnlyList<(double x, double y)> pts, double w0, double w1, bool on = true)
    {
        var col = on ? On : Off;
        int n = pts.Count - 1;
        for (int i = 0; i < n; i++)
        {
            var a0 = P(pts[i].x, pts[i].y); var a1 = P(pts[i + 1].x, pts[i + 1].y);
            float a = (float)(w0 + (w1 - w0) * i / n) * 2, b = (float)(w0 + (w1 - w0) * (i + 1) / n) * 2;
            var d = a1 - a0;
            float L = d.Length();
            if (L < 1e-4f) continue;
            var nr = new Vector2(-d.Y, d.X) / L;
            GlowList.Quad(a0 + nr * a, a1 + nr * b, a1 - nr * b, a0 - nr * a, col);
            if (i < n - 1) GlowList.Dot(a1.X, a1.Y, b, col);
        }
    }
}

internal sealed class GlitchSpiderScene : GlitchScene
{
    public override string Id => "glitch-pauk";
    public override string Name => "Glitch pauk";
    protected override int Seed => 1;

    protected override void Mask()
    {
        double by = 4 * Math.Sin(T);
        Poly(new[] { (320.0, 92 + by), (333.0, 122 + by), (320.0, 140 + by), (307.0, 122 + by) });
        Poly(new[] { (320.0, 146 + by), (346.0, 195 + by), (320.0, 285 + by), (294.0, 195 + by) });
        var legs = new[]
        {
            ((334f, 128f), new[] { (395f, 112f), (415f, 30f) }, 0.0f),
            ((338f, 142f), new[] { (440f, 128f), (470f, 52f) }, 0.8f),
            ((340f, 168f), new[] { (445f, 195f), (470f, 295f) }, 1.6f),
            ((334f, 186f), new[] { (392f, 228f), (408f, 340f) }, 2.4f)
        };
        foreach (int e in new[] { 1, -1 })
            foreach (var (b, pts, ph) in legs)
            {
                float a = 0.06f * MathF.Sin(T * 2 + ph + (e < 0 ? MathF.PI : 0)) * e;
                var bb = new Vector2((float)Mx(b.Item1, e), (float)(b.Item2 + by));
                var P0 = new List<(double, double)> { (bb.X, bb.Y) };
                foreach (var (x, y) in pts)
                {
                    var r = Rot(new Vector2((float)Mx(x, e), (float)(y + by)), bb, a);
                    P0.Add((r.X, r.Y));
                }
                Taper(P0, 12, 1.5);
            }
        Poly(new[] { (320.0, 190 + by), (330.0, 215 + by), (320.0, 240 + by), (310.0, 215 + by) }, false);
    }
}

internal sealed class GlitchElephantScene : GlitchScene
{
    public override string Id => "glitch-slon";
    public override string Name => "Glitch slon";
    protected override int Seed => 5;

    protected override void Mask()
    {
        double fl = Math.Sin(T * 2);
        foreach (int e in new[] { 1, -1 })
        {
            Poly(new[] { (320.0, 70.0), (Mx(285, e), 78.0), (Mx(262, e), 128.0), (Mx(275, e), 190.0), (Mx(302, e), 215.0), (320.0, 215.0) });
            double f = 1 + 0.12 * fl;
            Poly(new[] { (Mx(270, e), 95.0), (Mx(320 - 125 * f, e), 70.0), (Mx(320 - 170 * f, e), 130.0), (Mx(320 - 150 * f, e), 225.0), (Mx(320 - 95 * f, e), 250.0), (Mx(278, e), 185.0) });
        }
        double sw = Math.Sin(T);
        Taper(new[] { (320.0, 200.0), (318 + 6.0 * sw, 245.0), (314 + 18.0 * sw, 290.0), (300 + 40.0 * sw, 325.0), (320 + 60.0 * sw, 338.0) }, 22, 6);
        foreach (int e in new[] { 1, -1 })
        {
            Poly(new[] { (Mx(288, e), 138.0), (Mx(304, e), 130.0), (Mx(308, e), 142.0), (Mx(294, e), 146.0) }, false);
            Taper(new[] { (Mx(296, e), 205.0), (Mx(278, e), 245.0), (Mx(262, e), 262.0) }, 4, 1, false);
            Taper(new[] { (Mx(270, e), 112.0), (Mx(244, e), 140.0), (Mx(240, e), 190.0) }, 3, 1, false);
        }
    }
}

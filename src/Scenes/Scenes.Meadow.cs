using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Svitac.Scenes;

/// <summary>
/// Livada uz jezero (anime krajolik, dan ili zalazak). Nebo s oblacima, planine, šume i livada su pečene slike
/// (izrađene 3D renderom terena); shader crta jezero s odrazom i valićima, njiše krošnju, sjene oblaka i zrake sunca.
/// Vlati trave, cvijeće, latice, pelud, paperje i ptice su vektori. Unutarnje jedinice su jedinice pregleda
/// 960×540 (dizajn = ·4/3). Petlja 8 s.
/// </summary>
internal sealed class MeadowScene : Scene
{
    private readonly bool _sunset;
    public MeadowScene(bool sunset) { _sunset = sunset; }

    public override string Id => _sunset ? "livada-zalazak" : "livada";
    public override string Name => _sunset ? "Livada uz jezero (zalazak)" : "Livada uz jezero";
    public override string Shader => "livada";
    public override string[] Textures => _sunset
        ? new[] { "livada-zalazak.jpg", "livada-podaci.png", "livada-zalazak-stablo.png" }
        : new[] { "livada.jpg", "livada-podaci.png", "livada-stablo.png" };
    public override double Period => 8;
    public override int Frames => 160;
    public override float BaseHue => _sunset ? 25 : 120;
    public override bool BloomMain => true;
    public override float BloomThreshold => 0.9f;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.5f;
    public override float GlowBig => 0.4f;
    public override float SmallSigma => 8;
    public override float BigSigma => 30;

    private const float K = 4f / 3, HZ = 262, Tau = MathF.Tau;
    private const double LoopSeconds = 8;

    private static float[] _shore;
    private static float[] Shore()
    {
        if (_shore != null) return _shore;
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene.livada-obala.txt");
        using var r = new StreamReader(st!);
        _shore = r.ReadToEnd().Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return _shore;
    }

    private record struct Blade(float Y0, float X0, float H, float W, int Tone, float Ph, float Lean, bool Flower);
    private sealed class Particle
    {
        public int Kind; // 0 latica, 1 pelud, 2 paperje, 3 ptica
        public float X0, Y0, Vx, Vy, Life, Ph, Sz; public int Spin; public (int r, int g, int b) Col;
    }

    private List<Blade> _blades;
    private List<Particle> _parts;

    // ---------------------------------------------------------------- boje
    private static readonly (int, int, int)[][] GrassDay =
    {
        new[] { (34, 98, 84), (56, 140, 86) }, new[] { (60, 140, 70), (108, 184, 74) },
        new[] { (96, 170, 66), (168, 214, 88) }, new[] { (140, 196, 80), (214, 238, 132) }
    };
    private static readonly (int, int, int)[][] GrassSunset =
    {
        new[] { (26, 42, 66), (40, 70, 78) }, new[] { (44, 70, 66), (104, 112, 70) },
        new[] { (84, 96, 62), (196, 156, 82) }, new[] { (140, 116, 66), (255, 196, 112) }
    };
    private static readonly (int, int, int)[][] FlowersDay =
    {
        new[] { (255, 255, 255), (255, 214, 90) }, new[] { (255, 236, 120), (230, 150, 40) }, new[] { (255, 190, 214), (255, 240, 200) },
        new[] { (150, 200, 255), (255, 255, 255) }, new[] { (240, 120, 140), (255, 225, 120) }
    };

    private (int, int, int)[][] Grass => _sunset ? GrassSunset : GrassDay;
    private (int, int, int) Gust => _sunset ? (255, 222, 150) : (226, 246, 150);
    private (int, int, int) Stem => _sunset ? (40, 74, 64) : (54, 128, 70);
    private (int, int, int) Flower(int i, int j)
    {
        var c = FlowersDay[i][j];
        if (!_sunset) return c;
        return j == 0 ? ((int)(c.Item1 * 1.0), (int)(c.Item2 * 0.8), (int)(c.Item3 * 0.7))
                      : ((int)(c.Item1 * 1.0), (int)(c.Item2 * 0.85), (int)(c.Item3 * 0.75));
    }

    // ---------------------------------------------------------------- priprema
    private static double U(Random r, double a, double b) => a + r.NextDouble() * (b - a);
    private static double Normal(Random r)
    {
        double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }

    protected override void Init()
    {
        Shore();
        var r = new Random(91);
        float xa = VisX0 / K - 20, xb = VisX1 / K + 20;
        int nb = (int)(9000 * (xb - xa) / 1000);
        var list = new List<Blade>(nb + 600);
        for (int i = 0; i < nb; i++)
        {
            float y0 = 372 + (float)Math.Pow(r.NextDouble(), 0.75) * 190;
            float sc = (y0 - HZ) / (540 - HZ);
            float x0 = (float)U(r, xa, xb);
            float h = (float)(Math.Pow(sc, 1.6) * U(r, 22, 60)), w = (float)Math.Max(0.6, sc * U(r, 2.6, 5.0));
            double q = r.NextDouble();
            int tone = q < 0.22 ? 0 : q < 0.60 ? 1 : q < 0.88 ? 2 : 3;
            float ph = (float)U(r, 0, Tau), lean = (float)U(r, -0.35, 0.15);
            if (y0 < 480 && Math.Abs(x0 - 898) < 24) continue;   // iza debla
            list.Add(new Blade(y0, x0, h, w, tone, ph, lean, false));
        }
        // ispod slike (uspravni ekran uz vodoravni): livada se nastavlja, vlati pune veličine, rjeđe (tlo je i na slici)
        float yb = VisY1 / K + 40;
        if (yb > 560)
        {
            int ne = (int)(22 * (yb - 545) * (xb - xa) / 1000);
            for (int i = 0; i < ne; i++)
            {
                float y0 = (float)U(r, 545, yb), x0 = (float)U(r, xa, xb);
                double q = r.NextDouble();
                int tone = q < 0.22 ? 0 : q < 0.60 ? 1 : q < 0.88 ? 2 : 3;
                if (r.NextDouble() < 0.05)
                    list.Add(new Blade(y0, x0, (float)U(r, 16, 40), (float)U(r, 3.0, 5.5), r.Next(5), (float)U(r, 0, Tau), 0, true));
                else
                    list.Add(new Blade(y0, x0, (float)U(r, 22, 60), (float)U(r, 2.6, 5.0), tone, (float)U(r, 0, Tau), (float)U(r, -0.35, 0.15), false));
            }
        }
        int nf = (int)(420 * (xb - xa) / 1000);
        float[] patches = { 120, 330, 560, 700, 820 };
        for (int i = 0; i < nf; i++)
        {
            float y0 = 378 + (float)Math.Pow(r.NextDouble(), 0.8) * 175;
            float sc = (y0 - HZ) / (540 - HZ);
            float x0 = r.NextDouble() < 0.7
                ? (float)(xa + (((patches[r.Next(5)] + Normal(r) * 110) - xa) % 1000 + 1000) % 1000)
                : (float)U(r, xa, xb);
            if (x0 > xb) continue;
            if (y0 < 480 && Math.Abs(x0 - 898) < 24) continue;
            list.Add(new Blade(y0, x0, (float)(Math.Pow(sc, 1.5) * U(r, 16, 40)), (float)(sc * U(r, 3.0, 5.5)), r.Next(5), (float)U(r, 0, Tau), 0, true));
        }
        list.Sort((a, b) => a.Y0.CompareTo(b.Y0));
        _blades = list;

        var pr = new Random(55);
        var parts = new List<Particle>();
        float pw = xb - xa;
        for (int i = 0; i < (int)(70 * pw / 1000); i++)
        {
            (int, int, int)[] pc = { (255, 236, 244), (255, 210, 226), (255, 250, 236) };
            parts.Add(new Particle { Kind = 0, X0 = (float)U(pr, xa - 150, xb), Y0 = (float)U(pr, 40, 480), Vx = (float)U(pr, 60, 120), Vy = (float)U(pr, -8, 20),
                Life = pr.Next(2) == 0 ? 1 : 0.5f, Ph = (float)pr.NextDouble(), Sz = (float)U(pr, 2.5, 5.5), Spin = 2 + pr.Next(3), Col = pc[pr.Next(3)] });
        }
        for (int i = 0; i < (int)((_sunset ? 150 : 110) * pw / 1000); i++)
            parts.Add(new Particle { Kind = 1, X0 = (float)U(pr, xa, xb), Y0 = (float)U(pr, 120, 520), Vx = (float)U(pr, 6, 22), Vy = (float)U(pr, -14, -3),
                Life = pr.Next(2) == 0 ? 1 : 0.5f, Ph = (float)pr.NextDouble(), Sz = (float)U(pr, 1.0, 2.6), Spin = 3 + pr.Next(3) });
        for (int i = 0; i < (int)(22 * pw / 1000); i++)
            parts.Add(new Particle { Kind = 2, X0 = (float)U(pr, xa - 60, xb), Y0 = (float)U(pr, 200, 470), Vx = (float)U(pr, 30, 60), Vy = (float)U(pr, -12, 2),
                Life = 1, Ph = (float)pr.NextDouble(), Sz = (float)U(pr, 3, 6), Spin = 1 + pr.Next(2) });
        float bx = _sunset ? 250 : 300, by = _sunset ? 110 : 150;
        int[] flaps = { 10, 12, 16 };
        for (int i = 0; i < 5; i++)
            parts.Add(new Particle { Kind = 3, X0 = bx + i * 14 + (float)U(pr, -6, 6), Y0 = by + i * 6 + (float)U(pr, -4, 4), Vx = 22, Vy = -2,
                Life = 1, Ph = 0, Sz = (float)U(pr, 3, 4.5), Spin = flaps[pr.Next(3)] });
        _parts = parts;
    }

    // ---------------------------------------------------------------- okvir
    private static Vector2 P(float x, float y) => new(x * K, y * K);
    private static Vector4 C((int r, int g, int b) c, float a = 1) => Rgb(c.r, c.g, c.b, a);

    private static float Wind(float x, float y, float t)
    {
        float g = 0.5f + 0.5f * MathF.Sin(x * 0.012f - y * 0.02f - Tau * 2 * t);
        float g2 = 0.5f + 0.5f * MathF.Sin(x * 0.004f + y * 0.006f - Tau * t + 1.3f);
        return g * g * g * 0.8f + g2 * 0.35f;
    }

    protected override void Draw(SceneFrame f)
    {
        float t = (float)f.Loop;
        SetData();
        var d = BaseList;
        var grass = Grass; var gust = Gust;
        foreach (var b in _blades)
        {
            float g = Wind(b.X0, b.Y0, t);
            float bend = b.Lean + 0.55f * g + 0.08f * MathF.Sin(Tau * 3 * t + b.Ph);
            float tx = b.X0 + MathF.Sin(bend) * b.H, ty = b.Y0 - MathF.Cos(bend) * b.H;
            float mx = b.X0 + MathF.Sin(bend * 0.45f) * b.H * 0.55f, my = b.Y0 - MathF.Cos(bend * 0.45f) * b.H * 0.55f;
            if (!b.Flower)
            {
                var lo = grass[b.Tone][0]; var hi = grass[b.Tone][1];
                float k = Math.Min(1, g * 0.55f);
                var hc = ((int)(hi.Item1 + (gust.Item1 - hi.Item1) * k), (int)(hi.Item2 + (gust.Item2 - hi.Item2) * k), (int)(hi.Item3 + (gust.Item3 - hi.Item3) * k));
                d.Quad(P(b.X0 - b.W / 2, b.Y0), P(b.X0 + b.W / 2, b.Y0), P(mx + b.W * 0.32f, my), P(mx - b.W * 0.32f, my), C(lo));
                d.Tri(P(mx - b.W * 0.32f, my), P(mx + b.W * 0.32f, my), P(tx, ty), C(hc));
            }
            else
            {
                d.Line(new[] { P(b.X0, b.Y0), P(mx, my), P(tx, ty) }, Math.Max(0.5f, b.W * 0.25f * K), C(Stem));
                float R = b.W;
                var petal = C(Flower(b.Tone, 0)); var core = C(Flower(b.Tone, 1));
                for (int k = 0; k < 5; k++)
                {
                    float a = b.Ph + k * Tau / 5;
                    var c = P(tx + MathF.Cos(a) * R * 0.6f, ty + MathF.Sin(a) * R * 0.42f);
                    d.Ellipse(c.X, c.Y, R * 0.55f * K, R * 0.45f * K, petal);
                }
                var cc = P(tx, ty);
                d.Ellipse(cc.X, cc.Y, R * 0.3f * K, R * 0.26f * K, core);
            }
        }
        DrawParticles(d, t);
    }

    private void DrawParticles(VecList d, float t)
    {
        float loopSec = (float)LoopSeconds;
        var petK = _sunset ? (1f, 0.86f, 0.8f) : (1f, 1f, 1f);
        var moteIn = _sunset ? (255, 214, 120) : (255, 250, 220);
        var moteOut = _sunset ? (255, 170, 80) : (255, 236, 160);
        var bird = _sunset ? (34, 24, 50) : (40, 60, 96);
        foreach (var p in _parts)
        {
            float L = p.Life * loopSec;
            float u = ((t / p.Life + p.Ph) % 1f + 1f) % 1f;
            float ts = u * L;
            float px = p.X0 + p.Vx * ts + 10 * MathF.Sin(Tau * (u * 2 + p.Ph));
            float py = p.Y0 + p.Vy * ts + 8 * MathF.Sin(Tau * (u * 3 + p.Ph * 2));
            float a = MathF.Pow(MathF.Sin(MathF.PI * u), 0.6f);
            if (a <= 0.01f) continue;
            switch (p.Kind)
            {
                case 0:
                {
                    float ang = Tau * (p.Spin * t / p.Life + p.Ph);
                    float fl = MathF.Abs(MathF.Cos(Tau * (p.Spin * t / p.Life) + p.Ph * 5)) * 0.8f + 0.2f;
                    var pts = new Vector2[10];
                    for (int k = 0; k < 10; k++)
                    {
                        float bb = k * Tau / 10, ex = MathF.Cos(bb) * p.Sz, ey = MathF.Sin(bb) * p.Sz * 0.55f * fl;
                        pts[k] = P(px + ex * MathF.Cos(ang) - ey * MathF.Sin(ang), py + ex * MathF.Sin(ang) + ey * MathF.Cos(ang));
                    }
                    d.Polygon(pts, Rgb((int)(p.Col.r * petK.Item1), (int)(p.Col.g * petK.Item2), (int)(p.Col.b * petK.Item3), a));
                    break;
                }
                case 1:
                {
                    float tw = 0.6f + 0.4f * MathF.Sin(Tau * (p.Spin * t / p.Life + p.Ph));
                    var c = P(px, py);
                    d.Blend(true);
                    d.Dot(c.X, c.Y, p.Sz * 1.2f * K, C(moteOut, 60 / 255f * a * tw * 1.1f));
                    d.Dot(c.X, c.Y, p.Sz * 0.5f * K, C(moteIn, 230 / 255f * a * tw * 1.1f));
                    d.Blend(false);
                    break;
                }
                case 2:
                {
                    var c = P(px, py);
                    for (int k = 0; k < 8; k++)
                    {
                        float bb = k * Tau / 8 + t * Tau * p.Spin;
                        d.Line(c, c + new Vector2(MathF.Cos(bb), MathF.Sin(bb)) * p.Sz * 0.5f * K, 0.6f, Rgb(255, 255, 255, 0.78f * a));
                    }
                    d.Dot(c.X, c.Y, 1.0f, Rgb(255, 255, 250, a));
                    break;
                }
                default:
                {
                    float fl = MathF.Sin(Tau * p.Spin * t), sz = p.Sz * 0.5f;
                    d.Line(new[] { P(px - sz, py - sz * 0.6f * fl), P(px, py), P(px + sz, py - sz * 0.6f * fl) }, 1.2f, C(bird, 0.86f * a));
                    break;
                }
            }
        }
    }

    private void SetData()
    {
        var s = Shore();
        for (int i = 0; i < 480; i++)
        {
            float V(int j) => j < s.Length ? s[j] : -1;
            Data.Set(i, V(i * 4), V(i * 4 + 1), V(i * 4 + 2), V(i * 4 + 3));
        }
        if (_sunset)
        {
            Data.Set(480, 418, 152, 1, 0.95f);
            Data.Set(481, 1.0f, 0.62f, 0.32f, 0.18f);
            Data.Set(482, 1.0f, 0.78f, 0.45f);
            Data.Set(483, 0.36f, 0.26f, 0.42f);
            Data.Set(484, 1.0f, 0.8f, 0.62f);
            Data.Set(485, 0.78f, 0.82f, 1.0f);
        }
        else
        {
            Data.Set(480, 668, 86, 0, 0.8f);
            Data.Set(481, 1.0f, 0.94f, 0.75f, 0.22f);
            Data.Set(482, 1.0f, 0.965f, 0.85f);
            Data.Set(483, 0.184f, 0.435f, 0.749f);
            Data.Set(484, 0.9f, 0.965f, 1.0f);
            Data.Set(485, 0.78f, 0.82f, 1.0f);
        }
    }
}

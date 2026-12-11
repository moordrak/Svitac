using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Aurora: zavjese polarne svjetlosti crta shader; zvijezde su točke veličine jednog piksela zaslona –
/// prava zviježđa (položaji iz rektascenzije i deklinacije) i nasumično rasute slabije zvijezde.
/// </summary>
internal sealed class AuroraScene : Scene
{
    public override string Id => "aurora";
    public override string Name => "Aurora";
    public override float ToneMap => 1.4f;
    public override float BaseHue => 230;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.9f;
    public override float GlowBig => 0;
    public override float SmallSigma => 2.5f;

    // (rektascenzija h, deklinacija °, magnituda, boja: 0 bijela, 1 plavkasta, 2 narančasta)
    private static readonly (string Name, float Cx, float Cy, float Scale, (double ra, double dec, double mag, int c)[] Stars)[] Constellations =
    {
        ("Veliki medvjed", 250, 105, 9.5f, new[] { (11.062, 61.75, 1.8, 0), (11.031, 56.38, 2.4, 0), (11.897, 53.69, 2.4, 0), (12.257, 57.03, 3.3, 0), (12.900, 55.96, 1.8, 0), (13.399, 54.93, 2.2, 0), (13.792, 49.31, 1.9, 1), (13.420, 54.99, 4.0, 0) }),
        ("Kasiopeja", 640, 70, 9f, new[] { (0.153, 59.15, 2.3, 0), (0.675, 56.54, 2.2, 2), (0.945, 60.72, 2.4, 1), (1.430, 60.24, 2.7, 0), (1.907, 63.67, 3.4, 1) }),
        ("Labud", 960, 115, 8f, new[] { (20.690, 45.28, 1.25, 0), (20.370, 40.26, 2.2, 0), (20.770, 33.97, 2.5, 2), (19.750, 45.13, 2.9, 1), (19.512, 27.96, 3.1, 2), (20.230, 41.0, 4.5, 0) }),
        ("Lira", 1180, 95, 11f, new[] { (18.616, 38.78, 0.0, 1), (18.835, 33.36, 3.5, 1), (18.982, 32.69, 3.3, 1), (18.746, 37.60, 4.3, 0), (18.908, 36.90, 4.3, 2) }),
        ("Orion", 420, 225, 8.5f, new[] { (5.919, 7.41, 0.5, 2), (5.242, -8.20, 0.1, 1), (5.419, 6.35, 1.6, 1), (5.796, -9.67, 2.1, 1), (5.679, -1.94, 1.8, 1), (5.604, -1.20, 1.7, 1), (5.533, -0.30, 2.2, 1), (5.585, 9.93, 3.4, 1), (5.590, -5.39, 4.0, 0) }),
        ("Lav", 800, 230, 8f, new[] { (10.139, 11.97, 1.4, 1), (10.333, 19.84, 2.0, 2), (11.818, 14.57, 2.1, 0), (11.235, 20.52, 2.6, 0), (11.237, 15.43, 3.3, 0), (10.122, 16.76, 3.5, 0), (10.278, 23.42, 3.4, 0), (9.879, 26.00, 3.9, 2) }),
        ("Plejade", 95, 250, 14f, new[] { (3.791, 24.10, 2.9, 1), (3.747, 24.11, 3.7, 1), (3.763, 24.37, 3.9, 1), (3.819, 24.05, 3.6, 1), (3.749, 23.95, 4.2, 1), (3.755, 24.47, 4.3, 1), (3.773, 24.55, 5.0, 1) }),
    };

    private readonly List<(float x, float y, float b, Vector3 c, float ph)> _stars = new();

    protected override void Init()
    {
        _stars.Clear();
        var cols = new[] { new Vector3(1, 1, 1), new Vector3(0.78f, 0.86f, 1), new Vector3(1, 0.72f, 0.45f) };
        foreach (var con in Constellations)
        {
            double ra0 = con.Stars.Average(s => s.ra), dec0 = con.Stars.Average(s => s.dec);
            double cosd = Math.Cos(dec0 * Math.PI / 180);
            foreach (var (ra, dec, mag, c) in con.Stars)
            {
                // nebo gledano odozdo: istok je lijevo
                float x = con.Cx - (float)((ra - ra0) * 15 * cosd) * con.Scale;
                float y = con.Cy - (float)(dec - dec0) * con.Scale;
                float b = (float)Math.Clamp(Math.Pow(2.512, (2.0 - mag) / 1.6), 0.25, 2.2);
                _stars.Add((x, y, b, cols[c], (float)(x * 0.137 + y * 0.311)));
            }
        }
        // slabije zvijezde nasumično po cijelom nebu (i na širokim ekranima), gušće pri vrhu
        var rng = new Random(11);
        float x0 = Math.Min(0, VisX0) - 20, x1 = Math.Max(DesignWidth, VisX1) + 20;
        int n = (int)(520 * (x1 - x0) / DesignWidth);
        for (int i = 0; i < n; i++)
        {
            float x = (float)rng.U(x0, x1);
            float y = (float)(Math.Pow(rng.NextDouble(), 1.35) * 400);
            float b = (float)(0.12 + 0.55 * Math.Pow(rng.NextDouble(), 3));
            var c = rng.NextDouble() < 0.7 ? cols[0] : cols[rng.Next(1, 3)];
            _stars.Add((x, y, b, c, (float)(rng.NextDouble() * 6.28)));
        }
    }

    protected override void Draw(SceneFrame f)
    {
        BaseList.Blend(true);
        GlowList.Blend(true);
        float px = 1f / f.Scale;
        foreach (var (x, y, b, c, ph) in _stars)
        {
            // pridržano na mrežu piksela, da svaka zvijezda bude točno jedan oštar piksel
            float sx = MathF.Floor(x * f.Scale + f.OffX), sy = MathF.Floor(y * f.Scale + f.OffY);
            float dx = (sx - f.OffX) / f.Scale, dy = (sy - f.OffY) / f.Scale;
            if (dx < VisX0 - 2 || dx > VisX1 + 2) continue;
            float tw = b * (0.72f + 0.28f * (float)Math.Sin(f.Time * (1.3 + (ph % 1.7)) + ph));
            var col = new Vector4(c * Math.Min(tw, 1.6f), 1);
            BaseList.Rect(dx, dy, dx + px, dy + px, col);
            if (b > 0.9f) GlowList.Rect(dx, dy, dx + px, dy + px, new Vector4(c * (b - 0.6f) * 0.5f, 1));
        }
    }
}

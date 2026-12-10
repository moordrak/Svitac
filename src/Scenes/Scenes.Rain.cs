using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Kišna ulica kroz mokro staklo (rain.py): mutna svjetla (bokeh), automobili, odsjaji na mokroj cesti,
/// kapi na staklu lome mutnu sliku iza sebe; neke kapi se slijevaju. "Tamno" ima obrise zgrada i manje kiše.
/// </summary>
internal sealed class RainScene : Scene
{
    private readonly bool _dark;
    public RainScene(bool dark) { _dark = dark; }
    public override string Id => _dark ? "kisna-ulica-tamno" : "kisna-ulica";
    public override string Name => _dark ? "Kišna ulica (tamno)" : "Kišna ulica";
    public override string Shader => "kisa";
    public override string[] Textures => new[] { _dark ? "kisa-tamno.jpg" : "kisa.jpg" };
    public override float BaseHue => 220;
    public override float GlowLayer => 0;
    public override float GlowSmall => 1.1f;
    public override float GlowBig => 0.385f;
    public override float SmallSigma => 2.5f;
    public override float BigSigma => 18;
    public override float ToneMap => 1.2f;
    /// <summary>Gustoća kapi na staklu (udio polja 36×36 s kapi).</summary>
    public override float Param0 => _dark ? 0.31f : 0.7f;

    private const float W = DesignWidth, H = DesignHeight, VX = W * 0.56f, VY = H * 0.58f;
    private readonly List<(float x, float y, float r, Vector3 c, float ph, float w, float h)> _lights = new();
    private readonly List<(float x, float ph, int sp, float r, float wob)> _run = new();

    protected override void Init()
    {
        var rng = new Random(4);
        _lights.Clear();
        var cols = new[] { new Vector3(1, 0.7f, 0.1f), new Vector3(1, 0.45f, 0.05f), new Vector3(1, 0.12f, 0.06f), new Vector3(1, 0.8f, 0.5f), new Vector3(0.25f, 0.55f, 1), new Vector3(1, 0.2f, 0.1f), new Vector3(1, 0.8f, 0.2f) };
        float wide = Math.Max(1f, (VisX1 - VisX0) / W);
        for (int i = 0; i < (int)(95 * wide); i++)
        {
            double d = Math.Pow(rng.NextDouble(), 1.6);
            _ = rng.U(-1.1, 1.1);
            float x = (float)(VX + rng.N() * 0.6 * W * 0.45 * (0.1 + d) * wide);
            float y = (float)(VY + (rng.NextDouble() * 0.6 - 0.25) * H * 0.35 * (0.2 + d));
            float r = (float)(8 + 34 * d * rng.NextDouble() + 5);
            _lights.Add((x, y, r, cols[rng.Next(7)], (float)rng.NextDouble(), 0, 0));
        }
        foreach (var (x, y, r) in new[] { (W * 0.16f, H * 0.15f, 44f), (W * 0.22f, H * 0.36f, 32f), (W * 0.29f, H * 0.47f, 24f), (W * 0.80f, H * 0.32f, 20f) })
            _lights.Add((x, y, r, new Vector3(1, 0.72f, 0.12f), (float)rng.NextDouble(), 0, 0));
        foreach (var (x, y, w, h, c) in new[] { (W * 0.08f, H * 0.5f, 90f, 40f, new Vector3(1, 0.3f, 0.6f)), (W * 0.13f, H * 0.57f, 110f, 22f, new Vector3(0.5f, 0.8f, 1)),
                     (W * 0.79f, H * 0.5f, 70f, 30f, new Vector3(0.5f, 0.85f, 1)), (W * 0.83f, H * 0.56f, 60f, 24f, new Vector3(1, 0.3f, 0.3f)) })
            _lights.Add((x, y, 0, c, 0, w, h));
        _run.Clear();
        int runs = _dark ? 6 : 10;
        for (int i = 0; i < runs; i++)
            _run.Add(((float)rng.U(VisX0, VisX1), (float)rng.NextDouble(), rng.Next(1, 3), (float)rng.U(4, 8), (float)rng.U(0.2, 0.8)));
    }

    private void Disc(float x, float y, float r, Vector3 c, float a)
    {
        // ravni disk (75 %) sa svjetlijim rubom, kao disc() u pregledu
        GlowList.Dot(x, y, r, new Vector4(c * (0.75f * a), 0));
        GlowList.EllipseLine(x, y, r - 1.2f, r - 1.2f, 2.4f, new Vector4(c * (0.2f * a), 0));
        // odraz na mokroj cesti: zrcaljeno oko 60 % visine i razvučeno okomito
        float top = H * 0.6f;
        if (y < top)
        {
            float ry = 2 * top - y, dy = ry - top;
            float k = 0.9f * 0.55f * MathF.Exp(-dy / 400);
            if (ry - r * 3 < H) GlowList.Ellipse(x, ry, r * 0.9f, r * 3.2f, new Vector4(c * (0.75f * a * k), 0));
        }
    }

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop;
        float T = (float)(t * Math.PI * 2);
        foreach (var (x, y, r, c, ph, w, h) in _lights)
        {
            if (r == 0)
            {
                GlowList.Rect(x, y, x + w, y + h, new Vector4(c * (0.8f + 0.2f * MathF.Sin(T * 3 + x)), 0));
                continue;
            }
            float a = 0.42f + 0.12f * MathF.Sin(T * 2 + ph * 6.28f);
            Disc(x, y, r, c, a);
            if (y > H * 0.45f)
            {
                // svjetlosni trag na cesti ispod svjetla
                float x0 = x - r * 0.45f, x1 = x + r * 0.45f, y0 = y + r;
                for (int s = 0; s < 6; s++)
                {
                    float ya = y0 + s * 60, yb = ya + 60;
                    if (ya >= H) break;
                    float ka = a * 0.55f * 0.75f * MathF.Exp(-(ya - y0) / 220), kb = a * 0.55f * 0.75f * MathF.Exp(-(yb - y0) / 220);
                    GlowList.RectGrad(x0, ya, x1, yb, new Vector4(c * ka, 0), new Vector4(c * kb, 0));
                }
            }
        }
        foreach (var (p, dirn) in new[] { (0.0, 1), (0.33, 1), (0.66, 1), (0.15, -1), (0.5, -1), (0.85, -1) })
        {
            double q = ((p + t * dirn) % 1.0 + 1) % 1.0;
            float s = (float)(0.15 + q * 0.85);
            float cx = VX + (dirn > 0 ? -1 : 1) * W * 0.04f * s * 3 - (dirn > 0 ? W * 0.05f : -W * 0.07f) * s;
            float cy = VY + H * 0.32f * MathF.Pow(s, 1.4f), rr = 4 + 18 * s, sp = 26 * s;
            var c = dirn > 0 ? new Vector3(1, 0.12f, 0.05f) : new Vector3(1, 0.95f, 0.75f);
            float a = (float)(Math.Min(1, q * 4) * Math.Min(1, (1 - q) * 6));
            Disc(cx - sp, cy, rr, c, a * 0.9f);
            Disc(cx + sp, cy, rr, c, a * 0.9f);
        }
        // kapi koje se slijevaju (crta ih završni shader)
        int i = 0;
        foreach (var (x, ph, sp, r, wob) in _run)
        {
            float yh = (float)((((ph + t * sp) % 1.0) * 1.4 - 0.1) * H);
            Data.Set(i++, x, yh, r, wob);
        }
        Data.Set(16, i, 0, 0, 0);
    }
}

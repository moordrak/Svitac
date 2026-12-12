using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Anime krajolici s jednim glavnim stablom (iz anime-scenes enginea): veliko stablo u jesen i u proljeće, zalazak,
/// proljeće s borom i jesenska padina. Sve osim glavnog stabla je pečena slika; stablo je zaseban sloj koji shader
/// njiše, trava u prvom planu se povija, a lišće ili latice padaju s krošnje (vektori). Prvi plan ostaje oštar:
/// nema magle ni zamućenja preko stabla i trave. Petlja 8 s.
/// </summary>
internal sealed class AnimeScene : Scene
{
    /// <summary>Opis jedne scene: slike, izrez stabla, deblo, livada i čestice (sve u jedinicama dizajna 1280×720).</summary>
    private sealed record Look(
        string Id, string Name, string Image, float Hue,
        AnimeBake.Entry Tree, float Sway, Vector4 Grass, Vector3 GustColor,
        (int r, int g, int b)[] Fall, int FallCount, bool Petals,
        (int r, int g, int b) Mote, int MoteCount, (int r, int g, int b) Sky);

    private static readonly Look[] Looks =
    {
        new("veliko-stablo-proljece", "Veliko stablo u cvatu", "anime-veliko-stablo-proljece", 330,
            AnimeBake.VelikoStabloProljece, 7, new(380, 720, 3.2f, 0.10f), new(0.95f, 1f, 0.85f),
            new[] { (255, 182, 206), (252, 150, 184), (255, 226, 236), (240, 120, 160) }, 70, true,
            (255, 250, 225), 26, (57, 116, 191)),
        new("veliko-stablo-jesen", "Veliko stablo u jesen", "anime-veliko-stablo-jesen", 25,
            AnimeBake.VelikoStabloJesen, 7, new(360, 720, 3.0f, 0.12f), new(1f, 0.82f, 0.5f),
            new[] { (214, 58, 40), (236, 140, 40), (250, 196, 64), (170, 40, 36) }, 60, false,
            (255, 214, 140), 40, (53, 56, 84)),
        new("zalazak-jesen", "Jesenski zalazak", "anime-zalazak", 25,
            AnimeBake.Zalazak, 5, new(470, 720, 2.6f, 0.12f), new(1f, 0.8f, 0.5f),
            new[] { (200, 52, 40), (232, 120, 40), (246, 184, 60) }, 40, false,
            (255, 206, 130), 40, (52, 59, 80)),
        new("proljece-bor", "Proljeće sa starim borom", "anime-proljece", 110,
            AnimeBake.Proljece, 3.5f, new(450, 720, 2.6f, 0.10f), new(0.92f, 1f, 0.8f),
            new[] { (255, 255, 250), (255, 226, 236), (250, 246, 210) }, 30, true,
            (255, 252, 230), 30, (14, 79, 155)),
        new("jesenska-padina", "Jesenska padina", "anime-jesen", 35,
            AnimeBake.Jesen, 5, new(520, 720, 2.6f, 0.10f), new(1f, 0.86f, 0.55f),
            new[] { (214, 90, 36), (236, 150, 46), (246, 200, 80), (176, 64, 32) }, 45, false,
            (255, 236, 180), 24, (55, 100, 156)),
    };

    private readonly Look _l;
    public AnimeScene(int i) { _l = Looks[i]; }
    public static int Count => Looks.Length;

    public override string Id => _l.Id;
    public override string Name => _l.Name;
    public override string Shader => "anime-krajolik";
    public override string[] Textures => new[] { _l.Image + ".jpg", _l.Image + "-stablo.png" };
    public override double Period => 8;
    public override int Frames => 160;
    public override float BaseHue => _l.Hue;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;

    private const float Tau = MathF.Tau;

    private sealed class Particle
    {
        public bool Mote;
        public float X0, Y0, Vx, Vy, Life, Ph, Sz; public int Spin; public (int r, int g, int b) Col;
    }
    private List<Particle> _parts;

    private static double U(Random r, double a, double b) => a + r.NextDouble() * (b - a);

    protected override void Init()
    {
        var r = new Random(_l.Id.Length * 131 + 7);
        var c = _l.Tree.Crown;   // x0, y0, x1, y1 krošnje
        var parts = new List<Particle>();
        for (int i = 0; i < _l.FallCount; i++)
            parts.Add(new Particle
            {
                X0 = (float)U(r, c.X, c.Z), Y0 = (float)U(r, c.Y + (c.W - c.Y) * 0.2, c.W), Vx = (float)U(r, 14, 40), Vy = (float)U(r, 22, 46),
                Life = r.Next(2) == 0 ? 1 : 0.5f, Ph = (float)r.NextDouble(), Sz = (float)U(r, _l.Petals ? 2.6 : 3.4, _l.Petals ? 4.6 : 6.4),
                Spin = 1 + r.Next(3), Col = _l.Fall[r.Next(_l.Fall.Length)]
            });
        float xa = VisX0 - 20, xb = VisX1 + 20;
        int nm = (int)(_l.MoteCount * (xb - xa) / 1300);
        for (int i = 0; i < nm; i++)
            parts.Add(new Particle
            {
                Mote = true, X0 = (float)U(r, xa, xb), Y0 = (float)U(r, 200, 640), Vx = (float)U(r, 6, 18), Vy = (float)U(r, -12, -3),
                Life = r.Next(2) == 0 ? 1 : 0.5f, Ph = (float)r.NextDouble(), Sz = (float)U(r, 1.0, 2.4), Spin = 2 + r.Next(3)
            });
        _parts = parts;
    }

    protected override void Draw(SceneFrame f)
    {
        float t = (float)f.Loop;
        var tr = _l.Tree;
        Data.Set(0, tr.Rect.X, tr.Rect.Y, tr.Rect.Z, tr.Rect.W);
        Data.Set(1, 0, tr.BaseY, tr.Crown.Y, _l.Sway);
        Data.Set(2, _l.Grass.X, _l.Grass.Y, _l.Grass.Z, _l.Grass.W);
        Data.Set(3, _l.GustColor.X, _l.GustColor.Y, _l.GustColor.Z, 0);
        // nebo iznad slike (uspravni ekran): boja vrha slike i tamniji zenit
        Data.Set(4, _l.Sky.r / 255f, _l.Sky.g / 255f, _l.Sky.b / 255f, 0);
        Data.Set(5, _l.Sky.r / 255f * 0.72f, _l.Sky.g / 255f * 0.74f, _l.Sky.b / 255f * 0.8f, 0);
        var d = BaseList;
        float loop = (float)Period;
        foreach (var p in _parts)
        {
            float L = p.Life * loop;
            float u = ((t / p.Life + p.Ph) % 1f + 1f) % 1f;
            float ts = u * L;
            float px = p.X0 + p.Vx * ts + 12 * MathF.Sin(Tau * (u * 2 + p.Ph));
            float py = p.Y0 + p.Vy * ts + 6 * MathF.Sin(Tau * (u * 3 + p.Ph * 2));
            float a = MathF.Pow(MathF.Sin(MathF.PI * u), 0.6f);
            if (a <= 0.01f) continue;
            if (p.Mote)
            {
                float tw = 0.6f + 0.4f * MathF.Sin(Tau * (p.Spin * t / p.Life + p.Ph));
                d.Blend(true);
                d.Dot(px, py, p.Sz * 1.3f, Rgb(_l.Mote, 1, 0.22f * a * tw));
                d.Dot(px, py, p.Sz * 0.5f, Rgb(_l.Mote, 1, 0.85f * a * tw));
                d.Blend(false);
                continue;
            }
            // list ili latica: elipsa koja se vrti i prevrće (spljošti) dok pada
            float ang = Tau * (p.Spin * t / p.Life + p.Ph);
            float fl = MathF.Abs(MathF.Cos(Tau * (p.Spin * t / p.Life) + p.Ph * 5)) * 0.8f + 0.2f;
            var pts = new Vector2[10];
            for (int k = 0; k < 10; k++)
            {
                float bb = k * Tau / 10, ex = MathF.Cos(bb) * p.Sz, ey = MathF.Sin(bb) * p.Sz * (_l.Petals ? 0.6f : 0.42f) * fl;
                pts[k] = new Vector2(px + ex * MathF.Cos(ang) - ey * MathF.Sin(ang), py + ex * MathF.Sin(ang) + ey * MathF.Cos(ang));
            }
            float shade = 0.75f + 0.25f * fl;
            d.Polygon(pts, Rgb(p.Col, shade, a));
        }
    }
}

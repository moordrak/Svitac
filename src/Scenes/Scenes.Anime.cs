using System.Numerics;
using Vortice.Direct3D11;

namespace Svitac.Scenes;

/// <summary>
/// Anime krajolici iz anime-scenes enginea (veliko stablo u cvatu i u jesen, jesenski zalazak, proljeće s borom, jesenska
/// padina) kao pravi svijet preko više ekrana: x −787..1347, y −627..1347 (dizajn), bez zrcaljenja i rastezanja.
/// Pozadina je jedna slika; oblaci klize, zrake dišu. Stabla su slojevi enginea u mirovanju s mapom dijelova: kostur
/// (deblo, grane) savija isto polje pomaka kao u engineu, a svaki grozd lišća visi na svom zglobu, njiše se i talasa.
/// Grmlje se povija kao teška tkanina, ~40 000 vlati trave crta GPU, a lišće ili latice nosi vjetar. Sve pokreće jedno
/// polje vjetra s naletima koji putuju slijeva nadesno (ciklusi različite jačine kroz 20 minuta).
/// </summary>
internal sealed class AnimeScene : Scene, IGpuScene, ITextureMaker
{
    private sealed record Look(
        string Id, string Name, float Hue, float Hor,
        (int r, int g, int b)[] Fall, int FallCount, bool Petals,
        (int r, int g, int b) Mote, int MoteCount);

    private static readonly Look[] Looks =
    {
        new("veliko-stablo-proljece", "Veliko stablo u cvatu", 330, 756,
            new[] { (255, 182, 206), (252, 150, 184), (255, 226, 236), (240, 120, 160) }, 90, true, (255, 250, 225), 26),
        new("veliko-stablo-jesen", "Veliko stablo u jesen", 25, 756, null, 80, false, (255, 214, 140), 40),
        new("zalazak-jesen", "Jesenski zalazak", 25, 691, null, 70, false, (255, 206, 130), 40),
        new("proljece-bor", "Proljeće sa starim borom", 110, 691,
            new[] { (255, 255, 250), (255, 226, 236), (250, 246, 210) }, 50, true, (255, 252, 230), 30),
        new("jesenska-padina", "Jesenska padina", 35, 691, null, 80, false, (255, 236, 180), 24),
    };

    private readonly Look _l;
    public AnimeScene(int i) { _l = Looks[i]; }
    public static int Count => Looks.Length;

    private string Pre => "anime-" + _l.Id;
    public override string Id => _l.Id;
    public override string Name => _l.Name;
    public override string Shader => "anime-svijet";
    public override string[] Textures => new[]
    {
        Pre + "-pozadina.jpg", Data_.Clouds ? Pre + "-oblaci.png" : "anime-prazno", Pre + "-nebo.png",
        Data_.Rays ? Pre + "-zrake.jpg" : "anime-prazno", Pre + "-ostatak.png"
    };
    public override double Period => 0;
    public override float BaseHue => _l.Hue;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;

    private AnimeWorldData _data;
    private AnimeWorldData Data_ => _data ??= AnimeWorldData.Load(Pre + "-podaci.bin");

    // ---------------------------------------------------------------- GPU
    private AnimeGpu _gpu;
    private float _windT;

    public void DrawGpu(ID3D11Device dev, ID3D11DeviceContext ctx, SceneFrame f, int w, int h)
    {
        if (_gpu != null && _gpu.Device != dev) ReleaseGpu();
        _gpu ??= new AnimeGpu(dev, ctx, Data_, Pre, _l.Hor);
        _gpu.Draw(ctx, _windT);
    }

    public void ReleaseGpu() { _gpu?.Dispose(); _gpu = null; }

    // ---------------------------------------------------------------- čestice: lišće / latice s krošanja, prašina u svjetlu
    private sealed class Leaf { public float U, V, R, Life, Ph, Fr, Vx, Vy, S; public int Spin; public (int r, int g, int b) Col; public bool Mote; }
    private List<Leaf> _parts;
    private List<(Vector2 C, float R, float M, int[] Cols)> _crowns;

    private static float H01(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777216f; }

    protected override void Init()
    {
        var d = Data_;
        _crowns = new();
        // krošnje dva bliža sloja (iz njih pada lišće)
        var near = d.Layers.Count > 0 ? d.Layers.Skip(Math.Max(0, d.Layers.Count - 2)) : Enumerable.Empty<AnimeWorldData.Layer>();
        foreach (var L in near)
            foreach (var T in L.Trees)
            {
                if (T.Cls == 3) continue;
                float cv = T.Top + (1066 - T.Top) * 0.3f;
                var c = new Vector2(T.X + (T.Ccx - 337) * T.M, T.Y + (cv - 1066) * T.M);
                if (c.X < VisX0 - 300 || c.X > VisX1 + 300) continue;
                _crowns.Add((c, T.Cr * T.M * 0.75f, T.M, T.Cols.Where(x => x != 0).ToArray()));
            }
        var r = new Random(_l.Id.Length * 131 + 7);
        var parts = new List<Leaf>();
        float span = Math.Max(1, (VisX1 - VisX0) / 1280f);
        int nf = _crowns.Count == 0 ? 0 : (int)(_l.FallCount * Math.Min(2.2f, span));
        for (int i = 0; i < nf; i++)
            parts.Add(new Leaf
            {
                Life = 7 + (float)r.NextDouble() * 7, Ph = (float)r.NextDouble(), Fr = 1.6f + (float)r.NextDouble() * 2.4f,
                Vx = 200 + (float)r.NextDouble() * 150, Vy = 12 + (float)r.NextDouble() * 22, S = 4 + (float)r.NextDouble() * 2.6f,
                Spin = 1 + r.Next(3), Col = _l.Fall != null ? _l.Fall[r.Next(_l.Fall.Length)] : default
            });
        float xa = VisX0 - 20, xb = VisX1 + 20;
        int nm = (int)(_l.MoteCount * (xb - xa) / 1300);
        for (int i = 0; i < nm; i++)
            parts.Add(new Leaf
            {
                Mote = true, U = xa + (float)r.NextDouble() * (xb - xa), V = 200 + (float)r.NextDouble() * 440, Vx = 6 + (float)r.NextDouble() * 12,
                Vy = -3 - (float)r.NextDouble() * 9, Life = 8 + (float)r.NextDouble() * 8, Ph = (float)r.NextDouble(), S = 1 + (float)r.NextDouble() * 1.4f,
                Spin = 2 + r.Next(3)
            });
        _parts = parts;
    }

    protected override void Draw(SceneFrame f)
    {
        var d = Data_;
        double tm = f.Time % AnimeWind.Period;
        _windT = (float)tm;
        float t = (float)tm;
        // pozadinski shader: oblaci, zrake, svijet, post-obrada
        float span = d.CloudW * d.CloudScale + 260;
        Data.Set(0, d.CloudX, d.CloudY, d.CloudScale, d.CloudW);
        Data.Set(1, d.CloudH, (float)(f.Time * d.CloudSpeed % span), span, 0);
        float k = 0.5f + 0.5f * MathF.Sin(t * 0.7f), shim = 0.84f + 0.16f * AnimeWind.Noise1(t * 1.1f);
        Data.Set(2, d.RaysX, d.RaysY, d.RaysScale, d.RaysW);
        Data.Set(3, d.RaysH, (0.32f + 0.16f * k) * shim, (0.32f + 0.16f * (1 - k)) * shim, d.Rays ? 1 : 0);
        Data.Set(4, d.World.X, d.World.Y, d.World.Z, d.World.W);
        Data.Set(5, d.FitNX, d.FitNY, 0, 0);
        for (int i = 0; i < d.FitNX * d.FitNY * 3 && 8 + i < SceneData.Count; i++)
            Data.Set(8 + i, d.Fit[i * 4], d.Fit[i * 4 + 1], d.Fit[i * 4 + 2], d.Fit[i * 4 + 3]);
        Data.Used = SceneData.Count;
        DrawParticles(f.Time);
    }

    private void DrawParticles(double time)
    {
        var dl = BaseList;
        float T = (float)(time % 3600);
        for (int idx = 0; idx < _parts.Count; idx++)
        {
            var p = _parts[idx];
            double u = time / p.Life + p.Ph;
            int cyc = (int)Math.Floor(u);
            float fu = (float)(u - cyc), age = fu * p.Life;
            float a = MathF.Pow(MathF.Sin(MathF.PI * fu), 0.5f);
            if (a < 0.02f) continue;
            if (p.Mote)
            {
                float px0 = p.U + p.Vx * age, py0 = p.V + p.Vy * age;
                float tw = 0.6f + 0.4f * MathF.Sin(MathF.Tau * (p.Spin * T / p.Life + p.Ph));
                dl.Blend(true);
                dl.Dot(px0, py0, p.S * 1.3f, Rgb(_l.Mote, 1, 0.22f * a * tw));
                dl.Dot(px0, py0, p.S * 0.5f, Rgb(_l.Mote, 1, 0.85f * a * tw));
                dl.Blend(false);
                continue;
            }
            // nova krošnja i mjesto za svaki ciklus; vjetar nosi list od trenutka kad se otkine
            var cr = _crowns[(int)(H01(idx, cyc) * _crowns.Count) % _crowns.Count];
            float an = H01(idx, cyc * 3 + 1) * MathF.Tau, dd = MathF.Sqrt(H01(idx, cyc * 3 + 2));
            float x0 = cr.C.X + MathF.Cos(an) * dd * cr.R, y0 = cr.C.Y + MathF.Sin(an) * dd * cr.R * 0.6f;
            float m = Math.Clamp(cr.M / 0.4f, 0.5f, 2.2f);
            float carry = (float)(AnimeWind.Carry(time) - AnimeWind.Carry(time - age)) * p.Vx * m / 1.5f;
            float tt = (float)(time % 3600);
            float px = x0 + carry + 9 * m * MathF.Sin(tt * p.Fr * 0.7f + p.Ph * 6.28f);
            float py = y0 + p.Vy * m * age + 12 * m * MathF.Sin(tt * p.Fr * 0.9f + p.Ph * 6.28f) * Math.Min(1, age);
            var col = _l.Fall != null ? p.Col : Hex(cr.Cols.Length > 0 ? cr.Cols[(int)(H01(idx, cyc * 3 + 3) * cr.Cols.Length) % cr.Cols.Length] : 0xb86a2a);
            float rot = tt * p.Fr * 0.8f + p.Ph * 6.28f, flip = MathF.Cos(tt * p.Fr * 1.5f + p.Ph * 6.28f);
            float s = p.S * m * (_l.Petals ? 0.75f : 1f), fy = Math.Max(0.12f, Math.Abs(flip));
            float shade = flip < 0 ? 0.78f : 1f;
            var pts = new Vector2[12];
            for (int q = 0; q < 12; q++)
            {
                float b = q * MathF.Tau / 12, ex = MathF.Cos(b) * s, ey = MathF.Sin(b) * s * (_l.Petals ? 0.6f : 0.42f) * fy;
                if (!_l.Petals && b > MathF.PI) ey *= 0.85f;
                pts[q] = new Vector2(px + ex * MathF.Cos(rot) - ey * MathF.Sin(rot), py + ex * MathF.Sin(rot) + ey * MathF.Cos(rot));
            }
            dl.Polygon(pts, Rgb(col, shade, a));
        }
    }

    public bool Makes(string name) => name == "anime-prazno";
    public System.Drawing.Bitmap Make(string name) => new(1, 1, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

    private static (int r, int g, int b) Hex(int v) => ((v >> 16) & 255, (v >> 8) & 255, v & 255);
}

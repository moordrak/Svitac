using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Svitac.Scenes;

/// <summary>
/// Pas – psihodelija (psy.py, v2): vrtložno dugino polje unutar obrisa labradora, sjaj oko njega,
/// prskane točkice i spiralice. Polje računa shader; obris (maska) je slika, točkice i crte su vektori.
/// </summary>
internal sealed class PsyDogScene : Scene
{
    public override string Id => "pas-psihodelija";
    public override string Name => "Pas – psihodelija";
    public override string Shader => "psihodelija";
    public override string[] Textures => new[] { "psihodelija-maska.png" };
    public override float BaseHue => 30;
    public override bool BloomMain => true;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.45f;
    public override float GlowBig => 0;
    public override float SmallSigma => 8;

    private static readonly Vector3[] PalC =
    {
        new(255, 30, 60), new(255, 140, 0), new(255, 235, 0), new(60, 230, 60), new(0, 200, 255), new(40, 80, 255), new(170, 40, 255), new(255, 40, 200), new(255, 30, 60)
    };
    private static Vector4 Pal9(double x, float k = 1)
    {
        x = ((x % 1) + 1) % 1 * 8;
        int i = (int)x;
        float f = (float)(x - i);
        var c = PalC[i] * (1 - f) + PalC[Math.Min(i + 1, 8)] * f;
        return new Vector4(c / 255f * k, 1);
    }

    private static List<float[]> _v, _p, _s;
    private static List<Vector2> _sil;
    private static readonly List<List<Vector2>> _inner = new();

    private static void LoadData()
    {
        if (_v != null) return;
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("scene.psihodelija.txt");
        using var r = new StreamReader(st!);
        List<float[]> Parse(string s) => s.Split(';').Select(e => e.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToList();
        var v = new List<float[]>(); var p = new List<float[]>(); var sw = new List<float[]>();
        string line;
        while ((line = r.ReadLine()) != null)
        {
            if (line.Length < 2) continue;
            var body = line[2..];
            switch (line[0])
            {
                case 'V': v = Parse(body); break;
                case 'P': p = Parse(body); break;
                case 'S': sw = Parse(body); break;
                case 'L': _sil = Parse(body).Select(a => new Vector2(a[0], a[1])).ToList(); break;
                case 'I': _inner.Add(Parse(body).Select(a => new Vector2(a[0], a[1])).ToList()); break;
            }
        }
        _p = p; _s = sw; _v = v;
    }

    protected override void Init() => LoadData();

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop, T = 2 * Math.PI * t;
        for (int i = 0; i < _v.Count; i++) Data.Set(i, _v[i][0], _v[i][1], _v[i][2], _v[i][3]);
        Data.Set(31, _v.Count, 0, 0, 0);
        var B = BaseList;
        foreach (var q in _p)
        {
            float x = q[0], y = q[1], r = q[2], c = q[3], a = q[4], dr = q[5], ph = q[6];
            double p = (t + ph) % 1.0;
            float px = (float)(x + Math.Cos(a) * dr * p), py = (float)(y + Math.Sin(a) * dr * p);
            float tw = (float)Math.Sin(Math.PI * p);
            B.Dot(px, py, r, Pal9(c + t * 0.1, tw));
        }
        foreach (var q in _s)
        {
            float x = q[0], y = q[1], r = q[2], c = q[3], sg = q[4];
            var pts = Enumerable.Range(0, 36).Select(j => new Vector2(
                (float)(x + r * (1 - j / 36.0) * Math.Cos(sg * (j * 0.35 + T))),
                (float)(y + r * (1 - j / 36.0) * Math.Sin(sg * (j * 0.35 + T))))).ToList();
            B.Line(pts, 4, Pal9(c));
        }
        foreach (var ln in _inner) B.Line(ln, 5, Rgb(10, 5, 15));
        B.Line(_sil, 7, Rgb(8, 4, 12), true);
        B.Line(_sil, 2, Rgb(255, 255, 255), true);
        B.Ellipse(903, 213, 10, 10, Rgb(20, 10, 30));
        B.Ellipse(783, 165, 9, 6, Rgb(255, 255, 255));
        B.Ellipse(784, 165, 4, 4, Rgb(20, 10, 30));
    }
}

using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Neonski oblici (shapes.py, v3): staklasti torusi (3D mreža, svijetli rubovi po Fresnelu, odsjaj),
/// tanki prstenovi, trokutasti okviri i kuglice lete iz dubine prema kameri; svaki baca sjenu na ono iza sebe.
/// </summary>
internal sealed class NeonShapesScene : Scene
{
    public override string Id => "neonski-oblici";
    public override string Name => "Neonski oblici";
    public override string Shader => "tamno";
    public override double Period => 8;
    public override int Frames => 120;
    public override float BaseHue => 210;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.7f;
    public override float GlowBig => 0.6f;
    public override float SmallSigma => 6;
    public override float BigSigma => 20;

    private const float F = 900, ZN = 7, ZF = 45;
    private static readonly Vector3 LD = Vector3.Normalize(new Vector3(-0.5f, -0.7f, -0.6f));
    private sealed class Obj
    {
        public string K;
        public double U, X, Y, Ph, Size;
        public Vector3 Ax, Ax2;
        public int Spin;
        public Vector3 Col;
    }
    private readonly List<Obj> _objs = new();
    private float _wide = 1;

    protected override void Init()
    {
        var rng = new Random(7);
        _wide = Math.Max(1f, (VisX1 - VisX0) / DesignWidth);
        _objs.Clear();
        var kinds = Enumerable.Repeat("torus", 22).Concat(Enumerable.Repeat("ring", 40)).Concat(Enumerable.Repeat("tri", 30)).Concat(Enumerable.Repeat("ball", 45));
        var ringCols = new[] { new Vector3(150, 60, 255), new Vector3(110, 70, 230), new Vector3(220, 200, 60), new Vector3(60, 90, 255) };
        var ballCols = new[] { new Vector3(60, 255, 90), new Vector3(255, 50, 50), new Vector3(255, 170, 40) };
        int reps = (int)Math.Ceiling(_wide);
        for (int r = 0; r < reps; r++)
            foreach (var k in kinds)
            {
                var o = new Obj
                {
                    K = k, U = rng.NextDouble(), X = rng.U(-1, 1), Y = rng.U(-1, 1), Ax = rng.N3(), Ax2 = rng.N3(),
                    Ph = rng.NextDouble() * 6.28, Spin = new[] { 1, 1, 2, -1, -1 }[rng.Next(5)]
                };
                o.Size = k switch { "torus" => rng.U(1.4, 2.4), "ring" => rng.U(0.8, 2.6), "tri" => rng.U(0.7, 1.4), _ => rng.U(0.12, 0.3) };
                o.Col = k switch { "torus" => new Vector3(40, 150, 255), "ring" => ringCols[rng.Next(4)], "tri" => new Vector3(255, 150, 30), _ => ballCols[rng.Next(3)] };
                _objs.Add(o);
            }
    }

    private static Vector2 Proj(Vector3 p)
    {
        float z = Math.Max(p.Z, 0.3f);
        return new Vector2(DesignWidth / 2f + F * p.X / z, DesignHeight / 2f + F * p.Y / z);
    }

    private static float Fade(float z) => Math.Clamp((ZF - z) / 10, 0, 1) * Math.Clamp((z - ZN) / 4, 0, 1);

    protected override void Draw(SceneFrame f)
    {
        double t = f.Loop, T = 2 * Math.PI * t;
        var items = new List<(float z, Obj o, Vector3 ctr, Matrix4x4 R)>();
        foreach (var o in _objs)
        {
            float z = (float)(ZF - ((o.U + t) % 1.0) * (ZF - ZN));
            var ctr = new Vector3((float)(o.X * z * 0.8 * _wide), (float)(o.Y * z * 0.48), z);
            var R = Rnd.Rot(o.Ax2, o.Ph) * Rnd.Rot(o.Ax, o.Spin * T + o.Ph);   // R = rot(ax)·rot(ax2) (v·M redoslijed)
            items.Add((z, o, ctr, R));
        }
        items.Sort((a, b) => b.z.CompareTo(a.z));
        foreach (var (z, o, ctr, R) in items)
        {
            float a = Fade(z);
            if (a <= 0.01f) continue;
            var sc = Proj(ctr);
            float rad = F * (float)o.Size * 1.4f / z + 40;
            if (sc.X + rad < VisX0 || sc.X - rad > VisX1 || sc.Y + rad < 0 || sc.Y - rad > DesignHeight) continue;
            float sh = F * 1.0f / z + 4;
            var off = new Vector2(sh, sh * 1.3f);
            if (o.K == "torus") Torus(o, z, ctr, R, a, off);
            else Lines(o, z, ctr, R, a, off);
        }
    }

    private void Torus(Obj o, float z, Vector3 ctr, Matrix4x4 R, float a, Vector2 off)
    {
        float S = (float)o.Size, r = S * 0.3f;
        float Rp = F * S / z, rp = F * r / z;
        int nu = Math.Clamp((int)(MathF.Tau * (Rp + rp) / 7), 24, 120), nv = Math.Clamp((int)(MathF.Tau * rp / 5), 8, 28);
        var pos = new Vector2[nu, nv];
        var col = new Vector4[nu, nv];
        var c = o.Col / 255f;
        for (int i = 0; i < nu; i++)
        {
            float u = i * MathF.Tau / nu, cu = MathF.Cos(u), su = MathF.Sin(u);
            for (int j = 0; j < nv; j++)
            {
                float v = j * MathF.Tau / nv, cv = MathF.Cos(v), sv = MathF.Sin(v);
                var loc = new Vector3((S + r * cv) * cu, (S + r * cv) * su, r * sv);
                var nl = new Vector3(cv * cu, cv * su, sv);
                var P = R.Mul(loc) + ctr;
                var N = R.Mul(nl);
                var vd = Vector3.Normalize(-P);
                float ndv = Vector3.Dot(N, vd);
                float fres = MathF.Pow(1 - Math.Abs(ndv), 2.2f);
                var hv = Vector3.Normalize(-LD + vd);
                float spec = ndv > 0 ? MathF.Pow(Math.Clamp(Vector3.Dot(N, hv), 0, 1), 30) : 0;
                var rgb = (fres * c * 1.15f + 0.025f * c + spec * new Vector3(230, 245, 255) / 255f * 0.9f) * a * 0.32f;
                pos[i, j] = Proj(P);
                col[i, j] = new Vector4(rgb, 0);
            }
        }
        // sjena: ista mreža, pomaknuta, tamna (tri pomaka za meki rub)
        BaseList.Blend(false);
        float blur = Math.Min(16, Math.Max(3, off.X * 0.8f));
        foreach (var jit in new[] { Vector2.Zero, new Vector2(blur * 0.5f, blur * 0.3f), new Vector2(-blur * 0.4f, -blur * 0.4f) })
        {
            var sc = new Vector4(0, 0, 0, 0.11f * a);
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    int i1 = (i + 1) % nu, j1 = (j + 1) % nv;
                    var d = off + jit;
                    BaseList.Quad(pos[i, j] + d, pos[i1, j] + d, pos[i1, j1] + d, pos[i, j1] + d, sc);
                }
        }
        // staklo (zbraja se: vide se i prednja i stražnja stjenka)
        BaseList.Blend(true);
        for (int pass = 0; pass < 2; pass++)
        {
            var list = pass == 0 ? BaseList : GlowList;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    int i1 = (i + 1) % nu, j1 = (j + 1) % nv;
                    list.Tri(pos[i, j], pos[i1, j], pos[i1, j1], col[i, j], col[i1, j], col[i1, j1]);
                    list.Tri(pos[i, j], pos[i1, j1], pos[i, j1], col[i, j], col[i1, j1], col[i, j1]);
                }
        }
    }

    private void Lines(Obj o, float z, Vector3 ctr, Matrix4x4 R, float a, Vector2 off)
    {
        float s = (float)o.Size;
        var polys = new List<(List<Vector2> pts, bool closed)>();
        float w;
        if (o.K == "ring")
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 72; i++) { float q = i * MathF.Tau / 72; pts.Add(Proj(R.Mul(new Vector3(s * MathF.Cos(q), s * MathF.Sin(q), 0)) + ctr)); }
            polys.Add((pts, true));
            w = Math.Max(1, (int)(F * 0.02f / z * s) + 1);
        }
        else if (o.K == "tri")
        {
            var V = new[] { MathF.PI / 2, MathF.PI / 2 + 2.094f, MathF.PI / 2 + 4.189f }.Select(q => new Vector3(s * MathF.Cos(q), s * MathF.Sin(q), 0)).ToArray();
            var dep = new Vector3(0, 0, s * 0.5f);
            var A = V.Select(v => Proj(R.Mul(v) + ctr)).ToList();
            var B = V.Select(v => Proj(R.Mul(v * 0.82f + dep) + ctr)).ToList();
            polys.Add((A, true)); polys.Add((B, true));
            for (int i = 0; i < 3; i++) polys.Add((new List<Vector2> { A[i], B[i] }, false));
            w = Math.Max(1, (int)(F * 0.045f / z)) + 1;
        }
        else
        {
            var c = Proj(ctr);
            float r = F * s / z;
            w = Math.Max(2, (int)(r * 0.3f));
            var pts = new List<Vector2>();
            int n = Math.Clamp((int)(r * 0.8f), 12, 48);
            for (int i = 0; i < n; i++) { float q = i * MathF.Tau / n; pts.Add(c + new Vector2(r * MathF.Cos(q), r * MathF.Sin(q))); }
            polys.Add((pts, true));
        }
        var col = new Vector4(o.Col / 255f * a, 0);
        BaseList.Blend(false);
        float blur = Math.Min(16, Math.Max(3, off.X * 0.8f));
        foreach (var (pts, closed) in polys)
        {
            var sp = pts.Select(p => p + off).ToList();
            BaseList.Line(sp, w + blur, new Vector4(0, 0, 0, 0.22f * a), closed);
            BaseList.Line(sp, w + blur * 0.4f, new Vector4(0, 0, 0, 0.3f * a), closed);
        }
        BaseList.Blend(true);
        foreach (var (pts, closed) in polys)
        {
            BaseList.Line(pts, w, col, closed);
            GlowList.Line(pts, w, col, closed);
        }
    }
}

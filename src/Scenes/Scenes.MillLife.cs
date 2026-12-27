using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Doba dana u zimskoj sceni mlina (12–24 h). Slojevi su izrađeni za 15 h; ovdje su položaj i boja sunca odnosno
/// mjeseca te množitelji izravnog svjetla i svjetla neba, a shader njima mijenja boju svakog sloja.
/// </summary>
internal static class MillDay
{
    private const float Lu = 0.4171903f;       // prosječna svjetlina neba u 15 h

    /// <summary>Az, El: smjer izvora u stupnjevima; Cloud: boja izvora na oblacima; Sun, Sky: množitelji; Lamp: svjetlo iz mlina.</summary>
    private readonly record struct Key(float H, float Az, float El, Vector3 Cloud, Vector3 Sun, Vector3 Sky, Vector3 Disk, float Stars, bool Moon, float Lamp);

    // redoslijed odgovara nebima u mlinz-nebo-doba.bin
    private static readonly Key[] Keys =
    {
        new(12.0f, -62, 21.5f, new Vector3(1, .92f, .80f) * Lu * 1.15f, new(1.35f, 1.75f, 2.5f), new(1.55f, 1.45f, 1.28f), new Vector3(1, .95f, .85f) * Lu, 0, false, .35f),
        new(13.5f, -41, 18.5f, new Vector3(1, .84f, .64f) * Lu * 1.1f, new(1.22f, 1.45f, 1.85f), new(1.35f, 1.28f, 1.17f), new Vector3(1, .92f, .75f) * Lu, 0, false, .5f),
        new(15.0f, -19.8f, 12.5f, new Vector3(1, .70f, .42f) * Lu, Vector3.One, Vector3.One, new Vector3(1, .86f, .62f) * Lu, 0, false, 1),
        new(16.0f, -7, 5, new Vector3(1, .52f, .24f) * Lu * .85f, new(.80f, .55f, .40f), new(.74f, .68f, .70f), new Vector3(1, .62f, .30f) * Lu, 0, false, 1.15f),
        new(16.6f, 0, .2f, new Vector3(1, .34f, .16f) * Lu * .42f, new(.26f, .12f, .07f), new(.47f, .42f, .50f), new Vector3(1, .35f, .10f) * Lu * .5f, 0, false, 1.2f),
        new(17.4f, 4, -5, new Vector3(.55f, .26f, .28f) * Lu * .16f, new(.05f, .035f, .04f), new(.20f, .215f, .30f), Vector3.Zero, .15f, false, 1.2f),
        new(18.4f, -40, 7, new Vector3(.60f, .74f, 1) * Lu * .035f, new(.052f, .070f, .112f), new(.112f, .114f, .158f), new(.86f, .92f, 1), .7f, true, 1.1f),
        new(20.0f, -31, 11, new Vector3(.62f, .76f, 1) * Lu * .060f, new(.098f, .135f, .220f), new(.102f, .102f, .132f), new Vector3(.90f, .95f, 1) * 1.2f, 1, true, 1.05f),
        new(24.0f, -14, 16.5f, new Vector3(.64f, .78f, 1) * Lu * .070f, new(.122f, .168f, .275f), new(.100f, .100f, .130f), new Vector3(.92f, .96f, 1) * 1.3f, 1, true, 1)
    };

    /// <summary>Upiše veličine doba dana u stalnice shadera (D[1], D[2], D[84..87]).</summary>
    public static void Set(SceneData d, float hour, Vector3 sky, float lods, float lum)
    {
        float h = Math.Clamp(hour, 12, 24);
        int i = 0;
        while (i < Keys.Length - 2 && h >= Keys[i + 1].H) i++;
        Key a = Keys[i], b = Keys[i + 1];
        float t = (h - a.H) / (b.H - a.H);
        float L(float x, float y) => x + (y - x) * t;
        Vector3 V(Vector3 x, Vector3 y) => Vector3.Lerp(x, y, t);
        float az = L(a.Az, b.Az), el = L(a.El, b.El);
        var disk = V(a.Disk, b.Disk);
        bool moon = a.Moon;
        if (a.Moon != b.Moon)
        {
            // sunce je već pod obzorom, a mjesec izlazi lijevo iza šume
            moon = h >= 17.55f;
            az = moon ? -43.5f + 3.5f * (h - a.H) : 4 + 3 * t;
            el = moon ? 7 * (h - a.H) : -5 - 4 * t;
            disk = moon ? b.Disk * Math.Clamp((h - 17.7f) / 0.7f, 0, 1) : Vector3.Zero;
        }
        az *= MathF.PI / 180; el *= MathF.PI / 180;
        d.Set(1, MathF.Sin(az) * MathF.Cos(el), MathF.Cos(az) * MathF.Cos(el), MathF.Sin(el), lods);
        var sk = V(a.Sky, b.Sky);
        d.Set(2, sky.X * sk.X, sky.Y * sk.Y, sky.Z * sk.Z, lum);
        void Put(int n, Vector3 v, float w) => d.Set(n, v.X, v.Y, v.Z, w);
        Put(84, V(a.Cloud, b.Cloud), L(a.Stars, b.Stars));
        Put(85, disk, moon ? 1 : 0);
        Put(86, V(a.Sun, b.Sun), i + t);
        Put(87, sk, L(a.Lamp, b.Lamp));
    }
}

/// <summary>
/// Bijeli jelen i tri srne na proplanku lijevo od mlina. Kadrovi su izrađeni 3D renderom (mlinz-jelen, mlinz-srna);
/// ovdje se određuje tko je gdje i koji se kadrovi crtaju. Srne hodaju stazom u cijelim koracima (noge ne klize),
/// spuste glavu, pasu, podignu je i okrenu se; svaki raspored je zatvorena petlja od nekoliko minuta.
/// </summary>
internal sealed class MillAnimals
{
    // kadrovi srne u atlasu: hod 0–47, paša 48–79, podizanje glave 80–103, okret prema gledatelju 104–128, prvi korak 129–137
    private const int Walk = 0, WalkN = 48, Graze = 48, GrazeN = 32, Raise = 80, RaiseN = 24, Turn = 104, TurnN = 25, Start = 129, StartN = 9;
    private const float Eye = MillScene.Eye, Foc = MillScene.Foc, Hor = MillScene.Hor;
    /// <summary>Put po ciklusu hoda u metrima uzduž staze i udaljenost za koju su kadrovi izrađeni.</summary>
    private const float Step = 1.01f, RefY = 48.3f;

    private enum Act { Graze, Raise, Lower, Stand, Start, Stop, Walk, Turn }
    private readonly record struct Part(Act A, float T0, float Len, float From, float To, int Dir);

    private sealed class Doe
    {
        public Vector2 P0, P1;          // staza u metrima (x, udaljenost)
        public float[] Y;               // visina tla na slici uzduž staze (jedinice dizajna)
        public int Cells;
        public readonly List<Part> Parts = new();
        public float Total;
    }

    private readonly Doe[] _does =
    {
        // od najudaljenije prema najbližoj (tim se redom i crtaju)
        new() { P0 = new(-47.80f, 49.40f), P1 = new(-43.32f, 50.89f), Cells = 4,
            Y = new[] { 489.0f, 488.4f, 488.1f, 487.6f, 487.1f, 487.2f, 486.8f, 487.2f, 487.8f, 488.2f, 487.4f, 486.7f, 487.0f } },
        new() { P0 = new(-52.14f, 46.34f), P1 = new(-46.92f, 47.89f), Cells = 5,
            Y = new[] { 500.9f, 500.9f, 498.2f, 497.0f, 495.7f, 495.4f, 495.4f, 494.3f, 493.4f, 493.5f, 493.6f, 494.0f, 493.9f } },
        new() { P0 = new(-47.60f, 45.82f), P1 = new(-41.60f, 47.61f), Cells = 6,
            Y = new[] { 507.9f, 508.6f, 508.4f, 509.0f, 508.6f, 508.5f, 508.7f, 510.2f, 511.8f, 511.0f, 508.7f, 506.6f, 506.0f } }
    };

    public MillAnimals()
    {
        for (int i = 0; i < _does.Length; i++) Plan(_does[i], new Random(41 + i * 7), new[] { 3, 1, 4 }[i], new[] { -1, 1, -1 }[i]);
    }

    /// <summary>Raspored jedne srne: paša, pogled uokolo, šetnja do sljedećeg mjesta; na kraju se vrati na početak.</summary>
    private static void Plan(Doe d, Random r, int cell0, int dir0)
    {
        float t = 0;
        int cell = cell0, dir = dir0;
        void Add(Act a, float len, float from, float to) { d.Parts.Add(new Part(a, t, len, from, to, dir)); t += len; }
        void Go(int to)
        {
            if (to == cell) return;
            int nd = Math.Sign(to - cell);
            if (nd != dir) { Add(Act.Turn, 2.6f, cell, cell); dir = nd; }
            Add(Act.Start, 0.35f, cell, cell);
            Add(Act.Walk, Math.Abs(to - cell) * (1.25f + 0.2f * r.NextSingle()), cell, to);
            cell = to;
            Add(Act.Stop, 0.4f, cell, cell);
        }
        for (int k = 0; k < 14; k++)
        {
            Add(Act.Lower, 1.3f + 0.4f * r.NextSingle(), cell, cell);
            Add(Act.Graze, 4.2f * (1 + r.Next(3)), cell, cell);
            Add(Act.Raise, 1.0f + 0.4f * r.NextSingle(), cell, cell);
            Add(Act.Stand, 1.2f + 3.5f * r.NextSingle(), cell, cell);
            // ponekad samo pogleda uokolo pa nastavi pasti na istom mjestu
            if (r.NextDouble() < 0.2) continue;
            int to = cell;
            while (to == cell) to = Math.Clamp(cell + (r.Next(2) == 0 ? -1 : 1) * (1 + r.Next(3)), 0, d.Cells);
            Go(to);
        }
        Go(cell0);
        if (dir != dir0) { Add(Act.Turn, 2.6f, cell, cell); dir = dir0; }
        d.Total = t;
    }

    private static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    /// <summary>Kraće pretapanje susjednih kadrova: brzi dijelovi (noge, rogovi) ne ostavljaju dvostruki trag.</summary>
    private static float Sharp(float x) => Smooth((x - 0.25f) * 2);

    /// <summary>Upiše položaje i kadrove u D[90..97] (srne 0–2, jelen 3).</summary>
    public void Set(SceneData data, double time)
    {
        for (int i = 0; i < _does.Length; i++)
        {
            var d = _does[i];
            float t = (float)(time % d.Total);
            int lo = 0, hi = d.Parts.Count - 1;
            while (lo < hi) { int m = (lo + hi + 1) / 2; if (d.Parts[m].T0 <= t) lo = m; else hi = m - 1; }
            var p = d.Parts[lo];
            float u = Math.Clamp((t - p.T0) / p.Len, 0, 1), cell = p.From + (p.To - p.From) * u, flip = p.Dir;
            float fr; int first, count; bool loop = false;
            switch (p.A)
            {
                case Act.Walk: first = Walk; count = WalkN; loop = true; fr = u * Math.Abs(p.To - p.From) * WalkN; break;
                case Act.Graze: first = Graze; count = GrazeN; loop = true; fr = u * MathF.Round(p.Len / 4.2f) * GrazeN; break;
                case Act.Raise: first = Raise; count = RaiseN; fr = Smooth(u) * (RaiseN - 1); break;
                case Act.Lower: first = Raise; count = RaiseN; fr = (1 - Smooth(u)) * (RaiseN - 1); break;
                case Act.Start: first = Start; count = StartN; fr = u * (StartN - 1); break;
                case Act.Stop: first = Start; count = StartN; fr = (1 - u) * (StartN - 1); break;
                case Act.Turn:
                    // druga polovica okreta je zrcalna slika prve
                    first = Turn; count = TurnN; float q = Smooth(u) * 2;
                    if (q > 1) { q = 2 - q; flip = -flip; }
                    fr = q * (TurnN - 1);
                    break;
                default: first = Raise; count = RaiseN; fr = RaiseN - 1; break;
            }
            int f0 = (int)fr, f1 = f0 + 1;
            float mix = fr - f0;
            if (loop) { f0 %= count; f1 %= count; }
            else { f0 = Math.Min(f0, count - 1); f1 = Math.Min(f1, count - 1); }

            float s = Math.Clamp(cell * Step / Vector2.Distance(d.P0, d.P1), 0, 1);
            var w = Vector2.Lerp(d.P0, d.P1, s);
            float g = s * (d.Y.Length - 1);
            int g0 = Math.Min((int)g, d.Y.Length - 2);
            data.Set(90 + i, 640 + w.X / w.Y * Foc, d.Y[g0] + (d.Y[g0 + 1] - d.Y[g0]) * (g - g0), RefY / w.Y, flip);
            data.Set(94 + i, first + f0, first + f1, Sharp(mix), w.Y);
        }

        // jelen gleda prema mlinu (srednji kadar), malo pomiče glavu i svakih petnaestak sekundi njome zatrese
        const double slot = 15;
        double k = Math.Floor(time / slot);
        float h = Rnd(k, 1), at = 1.5f + 9 * Rnd(k, 2), len = 1.9f + 0.9f * h, x = (float)(time - k * slot) - at;
        float look = 0.10f * MathF.Sin((float)(time % 37 / 37 * Math.Tau)) + 0.06f * MathF.Sin((float)(time % 23 / 23 * Math.Tau));
        if (x > 0 && x < len)
        {
            float env = MathF.Pow(MathF.Sin(MathF.PI * x / len), 0.7f);
            look = look * (1 - env) + (0.62f + 0.33f * Rnd(k, 3)) * env * MathF.Sin(MathF.Tau * 1.75f * x);
        }
        float v = (Math.Clamp(look, -1, 1) + 1) * 14;
        int v0 = Math.Min((int)v, 27);
        data.Set(93, 640 - 38.93f / 49.15f * Foc, Hor + (Eye - 0.67f) / 49.15f * Foc, 1, 1);
        data.Set(97, v0, v0 + 1, Sharp(v - v0), 49.15f);
    }

    private static float Rnd(double a, int b)
    {
        double s = Math.Sin(a * 12.9898 + b * 78.233) * 43758.5453;
        return (float)(s - Math.Floor(s));
    }
}

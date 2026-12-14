namespace Svitac;

// Božićni efekti (2.35.0): lampice, snijeg, bor, slatki štapić, adventski vijenac, zvijezda repatica
// i snježni otisak (tipkanje). Rade po položaju tipki (UX/UY), pa prelaze i na miš, memoriju i trake.
public sealed partial class EffectRenderer
{
    public static bool IsChristmasEffect(EffectType e) => e is EffectType.ChristmasLights or EffectType.Snowfall
        or EffectType.ChristmasTree or EffectType.CandyCane or EffectType.Advent or EffectType.Comet or EffectType.SnowflakeTyping;

    /// <summary>Načini efekta Božićne lampice (EffectParams.LightsMode).</summary>
    public static readonly string[] LightsModes = { L.N("Treperenje"), L.N("Trk duž žice"), L.N("Naizmjence"), L.N("Sve redom") };

    // ---- stanje ----
    private LightKey[] _xmasFor;
    private int[] _wire = Array.Empty<int>();          // redni broj žaruljice na "žici" (zmijoliko red po red)
    private float _xMinX, _xMaxX, _xMinY, _xMaxY;      // opseg svih tipki i uređaja
    private float _kbMinX, _kbMaxX, _kbMinY, _kbMaxY;  // opseg same tipkovnice
    private bool[] _bottomRow = Array.Empty<bool>();
    private double[] _pile = Array.Empty<double>();
    private readonly List<(double X, double Y, double V, double Ph, double Size)> _flakes = new();
    private readonly List<(double X, double Y, double Born, int C)> _trail = new();
    private double _trailAcc;

    private void EnsureXmas(LightKey[] keys)
    {
        if (ReferenceEquals(_xmasFor, keys)) return;
        _xmasFor = keys;
        EnsureGrid(keys);
        _wire = new int[keys.Length];
        var onPath = new bool[keys.Length];
        int n = 0;
        foreach (int i in _path) { _wire[i] = n++; onPath[i] = true; }
        foreach (int i in Enumerable.Range(0, keys.Length).Where(i => !onPath[i]).OrderBy(i => keys[i].UY).ThenBy(i => keys[i].UX))
            _wire[i] = n++;
        _xMinX = keys.Length > 0 ? keys.Min(k => k.UX) : 0; _xMaxX = keys.Length > 0 ? keys.Max(k => k.UX) : 1;
        _xMinY = keys.Length > 0 ? keys.Min(k => k.UY) : 0; _xMaxY = keys.Length > 0 ? keys.Max(k => k.UY) : 1;
        var kb = keys.Where(k => k.OnKeyboard).ToArray();
        if (kb.Length == 0) kb = keys;
        _kbMinX = kb.Length > 0 ? kb.Min(k => k.UX) : 0; _kbMaxX = kb.Length > 0 ? kb.Max(k => k.UX) : 1;
        _kbMinY = kb.Length > 0 ? kb.Min(k => k.UY) : 0; _kbMaxY = kb.Length > 0 ? kb.Max(k => k.UY) : 1;
        _bottomRow = keys.Select(k => k.OnKeyboard && k.UY > _kbMaxY - 0.5f).ToArray();
        _pile = new double[keys.Length];
        _flakes.Clear();
        _trail.Clear();
    }

    /// <summary>Glatko treperenje 0..1 po tipki (zbroj sinusa s faznim pomacima iz Hash).</summary>
    private static double Twinkle(int i, double t, double rate)
    {
        double p1 = Hash(i, 11) * 6.283, p2 = Hash(i, 23) * 6.283, p3 = Hash(i, 37) * 6.283;
        double f1 = 0.6 + 0.8 * Hash(i, 41), f2 = 0.6 + 0.8 * Hash(i, 53);
        double v = 0.5 * Math.Sin(t * rate * 2.1 * f1 + p1) + 0.3 * Math.Sin(t * rate * 3.7 * f2 + p2) + 0.2 * Math.Sin(t * rate * 6.3 + p3);
        return 0.5 + 0.5 * v;
    }

    /// <summary>Tipka u okviru tipkovnice (i okrugle tipke, logo) – ne miš, memorija ni trake.</summary>
    private bool KbArea(LightKey k) => k.OnKeyboard
        || k.UX >= _kbMinX - 1 && k.UX <= _kbMaxX + 1 && k.UY >= _kbMinY - 1.6f && k.UY <= _kbMaxY + 0.5f;

    /// <summary>Red tipkovnice: 0,5 = F red, ~1,7 = brojevi … ~5,5 = donji red.</summary>
    private double KbRow(LightKey k) => (k.UY - _kbMinY) / Math.Max(1, (_kbMaxY - _kbMinY) / 5.0) + 0.5;

    private static Color Rgb(string hex) => ColorUtil.Parse(hex, Color.Black);

    private void RenderChristmas(EffectType e, EffectParams ep, LightKey[] keys, double t, double dt, double speed,
                                 Color c1, Color c2, Color bg, List<Color> stops, Press[] presses, Color[] frame)
    {
        EnsureXmas(keys);
        switch (e)
        {
            case EffectType.ChristmasLights: RenderLights(ep, keys, t, speed, stops, frame); break;
            case EffectType.Snowfall: RenderSnow(keys, dt, speed, c1, c2, bg, frame); break;
            case EffectType.ChristmasTree: RenderTree(keys, t, speed, stops, bg, frame); break;
            case EffectType.CandyCane: RenderCandyCane(ep, keys, t, speed, stops, frame); break;
            case EffectType.Advent: RenderAdvent(keys, t, speed, c1, c2, bg, frame); break;
            case EffectType.Comet: RenderComet(keys, t, dt, speed, stops, bg, frame); break;
            case EffectType.SnowflakeTyping: RenderSnowflakeTyping(keys, t, speed, c1, c2, bg, presses, frame); break;
        }
    }

    // ---- Božićne lampice ----
    private void RenderLights(EffectParams ep, LightKey[] keys, double t, double speed, List<Color> stops, Color[] frame)
    {
        int n = Math.Max(1, stops.Count);
        double ts = t * speed;
        int mode = Math.Clamp(ep.LightsMode, 0, 3);
        if (mode == 3) mode = (int)(ts / 10) % 3;     // svakih ~10 s (na brzini 50) drugi način
        for (int i = 0; i < keys.Length; i++)
        {
            int w = _wire[i];
            Color col;
            double b;
            switch (mode)
            {
                case 1:   // trk: boje putuju duž žice
                    col = stops[((w - (int)Math.Floor(ts * 6)) % n + n) % n];
                    b = 0.95;
                    break;
                case 2:   // naizmjence: parne pa neparne žaruljice
                {
                    col = stops[w % n];
                    double ph = (ts * 1.2) % 2;
                    bool on = ph < 1 ? w % 2 == 0 : w % 2 == 1;
                    b = on ? 0.15 + 0.85 * Math.Sin(Math.PI * (ph % 1)) : 0.12;
                    break;
                }
                default:  // treperenje
                    col = stops[w % n];
                    b = 0.35 + 0.65 * Math.Pow(Twinkle(i, ts, 1.3), 1.5);
                    break;
            }
            frame[keys[i].Zone] = ColorUtil.Scale(col, b);
        }
    }

    // ---- Snijeg ----
    private void RenderSnow(LightKey[] keys, double dt, double speed, Color flake, Color pileCol, Color bg, Color[] frame)
    {
        double w = _xMaxX - _xMinX + 2, top = _xMinY - 1.5, bottom = _xMaxY + 1;
        int want = Math.Clamp((int)(w * 1.25), 6, 80);
        while (_flakes.Count < want)
            _flakes.Add((_xMinX - 1 + _rnd.NextDouble() * w, top + _rnd.NextDouble() * (bottom - top), 0.9 + _rnd.NextDouble() * 0.7,
                         _rnd.NextDouble() * 6.283, 0.7 + _rnd.NextDouble() * 0.4));
        double fall = dt * speed;
        double tsec = _lastT;
        for (int f = 0; f < _flakes.Count; f++)
        {
            var p = _flakes[f];
            double ny = p.Y + p.V * fall;
            // pahulja koja padne na donji red tipkovnice ostaje kao nanos
            double x = p.X + 0.6 * Math.Sin(tsec * 1.1 + p.Ph);
            double rowY = _kbMaxY;
            if (p.Y < rowY && ny >= rowY)
            {
                int best = -1;
                double bd = 1e9;
                for (int i = 0; i < keys.Length; i++)
                    if (_bottomRow[i] && Math.Abs(keys[i].UX - x) < bd) { bd = Math.Abs(keys[i].UX - x); best = i; }
                if (best >= 0 && bd < 1.5) _pile[best] = Math.Min(1, _pile[best] + 0.55);
            }
            if (ny > bottom) { ny = top - _rnd.NextDouble() * 3; p.X = _xMinX - 1 + _rnd.NextDouble() * w; }
            _flakes[f] = (p.X, ny, p.V, p.Ph, p.Size);
        }
        double melt = Math.Pow(0.85, fall);     // nanos se polako topi
        for (int i = 0; i < keys.Length; i++)
        {
            var k = keys[i];
            double lit = 0;
            foreach (var p in _flakes)
            {
                double x = p.X + 0.6 * Math.Sin(tsec * 1.1 + p.Ph);
                double dx = k.UX - x, dy = (k.UY - p.Y) * 1.2;
                double s = p.Size * 0.5;
                double d2 = dx * dx + dy * dy;
                if (d2 < 9) lit += Math.Exp(-d2 / (2 * s * s));
            }
            _pile[i] *= melt;
            var col = ColorUtil.Lerp(bg, flake, Math.Clamp(lit * 1.5, 0, 1));
            frame[k.Zone] = Max(col, ColorUtil.Lerp(bg, pileCol, _pile[i] * 0.8));
        }
    }

    // ---- Bor ----
    private void RenderTree(LightKey[] keys, double t, double speed, List<Color> stops, Color bg, Color[] frame)
    {
        Color green = stops[0], star = stops.Count > 1 ? stops[1] : Rgb("#FFC83A");
        var orn = stops.Count > 2 ? stops.Skip(2).ToList() : new List<Color> { star, Rgb("#FF1E2E") };
        var trunk = Rgb("#5A2A0A");
        double ts = t * speed;
        // bor stoji na glavnom dijelu tipkovnice: vrh na F redu, deblo na razmaknici
        double cx = _kbMinX + (_kbMaxX - _kbMinX) * 0.385;
        double sTwinkle = 0.7 + 0.3 * Math.Sin(ts * 4) + 0.15 * Math.Sin(ts * 11);
        double giftX = _kbMinX + (_kbMaxX - _kbMinX) * 0.82;
        for (int i = 0; i < keys.Length; i++)
        {
            var k = keys[i];
            Color col;
            if (!KbArea(k))
            {
                // miš, memorija i trake: zelene grančice s kuglicama koje trepere
                bool o = Hash(i, 7) < 0.35;
                col = o ? ColorUtil.Scale(orn[(int)(Hash(i, 9) * orn.Count) % orn.Count], 0.55 + 0.45 * Twinkle(i, ts, 1.6))
                        : ColorUtil.Scale(green, 0.75 + 0.25 * Twinkle(i, ts, 0.4));
                frame[k.Zone] = col;
                continue;
            }
            double r = KbRow(k);
            double half = 0.5 + Math.Max(0, r) * 1.15;
            double dx = k.UX - cx;
            bool inTree = Math.Abs(dx) <= half + 0.3 && r > 0.75 && r < 4.9 && k.UX < giftX - 2.5;
            bool isStar = r <= 0.75 && Math.Abs(dx) < 1.0;
            bool isTrunk = r >= 4.9 && Math.Abs(dx) < 1.6;
            if (isStar) col = ColorUtil.Scale(star, Math.Clamp(sTwinkle, 0, 1));
            else if (isTrunk) col = trunk;
            else if (inTree)
            {
                col = ColorUtil.Scale(green, 0.75 + 0.25 * Twinkle(i, ts, 0.4));
                double g = Math.Sin(r * 2.3 - dx * 0.55 - ts * 3.0);
                double gl = Math.Clamp((g - 0.8) / 0.2, 0, 1);
                col = ColorUtil.Lerp(col, Rgb("#FFF0C0"), gl * 0.6);
                if (Hash(i, 3) < 0.26)
                    col = ColorUtil.Scale(orn[(int)(Hash(i, 5) * orn.Count) % orn.Count], 0.55 + 0.45 * Twinkle(i, ts, 1.6));
            }
            else if (k.UX > giftX && r > 1.5)
            {
                // pokloni na brojčaniku: kutije u bojama kuglica s vrpcom u boji zvijezde
                double gx = k.UX - giftX, gy = k.UY - _kbMinY;
                int box = ((int)(gx / 2) + (int)(gy / 2)) % 2;
                col = orn[box % orn.Count];
                if (Math.Abs(gx - 1.1) < 0.6 || Math.Abs(r - 3.6) < 0.4) col = star;
            }
            else col = bg;
            frame[k.Zone] = col;
        }
    }

    // ---- Slatki štapić ----
    private void RenderCandyCane(EffectParams ep, LightKey[] keys, double t, double speed, List<Color> stops, Color[] frame)
    {
        int n = Math.Max(1, stops.Count);
        double ts = t * speed;
        double ccx = (_xMinX + _xMaxX) / 2, ccy = (_xMinY + _xMaxY) / 2;
        double shine = (ts * 9) % 40 - 8;
        foreach (var k in keys)
        {
            double along = ep.Direction switch
            {
                1 => -(k.UX - _xMinX) + (k.UY - _xMinY) * 0.9,
                2 => k.UY,
                4 => -k.UY,
                3 => Math.Sqrt((k.UX - ccx) * (k.UX - ccx) + (k.UY - ccy) * (k.UY - ccy) * 2),
                _ => (k.UX - _xMinX) + (k.UY - _xMinY) * 0.9
            };
            double u = (along - ts * 4.0) / 1.6;
            int a = (int)Math.Floor(u);
            double f = u - a;
            int ia = (a % n + n) % n;
            var col = ColorUtil.Lerp(stops[ia], stops[(ia + 1) % n], Math.Clamp((f - 0.85) / 0.15, 0, 1));
            double sh = Math.Exp(-Math.Pow(k.UX - _xMinX - (k.UY - _xMinY) * 0.5 - shine, 2) / 2.0);
            frame[k.Zone] = ColorUtil.Scale(ColorUtil.Lerp(col, Color.White, sh * 0.35), 0.95);
        }
    }

    // ---- Adventski vijenac ----
    /// <summary>Koliko adventskih svijeća gori: po nedjeljama došašća do Badnjaka, inače sve četiri.</summary>
    public static int AdventCandles(DateTime d)
    {
        var xmas = new DateTime(d.Year, 12, 25);
        var fourth = xmas.AddDays(-1);
        while (fourth.DayOfWeek != DayOfWeek.Sunday) fourth = fourth.AddDays(-1);
        var first = fourth.AddDays(-21);
        if (d.Date < first || d.Date >= xmas) return 4;
        return Math.Clamp((d.Date - first).Days / 7 + 1, 1, 4);
    }

    private void RenderAdvent(LightKey[] keys, double t, double speed, Color candle, Color pink, Color bg, Color[] frame)
    {
        int lit = AdventCandles(DateTime.Now);
        var wreath = Rgb("#0E5A2C");
        var berry = Rgb("#C0102A");
        Color flameA = Rgb("#FF6A00"), flameB = Rgb("#FFE08A"), glowC = Rgb("#FF9A3A");
        double ts = t * speed;
        double span = _kbMaxX - _kbMinX;
        // četiri svijeće razmaknute preko tipkovnice (na G815: F1/F2, F5/F6, F9/F10 i medijske tipke)
        double[] cxs = { _kbMinX + span * 0.17, _kbMinX + span * 0.37, _kbMinX + span * 0.575, _kbMinX + span * 0.94 };
        for (int i = 0; i < keys.Length; i++)
        {
            var k = keys[i];
            if (!KbArea(k))
            {
                // ostali uređaji: topli odsjaj plamena koji treperi
                double f = Twinkle(i, ts, 3.0);
                frame[k.Zone] = ColorUtil.Scale(ColorUtil.Lerp(flameA, flameB, f), (0.25 + 0.4 * f) * lit / 4.0);
                continue;
            }
            double r = KbRow(k);
            Color col = bg;
            if (r > 5.0)
            {
                col = Hash(i, 13) < 0.3 ? berry : ColorUtil.Scale(wreath, 0.7 + 0.3 * Twinkle(i, ts, 0.3));
            }
            for (int c = 0; c < 4; c++)
            {
                double dx = Math.Abs(k.UX - cxs[c]);
                bool body = dx < 0.95 && r > 1.0 && r <= 5.0;
                bool flame = dx < 0.8 && r <= 1.0 && r > 0;
                if (body) col = c == 2 ? pink : candle;
                else if (flame)
                {
                    if (c < lit)
                    {
                        double f = Twinkle(i, ts, 3.0);
                        col = ColorUtil.Scale(ColorUtil.Lerp(flameA, flameB, f), 0.85 + 0.15 * f);
                    }
                    else col = Rgb("#1A1208");
                }
                else if (c < lit && dx < 2.4 && r <= 5.0 && r > 1.0)
                {
                    double g = Math.Exp(-dx * dx / 1.4) * (0.25 + 0.1 * Math.Sin(ts * 7 + c));
                    col = Max(col, ColorUtil.Scale(glowC, g));
                }
            }
            frame[k.Zone] = col;
        }
    }

    // ---- Zvijezda repatica ----
    private void RenderComet(LightKey[] keys, double t, double dt, double speed, List<Color> stops, Color bg, Color[] frame)
    {
        Color head = stops[0];
        var tail = stops.Count > 1 ? stops.Skip(1).ToList() : new List<Color> { head };
        double ts = t * speed;
        const double period = 3.0;
        double u = ts % period / period;
        double x0 = _xMinX - 1, x1 = _xMaxX + 1;
        double hx = x0 + u * (x1 - x0);
        double hy = _kbMaxY - (_kbMaxY - _kbMinY) * 0.92 * Math.Sin(Math.PI * u);
        _trailAcc += dt * speed * 100;       // ~5 iskri po sličici na 20 fps
        while (_trailAcc >= 1)
        {
            _trailAcc -= 1;
            _trail.Add((hx + (_rnd.NextDouble() - 0.5) * 0.5, hy + (_rnd.NextDouble() - 0.5) * 0.7, ts, _rnd.Next(tail.Count)));
        }
        _trail.RemoveAll(p => ts - p.Born > 1.4 || ts < p.Born);
        if (_trail.Count > 400) _trail.RemoveRange(0, _trail.Count - 400);
        for (int i = 0; i < keys.Length; i++)
        {
            var k = keys[i];
            Color col = bg;
            // poneka zvjezdica na nebu
            if (Hash(i, 17) < 0.12)
            {
                double tw = Math.Pow(Math.Clamp(Math.Sin(ts * 2.3 + Hash(i, 19) * 6.283), 0, 1), 3);
                col = ColorUtil.Lerp(bg, Color.FromArgb(200, 215, 255), tw * 0.7);
            }
            foreach (var p in _trail)
            {
                double dx = k.UX - p.X, dy = k.UY - p.Y;
                double d2 = dx * dx + dy * dy;
                if (d2 > 4) continue;
                double age = (ts - p.Born) / 1.4;
                double w = Math.Exp(-d2 / 0.55) * Math.Pow(1 - age, 1.5);
                double sp = 0.6 + 0.4 * Math.Sin(ts * 25 + p.X * 3);
                col = Max(col, ColorUtil.Scale(tail[p.C % tail.Count], Math.Clamp(w * sp * 1.8, 0, 1)));
            }
            double hd = Math.Exp(-((k.UX - hx) * (k.UX - hx) + (k.UY - hy) * (k.UY - hy)) / 1.3);
            frame[k.Zone] = ColorUtil.Lerp(col, head, Math.Clamp(hd * 1.4, 0, 1));
        }
    }

    // ---- Snježni otisak (tipkanje) ----
    private static readonly (double X, double Y)[] FlakeDirs =
        Enumerable.Range(0, 6).Select(a => (Math.Cos(a * Math.PI / 3), Math.Sin(a * Math.PI / 3))).ToArray();

    private void RenderSnowflakeTyping(LightKey[] keys, double t, double speed, Color flash, Color ice, Color bg, Press[] presses, Color[] frame)
    {
        double life = Math.Clamp(1.6 / speed, 0.4, 6);
        foreach (var k in keys)
        {
            Color col = bg;
            foreach (var p in presses)
            {
                double a = t - p.T;
                if (a < 0 || a > life) continue;
                double fade = Math.Pow(1 - a / life, 1.5);
                double px = k.UX - p.UX, py = (k.UY - p.UY) * 1.15;
                if (k.Id == p.Id)
                {
                    col = Max(col, ColorUtil.Scale(ColorUtil.Lerp(ice, flash, Math.Max(0, 1 - a / life * 4)), Math.Min(1, fade * 1.3)));
                    continue;
                }
                // šest krakova pahulje rastu od pritisnute tipke
                double reach = Math.Min(a / life * 8, 2.6);
                double val = 0;
                foreach (var (dx, dy) in FlakeDirs)
                {
                    double along = px * dx + py * dy;
                    double perp = Math.Abs(-px * dy + py * dx);
                    if (along > 0 && along < reach && perp < 0.6) val = Math.Max(val, 1 - along / 4.0);
                }
                if (val > 0) col = Max(col, ColorUtil.Scale(ice, val * fade));
            }
            frame[k.Zone] = col;
        }
    }
}

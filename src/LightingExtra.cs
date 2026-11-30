using System.Runtime.InteropServices;

namespace Svitac;

// Efekti iz verzije 2.10: polarna svjetlost, plazma, otkucaj srca, vatromet, toplinska karta tipkanja,
// tajmer, rotirka, zmija, igra života, temperatura sustava, tekst koji prolazi i proždirač.
public sealed partial class EffectRenderer
{
    public static bool IsExtraEffect(EffectType e) => e is EffectType.Aurora or EffectType.Plasma or EffectType.Heartbeat
        or EffectType.Fireworks or EffectType.TypingHeatmap or EffectType.Timer or EffectType.Police or EffectType.Snake
        or EffectType.Life or EffectType.CpuTemp or EffectType.Ticker or EffectType.Glutton or EffectType.Picture;

    /// <summary>Temperatura CPU-a u °C (null = nepoznata). Postavlja je AppController iz modula Ventilatori.</summary>
    public static Func<float?> CpuTempSource;

    // ---- mreža tipkovnice (za zmiju, igru života, tekst i proždirača) ----
    private LightKey[] _gridFor;
    private int _gRows, _gCols;
    private List<int>[] _cellKeys = Array.Empty<List<int>>();
    private int[] _keyRow = Array.Empty<int>();
    private int[] _keyCol = Array.Empty<int>();
    private int[] _path = Array.Empty<int>();        // tipke tipkovnice red po red, zmijoliko

    private void EnsureGrid(LightKey[] keys)
    {
        if (ReferenceEquals(_gridFor, keys)) return;
        _gridFor = keys;
        var kb = Enumerable.Range(0, keys.Length).Where(i => keys[i].OnKeyboard).ToList();
        if (kb.Count == 0) kb = Enumerable.Range(0, keys.Length).ToList();
        // redovi: grupiraj po visini (UY); pravi red ima barem 4 tipke, pa visoke tipke
        // (Enter, + i Enter na numeričkoj) ne stvaraju svoj red nego idu najbližem
        var ys = kb.Select(i => keys[i].UY).OrderBy(y => y).ToList();
        var groups = new List<List<float>>();
        foreach (var y in ys)
        {
            if (groups.Count == 0 || y - groups[^1][^1] > 0.3f) groups.Add(new List<float>());
            groups[^1].Add(y);
        }
        var rowY = groups.Where(g => g.Count >= 4).Select(g => g.Average()).ToList();
        if (rowY.Count == 0) rowY = groups.Select(g => g.Average()).ToList();
        _gRows = rowY.Count;
        // stupac 0 = najljevija tipka prvog reda (Esc), kao na pregledu; G tipke lijevo od nje idu u stupac 0
        float minX = kb.Where(i => Math.Abs(keys[i].UY - rowY[0]) < 0.3f).DefaultIfEmpty(kb[0]).Min(i => keys[i].UX);
        float minAll = kb.Min(i => keys[i].UX);
        if (minX - minAll > 3) minX = minAll;
        _gCols = (int)Math.Floor(kb.Max(i => keys[i].UX) - minX) + 1;
        _cellKeys = new List<int>[_gRows * _gCols];
        for (int c = 0; c < _cellKeys.Length; c++) _cellKeys[c] = new List<int>();
        _keyRow = Enumerable.Repeat(-1, keys.Length).ToArray();
        _keyCol = Enumerable.Repeat(-1, keys.Length).ToArray();
        foreach (int i in kb)
        {
            int r = 0;
            for (int j = 0; j < rowY.Count; j++) if (Math.Abs(keys[i].UY - rowY[j]) < Math.Abs(keys[i].UY - rowY[r])) r = j;
            int col = Math.Clamp((int)Math.Floor(keys[i].UX - minX + 0.5f), 0, _gCols - 1);
            _keyCol[i] = col;
            _keyRow[i] = r;
            _cellKeys[r * _gCols + col].Add(i);
        }
        var path = new List<int>();
        for (int r = 0; r < _gRows; r++)
        {
            var row = kb.Where(i => _keyRow[i] == r).OrderBy(i => keys[i].UX).ToList();
            if (r % 2 == 1) row.Reverse();
            path.AddRange(row);
        }
        _path = path.ToArray();
        _snake.Clear(); _life = null; _gluttonPos = 0; _eaten = null;
    }

    private bool ValidCell(int r, int c) => r >= 0 && r < _gRows && c >= 0 && c < _gCols && _cellKeys[r * _gCols + c].Count > 0;

    private static Color Max(Color a, Color b) => Color.FromArgb(Math.Max(a.R, b.R), Math.Max(a.G, b.G), Math.Max(a.B, b.B));

    private static Color Ramp(List<Color> stops, double k)
    {
        k = Math.Clamp(k, 0, 1) * (stops.Count - 1);
        int a = Math.Min((int)k, stops.Count - 2);
        return ColorUtil.Lerp(stops[a], stops[a + 1], k - a);
    }

    // ---- stanje ----
    private EffectType _lastExtra;
    private readonly List<(double X, double Y, double TY, double Hue)> _rockets = new();
    private readonly List<(double X, double Y, double VX, double VY, double Age, double Hue)> _sparks = new();
    private double _nextRocket;
    private double[] _heat = Array.Empty<double>();
    private double _heatSeen;
    private double _timerStart;
    private int _timerMinutes;
    private readonly List<(int R, int C)> _snake = new();
    private (int R, int C) _snakeDir = (0, 1), _apple;
    private double _snakeAcc, _snakeDead;
    private byte[] _life, _lifePrev, _lifeBorn;
    private double _lifeAcc, _lifeChanged;
    private int _lifeGen;
    private double _gluttonPos, _gluttonFlash = -10;
    private bool[] _eaten;
    private float _cpuTempSmooth = float.NaN;
    private double _cpuLoad, _cpuLoadT;
    private long _idlePrev, _totalPrev;

    private void RenderExtra(EffectType e, EffectParams ep, LightKey[] keys, double t, double dt, double speed,
                             Color c1, Color c2, Color bg, List<Color> stops, Press[] presses, Color[] frame)
    {
        bool fresh = e != _lastExtra;
        _lastExtra = e;
        switch (e)
        {
            case EffectType.Aurora:
            {
                // zavjese svjetlosti valovito se miču vodoravno; boje idu kroz paletu
                double ts = t * speed;
                foreach (var k in keys)
                {
                    double cy = 0.3 + 0.22 * Math.Sin(k.UX * 0.28 + ts * 0.6) + 0.2 * (Noise(k.UX * 0.18, ts * 0.25) - 0.5);
                    double curtain = Math.Exp(-Math.Pow((k.NY - cy) * 3.2, 2));
                    double ray = 0.55 + 0.45 * Noise(k.UX * 0.9, ts * 0.9 + 17);
                    double hue = Noise(k.UX * 0.08 + ts * 0.05, 3.3);
                    frame[k.Zone] = ColorUtil.Lerp(bg, Ramp(stops, hue * 1.4 - 0.1), Math.Clamp(curtain * ray * 1.15, 0, 1));
                }
                break;
            }

            case EffectType.Plasma:
            {
                // zbroj sinusa: mekane mrlje koje se stapaju (lava lampa)
                double ts = t * speed;
                double cx = 11 + Math.Sin(ts * 0.4) * 6, cyy = 3 + Math.Cos(ts * 0.5) * 2;
                var cyc = new List<Color>(stops) { stops[0] };
                foreach (var k in keys)
                {
                    double v = Math.Sin(k.UX * 0.32 + ts) + Math.Sin(k.UY * 0.55 + ts * 0.7) + Math.Sin(k.UX * 0.18 + k.UY * 0.35 + ts * 1.3)
                             + Math.Sin(Math.Sqrt((k.UX - cx) * (k.UX - cx) + (k.UY - cyy) * (k.UY - cyy)) * 0.45 - ts * 1.1);
                    frame[k.Zone] = ep.Rainbow ? ColorUtil.Hsv((v + 4) / 8, 1, 1) : Ramp(cyc, (v + 4) / 8);
                }
                break;
            }

            case EffectType.Heartbeat:
            {
                // "lub-dub": dva udarca koja putuju od središta; Brzina 50 = 60 otkucaja u minuti
                double bpm = Math.Clamp(60 * speed, 30, 160);
                double ph = (t * bpm / 60.0) % 1;
                foreach (var k in keys)
                {
                    double d = Math.Sqrt(Math.Pow(k.NX - 0.5, 2) + Math.Pow((k.NY - 0.5) * 0.5, 2));
                    double tau = ph - d * 0.55;
                    double I = Math.Clamp(Gauss(tau, 0.05, 0.035) + 0.75 * Gauss(tau, 0.25, 0.04), 0, 1);
                    frame[k.Zone] = I > 0.75 ? ColorUtil.Lerp(c1, c2, (I - 0.75) * 4) : ColorUtil.Lerp(bg, c1, I / 0.75);
                }
                break;
            }

            case EffectType.Fireworks:
            {
                float minX = keys.Min(k => k.UX), maxX = keys.Max(k => k.UX), maxY = keys.Max(k => k.UY);
                if (fresh) { _rockets.Clear(); _sparks.Clear(); _nextRocket = t; }
                if (t >= _nextRocket)
                {
                    _nextRocket = t + (0.5 + _rnd.NextDouble() * 0.7) / Math.Max(0.2, speed);
                    _rockets.Add((minX + 1 + _rnd.NextDouble() * Math.Max(1, maxX - minX - 2), maxY + 1, 0.5 + _rnd.NextDouble() * 2.2, _rnd.NextDouble()));
                }
                for (int i = _rockets.Count - 1; i >= 0; i--)
                {
                    var r = _rockets[i];
                    r.Y -= dt * 11;
                    if (r.Y <= r.TY)
                    {
                        _rockets.RemoveAt(i);
                        for (int a = 0; a < 16; a++)
                        {
                            double an = a / 16.0 * Math.PI * 2, sp = 3 + _rnd.NextDouble() * 1.5;
                            _sparks.Add((r.X, r.Y, Math.Cos(an) * sp, Math.Sin(an) * sp * 0.7, 0, r.Hue + (_rnd.NextDouble() - 0.5) * 0.06));
                        }
                    }
                    else _rockets[i] = r;
                }
                for (int i = _sparks.Count - 1; i >= 0; i--)
                {
                    var p = _sparks[i];
                    p.X += p.VX * dt; p.Y += p.VY * dt; p.VY += 3.2 * dt; p.VX *= 1 - dt * 0.8; p.Age += dt;
                    if (p.Age >= 1.4) _sparks.RemoveAt(i); else _sparks[i] = p;
                }
                foreach (var k in keys)
                {
                    var col = bg;
                    foreach (var r in _rockets)
                    {
                        double d = Math.Sqrt(Math.Pow(k.UX - r.X, 2) + Math.Pow((k.UY - r.Y) * 1.2, 2));
                        if (d < 0.7) col = Max(col, Color.FromArgb(255, 230, 190));
                        else if (Math.Abs(k.UX - r.X) < 0.6 && k.UY > r.Y && k.UY - r.Y < 2)
                            col = Max(col, ColorUtil.Scale(Color.FromArgb(255, 160, 60), 1 - (k.UY - r.Y) / 2));
                    }
                    foreach (var p in _sparks)
                    {
                        double d = Math.Sqrt(Math.Pow(k.UX - p.X, 2) + Math.Pow(k.UY - p.Y, 2));
                        if (d >= 0.75) continue;
                        var sc = ep.Rainbow ? ColorUtil.Hsv(p.Hue, 0.85, 1) : ColorUtil.Lerp(c1, c2, p.Hue - Math.Floor(p.Hue));
                        if (p.Age < 0.12) sc = ColorUtil.Lerp(sc, Color.White, 0.6);
                        col = Max(col, ColorUtil.Scale(sc, (1 - p.Age / 1.4) * (1 - d / 0.75 * 0.5)));
                    }
                    frame[k.Zone] = col;
                }
                break;
            }

            case EffectType.TypingHeatmap:
            {
                // svaki pritisak zagrije tipku; tipke se polako hlade (Brzina = brzina hlađenja)
                if (_heat.Length != keys.Length) { _heat = new double[keys.Length]; _heatSeen = t; }
                var idx = new Dictionary<string, int>();
                for (int i = 0; i < keys.Length; i++) idx.TryAdd(keys[i].Id, i);
                foreach (var p in presses)
                {
                    if (p.T <= _heatSeen) continue;
                    if (idx.TryGetValue(p.Id, out int i)) _heat[i] = Math.Min(1.3, _heat[i] + 0.12);
                }
                if (presses.Length > 0) _heatSeen = Math.Max(_heatSeen, presses.Max(p => p.T));
                double cool = Math.Exp(-dt * 0.02 * speed);
                for (int i = 0; i < keys.Length; i++)
                {
                    _heat[i] *= cool;
                    frame[keys[i].Zone] = Ramp(stops, _heat[i]);
                }
                break;
            }

            case EffectType.Timer:
            {
                // traka napretka; Brzina = trajanje u minutama. Na kraju tri bljeska, pa ispočetka.
                int minutes = Math.Clamp(ep.Speed, 1, 100);
                if (fresh || minutes != _timerMinutes) { _timerStart = t; _timerMinutes = minutes; }
                double dur = minutes * 60.0, el = t - _timerStart;
                if (el >= dur + 3) { _timerStart = t; el = 0; }
                if (el >= dur)
                {
                    var f = (el - dur) % 1 < 0.5 ? c2 : bg;
                    foreach (var k in keys) frame[k.Zone] = f;
                    break;
                }
                double p = el / dur;
                var col = ColorUtil.Lerp(c1, c2, p * p);
                double pulse = 0.5 + 0.5 * Math.Sin(t * 6);
                foreach (var k in keys)
                {
                    double d = p - k.NX;
                    frame[k.Zone] = d > 0.02 ? col : d > -0.02 ? ColorUtil.Lerp(bg, col, pulse) : bg;
                }
                break;
            }

            case EffectType.Police:
            {
                // lijevo dva bljeska Bojom 1, desno dva Bojom 2
                double ph = (t * 1.1 * speed) % 1;
                static double Fl(double x) => x < 0.08 || (x > 0.14 && x < 0.22) ? 1 : 0;
                double L = ph < 0.5 ? Fl(ph) : 0, R = ph >= 0.5 ? Fl(ph - 0.5) : 0;
                foreach (var k in keys)
                {
                    bool left = k.NX < 0.5;
                    double v = left ? L : R;
                    frame[k.Zone] = v > 0 ? (left ? c1 : c2) : ColorUtil.Lerp(bg, left ? c1 : c2, 0.04);
                }
                break;
            }

            case EffectType.Snake:
                RenderSnake(keys, t, dt, speed, c1, c2, bg, frame);
                break;

            case EffectType.Life:
                RenderLife(keys, t, dt, speed, c1, c2, bg, frame);
                break;

            case EffectType.CpuTemp:
            {
                // boja prati temperaturu CPU-a (40 → 90 °C); bez senzora prati opterećenje CPU-a
                UpdateCpuLoad(t);
                float? temp = CpuTempSource?.Invoke();
                float target = temp ?? (float)(40 + _cpuLoad * 50);
                _cpuTempSmooth = float.IsNaN(_cpuTempSmooth) ? target : _cpuTempSmooth + (target - _cpuTempSmooth) * (float)Math.Min(1, dt * 1.5);
                var col = Ramp(stops, (_cpuTempSmooth - 40) / 50.0);
                if (_cpuTempSmooth > 82) col = ColorUtil.Scale(col, 0.6 + 0.4 * Math.Abs(Math.Sin(t * 5)));
                EnsureGrid(keys);
                var top = Enumerable.Range(0, keys.Length).Where(i => _keyRow[i] == 0).OrderBy(i => keys[i].UX).ToArray();
                var topPos = new Dictionary<int, double>();
                for (int j = 0; j < top.Length; j++) topPos[top[j]] = top.Length > 1 ? j / (double)(top.Length - 1) : 0;
                for (int i = 0; i < keys.Length; i++)
                    frame[keys[i].Zone] = topPos.TryGetValue(i, out double q)
                        ? (q <= _cpuLoad ? Color.White : ColorUtil.Lerp(bg, col, 0.18))
                        : col;
                break;
            }

            case EffectType.Ticker:
                RenderTicker(ep, keys, t, speed, c1, bg, frame);
                break;

            case EffectType.Glutton:
                RenderGlutton(keys, t, dt, speed, c1, c2, bg, frame);
                break;

            case EffectType.Picture:
                RenderPicture(ep, keys, t, speed, frame);
                break;
        }
    }

    private static double Gauss(double x, double m, double w) => Math.Exp(-(x - m) * (x - m) / (2 * w * w));

    // ---- zmija ----
    private void RenderSnake(LightKey[] keys, double t, double dt, double speed, Color c1, Color c2, Color bg, Color[] frame)
    {
        EnsureGrid(keys);
        foreach (var k in keys) frame[k.Zone] = bg;
        if (_gRows == 0) return;
        bool Free((int R, int C) c) => ValidCell(c.R, c.C) && !_snake.Contains(c);
        (int, int) RandomCell()
        {
            for (int n = 0; n < 500; n++) { var c = (_rnd.Next(_gRows), _rnd.Next(_gCols)); if (Free(c)) return c; }
            return (0, 0);
        }
        if (_snake.Count == 0)
        {
            var start = RandomCell();
            _snake.Add(start);
            _apple = RandomCell();
        }
        if (_snakeDead > 0)
        {
            _snakeDead -= dt;
            double f = Math.Abs(Math.Sin(_snakeDead * 14));
            foreach (var k in keys) frame[k.Zone] = ColorUtil.Lerp(bg, c2, f * 0.8);
            if (_snakeDead <= 0) _snake.Clear();
            return;
        }
        _snakeAcc += dt * 9 * speed;
        while (_snakeAcc > 1)
        {
            _snakeAcc--;
            var h = _snake[0];
            var opts = new[] { (0, 1), (0, -1), (1, 0), (-1, 0) }
                .Select(d => (R: h.R + d.Item1, C: h.C + d.Item2))
                .Where(Free)
                .OrderBy(c => Math.Abs(c.R - _apple.R) + Math.Abs(c.C - _apple.C) + _rnd.NextDouble() * 1.2)
                .ToList();
            if (opts.Count == 0) { _snakeDead = 0.9; return; }
            _snake.Insert(0, opts[0]);
            if (opts[0] == _apple)
            {
                _apple = RandomCell();
                if (_snake.Count > 22) { _snakeDead = 0.9; return; }
            }
            else if (_snake.Count > 3) _snake.RemoveAt(_snake.Count - 1);
        }
        for (int i = _snake.Count - 1; i >= 0; i--)
        {
            var cell = _snake[i];
            var col = i == 0 ? ColorUtil.Lerp(c1, Color.White, 0.6) : ColorUtil.Lerp(bg, c1, 1 - i / (double)(_snake.Count + 4));
            foreach (int n in _cellKeys[cell.R * _gCols + cell.C]) frame[keys[n].Zone] = col;
        }
        var ac = ColorUtil.Lerp(bg, c2, 0.65 + 0.35 * Math.Sin(t * 7));
        if (ValidCell(_apple.R, _apple.C)) foreach (int n in _cellKeys[_apple.R * _gCols + _apple.C]) frame[keys[n].Zone] = ac;
    }

    // ---- igra života ----
    private void RenderLife(LightKey[] keys, double t, double dt, double speed, Color c1, Color c2, Color bg, Color[] frame)
    {
        EnsureGrid(keys);
        foreach (var k in keys) frame[k.Zone] = bg;
        int n = _gRows * _gCols;
        if (n == 0) return;
        void Seed()
        {
            _life = new byte[n]; _lifePrev = new byte[n]; _lifeBorn = new byte[n]; _lifeGen = 0;
            for (int i = 0; i < n; i++) if (_cellKeys[i].Count > 0 && _rnd.NextDouble() < 0.36) _life[i] = 1;
        }
        if (_life == null || _life.Length != n) Seed();
        _lifeAcc += dt * 3 * speed;
        if (_lifeAcc > 1)
        {
            _lifeAcc = 0;
            var ng = new byte[n]; var born = new byte[n];
            for (int r = 0; r < _gRows; r++)
                for (int c = 0; c < _gCols; c++)
                {
                    int i = r * _gCols + c;
                    if (_cellKeys[i].Count == 0) continue;
                    int cnt = 0;
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                            if (dr != 0 || dc != 0) cnt += _life[((r + dr + _gRows) % _gRows) * _gCols + (c + dc + _gCols) % _gCols];
                    ng[i] = (byte)((_life[i] == 1 && (cnt == 2 || cnt == 3)) || (_life[i] == 0 && cnt == 3) ? 1 : 0);
                    if (ng[i] == 1 && _life[i] == 0) born[i] = 1;
                }
            int pop = ng.Sum(b => b);
            bool same = ng.AsSpan().SequenceEqual(_lifePrev);
            _lifePrev = _life; _life = ng; _lifeBorn = born; _lifeGen++; _lifeChanged = t;
            if (pop < 6 || same || _lifeGen > 60) Seed();
        }
        double k2 = Math.Clamp((t - _lifeChanged) * 6, 0, 1);
        for (int i = 0; i < n; i++)
        {
            double v = _lifePrev[i] + (_life[i] - _lifePrev[i]) * k2;
            if (v <= 0.01) continue;
            var col = ColorUtil.Lerp(bg, _lifeBorn[i] == 1 ? c2 : c1, v);
            foreach (int kk in _cellKeys[i]) frame[keys[kk].Zone] = col;
        }
    }

    // ---- proždirač ----
    private void RenderGlutton(LightKey[] keys, double t, double dt, double speed, Color c1, Color c2, Color bg, Color[] frame)
    {
        EnsureGrid(keys);
        if (_path.Length == 0) { foreach (var k in keys) frame[k.Zone] = bg; return; }
        if (_eaten == null || _eaten.Length != keys.Length) { _eaten = new bool[keys.Length]; _gluttonPos = 0; }
        var power = new HashSet<int> { _path[Math.Min(3, _path.Length - 1)], _path[(int)(_path.Length * 0.3)], _path[(int)(_path.Length * 0.62)], _path[Math.Max(0, _path.Length - 6)] };
        int prev = (int)_gluttonPos;
        _gluttonPos += dt * 11 * speed;
        if (_gluttonPos >= _path.Length + 6) { _gluttonPos = 0; prev = 0; Array.Clear(_eaten); }
        for (int i = prev; i <= Math.Min((int)_gluttonPos, _path.Length - 1); i++)
        {
            int n = _path[i];
            if (_eaten[n]) continue;
            _eaten[n] = true;
            if (power.Contains(n)) _gluttonFlash = t;
        }
        double fl = Math.Clamp(1 - (t - _gluttonFlash) / 0.6, 0, 1);
        var orb = Color.FromArgb(255, 60, 200);
        for (int i = 0; i < keys.Length; i++)
        {
            Color c = _eaten[i] ? bg
                : power.Contains(i) ? ColorUtil.Scale(orb, 0.55 + 0.45 * Math.Sin(t * 6))
                : ColorUtil.Lerp(bg, c2, 0.35);
            if (fl > 0) c = ColorUtil.Lerp(c, ColorUtil.Scale(c1, 0.7), fl * 0.8);
            frame[keys[i].Zone] = c;
        }
        int head = (int)_gluttonPos;
        for (int j = 0; j < 4; j++)
        {
            int i = head - j;
            if (i < 0 || i >= _path.Length) continue;
            frame[keys[_path[i]].Zone] = j == 0
                ? (Math.Sin(t * 22) > 0 ? c1 : ColorUtil.Lerp(c1, Color.White, 0.7))
                : ColorUtil.Scale(c1, 0.55 - j * 0.13);
        }
    }

    // ---- tekst koji prolazi ----
    private string _tickerText;
    private bool[][] _tickerCols = Array.Empty<bool[]>();

    private void RenderTicker(EffectParams ep, LightKey[] keys, double t, double speed, Color c1, Color bg, Color[] frame)
    {
        EnsureGrid(keys);
        foreach (var k in keys) frame[k.Zone] = bg;
        if (_gRows == 0) return;
        string text = string.IsNullOrWhiteSpace(ep.Text) ? "SVITAC" : ep.Text;
        string key = text + "\u0001" + (ep.Font ?? "tall") + "\u0001" + ep.LetterSpacing;
        if (key != _tickerText) { _tickerText = key; _tickerCols = PixelFont.Columns(text + "  ", ep.Font ?? "tall", ep.LetterSpacing); }
        if (_tickerCols.Length == 0) return;
        // slova su visoka 6 piksela i idu preko svih redova tipkovnice (ako ih je više od 6, preko donjih 6)
        int first = Math.Max(0, _gRows - PixelFont.Height);
        int rows = Math.Min(_gRows, PixelFont.Height);
        int off = (int)Math.Floor(t * 7 * speed);
        int total = _tickerCols.Length;
        for (int r = 0; r < rows; r++)
        {
            int fr = rows == PixelFont.Height ? r : (int)Math.Round(r * (PixelFont.Height - 1) / (double)Math.Max(1, rows - 1));
            for (int c = 0; c < _gCols; c++)
            {
                var col = _tickerCols[((c + off) % total + total) % total];
                if (!col[fr]) continue;
                var color = ep.Rainbow ? ColorUtil.Hsv((c + off) / 40.0 + t * 0.05, 0.8, 1) : c1;
                foreach (int n in _cellKeys[(first + r) * _gCols + c]) frame[keys[n].Zone] = color;
            }
        }
    }

    // ---- slika (pixel art) ----
    private void RenderPicture(EffectParams ep, LightKey[] keys, double t, double speed, Color[] frame)
    {
        EnsureGrid(keys);
        var art = PixelArt.Find(ep.Picture);
        double ts = t * speed;
        for (int i = 0; i < keys.Length; i++)
        {
            int r, c;
            if (_keyRow[i] >= 0)
            {
                r = _gRows <= 1 ? 0 : (int)Math.Round(_keyRow[i] * (PixelArt.Rows - 1) / (double)(_gRows - 1));
                c = Math.Min(PixelArt.Cols - 1, _keyCol[i]);
            }
            else
            {
                // miš, trake, memorija: uzmu piksel s istog mjesta na slici
                r = Math.Clamp((int)(keys[i].NY * PixelArt.Rows), 0, PixelArt.Rows - 1);
                c = Math.Clamp((int)(keys[i].NX * PixelArt.Cols), 0, PixelArt.Cols - 1);
            }
            frame[keys[i].Zone] = art.Pixel(r, c, ts, keys[i].UX * 1.7 + r * 3.1);
        }
    }

    // ---- opterećenje CPU-a (GetSystemTimes) ----
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private void UpdateCpuLoad(double t)
    {
        if (t - _cpuLoadT < 0.5) return;
        _cpuLoadT = t;
        try
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user)) return;
            long total = kernel + user;            // kernel uključuje idle
            long dIdle = idle - _idlePrev, dTotal = total - _totalPrev;
            _idlePrev = idle; _totalPrev = total;
            if (dTotal > 0) _cpuLoad = _cpuLoad * 0.5 + 0.5 * Math.Clamp(1 - dIdle / (double)dTotal, 0, 1);
        }
        catch { }
    }
}

/// <summary>Mali font visine 5 piksela za efekt "Tekst koji prolazi".</summary>
public static class PixelFont
{
    private static readonly Dictionary<char, string[]> G = new()
    {
        ['A'] = new[] { "010", "101", "111", "101", "101" },
        ['B'] = new[] { "110", "101", "110", "101", "110" },
        ['C'] = new[] { "011", "100", "100", "100", "011" },
        ['D'] = new[] { "110", "101", "101", "101", "110" },
        ['E'] = new[] { "111", "100", "110", "100", "111" },
        ['F'] = new[] { "111", "100", "110", "100", "100" },
        ['G'] = new[] { "011", "100", "101", "101", "011" },
        ['H'] = new[] { "101", "101", "111", "101", "101" },
        ['I'] = new[] { "111", "010", "010", "010", "111" },
        ['J'] = new[] { "001", "001", "001", "101", "010" },
        ['K'] = new[] { "101", "101", "110", "101", "101" },
        ['L'] = new[] { "100", "100", "100", "100", "111" },
        ['M'] = new[] { "10001", "11011", "10101", "10001", "10001" },
        ['N'] = new[] { "1001", "1101", "1011", "1001", "1001" },
        ['O'] = new[] { "010", "101", "101", "101", "010" },
        ['P'] = new[] { "110", "101", "110", "100", "100" },
        ['Q'] = new[] { "010", "101", "101", "110", "011" },
        ['R'] = new[] { "110", "101", "110", "101", "101" },
        ['S'] = new[] { "011", "100", "010", "001", "110" },
        ['T'] = new[] { "111", "010", "010", "010", "010" },
        ['U'] = new[] { "101", "101", "101", "101", "111" },
        ['V'] = new[] { "101", "101", "101", "101", "010" },
        ['W'] = new[] { "10001", "10001", "10101", "11011", "10001" },
        ['X'] = new[] { "101", "101", "010", "101", "101" },
        ['Y'] = new[] { "101", "101", "010", "010", "010" },
        ['Z'] = new[] { "111", "001", "010", "100", "111" },
        ['Č'] = new[] { "101", "010", "111", "100", "111" },
        ['Ć'] = new[] { "001", "010", "111", "100", "111" },
        ['Š'] = new[] { "101", "010", "011", "010", "110" },
        ['Ž'] = new[] { "101", "010", "111", "010", "111" },
        ['Đ'] = new[] { "0110", "0101", "1111", "0101", "0110" },
        ['0'] = new[] { "111", "101", "101", "101", "111" },
        ['1'] = new[] { "010", "110", "010", "010", "111" },
        ['2'] = new[] { "110", "001", "010", "100", "111" },
        ['3'] = new[] { "110", "001", "010", "001", "110" },
        ['4'] = new[] { "101", "101", "111", "001", "001" },
        ['5'] = new[] { "111", "100", "110", "001", "110" },
        ['6'] = new[] { "011", "100", "111", "101", "111" },
        ['7'] = new[] { "111", "001", "010", "010", "010" },
        ['8'] = new[] { "111", "101", "111", "101", "111" },
        ['9'] = new[] { "111", "101", "111", "001", "110" },
        [' '] = new[] { "00", "00", "00", "00", "00" },
        ['.'] = new[] { "0", "0", "0", "0", "1" },
        [','] = new[] { "00", "00", "00", "01", "10" },
        ['!'] = new[] { "1", "1", "1", "0", "1" },
        ['?'] = new[] { "110", "001", "010", "000", "010" },
        [':'] = new[] { "0", "1", "0", "1", "0" },
        ['-'] = new[] { "000", "000", "111", "000", "000" },
        ['+'] = new[] { "000", "010", "111", "010", "000" },
        ['/'] = new[] { "001", "001", "010", "100", "100" },
        ['%'] = new[] { "101", "001", "010", "100", "101" },
        ['°'] = new[] { "11", "11", "00", "00", "00" },
        ['<'] = new[] { "001", "010", "100", "010", "001" },
        ['>'] = new[] { "100", "010", "001", "010", "100" },
        ['#'] = new[] { "01010", "11111", "01010", "11111", "01010" },
        ['♥'] = new[] { "01010", "11111", "11111", "01110", "00100" },
    };

    public const int Height = 6;

    /// <summary>Fontovi za "Tekst koji prolazi": Id i hrvatski naziv (prevodi se s L.T).</summary>
    public static readonly (string Id, string Name)[] Fonts =
    {
        ("tall", "Visoki tanki (3×6)"),
        ("classic", "Klasični (3×5)"),
        ("wide", "Široki tanki (4×6)"),
        ("bold", "Podebljani (4×6)"),
    };

    public const int DefaultSpacing = 1;

    /// <summary>Stupci teksta (svaki stupac = 6 piksela odozgo prema dolje) u odabranom fontu,
    /// sa zadanim brojem praznih stupaca između slova.</summary>
    public static bool[][] Columns(string text, string font = "tall", int spacing = DefaultSpacing)
    {
        spacing = Math.Clamp(spacing, 0, 6);
        var cols = new List<bool[]>();
        foreach (char ch0 in text.ToUpperInvariant())
        {
            if (!G.TryGetValue(ch0, out var g)) g = G['?'];
            // 6 redova: klasični ostavlja gornji red prazan, ostali ponove srednji red
            string blank = new string('0', g[0].Length);
            var rows = font == "classic" ? new[] { blank, g[0], g[1], g[2], g[3], g[4] }
                                         : new[] { g[0], g[1], g[2], g[2], g[3], g[4] };
            // široki: uska (3 px) slova dobiju još jedan stupac. Ponovi se srednji stupac, osim kad je
            // on okomita crta (T, I, Y…): tada lijevi, da potezi ostanu tanki.
            if (font == "wide" && rows[0].Length == 3)
            {
                int run = 0, best = 0;
                foreach (var r in rows) { run = r[1] == '1' ? run + 1 : 0; best = Math.Max(best, run); }
                int dup = best >= 3 ? 0 : 1;
                rows = rows.Select(r => r.Substring(0, dup + 1) + r.Substring(dup)).ToArray();
            }
            int w = rows[0].Length;
            bool bold = font == "bold" && ch0 != ' ';
            int bw = bold ? w + 1 : w;
            for (int x = 0; x < bw; x++)
                cols.Add(rows.Select(row => (x < w && row[x] == '1') || (bold && x > 0 && row[x - 1] == '1')).ToArray());
            if (ch0 != ' ')
                for (int i = 0; i < spacing; i++) cols.Add(new bool[Height]);
        }
        return cols.ToArray();
    }
}

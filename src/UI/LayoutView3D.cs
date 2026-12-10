using System.Drawing.Drawing2D;
using System.Numerics;

namespace Svitac;

/// <summary>
/// 3D prikaz platna rasporeda: kućište računala na stolu, uređaji po stranicama kućišta, WLED traka oko
/// ruba stola te tipkovnica i miš. Crta se vlastitom projekcijom (GDI+, slikarev algoritam), pa ne treba
/// ni grafički pogon ni internet. Lijevi klik na prazno i povlačenje okreće pogled, kotačić zumira,
/// desni klik pomiče pogled; uređaji, kućište, tipkovnica i miš se povlače mišem.
/// </summary>
internal sealed class LayoutView3D : Control
{
    private List<KeyDef> _keys = new();
    public Scene3D Scene { get; set; }
    public Func<KeyDef, Color> ColorOf { get; set; }
    public Scene3DItem SelectedItem { get; private set; }
    public string SelectedFace { get; private set; } = "front";
    /// <summary>Promijenio se odabrani predmet ili stranica.</summary>
    public event Action SelectionChanged;
    /// <summary>Nešto je premješteno mišem (po završetku povlačenja): scenu treba spremiti.</summary>
    public event Action SceneEdited;

    // kamera kruži oko cilja
    private float _yaw = 0.35f, _pitch = 0.6f, _dist = 2000;
    private Vector3 _target;
    private const float Fov = 40f;
    private Vector3 _eye, _fwd, _right, _up;
    private float _f, _cx, _cy;
    private bool _fitted;

    private static readonly Vector3 LightDir = Vector3.Normalize(new Vector3(0.35f, 0.85f, 0.55f));

    // povlačenje
    private enum Drag { None, Orbit, Pan, Item, Keyboard, Mouse, Case }
    private Drag _drag;
    private Point _last;
    private bool _moved;
    private Vector2 _grab;              // pomak od točke hvatanja do mjesta predmeta
    private float _planeY;

    // za klikove: poligoni zadnjeg crtanja (na zaslonu), prioritet i dubina
    private readonly List<(PointF[] Poly, float Depth, int Prio, object Ref)> _picks = new();
    private static readonly object KbRef = new(), MouseRef = new();

    public LayoutView3D()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Stage;
        MinimumSize = new Size(480, 220);
    }

    public void SetKeys(List<KeyDef> keys)
    {
        _keys = keys ?? new List<KeyDef>();
        if (SelectedItem != null && Scene?.Items.Contains(SelectedItem) != true) SelectedItem = null;
        Invalidate();
    }

    public void SelectFace(string face)
    {
        if (!SceneGeo.Faces.Contains(face)) return;
        SelectedFace = face;
        if (SelectedItem != null && SelectedItem.Face != face) SelectedItem = null;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    public void SelectItem(Scene3DItem it)
    {
        SelectedItem = it;
        if (it != null) SelectedFace = it.Face;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    /// <summary>Pogled na cijeli stol (prema njegovoj veličini).</summary>
    public void FitView()
    {
        var s = Scene ?? new Scene3D();
        float m = Math.Max(s.DeskW, s.DeskD * 1.4f);
        _dist = m * 0.95f;
        _yaw = 0.35f;
        _pitch = 0.6f;
        _target = new Vector3(0, s.CaseH * 0.25f, 0);
        _fitted = true;
        Invalidate();
    }

    // ------------------------------------------------------------------ kamera

    private void SetupCamera()
    {
        float cp = MathF.Cos(_pitch);
        _eye = _target + _dist * new Vector3(cp * MathF.Sin(_yaw), MathF.Sin(_pitch), cp * MathF.Cos(_yaw));
        _fwd = Vector3.Normalize(_target - _eye);
        _right = Vector3.Normalize(Vector3.Cross(_fwd, Vector3.UnitY));
        _up = Vector3.Cross(_right, _fwd);
        _cx = Width / 2f;
        _cy = Height / 2f;
        _f = Height / 2f / MathF.Tan(Fov / 2 * MathF.PI / 180);
    }

    private bool Proj(Vector3 p, out PointF s, out float z)
    {
        var v = p - _eye;
        z = Vector3.Dot(v, _fwd);
        if (z < 10) { s = default; return false; }
        s = new PointF(_cx + Vector3.Dot(v, _right) / z * _f, _cy - Vector3.Dot(v, _up) / z * _f);
        return true;
    }

    private Vector3 RayDir(Point p) =>
        Vector3.Normalize(_fwd + _right * ((p.X - _cx) / _f) - _up * ((p.Y - _cy) / _f));

    private bool RayPlane(Point p, Vector3 o, Vector3 n, out Vector3 hit)
    {
        var d = RayDir(p);
        float den = Vector3.Dot(d, n);
        hit = default;
        if (MathF.Abs(den) < 1e-4f) return false;
        float t = Vector3.Dot(o - _eye, n) / den;
        if (t <= 0) return false;
        hit = _eye + d * t;
        return true;
    }

    // ------------------------------------------------------------------ crtanje

    private sealed class Prim
    {
        public float Depth;
        public Action<Graphics> Draw;
    }

    private static Color Shade(Color c, Vector3 n, float amb = 0.5f)
    {
        float l = amb + (1 - amb) * Math.Max(0, Vector3.Dot(Vector3.Normalize(n), LightDir));
        return Color.FromArgb(c.A, (int)Math.Min(255, c.R * l), (int)Math.Min(255, c.G * l), (int)Math.Min(255, c.B * l));
    }

    private bool Facing(Vector3 center, Vector3 n) => Vector3.Dot(n, _eye - center) > 0;

    /// <summary>Poligon na zaslonu (null ako je dio iza kamere) i njegova prosječna dubina.</summary>
    private PointF[] Poly(IReadOnlyList<Vector3> pts, out float depth)
    {
        var r = new PointF[pts.Count];
        depth = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            if (!Proj(pts[i], out r[i], out float z)) return null;
            depth += z;
        }
        depth /= pts.Count;
        return r;
    }

    /// <summary>Stranice kvadra (središte, tri osi i polovice) okrenute prema kameri.</summary>
    private List<(Vector3[] Pts, Vector3 N)> Box(Vector3 c, Vector3 a, Vector3 b, Vector3 n, float ha, float hb, float hn)
    {
        var list = new List<(Vector3[], Vector3)>(3);
        void F(Vector3 nn, Vector3 u, Vector3 v, float hNorm, float hu, float hv)
        {
            var fc = c + nn * hNorm;
            if (!Facing(fc, nn)) return;
            list.Add((new[] { fc - u * hu - v * hv, fc + u * hu - v * hv, fc + u * hu + v * hv, fc - u * hu + v * hv }, nn));
        }
        F(n, a, b, hn, ha, hb); F(-n, a, b, hn, ha, hb);
        F(a, b, n, ha, hb, hn); F(-a, b, n, ha, hb, hn);
        F(b, a, n, hb, ha, hn); F(-b, a, n, hb, ha, hn);
        return list;
    }

    private float LedPx(float z, float mm) => Math.Max(1.6f, mm * _f / z);

    private static bool IsDark(Color c) => c.R + c.G + c.B < 24;

    private void DrawLed(Graphics g, PointF p, float r, Color c, bool glow)
    {
        if (IsDark(c))
        {
            using var db = new SolidBrush(Color.FromArgb(52, 56, 66));
            g.FillEllipse(db, p.X - r, p.Y - r, 2 * r, 2 * r);
            return;
        }
        if (glow)
        {
            float gr = r * 2.4f;
            using var gb = new SolidBrush(Color.FromArgb(60, c));
            g.FillEllipse(gb, p.X - gr, p.Y - gr, 2 * gr, 2 * gr);
        }
        using var b = new SolidBrush(c);
        g.FillEllipse(b, p.X - r, p.Y - r, 2 * r, 2 * r);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (Scene == null || Width < 10 || Height < 10) return;
        if (!_fitted) FitView();
        SetupCamera();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _picks.Clear();

        var s = Scene;
        var map = SceneGeo.Map(s, _keys);
        Color Col(KeyDef k) => ColorOf?.Invoke(k) ?? Color.Black;
        bool glow = map.Count(p => p.Kind != ScenePointKind.Keyboard) < 400;
        var accent = Theme.Accent;

        // --- stol (zaseban sloj: odozgo se crta prvi, odozdo zadnji)
        var desk = new List<Prim>();
        var deskCol = Color.FromArgb(122, 94, 66);
        foreach (var (pts, n) in Box(new Vector3(0, -SceneGeo.DeskThick / 2, 0), Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY,
                     s.DeskW / 2, s.DeskD / 2, SceneGeo.DeskThick / 2))
        {
            var poly = Poly(pts, out float d);
            if (poly == null) continue;
            var c = Shade(deskCol, n, 0.45f);
            desk.Add(new Prim { Depth = d, Draw = gr => { using var b = new SolidBrush(c); gr.FillPolygon(b, poly); } });
        }
        foreach (var p in map.Where(p => p.Kind == ScenePointKind.DeskStrip))
        {
            if (!Proj(p.P, out var sp, out float z)) continue;
            var c = Col(p.Key);
            float r = LedPx(z, 5);
            desk.Add(new Prim { Depth = z, Draw = gr => DrawLed(gr, sp, r, c, glow) });
        }

        var prims = new List<Prim>();

        // --- kućište: prozirne stranice s rubovima
        foreach (var f in SceneGeo.Faces)
        {
            var fr = SceneGeo.Face(s, f);
            var hx = fr.Ax * (fr.SW / 2);
            var hy = fr.Ay * (fr.SH / 2);
            var poly = Poly(new[] { fr.O - hx - hy, fr.O + hx - hy, fr.O + hx + hy, fr.O - hx + hy }, out float d);
            if (poly == null) continue;
            bool sel = f == SelectedFace;
            string face = f;
            _picks.Add((poly, d, 1, face));
            prims.Add(new Prim
            {
                Depth = d + 0.5f,
                Draw = gr =>
                {
                    using var b = new SolidBrush(sel ? Color.FromArgb(56, accent) : Color.FromArgb(22, 154, 167, 184));
                    gr.FillPolygon(b, poly);
                    using var pen = new Pen(sel ? Color.FromArgb(200, accent) : Color.FromArgb(150, 136, 153, 170), sel ? 1.6f : 1f);
                    gr.DrawPolygon(pen, poly);
                }
            });
        }

        // --- predmeti na stranicama kućišta
        var byItem = map.Where(p => p.Kind == ScenePointKind.Item).GroupBy(p => p.Item).ToDictionary(x => x.Key, x => x.ToList());
        foreach (var it in s.Items)
        {
            var fr = SceneGeo.Frame(s, it);
            if (!Proj(fr.C, out _, out float cd)) continue;
            bool sel = it == SelectedItem;
            var (thick, depth) = SceneGeo.ItemBody(it.Type);
            var bodyCol = it.Type switch { "gpu" => Color.FromArgb(46, 49, 58), "ram" => Color.FromArgb(58, 62, 72), _ => Color.FromArgb(34, 37, 46) };
            if (sel) bodyCol = Theme.Lerp(bodyCol, accent, 0.45f);
            var faces = it.Type == "fan"
                ? Box(fr.C, fr.A, fr.B, fr.N, it.Len / 2, it.Len / 2, depth / 2)
                : Box(fr.C, fr.A, fr.B, fr.N, it.Len / 2, thick / 2, depth / 2);
            var body = new List<(PointF[] P, Color C, float D)>();
            foreach (var (pts, n) in faces)
            {
                var poly = Poly(pts, out float d);
                if (poly == null) continue;
                body.Add((poly, Shade(bodyCol, n), d));
                _picks.Add((poly, d, 3, it));
            }
            body.Sort((x, y) => y.D.CompareTo(x.D));
            // ventilator: tamni krug lopatica na prednjoj strani
            PointF[] disc = null;
            // ventilator: svjetla i krug lopatica na unutarnjoj strani (okrenuti u kućište)
            var lit = it.Type == "fan" ? -fr.N : fr.N;
            if (it.Type == "fan" && Facing(fr.C + lit * (depth / 2), lit))
            {
                var ring = new Vector3[24];
                for (int i = 0; i < ring.Length; i++)
                {
                    float t = i * 2 * MathF.PI / ring.Length;
                    ring[i] = fr.C + lit * (depth / 2 + 0.5f) + fr.A * (MathF.Sin(t) * it.Len * 0.46f) + fr.B * (MathF.Cos(t) * it.Len * 0.46f);
                }
                disc = Poly(ring, out _);
            }
            var leds = new List<(PointF P, float R, Color C)>();
            if (byItem.TryGetValue(it, out var pts2) && pts2.Count > 0)
            {
                foreach (var p in pts2)
                    if (Proj(p.P, out var sp, out float z)) leds.Add((sp, LedPx(z, it.Type == "fan" ? 4.5f : 4), Col(p.Key)));
            }
            else
            {
                int n = SceneGeo.DecorLeds(it);
                for (int i = 0; i < n; i++)
                    if (Proj(SceneGeo.ItemLed(s, it, fr, i, n), out var sp, out float z)) leds.Add((sp, LedPx(z, 3.5f), Color.Black));
            }
            bool ledsFront = Facing(fr.C + lit * (depth / 2), lit);
            var selPen = sel ? new Pen(accent, 1.6f) : null;
            prims.Add(new Prim
            {
                Depth = cd,
                Draw = gr =>
                {
                    void Leds() { foreach (var l in leds) DrawLed(gr, l.P, l.R, l.C, glow); }
                    if (!ledsFront) Leds();
                    foreach (var b in body)
                    {
                        using var br = new SolidBrush(b.C);
                        gr.FillPolygon(br, b.P);
                        if (selPen != null) gr.DrawPolygon(selPen, b.P);
                    }
                    if (disc != null)
                    {
                        using var db = new SolidBrush(Color.FromArgb(22, 24, 30));
                        gr.FillPolygon(db, disc);
                    }
                    if (ledsFront) Leds();
                    selPen?.Dispose();
                }
            });
        }

        // --- tipkovnica: tijelo i tipke u bojama efekta
        {
            var (_, _, kw, kh) = SceneGeo.KeyboardBox(_keys);
            float hw = kw * SceneGeo.KeyMm / 2 + 10, hd = kh * SceneGeo.KeyMm / 2 + 10;
            var c = new Vector3(s.KbX, SceneGeo.KbTop / 2, s.KbZ);
            var body = new List<(PointF[] P, Color C, float D)>();
            foreach (var (pts, n) in Box(c, Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, hw, hd, SceneGeo.KbTop / 2))
            {
                var poly = Poly(pts, out float d);
                if (poly == null) continue;
                body.Add((poly, Shade(Color.FromArgb(29, 31, 39), n, 0.6f), d));
                _picks.Add((poly, d, 2, KbRef));
            }
            body.Sort((x, y) => y.D.CompareTo(x.D));
            var caps = new List<(PointF[] P, Color C)>();
            if (_eye.Y > SceneGeo.KbTop)
                foreach (var p in map.Where(p => p.Kind == ScenePointKind.Keyboard))
                {
                    var k = p.Key;
                    float ha = Math.Max(2, k.W * SceneGeo.KeyMm / 2 - 2), hb = Math.Max(2, k.H * SceneGeo.KeyMm / 2 - 2);
                    var q = p.P + Vector3.UnitY;
                    var poly = Poly(new[] { q + new Vector3(-ha, 0, -hb), q + new Vector3(ha, 0, -hb), q + new Vector3(ha, 0, hb), q + new Vector3(-ha, 0, hb) }, out _);
                    if (poly == null) continue;
                    var col = Col(k);
                    caps.Add((poly, IsDark(col) ? Color.FromArgb(44, 47, 56) : col));
                }
            if (Proj(c, out _, out float kd))
                prims.Add(new Prim
                {
                    Depth = kd,
                    Draw = gr =>
                    {
                        foreach (var b in body) { using var br = new SolidBrush(b.C); gr.FillPolygon(br, b.P); }
                        foreach (var cp in caps) { using var br = new SolidBrush(cp.C); gr.FillPolygon(br, cp.P); }
                    }
                });
        }

        // --- miš: pola elipsoida i LED-ice
        {
            var mc = new Vector3(s.MouseX, 0, s.MouseZ);
            const int seg = 14, rings = 5;
            float rx = SceneGeo.MouseRx, ry = SceneGeo.MouseRy, rz = SceneGeo.MouseRz;
            Vector3 E(int i, int j)
            {
                float ph = i * 2 * MathF.PI / seg, th = j * (MathF.PI / 2) / rings;
                return mc + new Vector3(MathF.Cos(ph) * MathF.Cos(th) * rx, MathF.Sin(th) * ry, MathF.Sin(ph) * MathF.Cos(th) * rz);
            }
            var quads = new List<(PointF[] P, Color C, float D)>();
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < rings; j++)
                {
                    var a = E(i, j); var b = E(i + 1, j); var cc = E(i + 1, j + 1); var d4 = E(i, j + 1);
                    var ctr = (a + b + cc + d4) / 4;
                    var nn = Vector3.Normalize(new Vector3((ctr.X - mc.X) / (rx * rx), ctr.Y / (ry * ry), (ctr.Z - mc.Z) / (rz * rz)));
                    if (!Facing(ctr, nn)) continue;
                    var poly = Poly(new[] { a, b, cc, d4 }, out float d);
                    if (poly == null) continue;
                    quads.Add((poly, Shade(Color.FromArgb(29, 31, 39), nn, 0.6f), d));
                    _picks.Add((poly, d, 2, MouseRef));
                }
            quads.Sort((x, y) => y.D.CompareTo(x.D));
            var mleds = new List<(PointF P, float R, Color C)>();
            foreach (var p in map.Where(p => p.Kind == ScenePointKind.Mouse))
                if (Proj(p.P, out var sp, out float z)) mleds.Add((sp, LedPx(z, 4), Col(p.Key)));
            if (Proj(mc, out _, out float md))
                prims.Add(new Prim
                {
                    Depth = md,
                    Draw = gr =>
                    {
                        foreach (var q in quads) { using var br = new SolidBrush(q.C); gr.FillPolygon(br, q.P); }
                        foreach (var l in mleds) DrawLed(gr, l.P, l.R, l.C, glow);
                    }
                });
        }

        // --- uređaji koji nisu na sceni: mala svjetla uz tipkovnicu (kao na 2D slici)
        foreach (var p in map.Where(p => p.Kind == ScenePointKind.Loose))
        {
            if (!Proj(p.P, out var sp, out float z)) continue;
            var c = Col(p.Key);
            float r = LedPx(z, 3.5f);
            prims.Add(new Prim { Depth = z, Draw = gr => DrawLed(gr, sp, r, Color.FromArgb(150, c), false) });
        }

        desk.Sort((a, b) => b.Depth.CompareTo(a.Depth));
        prims.Sort((a, b) => b.Depth.CompareTo(a.Depth));
        bool above = _eye.Y > 0;
        if (above) foreach (var p in desk) p.Draw(g);
        foreach (var p in prims) p.Draw(g);
        if (!above) foreach (var p in desk) p.Draw(g);

        // --- natpisi
        float fs = 12f * DeviceDpi / 96f;
        using var font = new Font("Segoe UI", fs, FontStyle.Regular, GraphicsUnit.Pixel);
        using var soft = new SolidBrush(Color.FromArgb(200, Theme.TextSoft));
        string head = L.T("Stranica") + ": " + SceneGeo.FaceName(SelectedFace);
        if (SelectedItem != null) head += "   ·   " + SceneGeo.TypeName(SelectedItem.Type) + (SelectedItem.Device != null ? "" : " (" + L.T("bez uređaja") + ")");
        g.DrawString(head, font, soft, 10, 8);
        string hint = L.T("Lijevi klik na prazno i povuci = okretanje · kotačić = zum · desni klik = pomak pogleda");
        var sz = g.MeasureString(hint, font);
        g.DrawString(hint, font, soft, 10, Height - sz.Height - 6);
    }

    // ------------------------------------------------------------------ miš

    private static bool Inside(PointF[] poly, PointF p)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].Y > p.Y) != (poly[j].Y > p.Y) &&
                p.X < (poly[j].X - poly[i].X) * (p.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X)
                c = !c;
        return c;
    }

    private object Hit(Point p)
    {
        object best = null;
        int prio = 0;
        float depth = float.MaxValue;
        foreach (var (poly, d, pr, r) in _picks)
        {
            if (!Inside(poly, p)) continue;
            if (pr > prio || (pr == prio && d < depth)) { best = r; prio = pr; depth = d; }
        }
        return best;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (Scene == null) return;
        SetupCamera();
        _last = e.Location;
        _moved = false;
        if (e.Button is MouseButtons.Right or MouseButtons.Middle) { _drag = Drag.Pan; Capture = true; return; }
        if (e.Button != MouseButtons.Left) return;
        var s = Scene;
        var hit = Hit(e.Location);
        switch (hit)
        {
            case Scene3DItem it:
            {
                SelectItem(it);
                var fr = SceneGeo.Face(s, it.Face);
                if (RayPlane(e.Location, fr.O, fr.N, out var h))
                {
                    var l = h - fr.O;
                    _grab = new Vector2(it.U - Vector3.Dot(l, fr.Ax) / fr.SW, it.V - Vector3.Dot(l, fr.Ay) / fr.SH);
                    _drag = Drag.Item;
                }
                break;
            }
            case string face:
                SelectedItem = null;
                SelectFace(face);
                StartDeskDrag(e.Location, 0, s.CaseX, s.CaseZ, Drag.Case);
                break;
            case object o when o == KbRef:
                StartDeskDrag(e.Location, SceneGeo.KbTop, s.KbX, s.KbZ, Drag.Keyboard);
                break;
            case object o when o == MouseRef:
                StartDeskDrag(e.Location, SceneGeo.MouseRy, s.MouseX, s.MouseZ, Drag.Mouse);
                break;
            default:
                _drag = Drag.Orbit;
                break;
        }
        Capture = true;
    }

    private void StartDeskDrag(Point p, float y, float x0, float z0, Drag kind)
    {
        _planeY = y;
        if (RayPlane(p, new Vector3(0, y, 0), Vector3.UnitY, out var h))
        {
            _grab = new Vector2(x0 - h.X, z0 - h.Z);
            _drag = kind;
        }
        else _drag = Drag.Orbit;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Scene == null) return;
        if (_drag == Drag.None)
        {
            var h = Hit(e.Location);
            Cursor = h is Scene3DItem || h == KbRef || h == MouseRef ? Cursors.Hand : h is string ? Cursors.SizeAll : Cursors.Default;
            return;
        }
        int dx = e.X - _last.X, dy = e.Y - _last.Y;
        if (dx == 0 && dy == 0) return;
        _last = e.Location;
        _moved = true;
        SetupCamera();
        var s = Scene;
        switch (_drag)
        {
            case Drag.Orbit:
                _yaw -= dx * 0.008f;
                _pitch = Math.Clamp(_pitch + dy * 0.008f, -1.5f, 1.5f);
                break;
            case Drag.Pan:
            {
                float k = _dist * 2 * MathF.Tan(Fov / 2 * MathF.PI / 180) / Math.Max(1, Height);
                _target += (-_right * dx + _up * dy) * k;
                break;
            }
            case Drag.Item when SelectedItem != null:
            {
                var fr = SceneGeo.Face(s, SelectedItem.Face);
                if (RayPlane(e.Location, fr.O, fr.N, out var h))
                {
                    var l = h - fr.O;
                    SelectedItem.U = Math.Clamp(Vector3.Dot(l, fr.Ax) / fr.SW + _grab.X, -0.5f, 0.5f);
                    SelectedItem.V = Math.Clamp(Vector3.Dot(l, fr.Ay) / fr.SH + _grab.Y, -0.5f, 0.5f);
                }
                break;
            }
            case Drag.Case or Drag.Keyboard or Drag.Mouse:
                if (RayPlane(e.Location, new Vector3(0, _planeY, 0), Vector3.UnitY, out var dh))
                {
                    float x = dh.X + _grab.X, z = dh.Z + _grab.Y;
                    if (_drag == Drag.Case) { s.CaseX = x; s.CaseZ = z; }
                    else if (_drag == Drag.Keyboard) { s.KbX = x; s.KbZ = z; }
                    else { s.MouseX = x; s.MouseZ = z; }
                    s.ClampAll();
                }
                break;
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var d = _drag;
        _drag = Drag.None;
        Capture = false;
        if (_moved && d is Drag.Item or Drag.Case or Drag.Keyboard or Drag.Mouse) SceneEdited?.Invoke();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        float steps = e.Delta / 120f;
        _dist = Math.Clamp(_dist * MathF.Pow(0.88f, steps), 150, 20000);
        Invalidate();
    }
}

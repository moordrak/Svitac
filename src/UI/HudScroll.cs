using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Svitac;

/// <summary>
/// Futuristička okomita traka za pomicanje. Windows ne dopušta presvlačenje izvornih traka,
/// pa <see cref="HudScrollHost"/> izvornu traku sakrije (unutarnja kontrola je šira od okvira)
/// i preko tog mjesta nacrta ovu.
/// </summary>
internal sealed class HudScrollBar : Control
{
    private int _min, _max, _page = 1, _value;
    private bool _hover, _drag;
    private int _dragOffset;
    public event Action<int> Scrolled;
    public event Action<MouseEventArgs> Wheel;

    public HudScrollBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ScrollBar;
    }

    public int Value => _value;

    public void SetRange(int min, int max, int page, int value)
    {
        page = Math.Max(1, page);
        if (min == _min && max == _max && page == _page && value == _value) return;
        _min = min; _max = max; _page = page; _value = value;
        Invalidate();
    }

    private int MaxValue => Math.Max(_min, _max - _page + 1);

    private Rectangle Thumb()
    {
        int track = Math.Max(1, Height - 4);
        int span = Math.Max(1, _max - _min + 1);
        int len = Math.Clamp((int)((long)track * _page / span), Math.Min(track, LogicalToDeviceUnits(28)), track);
        int range = MaxValue - _min;
        int y = range <= 0 ? 0 : (int)((long)(track - len) * (_value - _min) / range);
        return new Rectangle(2, 2 + y, Width - 4, len);
    }

    private void ScrollTo(int v)
    {
        v = Math.Clamp(v, _min, MaxValue);
        if (v == _value) return;
        _value = v;
        Invalidate();
        Scrolled?.Invoke(v);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var t = Thumb();
        if (t.Contains(e.Location))
        {
            _drag = true;
            _dragOffset = e.Y - t.Y;
            Capture = true;
        }
        else ScrollTo(_value + (e.Y < t.Y ? -_page : _page));   // klik na stazu = stranica gore/dolje
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_drag) return;
        var t = Thumb();
        int track = Math.Max(1, Height - 4 - t.Height);
        int range = MaxValue - _min;
        if (range <= 0) return;
        int y = Math.Clamp(e.Y - _dragOffset - 2, 0, track);
        ScrollTo(_min + (int)Math.Round((double)y * range / track));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_drag) return;
        _drag = false;
        Capture = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Wheel?.Invoke(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Ground);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Theme.Hud)
        {
            // ostale teme: tanak zaobljen klizač bez staze
            var tt = Thumb();
            int a2 = _drag ? 220 : _hover ? 170 : 110;
            float tw = Math.Min(tt.Width, LogicalToDeviceUnits(_hover || _drag ? 6 : 4));
            var rr = new RectangleF(Width / 2f - tw / 2f, tt.Y + 1, tw, Math.Max(6, tt.Height - 2));
            using var tp = Theme.Rounded(rr, tw / 2f);
            using var tb = new SolidBrush(Color.FromArgb(a2, Theme.Kind == ThemeKind.Grafit ? Theme.Muted : Theme.Light ? Theme.Muted : Theme.TextSoft));
            g.FillPath(tb, tp);
            return;
        }
        // staza: tanka linija s kvačicama na krajevima
        float cx = Width / 2f;
        using (var p = new Pen(Theme.BorderSoft, 1f)) g.DrawLine(p, cx, 3, cx, Height - 4);
        using (var p = new Pen(Theme.Border, 1f))
        {
            g.DrawLine(p, cx - 3, 1, cx + 3, 1);
            g.DrawLine(p, cx - 3, Height - 2, cx + 3, Height - 2);
        }
        // klizač: odrezani kutovi i svjetleći rub
        var t = Thumb();
        int alpha = _drag ? 255 : _hover ? 210 : 140;
        var r = new RectangleF(t.X + 0.5f, t.Y + 0.5f, Math.Max(2, t.Width - 1), Math.Max(4, t.Height - 1));
        float cut = Math.Min(r.Width / 2f, LogicalToDeviceUnits(3));
        using var path = Theme.Cut(r, cut, true);
        using (var b = new LinearGradientBrush(r, Color.FromArgb(alpha / 2, Theme.Accent), Color.FromArgb(alpha / 5, Theme.Accent), 0f))
            g.FillPath(b, path);
        using (var p = new Pen(Color.FromArgb(alpha, Theme.Accent), 1f)) g.DrawPath(p, path);
        // svjetleća crtica na sredini klizača
        if (t.Height > LogicalToDeviceUnits(18))
        {
            float my = t.Y + t.Height / 2f;
            using var gp = new Pen(Color.FromArgb(alpha, Theme.Text), 1f);
            g.DrawLine(gp, cx, my - 3, cx, my + 3);
        }
    }
}

/// <summary>Okvir koji izvornu okomitu traku unutarnje kontrole zamjenjuje s <see cref="HudScrollBar"/>.</summary>
internal sealed class HudScrollHost : Panel
{
    private static readonly System.Windows.Forms.Timer SyncTimer = new() { Interval = 60 };
    private static readonly List<HudScrollHost> Hosts = new();

    private readonly Control _inner;
    private readonly HudScrollBar _bar = new();
    // unutarnja kontrola je u ovom panelu; izvorna traka pada desno izvan njega pa se nikad ne crta
    private readonly Panel _clip = new() { Margin = Padding.Empty, Padding = Padding.Empty };
    private bool _vVisible, _syncing;

    static HudScrollHost()
    {
        SyncTimer.Tick += (_, _) =>
        {
            foreach (var h in Hosts.ToArray())
                if (h.IsHandleCreated && h.Visible) h.Sync();
        };
    }

    private HudScrollHost(Control inner)
    {
        _inner = inner;
        Dock = inner.Dock;
        Anchor = inner.Anchor;
        Margin = inner.Margin;
        Size = inner.Size;
        MinimumSize = inner.MinimumSize;
        MaximumSize = inner.MaximumSize;
        Padding = Padding.Empty;
        BackColor = inner.BackColor;
        inner.Dock = DockStyle.None;
        inner.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        inner.Margin = Padding.Empty;
        inner.MinimumSize = Size.Empty;
        inner.MaximumSize = Size.Empty;
        _clip.BackColor = inner.BackColor;
        _clip.Controls.Add(inner);
        Controls.Add(_clip);
        Controls.Add(_bar);
        _bar.Scrolled += ScrollInner;
        _bar.Wheel += e => ForwardWheel(e.Delta);
        inner.MouseWheel += (_, _) => BeginSync();
        inner.BackColorChanged += (_, _) => { BackColor = inner.BackColor; _clip.BackColor = inner.BackColor; };
        if (inner is ScrollableControl sc) sc.Scroll += (_, _) => BeginSync();
        if (inner is ListBox lb) lb.SelectedIndexChanged += (_, _) => BeginSync();
        inner.ControlAdded += (_, _) => BeginSync();
        inner.ControlRemoved += (_, _) => BeginSync();
        Hosts.Add(this);
        if (!SyncTimer.Enabled) SyncTimer.Start();
    }

    /// <summary>Omota kontrolu (ListBox ili panel s AutoScroll) i preuzima njen Dock, Margin i veličinu.</summary>
    public static HudScrollHost Wrap(Control inner) => new(inner);

    public Control Inner => _inner;


    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Hosts.Remove(this);
            if (Hosts.Count == 0) SyncTimer.Stop();
        }
        base.Dispose(disposing);
    }

    private int BarWidth => LogicalToDeviceUnits(10);
    private int NativeWidth => SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        // širina klijentskog dijela unutarnje kontrole uvijek je Width - BarWidth: izvorna traka (kad postoji)
        // izlazi desno izvan okvira, pa se sadržaj ne preslaguje dok se traka pojavljuje/nestaje
        int b = BarWidth;
        int w = Math.Max(1, Width - b + (_vVisible ? NativeWidth : 0));
        var clip = new Rectangle(0, 0, Math.Max(1, Width - b), Height);
        if (_clip.Bounds != clip) _clip.Bounds = clip;
        if (_inner.Bounds != new Rectangle(0, 0, w, Height)) _inner.Bounds = new Rectangle(0, 0, w, Height);
        _bar.Bounds = new Rectangle(Width - b, 0, b, Height);
        _bar.Visible = _vVisible;
        base.OnLayout(levent);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        BeginSync();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) BeginSync();
    }

    private void BeginSync()
    {
        if (IsHandleCreated) BeginInvoke(new Action(Sync));
    }

    private void Sync()
    {
        if (_syncing || !_inner.IsHandleCreated || IsDisposed) return;
        _syncing = true;
        try
        {
            bool v = (GetWindowLong(_inner.Handle, GWL_STYLE) & WS_VSCROLL) != 0;
            if (v != _vVisible)
            {
                _vVisible = v;
                PerformLayout();
            }
            if (!v) return;
            var si = new SCROLLINFO { cbSize = Marshal.SizeOf<SCROLLINFO>(), fMask = SIF_ALL };
            if (!GetScrollInfo(_inner.Handle, SB_VERT, ref si)) return;
            _bar.SetRange(si.nMin, si.nMax, (int)si.nPage, si.nPos);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ScrollInner(int value)
    {
        switch (_inner)
        {
            case ListBox lb:
                if (lb.Items.Count > 0) lb.TopIndex = Math.Clamp(value, 0, lb.Items.Count - 1);
                break;
            case ScrollableControl sc:
                sc.AutoScrollPosition = new Point(-sc.AutoScrollPosition.X, value);
                break;
            default:
                SendMessage(_inner.Handle, WM_VSCROLL, (IntPtr)(SB_THUMBPOSITION | (value << 16)), IntPtr.Zero);
                SendMessage(_inner.Handle, WM_VSCROLL, (IntPtr)SB_ENDSCROLL, IntPtr.Zero);
                break;
        }
        BeginSync();
    }

    private void ForwardWheel(int delta)
    {
        if (!_inner.IsHandleCreated) return;
        var pt = _inner.PointToScreen(new Point(_inner.ClientSize.Width / 2, _inner.ClientSize.Height / 2));
        long lp = ((long)(pt.Y & 0xFFFF) << 16) | (uint)(pt.X & 0xFFFF);
        long wp = (long)(delta & 0xFFFF) << 16;
        SendMessage(_inner.Handle, WM_MOUSEWHEEL, (IntPtr)wp, (IntPtr)lp);
        BeginSync();
    }

    // ------------------------------------------------------------------ Win32

    private const int GWL_STYLE = -16;
    private const int WS_VSCROLL = 0x00200000;
    private const int SB_VERT = 1;
    private const int SIF_ALL = 0x17;
    private const int WM_VSCROLL = 0x0115;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int SB_THUMBPOSITION = 4;
    private const int SB_ENDSCROLL = 8;

    [StructLayout(LayoutKind.Sequential)]
    private struct SCROLLINFO
    {
        public int cbSize;
        public int fMask;
        public int nMin;
        public int nMax;
        public uint nPage;
        public int nPos;
        public int nTrackPos;
    }

    [DllImport("user32.dll")] private static extern bool GetScrollInfo(IntPtr hwnd, int nBar, ref SCROLLINFO lpsi);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}

/// <summary>Tamne izvorne trake (Windows 10 1809+) za kontrole koje se ne mogu omotati (npr. višeredni TextBox, popis ComboBoxa).</summary>
internal static class DarkScroll
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

    public static void Apply(IntPtr hwnd)
    {
        try { SetWindowTheme(hwnd, Theme.Light ? "Explorer" : "DarkMode_Explorer", null); } catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct COMBOBOXINFO
    {
        public int cbSize;
        public RECT rcItem;
        public RECT rcButton;
        public int stateButton;
        public IntPtr hwndCombo;
        public IntPtr hwndItem;
        public IntPtr hwndList;
    }

    [DllImport("user32.dll")] private static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO pcbi);

    /// <summary>Padajući popis ComboBoxa dobiva tamnu traku.</summary>
    public static void AttachCombo(ComboBox cb)
    {
        void Do()
        {
            try
            {
                var info = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() };
                if (GetComboBoxInfo(cb.Handle, ref info) && info.hwndList != IntPtr.Zero) Apply(info.hwndList);
            }
            catch { }
        }
        if (cb.IsHandleCreated) Do();
        cb.HandleCreated += (_, _) => Do();
    }

    public static void Attach(Control c)
    {
        if (c.IsHandleCreated) Apply(c.Handle);
        c.HandleCreated += (_, _) => Apply(c.Handle);
    }
}

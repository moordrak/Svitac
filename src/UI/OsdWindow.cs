using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Svitac;

/// <summary>
/// Natpis na ekranu (overlay) dolje u sredini glavnog ekrana: što je G tipka upravo uključila (efekt, paleta, scena,
/// uređaj, svjetlina). Ne preuzima fokus i klikovi prolaze kroz njega; nakon dvije sekunde polako nestane.
/// </summary>
internal sealed class OsdWindow : Form
{
    private static OsdWindow _inst;

    /// <summary>Prikaže natpis (poziva se na UI niti). colors = trake boja palete, level = traka 0..100 (−1 = bez trake).</summary>
    public static void ShowInfo(string title, string detail, IReadOnlyList<Color> colors = null, int level = -1)
    {
        try
        {
            if (_inst == null || _inst.IsDisposed) _inst = new OsdWindow();
            _inst.Display(title, detail, colors, level);
        }
        catch (Exception ex)
        {
            Log.Write("Natpis na ekranu: " + ex.Message);
        }
    }

    private const int FadeMs = 450;
    private int _holdMs = 1800;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private Bitmap _bmp;
    private Point _pos;

    private OsdWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        _timer.Tick += (_, _) => Step();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // slojeviti prozor, klikovi prolaze, bez fokusa, bez gumba na traci, uvijek na vrhu
            cp.ExStyle |= 0x00080000 | 0x00000020 | 0x08000000 | 0x00000080 | 0x00000008;
            return cp;
        }
    }

    private void Display(string title, string detail, IReadOnlyList<Color> colors, int level)
    {
        var scr = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        float k;
        using (var sg = Graphics.FromHwnd(IntPtr.Zero)) k = Math.Max(1f, sg.DpiX / 96f);

        int pad = (int)(22 * k), gap = (int)(6 * k), barH = (int)(10 * k), radius = (int)(14 * k);
        using var fTitle = Theme.HeadingPx(26 * k);
        using var fDetail = Theme.UiFont(13 * k);
        Size tSize, dSize = Size.Empty;
        using (var tmp = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(tmp))
        {
            tSize = Size.Ceiling(g.MeasureString(title ?? "", fTitle));
            if (!string.IsNullOrEmpty(detail)) dSize = Size.Ceiling(g.MeasureString(detail, fDetail));
        }
        bool bar = (colors != null && colors.Count > 0) || level >= 0;
        int w = Math.Max((int)(360 * k), Math.Max(tSize.Width, dSize.Width) + pad * 2);
        w = Math.Min(w, scr.WorkingArea.Width - (int)(40 * k));
        int h = pad + tSize.Height + (dSize.Height > 0 ? gap / 2 + dSize.Height : 0) + (bar ? gap * 2 + barH : 0) + pad;

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            var rect = new Rectangle(0, 0, w - 1, h - 1);
            using (var path = Round(rect, radius))
            {
                using (var bg = new SolidBrush(Color.FromArgb(225, 12, 14, 20))) g.FillPath(bg, path);
                using var pen = new Pen(Color.FromArgb(200, Theme.Accent), Math.Max(1f, 1.5f * k));
                g.DrawPath(pen, path);
            }
            var fmt = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            int y = pad;
            using (var tb = new SolidBrush(Color.White)) g.DrawString(title ?? "", fTitle, tb, new RectangleF(pad, y, w - pad * 2, tSize.Height), fmt);
            y += tSize.Height;
            if (dSize.Height > 0)
            {
                y += gap / 2;
                using var db = new SolidBrush(Color.FromArgb(210, 220, 228, 240));
                if (detail.Contains('\n'))
                {
                    // popis (npr. komande banke): lijevo poravnati retci, blok u sredini
                    using var left = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };
                    float x = Math.Max(pad, (w - dSize.Width) / 2f);
                    g.DrawString(detail, fDetail, db, new RectangleF(x, y, w - x - pad, dSize.Height), left);
                }
                else g.DrawString(detail, fDetail, db, new RectangleF(pad, y, w - pad * 2, dSize.Height), fmt);
                y += dSize.Height;
            }
            if (bar)
            {
                y += gap * 2;
                var br = new Rectangle(pad, y, w - pad * 2, barH);
                using var clip = Round(br, barH / 2);
                g.SetClip(clip);
                if (colors != null && colors.Count > 0)
                {
                    // boje palete kao prijelaz, kao na pločicama paleta
                    if (colors.Count == 1) using (var b1 = new SolidBrush(colors[0])) g.FillRectangle(b1, br);
                    else
                    {
                        using var lb = new LinearGradientBrush(new Rectangle(br.X - 1, br.Y, br.Width + 2, br.Height), colors[0], colors[^1], 0f);
                        var blend = new ColorBlend(colors.Count) { Colors = colors.ToArray(), Positions = Enumerable.Range(0, colors.Count).Select(i => i / (float)(colors.Count - 1)).ToArray() };
                        lb.InterpolationColors = blend;
                        g.FillRectangle(lb, br);
                    }
                }
                else
                {
                    using (var track = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) g.FillRectangle(track, br);
                    int fw = (int)Math.Round(br.Width * Math.Clamp(level, 0, 100) / 100.0);
                    using var fill = new SolidBrush(Theme.Accent);
                    g.FillRectangle(fill, br.X, br.Y, fw, br.Height);
                }
                g.ResetClip();
            }
        }

        _holdMs = detail != null && detail.Contains('\n') ? 3000 : 1800;   // popis se čita dulje
        _bmp?.Dispose();
        _bmp = bmp;
        var wa = scr.WorkingArea;
        _pos = new Point(wa.Left + (wa.Width - w) / 2, wa.Bottom - h - (int)(70 * k));
        if (!IsHandleCreated) CreateHandle();
        Push(255);
        if (!Visible)
        {
            Bounds = new Rectangle(_pos, bmp.Size);
            Show();
            Push(255);
        }
        _clock.Restart();
        _timer.Start();
    }

    private void Step()
    {
        long t = _clock.ElapsedMilliseconds;
        if (t < _holdMs) return;
        if (t >= _holdMs + FadeMs)
        {
            _timer.Stop();
            Hide();
            return;
        }
        Push((byte)(255 * (1 - (t - _holdMs) / (double)FadeMs)));
    }

    private void Push(int alpha)
    {
        if (_bmp == null || !IsHandleCreated) return;
        IntPtr screenDc = GetDC(IntPtr.Zero), memDc = CreateCompatibleDC(screenDc), hBmp = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            hBmp = _bmp.GetHbitmap(Color.FromArgb(0));
            old = SelectObject(memDc, hBmp);
            var size = new SIZE { cx = _bmp.Width, cy = _bmp.Height };
            var src = new POINT();
            var dst = new POINT { x = _pos.X, y = _pos.Y };
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = (byte)Math.Clamp(alpha, 0, 255), AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
        }
        finally
        {
            if (old != IntPtr.Zero) SelectObject(memDc, old);
            if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = Math.Max(2, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _bmp?.Dispose(); }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
}

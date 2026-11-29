using System.Drawing.Drawing2D;

namespace Svitac;

/// <summary>
/// Pločica jedne tipke s makroom na stranici Makroi (G1–G5 tipkovnice ili tipka miša):
/// velika oznaka tipke u boji naglaska, ispod naziv makroa i (po želji) kratka napomena.
/// </summary>
internal sealed class MacroChip : Control
{
    private bool _hover;
    private string _key = "", _desc = "", _note = "";
    private bool _selected, _empty, _warn;

    public MacroChip(string key)
    {
        _key = key;
        AccessibleName = key;
        AccessibleRole = AccessibleRole.RadioButton;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        Margin = new Padding(0, 0, 8, 8);
    }

    public string Key { get => _key; set { if (_key == value) return; _key = value; AccessibleName = value; Invalidate(); } }
    public string Desc { get => _desc; set { if (_desc == value) return; _desc = value ?? ""; Invalidate(); } }
    /// <summary>Kratka napomena u dnu pločice (npr. „nije dodijeljeno“).</summary>
    public string Note { get => _note; set { if (_note == value) return; _note = value ?? ""; Invalidate(); } }
    public bool Selected { get => _selected; set { if (_selected == value) return; _selected = value; Invalidate(); } }
    /// <summary>Makro je prazan: oznaka je prigušena.</summary>
    public bool Empty { get => _empty; set { if (_empty == value) return; _empty = value; Invalidate(); } }
    /// <summary>Napomena u boji upozorenja (tipka miša još nema radnju makroa).</summary>
    public bool Warn { get => _warn; set { if (_warn == value) return; _warn = value; Invalidate(); } }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.SmallShape(r, 8);
        using (var b = new SolidBrush(_hover && !_selected ? Theme.Hover : Theme.ControlBg)) g.FillPath(b, path);
        if (_selected)
        {
            using var lb = new LinearGradientBrush(r, Color.FromArgb(70, Theme.Accent), Color.FromArgb(8, Theme.Accent), 90f);
            g.FillPath(lb, path);
        }
        using (var p = new Pen(_selected || Focused ? Theme.Accent : Theme.BorderSoft, _selected ? 1.6f : 1f)) g.DrawPath(p, path);
        if (_selected && Theme.Hud)
            using (var gp = new Pen(Theme.Accent, 3)) g.DrawLine(gp, r.Left + 10, r.Bottom - 1.5f, r.Right - 10, r.Bottom - 1.5f);

        int pad = Math.Max(6, Width / 14);
        int lineH = Height / 3;
        using (var kf = Theme.Heading(Height > 70 ? 14f : 12f))
            TextRenderer.DrawText(g, _key, kf, new Rectangle(pad, 2, Width - 2 * pad, lineH + 6),
                _empty && !_selected ? Theme.Muted : Theme.Accent, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        using (var df = Theme.UiFont(9f))
            TextRenderer.DrawText(g, _desc, df, new Rectangle(pad, lineH + 8, Width - 2 * pad, lineH), _selected ? Theme.Text : Theme.TextSoft,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        if (_note.Length > 0)
            using (var nf = Theme.Mono(7f))
                TextRenderer.DrawText(g, _note, nf, new Rectangle(pad, Height - lineH + 2, Width - 2 * pad, lineH - 6), _warn ? Theme.Warn : Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

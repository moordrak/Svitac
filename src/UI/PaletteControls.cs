using System.Drawing.Drawing2D;

namespace Svitac;

/// <summary>Pločica palete: gradijent, osam polja boja i naziv.</summary>
internal sealed class PaletteTile : Control
{
    private bool _hover;
    private readonly Color[] _colors;
    public bool Selected { get; set; }
    public string PaletteId { get; }

    public PaletteTile(string id, string name, IEnumerable<string> colors)
    {
        PaletteId = id;
        Text = name;
        AccessibleName = name;
        _colors = colors.Select(h => ColorUtil.Parse(h, Color.Black)).ToArray();
        if (_colors.Length == 0) _colors = new[] { Theme.Border };
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(124, 60);
        Margin = new Padding(3);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.ClearBehind(this, g, Theme.Surface);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        g.SmoothingMode = Theme.Hud ? SmoothingMode.None : SmoothingMode.AntiAlias;
        using (var shape = Theme.Hud ? new GraphicsPath() : Theme.SmallShape(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 0))
        {
            if (Theme.Hud) shape.AddRectangle(r);
            using (var bg = new SolidBrush(_hover && !Selected ? Theme.Hover : Theme.ControlBg)) g.FillPath(bg, shape);
            if (Selected)
            {
                using var lb = new LinearGradientBrush(r, Color.FromArgb(Theme.Light ? 40 : 60, Theme.Accent), Color.FromArgb(8, Theme.Accent), 90f);
                g.FillPath(lb, shape);
            }
            using (var p = new Pen(Selected || Focused ? Theme.Accent : _hover ? Theme.Border : Theme.BorderSoft)) g.DrawPath(p, shape);
        }
        g.SmoothingMode = SmoothingMode.None;

        int pad = LogicalToDeviceUnits(8);
        int w = Width - 2 * pad;
        // gradijent kroz sve boje
        var bar = new Rectangle(pad, pad, Math.Max(2, w), LogicalToDeviceUnits(10));
        if (_colors.Length == 1)
        {
            using var b = new SolidBrush(_colors[0]);
            g.FillRectangle(b, bar);
        }
        else
        {
            using var lg = new LinearGradientBrush(new Rectangle(bar.X - 1, bar.Y, bar.Width + 2, bar.Height), Color.Black, Color.Black, 0f);
            var blend = new ColorBlend(_colors.Length)
            {
                Colors = _colors,
                Positions = Enumerable.Range(0, _colors.Length).Select(i => i / (float)(_colors.Length - 1)).ToArray()
            };
            lg.InterpolationColors = blend;
            g.FillRectangle(lg, bar);
        }
        // polja boja
        int sy = bar.Bottom + LogicalToDeviceUnits(4), sh = LogicalToDeviceUnits(7);
        float cw = w / (float)_colors.Length;
        for (int i = 0; i < _colors.Length; i++)
        {
            using var b = new SolidBrush(_colors[i]);
            g.FillRectangle(b, pad + i * cw, sy, Math.Max(1, cw - 2), sh);
        }
        using var f = Theme.UiFont(9.5f, Selected ? FontStyle.Bold : FontStyle.Regular);
        int ty = sy + sh + LogicalToDeviceUnits(2);
        TextRenderer.DrawText(g, Text, f, new Rectangle(pad - 1, ty, Width - pad - 4, Height - ty - 2), Selected ? Theme.Text : Theme.TextSoft,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Gumb kategorije (čip) s odrezanim kutom.</summary>
internal sealed class PaletteChip : Control
{
    private bool _hover;
    public bool Selected { get; set; }
    public string Key { get; }

    public PaletteChip(string key, string text)
    {
        Key = key;
        Text = text;
        AccessibleName = text;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Margin = new Padding(3);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.RadioButton;
        Font = Theme.UiFont(9.5f);
        Fit();
    }

    private void Fit() => Size = new Size(TextRenderer.MeasureText(Text ?? "", Font).Width + 24, Math.Max(28, Font.Height + 10));

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Fit();
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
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
        using var path = Theme.TopNav ? Theme.Rounded(r, r.Height / 2f) : Theme.SmallShape(r, LogicalToDeviceUnits(6));
        using (var b = new SolidBrush(Selected ? Theme.Accent : _hover ? Theme.Hover : Theme.ControlBg)) g.FillPath(b, path);
        using (var p = new Pen(Selected || Focused ? Theme.Accent : _hover ? Theme.Border : Theme.BorderSoft)) g.DrawPath(p, path);
        g.SmoothingMode = SmoothingMode.None;
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), Selected ? Theme.AccentInk : Theme.TextSoft,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

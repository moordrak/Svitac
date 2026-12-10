using System.Drawing.Drawing2D;

namespace Svitac;

/// <summary>
/// Dijalog „Sekcije trake“: WLED traka koja nije položena u ravnoj liniji nego u pravokutnik (npr. oko stola)
/// dijeli se u sekcije redom duž trake. Svaka sekcija leži uz jednu stranu (ili se preskače) i ima svoj smjer.
/// Pregled crta pravokutnik, a „Prikaži sekcije na traci“ ih boji i na stvarnoj traci.
/// </summary>
internal sealed class WledSectionsDialog : DarkDialog
{
    private static readonly Color[] SectionColors =
    {
        Color.FromArgb(255, 60, 60), Color.FromArgb(60, 220, 90), Color.FromArgb(60, 140, 255), Color.FromArgb(255, 200, 40),
        Color.FromArgb(220, 80, 255), Color.FromArgb(40, 230, 230), Color.FromArgb(255, 130, 40), Color.FromArgb(255, 110, 180)
    };

    private readonly WledManager _w;
    private readonly WledDevice _d;
    private readonly int _leds;
    private readonly List<WledSection> _sections;
    private readonly FlowLayoutPanel _rows;
    private readonly Label _summary;
    private readonly Panel _preview;
    private readonly CheckBox _testChk;
    private readonly ComboBox _startSide, _startDir;
    private bool _loading;

    public List<WledSection> Result { get; private set; }

    private static string SideName(string side) => side switch
    {
        "top" => L.T("Gore"),
        "right" => L.T("Desno"),
        "bottom" => L.T("Dolje"),
        "left" => L.T("Lijevo"),
        _ => L.T("Preskoči (ne svijetli)")
    };

    /// <summary>Smjer u riječima: indeks 0 = u smjeru kazaljke na satu, 1 = suprotno.</summary>
    private static string[] DirNames(string side) => side switch
    {
        "top" => new[] { L.T("→ slijeva nadesno"), L.T("← zdesna nalijevo") },
        "right" => new[] { L.T("↓ odozgo prema dolje"), L.T("↑ odozdo prema gore") },
        "bottom" => new[] { L.T("← zdesna nalijevo"), L.T("→ slijeva nadesno") },
        "left" => new[] { L.T("↑ odozdo prema gore"), L.T("↓ odozgo prema dolje") },
        _ => new[] { "—", "—" }
    };

    public WledSectionsDialog(WledManager w, WledDevice d)
    {
        _w = w;
        _d = d;
        _leds = Math.Max(1, d.LedCount);
        _sections = (d.Config.Sections ?? new()).Where(s => s != null).Select(s => s.Clone()).ToList();
        if (_sections.Count == 0) _sections.AddRange(FourSides("top", false));

        Text = L.F("Sekcije trake – {0}", d.DisplayName);
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(900, 600);
        MinimumSize = new Size(760, 520);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(10) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 520));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var intro = new Label
        {
            AutoSize = true, MaximumSize = new Size(860, 0), Margin = new Padding(3, 3, 3, 10),
            Text = L.F("Traka ima {0} LED-ica. Upiši sekcije redom kako idu duž trake, od prve LED-ice (one uz kontroler): uz koju stranu stola leži, koliko LED-ica ima i u kojem smjeru ide. LED-ice koje ne treba paliti (kabel, kut, iza noge stola) stavi u sekciju „Preskoči“.", d.LedCount)
        };
        root.Controls.Add(intro, 0, 0);
        root.SetColumnSpan(intro, 2);

        // lijevo: brzo popunjavanje, sekcije, dodaj
        var left = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Margin = new Padding(0) };
        var quick = Ui.Flow();
        quick.Controls.Add(new Label { AutoSize = true, Margin = new Padding(3, 8, 6, 3), Text = L.T("Brzo: traka počinje") });
        _startSide = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90, Margin = new Padding(3, 4, 6, 3) };
        foreach (var s in new[] { "top", "right", "bottom", "left" }) _startSide.Items.Add(SideName(s));
        _startSide.SelectedIndex = 0;
        _startDir = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 4, 6, 3) };
        _startDir.Items.AddRange(new object[] { L.T("u smjeru kazaljke na satu"), L.T("suprotno od kazaljke") });
        _startDir.SelectedIndex = 0;
        quick.Controls.Add(_startSide);
        quick.Controls.Add(_startDir);
        quick.Controls.Add(Ui.Btn(L.T("Popuni 4 strane"), (_, _) =>
        {
            string side = new[] { "top", "right", "bottom", "left" }[Math.Max(0, _startSide.SelectedIndex)];
            _sections.Clear();
            _sections.AddRange(FourSides(side, _startDir.SelectedIndex == 1));
            RebuildRows();
        }, 140));
        left.Controls.Add(quick);

        _rows = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 6, 0, 0) };
        left.Controls.Add(_rows);
        var addRow = Ui.Flow();
        addRow.Controls.Add(Ui.Btn(L.T("Dodaj sekciju"), (_, _) =>
        {
            int rest = _leds - _sections.Sum(s => Math.Max(0, s.Count));
            string next = _sections.Count > 0 ? Next(_sections[^1].Side, _sections[^1].Reverse) : "top";
            _sections.Add(new WledSection { Side = next, Count = Math.Max(1, rest), Reverse = _sections.Count > 0 && _sections[^1].Reverse });
            RebuildRows();
        }, 150));
        left.Controls.Add(addRow);
        root.Controls.Add(left, 0, 1);

        // desno: pregled i provjera na traci
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Margin = new Padding(8, 0, 0, 0) };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _preview = new DoubleBufferedPanel { Dock = DockStyle.Fill, MinimumSize = new Size(200, 180) };
        _preview.Paint += PaintPreview;
        _preview.Resize += (_, _) => _preview.Invalidate();
        right.Controls.Add(_preview, 0, 0);
        _summary = new Label { AutoSize = true, MaximumSize = new Size(340, 0), Margin = new Padding(3, 6, 3, 3) };
        right.Controls.Add(_summary, 0, 1);
        _testChk = new CheckBox
        {
            AutoSize = true, Margin = new Padding(3, 8, 3, 3), Enabled = d.Online,
            Text = L.T("Prikaži sekcije na traci (svaka u svojoj boji, prva LED-ica sekcije bijela)")
        };
        _testChk.MaximumSize = new Size(340, 0);
        _testChk.CheckedChanged += (_, _) => SendTest();
        right.Controls.Add(_testChk, 0, 2);
        root.Controls.Add(right, 1, 1);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        var cancel = new Button { Text = L.T("Odustani"), DialogResult = DialogResult.Cancel, Width = 100, Height = 28 };
        var ok = new Button { Text = L.T("Spremi"), Width = 100, Height = 28, Tag = "primary" };
        ok.Click += (_, _) =>
        {
            Result = _sections.Where(s => s.Count > 0).Select(s => s.Clone()).ToList();
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons, 0, 2);
        root.SetColumnSpan(buttons, 2);
        AcceptButton = ok;
        CancelButton = cancel;

        RebuildRows();
        FormClosed += (_, _) => _w.ShowTest(_d, null);
    }

    /// <summary>Sljedeća strana u smjeru obilaska.</summary>
    private static string Next(string side, bool ccw)
    {
        string[] order = { "top", "right", "bottom", "left" };
        int i = Array.IndexOf(order, side);
        if (i < 0) return "top";
        return order[(i + (ccw ? 3 : 1)) % 4];
    }

    /// <summary>Četiri strane redom od zadane, dulje strane (gore, dolje) otprilike dvaput dulje od kraćih.</summary>
    private List<WledSection> FourSides(string start, bool ccw)
    {
        int n = _leds;
        int longSide = (int)Math.Round(n / 3.0), shortTotal = n - 2 * longSide;
        int s1 = shortTotal / 2, s2 = shortTotal - s1;
        var list = new List<WledSection>();
        string side = start;
        bool firstShort = true;
        for (int i = 0; i < 4; i++)
        {
            int count = side is "top" or "bottom" ? longSide : (firstShort ? s1 : s2);
            if (side is "left" or "right") firstShort = false;
            list.Add(new WledSection { Side = side, Count = Math.Max(1, count), Reverse = ccw });
            side = Next(side, ccw);
        }
        return list;
    }

    // ================================================================= retci sekcija

    private void RebuildRows()
    {
        _loading = true;
        _rows.SuspendLayout();
        foreach (Control c in _rows.Controls) c.Dispose();
        _rows.Controls.Clear();
        for (int i = 0; i < _sections.Count; i++) _rows.Controls.Add(Row(i));
        Theme.Apply(_rows);
        _rows.ResumeLayout();
        _loading = false;
        UpdateInfo();
    }

    private Control Row(int index)
    {
        var s = _sections[index];
        var row = Ui.Flow();
        row.WrapContents = false;
        var color = new Panel { Width = 14, Height = 14, Margin = new Padding(3, 10, 6, 3), BackColor = s.Side == "skip" ? Color.FromArgb(60, 60, 60) : SectionColors[index % SectionColors.Length] };
        row.Controls.Add(color);
        row.Controls.Add(new Label { AutoSize = true, Margin = new Padding(0, 9, 6, 3), Text = $"{index + 1}.", MinimumSize = new Size(22, 0) });
        var side = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Margin = new Padding(3, 5, 6, 3) };
        foreach (var name in WledRectPlan.Sides) side.Items.Add(SideName(name));
        side.SelectedIndex = Math.Max(0, Array.IndexOf(WledRectPlan.Sides, s.Side));
        var count = new NumericUpDown { Minimum = 1, Maximum = 4096, Width = 70, Margin = new Padding(3, 6, 6, 3), Value = Math.Clamp(s.Count, 1, 4096) };
        var dir = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 5, 6, 3) };
        void FillDir()
        {
            dir.Items.Clear();
            dir.Items.AddRange(DirNames(s.Side).Cast<object>().ToArray());
            dir.SelectedIndex = s.Reverse ? 1 : 0;
            dir.Enabled = s.Side != "skip";
        }
        FillDir();
        var range = new Label { AutoSize = true, Margin = new Padding(3, 9, 6, 3), ForeColor = Theme.TextSoft, MinimumSize = new Size(80, 0) };
        range.Tag = "range";
        var del = Ui.Btn("✕", (_, _) => { _sections.RemoveAt(index); RebuildRows(); }, 32);
        del.Margin = new Padding(3, 4, 3, 3);

        side.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            s.Side = WledRectPlan.Sides[Math.Max(0, side.SelectedIndex)];
            _loading = true;
            FillDir();
            _loading = false;
            color.BackColor = s.Side == "skip" ? Color.FromArgb(60, 60, 60) : SectionColors[index % SectionColors.Length];
            UpdateInfo();
        };
        count.ValueChanged += (_, _) => { if (!_loading) { s.Count = (int)count.Value; UpdateInfo(); } };
        dir.SelectedIndexChanged += (_, _) => { if (!_loading) { s.Reverse = dir.SelectedIndex == 1; UpdateInfo(); } };

        row.Controls.AddRange(new Control[] { side, count, dir, range, del });
        return row;
    }

    private void UpdateInfo()
    {
        // rasponi LED-ica u retcima
        int start = 0;
        for (int i = 0; i < _rows.Controls.Count && i < _sections.Count; i++)
        {
            int n = Math.Max(0, _sections[i].Count);
            var lbl = _rows.Controls[i].Controls.OfType<Label>().FirstOrDefault(l => (l.Tag as string) == "range");
            if (lbl != null)
            {
                int a = start + 1, b = start + n;
                lbl.Text = a > _leds ? L.T("izvan trake") : $"{a}–{Math.Min(b, _leds)}";
                lbl.ForeColor = b > _leds ? Theme.Warn : Theme.TextSoft;
            }
            start += n;
        }
        int sum = _sections.Sum(s => Math.Max(0, s.Count));
        _summary.Text = sum == _leds ? L.F("Sekcije pokrivaju svih {0} LED-ica.", _leds)
            : sum < _leds ? L.F("Sekcije pokrivaju {0} od {1} LED-ica. Ostatak trake ({2}) neće svijetliti.", sum, _leds, _leds - sum)
            : L.F("Sekcije imaju {0} LED-ica, a traka {1}. Višak ({2}) se zanemaruje.", sum, _leds, sum - _leds);
        _summary.ForeColor = sum == _leds ? Theme.Good : Theme.Warn;
        _preview.Invalidate();
        SendTest();
    }

    // ================================================================= provjera na traci

    private void SendTest()
    {
        if (!_testChk.Checked || !_d.Online) { _w.ShowTest(_d, null); return; }
        var rgb = new byte[_d.LedCount * 3];
        int start = 0;
        for (int i = 0; i < _sections.Count; i++)
        {
            var s = _sections[i];
            int n = Math.Max(0, s.Count);
            if (s.Side != "skip")
            {
                var c = SectionColors[i % SectionColors.Length];
                for (int k = 0; k < n; k++)
                {
                    int led = start + k;
                    if (led >= _d.LedCount) break;
                    var col = k == 0 ? Color.White : c;
                    rgb[led * 3] = col.R;
                    rgb[led * 3 + 1] = col.G;
                    rgb[led * 3 + 2] = col.B;
                }
            }
            start += n;
        }
        _w.ShowTest(_d, rgb);
    }

    // ================================================================= pregled

    private void PaintPreview(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Surface);
        var plan = WledRectPlan.Build(_sections, _leds, _leds);   // jedna zona po LED-ici
        if (plan.Zones == 0) return;
        var area = RectangleF.Inflate(_preview.ClientRectangle, -30, -30);
        if (area.Width < 20 || area.Height < 20) return;
        float u = (float)Math.Min(area.Width / plan.W, area.Height / plan.H);
        float w = (float)plan.W * u, h = (float)plan.H * u;
        float ox = area.X + (area.Width - w) / 2, oy = area.Y + (area.Height - h) / 2;
        var table = new RectangleF(ox, oy, w, h);

        using (var tb = new SolidBrush(Color.FromArgb(Theme.Light ? 30 : 60, Theme.Muted))) g.FillRectangle(tb, RectangleF.Inflate(table, -6, -6));
        using (var tp = new Pen(Theme.Border, 1)) g.DrawRectangle(tp, table.X, table.Y, table.Width, table.Height);
        using (var font = new Font(Font.FontFamily, 8.5f))
        using (var tx = new SolidBrush(Theme.TextSoft))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(L.T("stol"), font, tx, table, sf);

        float dot = Math.Clamp(u * 0.75f, 3f, 10f);
        int secIndex = -1;
        foreach (var s in plan.Sections)
        {
            secIndex++;
            if (!s.Lit) continue;
            var col = SectionColors[secIndex % SectionColors.Length];
            using var b = new SolidBrush(col);
            for (int k = 0; k < s.Count; k++)
            {
                var (px, py) = plan.Point(s.Side, s.Along(k));
                float x = ox + (float)px * u, y = oy + (float)py * u;
                g.FillEllipse(b, x - dot / 2, y - dot / 2, dot, dot);
                if (k == 0)
                {
                    using var ring = new Pen(Theme.Text, 2);
                    g.DrawEllipse(ring, x - dot, y - dot, dot * 2, dot * 2);
                }
            }
            // strelica smjera na sredini sekcije
            if (s.Count >= 2)
            {
                var (ax, ay) = plan.Point(s.Side, s.Along(s.Count * 0.5 - 0.6));
                var (bx, by) = plan.Point(s.Side, s.Along(s.Count * 0.5 + 0.6));
                var a = new PointF(ox + (float)ax * u, oy + (float)ay * u);
                var bpt = new PointF(ox + (float)bx * u, oy + (float)by * u);
                // pomak prema van, da strelica ne prekrije LED-ice
                (float nx, float ny) = s.Side switch { "top" => (0f, -1f), "right" => (1f, 0f), "bottom" => (0f, 1f), _ => (-1f, 0f) };
                float off = dot + 9;
                a = new PointF(a.X + nx * off, a.Y + ny * off);
                bpt = new PointF(bpt.X + nx * off, bpt.Y + ny * off);
                float len = Math.Max(14, Math.Abs(bpt.X - a.X) + Math.Abs(bpt.Y - a.Y));
                var dirv = new PointF((bpt.X - a.X), (bpt.Y - a.Y));
                float dl = (float)Math.Sqrt(dirv.X * dirv.X + dirv.Y * dirv.Y);
                if (dl > 0.01f)
                {
                    var mid = new PointF((a.X + bpt.X) / 2, (a.Y + bpt.Y) / 2);
                    var a2 = new PointF(mid.X - dirv.X / dl * len / 2, mid.Y - dirv.Y / dl * len / 2);
                    var b2 = new PointF(mid.X + dirv.X / dl * len / 2, mid.Y + dirv.Y / dl * len / 2);
                    using var ap = new Pen(col, 2) { CustomEndCap = new AdjustableArrowCap(4, 4) };
                    g.DrawLine(ap, a2, b2);
                }
            }
        }
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    }
}

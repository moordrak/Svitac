using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace Svitac;

/// <summary>
/// Stranica „Ventilatori“: okretaji i snaga svakog ventilatora na matičnoj ploči i glavne temperature.
/// Ova verzija samo čita (ventilatorima upravlja BIOS); upravljanje dolazi kad se iz loga potvrdi raspored kanala.
/// </summary>
internal sealed class FansPage : Panel
{
    private readonly AppController _c;
    private bool _demo;
    private FanSnapshot _snap;

    private TeleBox _tCpu, _tGpu, _tCount;
    private Button _enableBtn, _disableBtn, _adminBtn, _reportBtn;
    private Label _status, _chip, _emptyNote;
    private FlowLayoutPanel _fanRow, _tempRow;
    private Control _fanCard, _tempCard;
    private readonly List<FanCard> _cards = new();
    private readonly Dictionary<string, TeleBox> _tempBoxes = new();
    private string _tempKey = "";

    private readonly System.Windows.Forms.Timer _spin = new() { Interval = 40 };

    // pojedinačne jezgre i „udaljenost do TjMax“ samo zatrpaju popis; prikazujemo zbirne vrijednosti
    private static readonly Regex Noise = new(@"(#\d+|Distance to TjMax)", RegexOptions.IgnoreCase);

    public FansPage(AppController c)
    {
        _c = c;
        BackColor = Theme.Ground;
        Build();
        _c.FansUpdated += Refresh;
        _c.StateChanged += Refresh;
        _spin.Tick += (_, _) =>
        {
            if (!Visible) return;
            foreach (var card in _cards) card.Step();
        };
        _spin.Start();
        Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _c.FansUpdated -= Refresh;
            _c.StateChanged -= Refresh;
            _spin.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>Za snimke zaslona: primjer s ploče B760M Pro RS.</summary>
    public void ShowDemo()
    {
        _demo = true;
        for (int i = 0; i < 30; i++) Refresh();   // nekoliko očitanja, da krivulje u poljima nisu prazne
    }

    private void Build()
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Theme.Ground, Padding = new Padding(0, 0, 0, 8) };
        _tCpu = new TeleBox("CPU", 104) { Spark = true, SparkMax = 100, Template = "100 °C" };
        _tGpu = new TeleBox("GPU", 104) { Spark = true, SparkMax = 100, Template = "100 °C" };
        _tCount = new TeleBox(L.T("Ventilatori"), 96) { Template = "0 / 0" };
        foreach (var t in new[] { _tCpu, _tGpu, _tCount }) { t.Fit(); top.Controls.Add(t); }

        _enableBtn = Ui.Btn(L.T("Uključi ventilatore"), (_, _) => SetEnabled(true), 190);
        _enableBtn.Tag = "primary";
        _enableBtn.Margin = new Padding(16, 4, 3, 3);
        _adminBtn = Ui.Btn(L.T("Ponovno pokreni kao administrator"), (_, _) =>
        {
            if (PawnIoHost.RestartElevated()) { if (TrayContext.Current != null) TrayContext.Current.RequestExit(); else Application.Exit(); }
        }, 260);
        _adminBtn.Tag = "primary";
        _adminBtn.Margin = new Padding(16, 4, 3, 3);
        _reportBtn = Ui.Btn(L.T("Otvori izvještaj"), (_, _) => OpenReport(), 160);
        _reportBtn.Margin = new Padding(16, 4, 3, 3);
        _disableBtn = Ui.Btn(L.T("Isključi"), (_, _) => SetEnabled(false), 110);
        _disableBtn.Margin = new Padding(6, 4, 3, 3);
        _status = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(14, 12, 3, 3), ForeColor = SystemColors.GrayText };
        top.Controls.AddRange(new Control[] { _enableBtn, _adminBtn, _reportBtn, _disableBtn, _status });

        var flow = Ui.Flow(FlowDirection.TopDown);
        flow.BackColor = Theme.Ground;

        _chip = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 2, 3, 6) };
        _fanRow = Ui.Flow(FlowDirection.LeftToRight);
        _fanRow.MaximumSize = new Size(1500, 0);
        var fanBody = Ui.Flow(FlowDirection.TopDown);
        fanBody.Controls.Add(_chip);
        fanBody.Controls.Add(_fanRow);
        _fanCard = Ui.Group(L.T("Ventilatori na ploči"), fanBody);

        _tempRow = Ui.Flow(FlowDirection.LeftToRight);
        _tempRow.MaximumSize = new Size(1500, 0);
        _tempCard = Ui.Group(L.T("Temperature"), _tempRow);

        _emptyNote = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Theme.TextSoft, Margin = new Padding(3, 4, 3, 12),
            Text = L.T("SVITAC može očitati ventilatore spojene na matičnu ploču i temperature procesora, ploče i grafičke kartice. Za to koristi biblioteku LibreHardwareMonitor i drajver PawnIO (isti koji služi za RGB na memoriji), pa program mora raditi kao administrator.")
        };
        var note = new Label
        {
            AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 10, 3, 3),
            Text = L.T("Ova verzija samo čita: ventilatorima i dalje upravlja BIOS i SVITAC ništa ne upisuje u čip. Pri prvom očitanju u log.txt se zapišu svi kanali, a „Otvori izvještaj“ pokazuje puni izvještaj. Pošalji ga, pa iz njega slijede krivulje i profili ventilatora.")
        };

        flow.Controls.Add(_emptyNote);
        flow.Controls.Add(_fanCard);
        flow.Controls.Add(_tempCard);
        flow.Controls.Add(note);

        Resize += (_, _) =>
        {
            var max = new Size(Math.Max(300, ClientSize.Width - 80), 0);
            _fanRow.MaximumSize = max;
            _tempRow.MaximumSize = max;
        };
        var host = HudScrollHost.Wrap(flow);
        host.Dock = DockStyle.Fill;
        Controls.Add(host);
        Controls.Add(top);
    }

    private void SetEnabled(bool on)
    {
        _demo = false;
        _c.Settings.FansEnabled = on;
        _c.FansSettingsChanged();
        Refresh();
    }

    private static void OpenReport()
    {
        try
        {
            string path = File.Exists(FanMonitor.ReportPath) ? FanMonitor.ReportPath : Log.FilePath;
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Write("Ventilatori: izvještaj se ne može otvoriti: " + ex.Message); }
    }

    public new void Refresh()
    {
        if (IsDisposed) return;
        bool enabled = _c.Settings.FansEnabled || _demo;
        bool elevated = PawnIoHost.IsElevated || _demo;
        _snap = _demo ? Jitter(_snap) : _c.Fans.Snapshot;
        bool ready = enabled && elevated && _snap != null;

        _enableBtn.Visible = !enabled;
        _adminBtn.Visible = enabled && !elevated;
        _reportBtn.Visible = ready && !_demo;
        _disableBtn.Visible = enabled && !_demo;
        _status.Text = _demo ? "" : _c.FansStatus;
        _emptyNote.Visible = !ready;
        _fanCard.Visible = ready;
        _tempCard.Visible = ready && _snap.Temps.Count > 0;

        if (!ready)
        {
            _tCpu.Set("—");
            _tGpu.Set("—");
            _tCount.Set("—");
            return;
        }

        _tCpu.Set(_snap.CpuTemp is float ct ? $"{ct:0} °C" : "—", _snap.CpuTemp);
        _tCpu.ValueColor = TempColor(_snap.CpuTemp);
        _tGpu.Set(_snap.GpuTemp is float gt ? $"{gt:0} °C" : "—", _snap.GpuTemp);
        _tGpu.ValueColor = TempColor(_snap.GpuTemp);
        int spinning = _snap.Fans.Count(f => f.Rpm > 0);
        _tCount.Set($"{spinning} / {_snap.Fans.Count}");
        _chip.Text = string.Join(" · ", new[] { _snap.Board, _snap.Chip }.Where(x => !string.IsNullOrEmpty(x)));

        // kartice ventilatora: broj se mijenja rijetko (samo pri prvom očitanju)
        if (_cards.Count != _snap.Fans.Count)
        {
            _fanRow.SuspendLayout();
            foreach (var old in _cards) old.Dispose();
            _cards.Clear();
            _fanRow.Controls.Clear();
            foreach (var _ in _snap.Fans)
            {
                var card = new FanCard();
                _cards.Add(card);
                _fanRow.Controls.Add(card);
            }
            _fanRow.ResumeLayout();
        }
        for (int i = 0; i < _cards.Count; i++) _cards[i].SetReading(_snap.Fans[i]);

        var temps = _snap.Temps.Where(t => !Noise.IsMatch(t.Name)).Take(16).ToList();
        string key = string.Join("|", temps.Select(t => t.Group + t.Name));
        if (key != _tempKey)
        {
            _tempKey = key;
            _tempRow.SuspendLayout();
            foreach (Control old in _tempRow.Controls.Cast<Control>().ToList()) old.Dispose();
            _tempRow.Controls.Clear();
            _tempBoxes.Clear();
            foreach (var t in temps)
            {
                var box = new TeleBox($"{t.Group} · {t.Name}", 120) { Spark = true, SparkMax = 100, Template = "100 °C" };
                box.Margin = new Padding(0, 0, 6, 6);
                _tempBoxes[t.Group + t.Name] = box;
                _tempRow.Controls.Add(box);
            }
            _tempRow.ResumeLayout();
        }
        foreach (var t in temps)
            if (_tempBoxes.TryGetValue(t.Group + t.Name, out var box))
            {
                box.Set($"{t.Value:0} °C", t.Value);
                box.ValueColor = TempColor(t.Value);
            }
    }

    private static Color TempColor(float? t) =>
        t is not float v ? Theme.Text : v >= 85 ? Theme.Danger : v >= 70 ? Theme.Warn : Theme.Text;

    /// <summary>Za snimke: male promjene da krivulje u poljima nisu ravne.</summary>
    private static FanSnapshot Jitter(FanSnapshot s)
    {
        var rnd = new Random();
        var n = FanMonitor.Demo();
        n.CpuTemp = Math.Clamp((s?.CpuTemp ?? 47) + rnd.Next(-2, 3), 40, 58);
        n.GpuTemp = Math.Clamp((s?.GpuTemp ?? 41) + rnd.Next(-1, 2), 36, 50);
        foreach (var t in n.Temps) t.Value += rnd.Next(-2, 3);
        return n;
    }
}

/// <summary>Kartica jednog ventilatora: rotor koji se vrti prema okretajima, broj okretaja i trenutna snaga.</summary>
internal sealed class FanCard : Control
{
    private FanReading _r = new();
    private float _angle;

    public FanCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(250, 112);
        Margin = new Padding(0, 0, 10, 10);
    }

    public void SetReading(FanReading r)
    {
        _r = r ?? new FanReading();
        Invalidate();
    }

    /// <summary>Pomak rotora (poziva se svakih 40 ms). Brzina je prikazna, ne stvarna.</summary>
    public void Step()
    {
        float rpm = _r.Rpm ?? 0;
        if (rpm <= 0) return;
        _angle = (_angle + Math.Clamp(rpm / 100f, 2f, 40f)) % 360f;
        Invalidate(new Rectangle(0, 0, 96, Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        bool on = (_r.Rpm ?? 0) > 0;
        using (var b = new SolidBrush(Theme.ControlBg)) g.FillRectangle(b, r);
        using (var p = new Pen(on ? Theme.Border : Theme.BorderSoft)) g.DrawRectangle(p, r);

        // rotor
        var c = new PointF(48, Height / 2f);
        float rad = 34;
        var tone = on ? Theme.Accent : Theme.Muted;
        using (var ring = new Pen(Color.FromArgb(on ? 120 : 60, tone), 1.5f)) g.DrawEllipse(ring, c.X - rad, c.Y - rad, rad * 2, rad * 2);
        var state = g.Save();
        g.TranslateTransform(c.X, c.Y);
        g.RotateTransform(_angle);
        using (var blade = new SolidBrush(Color.FromArgb(on ? 200 : 90, tone)))
        {
            for (int i = 0; i < 5; i++)
            {
                using var path = new GraphicsPath();
                path.AddBezier(0, -6, 10, -14, 26, -18, 29, -8);
                path.AddBezier(29, -8, 24, -2, 12, 2, 0, 6);
                path.CloseFigure();
                g.FillPath(blade, path);
                g.RotateTransform(72);
            }
        }
        g.Restore(state);
        using (var hub = new SolidBrush(Theme.Surface)) g.FillEllipse(hub, c.X - 8, c.Y - 8, 16, 16);
        using (var hp = new Pen(Color.FromArgb(on ? 200 : 90, tone), 1.5f)) g.DrawEllipse(hp, c.X - 8, c.Y - 8, 16, 16);

        // tekst
        int x = 96, w = Width - x - 10;
        using var nameFont = Theme.UiFont(9f);
        using var valueFont = Theme.Mono(17f);
        using var smallFont = Theme.Mono(7.5f);
        const TextFormatFlags F = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;
        TextRenderer.DrawText(g, _r.Name, nameFont, new Rectangle(x, 10, w, 18), Theme.TextSoft, F);
        string rpm = _r.Rpm is float v ? $"{v:0}" : "—";
        var vs = TextRenderer.MeasureText(g, rpm, valueFont, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, rpm, valueFont, new Rectangle(x, 30, w, vs.Height), on ? Theme.Text : Theme.Muted, F);
        TextRenderer.DrawText(g, on ? L.T("o/min") : L.T("stoji ili nije spojen"), smallFont,
            new Rectangle(x + (on ? vs.Width + 6 : 0), on ? 30 + vs.Height - 16 : 30 + vs.Height + 2, w, 14), Theme.Muted, F);
        if (!on) return;

        // snaga (PWM)
        if (_r.Percent is float pct)
        {
            int by = Height - 24;
            TextRenderer.DrawText(g, L.T("SNAGA") + $" {pct:0} %", smallFont, new Rectangle(x, by - 2, w, 14), Theme.Muted, F);
            var bar = new Rectangle(x, by + 13, w, 4);
            using (var bg = new SolidBrush(Theme.Input)) g.FillRectangle(bg, bar);
            using (var fg = new SolidBrush(Theme.Accent)) g.FillRectangle(fg, bar.X, bar.Y, (int)(bar.Width * Math.Clamp(pct / 100f, 0, 1)), bar.Height);
        }
    }
}

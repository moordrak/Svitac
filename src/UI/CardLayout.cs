namespace Svitac;

/// <summary>
/// Širine pločica (Card) u stupcu ili retku:
/// - u svim temama pločice jedna ispod druge imaju istu širinu (širinu najšire);
/// - u Auroři se pločice rašire na cijelu širinu stranice, pa su centrirane s jednakim slobodnim prostorom
///   lijevo i desno; pločice u retku (Osvjetljenje) ravnomjerno dijele širinu retka.
/// </summary>
internal static class CardLayout
{
    private static readonly HashSet<Control> Busy = new();

    public static void Attach(FlowLayoutPanel flow)
    {
        flow.Layout += (_, _) => Fit(flow);
        Control watched = null;
        void Watch()
        {
            if (watched != null) watched.Resize -= OnParentResize;
            watched = flow.Parent;
            if (watched != null) watched.Resize += OnParentResize;
        }
        void OnParentResize(object s, EventArgs e) => Fit(flow);
        flow.ParentChanged += (_, _) => Watch();
        flow.Resize += (_, _) => Fit(flow);
        Watch();
    }

    private static int Natural(Card c) =>
        c.Controls.Count == 0 ? c.Width : c.Controls.Cast<Control>().Max(x => x.Right) + c.Padding.Right;

    /// <summary>Širina koja se vidi (bez trake za pomicanje i unutarnjeg ruba).</summary>
    private static int Avail(FlowLayoutPanel flow)
    {
        Control v = flow;
        int pad = 0;
        while (v.AutoSize && !(v is ScrollableControl { AutoScroll: true }) && v.Parent != null)
        {
            pad += v.Padding.Horizontal + v.Margin.Horizontal;
            v = v.Parent;
        }
        return v.ClientSize.Width - v.Padding.Horizontal - pad - 2;
    }

    private static void SetWidth(Card c, int w)
    {
        if (c.MinimumSize.Width != w) c.MinimumSize = new Size(w, 0);
    }

    private static void Fit(FlowLayoutPanel flow)
    {
        if (!Busy.Add(flow)) return;
        try
        {
            bool aurora = Theme.Kind == ThemeKind.Aurora;
            var all = flow.Controls.Cast<Control>().Where(c => c.Visible || !flow.Visible).ToList();
            var cards = all.OfType<Card>().ToList();
            // pločice u ugniježđenom stupcu (npr. popis WLED uređaja) ravnaju se s ostalima
            if (flow.FlowDirection == FlowDirection.TopDown)
                foreach (var sub in all.OfType<FlowLayoutPanel>().Where(f => f.FlowDirection == FlowDirection.TopDown))
                    cards.AddRange(sub.Controls.OfType<Card>().Where(c => c.Visible || !sub.Visible));
            if (cards.Count == 0) return;

            if (flow.FlowDirection == FlowDirection.TopDown)
            {
                int target = cards.Max(Natural);
                if (aurora)
                {
                    int avail = Avail(flow) - cards[0].Margin.Horizontal;
                    if (avail > target) target = avail;
                }
                else if (cards.Count < 2)
                {
                    SetWidth(cards[0], 0);
                    return;
                }
                foreach (var c in cards) SetWidth(c, target);
                return;
            }

            if (!aurora || flow.FlowDirection != FlowDirection.LeftToRight || !flow.WrapContents) return;

            // redak koji se prelama: složi retke po prirodnim širinama pa višak podijeli pločicama u retku
            int room = Avail(flow);
            var row = new List<(Control C, int W)>();
            int used = 0;
            void Flush()
            {
                var rc = row.Where(r => r.C is Card).ToList();
                int extra = Math.Max(0, room - used);
                int each = rc.Count == 0 ? 0 : extra / rc.Count;
                foreach (var (c, w) in rc) SetWidth((Card)c, w - c.Margin.Horizontal + each);
                row.Clear();
                used = 0;
            }
            foreach (var c in all)
            {
                int w = (c is Card k ? Natural(k) : c.Width) + c.Margin.Horizontal;
                if (row.Count > 0 && used + w > room) Flush();
                row.Add((c, w));
                used += w;
            }
            Flush();
        }
        finally
        {
            Busy.Remove(flow);
        }
    }
}

/// <summary>
/// Stranica koja se pomiče i ne skače sama na vrh: WinForms inače pomakne sadržaj do kontrole koja dobije
/// fokus (npr. prva kvačica kad se prozor ponovno aktivira ili kad se kontrola s fokusom onemogući) i pri
/// preslagivanju zna vratiti položaj na početak. Ovdje položaj ostaje gdje ga je korisnik ostavio.
/// </summary>
internal sealed class ScrollFlow : FlowLayoutPanel
{
    private bool _reveal;

    /// <summary>Namjerno pomakni do kontrole (npr. do pločice koju je korisnik upravo otvorio).</summary>
    public void Reveal(Control c)
    {
        _reveal = true;
        try { ScrollControlIntoView(c); }
        finally { _reveal = false; }
    }

    protected override Point ScrollToControl(Control activeControl) =>
        _reveal ? base.ScrollToControl(activeControl) : DisplayRectangle.Location;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        var before = AutoScrollPosition;
        base.OnLayout(levent);
        if (AutoScroll && AutoScrollPosition != before)
            AutoScrollPosition = new Point(-before.X, -before.Y);
    }
}

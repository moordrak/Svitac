using System.Numerics;

namespace Svitac.Scenes;

/// <summary>
/// Izrezi glavnih stabala anime krajolika (jedinice dizajna 1280×720), izmjereni pri pečenju slika: pečeni su dva puta,
/// sa stablom i bez njega, a razlika je sloj stabla (res/scenes/anime-*-stablo.png).
/// </summary>
internal static class AnimeBake
{
    /// <summary>Rect = izrez slike stabla (x, y, širina, visina), Crown = krošnja (x0, y0, x1, y1), BaseY = tlo ispod debla.</summary>
    public sealed record Entry(Vector4 Rect, Vector4 Crown, float BaseY);

    public static readonly Entry VelikoStabloProljece = new(new(2.0f, 30.7f, 730.7f, 668.7f), new(5.3f, 30.7f, 729.3f, 432.7f), 696.0f);
    public static readonly Entry VelikoStabloJesen = new(new(2.0f, 0.0f, 704.7f, 638.7f), new(5.3f, 0.0f, 702.7f, 390.7f), 635.3f);
    public static readonly Entry Zalazak = new(new(103.3f, 0.0f, 422.7f, 530.0f), new(106.7f, 0.0f, 521.3f, 308.7f), 526.7f);
    public static readonly Entry Proljece = new(new(215.3f, 0.0f, 527.3f, 606.7f), new(218.7f, 0.0f, 739.3f, 592.7f), 603.3f);
    public static readonly Entry Jesen = new(new(330.0f, 0.0f, 366.0f, 502.7f), new(333.3f, 0.0f, 692.0f, 312.7f), 498.7f);
}

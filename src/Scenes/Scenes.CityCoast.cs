namespace Svitac.Scenes;

/// <summary>
/// Neonski grad (obala) – city2.py: noćni obris s tisućama prozora, ružičasta svjetlost odozdo,
/// obala sa svjetlima i odraz u vodi koji se valja. Obris je slika (2560 širine, dizajn je u sredini),
/// sve što se miče crta shader.
/// </summary>
internal sealed class CityCoastScene : Scene
{
    public override string Id => "neonski-grad-obala";
    public override string Name => "Neonski grad (obala)";
    public override string Shader => "grad-obala";
    public override string[] Textures => new[] { "grad-obala.jpg", "grad-obala-treptaji.png" };
    public override float BaseHue => 320;
    public override bool BloomMain => true;
    public override float BloomThreshold => 0.35f;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.9f;
    public override float GlowBig => 0.9f;
    public override float SmallSigma => 3;
    public override float BigSigma => 10;
    public override float ToneMap => 1.25f;

    // svjetla na antenama: x (dizajn), y, faza
    private const string Lights = "-620,384,0.291;-572,370,0.065;-462,314,0.434;-177,419,0.513;-157,431,0.853;-167,337,0.778;18,298,0.376;40,359,0.440;78,257,0.735;457,214,0.892;512,209,0.243;838,390,0.303;897,374,0.360;990,403,0.849;1006,347,0.064;1042,251,0.412;1052,372,0.725;1085,295,0.189;1088,263,0.279;1123,253,0.685;1191,299,0.081;1217,295,0.765;1211,386,0.194;1237,326,0.845;1475,256,0.288;1493,406,0.677;1525,361,0.340;1623,316,0.018;1767,377,0.369;1866,358,0.306;1900,362,0.340;-486,395,0.095;-190,326,0.302;-72,314,0.389;31,215,0.807;63,231,0.015;119,363,0.063;138,285,0.258;167,332,0.269;205,231,0.577;202,306,0.891;214,258,0.697;250,158,0.751;288,296,0.874;337,330,0.398;403,402,0.552;466,396,0.862;490,339,0.216;613,394,0.049;642,115,0.410;735,244,0.033;744,192,0.050;801,319,0.772;841,147,0.104;915,203,0.777;940,283,0.735;959,245,0.735;1046,345,0.086;1056,209,0.268;1145,243,0.564;1206,243,0.988;1222,270,0.834;1375,250,0.258;1374,335,0.858;1426,371,0.755;1446,190,0.038;1548,374,0.694;1653,396,0.979;1728,203,0.506;1756,183,0.144;1873,336,0.409;317,105,0.708;317,38,0.300;740,-2,0.300;995,78,0.300;154,138,0.300;-405,58,0.300;1627,56,0.492;1627,18,0.300";
    private static readonly (float x, float y, float ph)[] Ant = Lights.Split(';').Select(s =>
    {
        var p = s.Split(',');
        return (float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
    }).ToArray();

    protected override void Draw(SceneFrame f)
    {
        for (int i = 0; i < Ant.Length && i < 120; i++) Data.Set(i, Ant[i].x, Ant[i].y, Ant[i].ph, 0);
        Data.Set(127, Math.Min(Ant.Length, 120), 0, 0, 0);
    }
}

namespace Svitac.Scenes;

// Popularne dinamičke pozadine (pregledi u popularne-pozadine/, skripte u popularne-pozadine/skripte/).
// Sve crta pozadinski shader; statični dijelovi (pejzaž, galaksija, putanje svjetla oko crne rupe) su unaprijed
// izračunate slike u res/scenes, a sve što se miče računa se uživo.

internal sealed class PaperWavesScene : Scene
{
    public override string Id => "gradijentni-valovi";
    public override string Name => "Gradijentni valovi";
    public override double Period => 5;
    public override int Frames => 100;
    public override float BaseHue => 300;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
}

internal sealed class PixelLakeScene : Scene
{
    public override string Id => "pixel-jezero";
    public override string Name => "Pixel-art jezero";
    public override string[] Textures => new[] { "pixel-jezero.png", "pixel-jezero-maske.png" };
    public override double Period => 20;
    public override int Frames => 240;
    public override float BaseHue => 280;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
}

internal sealed class GalaxyScene : Scene
{
    public override string Id => "galaksija";
    public override string Name => "Galaksija";
    public override string[] Textures => new[] { "galaksija.jpg" };
    public override double Period => 12;
    public override int Frames => 240;
    public override float BaseHue => 230;
    public override float ToneMap => 1.5f;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
}

internal sealed class SynthwaveScene : Scene
{
    public override string Id => "synthwave";
    public override string Name => "Synthwave grad";
    public override double Period => 2;
    public override int Frames => 60;
    public override float BaseHue => 320;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
}

internal sealed class BlackHoleScene : Scene
{
    public override string Id => "crna-rupa";
    public override string Name => "Crna rupa";
    public override string[] Textures => new[] { "crna-rupa-0.png", "crna-rupa-1.png", "crna-rupa-2.png", "crna-rupa-3.png" };
    public override double Period => 5;
    public override int Frames => 100;
    public override float BaseHue => 30;
    public override float ToneMap => 1.3f;
    public override bool BloomMain => true;
    public override float BloomThreshold => 0.6f;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.6f;
    public override float GlowBig => 0.5f;
    public override float SmallSigma => 16;
    public override float BigSigma => 40;
}

internal sealed class WinterCabinScene : Scene
{
    public override string Id => "zimska-koliba";
    public override string Name => "Zimska koliba";
    public override string[] Textures => new[] { "zimska-koliba.jpg", "zimska-koliba-maske.png" };
    public override double Period => 6;
    public override int Frames => 120;
    public override float BaseHue => 220;
    public override float ToneMap => 1.5f;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0;
    public override float GlowBig => 0;
}

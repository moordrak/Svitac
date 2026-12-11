namespace Svitac.Scenes;

// Scene koje crta samo pozadinski shader (cijela slika na grafičkoj kartici).

internal sealed class PlasmaScene : Scene
{
    public override string Id => "plazma";
    public override string Name => "Plazma";
    public override float ToneMap => 1.4f;
    public override float BaseHue => 300;
}

internal sealed class WavesScene : Scene
{
    public override string Id => "valovi";
    public override string Name => "Valovi (bas puls)";
    public override float ToneMap => 1.4f;
    public override float BaseHue => 260;
}

internal sealed class ParticlesScene : Scene
{
    public override string Id => "cestice";
    public override string Name => "Čestice";
    public override float ToneMap => 1.4f;
    public override float BaseHue => 260;
}

internal sealed class AuroraScene : Scene
{
    public override string Id => "aurora";
    public override string Name => "Aurora";
    public override float ToneMap => 1.4f;
    public override float BaseHue => 230;
}

internal sealed class MatrixScene : Scene
{
    public override string Id => "matrix";
    public override string Name => "Matrix";
    public override string[] Textures => new[] { "matrix-znakovi.png" };
    public override double Period => 4;
    public override int Frames => 96;
    public override float BaseHue => 130;
    public override bool BloomMain => true;
    public override float GlowLayer => 0;
    public override float GlowSmall => 0.7f;
    public override float GlowBig => 0;
    public override float SmallSigma => 6;
    public override SceneOption[] Options => new[]
    {
        new SceneOption("velicina", "Veličina slova", 30, 150, 60),
        new SceneOption("gustoca", "Gustoća", 20, 150, 55),
    };
}

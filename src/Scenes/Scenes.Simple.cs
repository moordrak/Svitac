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

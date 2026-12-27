namespace Svitac.Scenes;

/// <summary>Sve generirane pozadine, redom kako ih je korisnik naveo.</summary>
public static class SceneCatalog
{
    private static readonly Func<Scene>[] Makers =
    {
        () => new NeonShapesScene(),
        () => new MoleculesScene(),
        () => new MatrixScene(),
        () => new GraffitiDogScene(),
        () => new GraffitiCatScene(),
        () => new WaterfallScene(),
        () => new CatFlowersScene(),
        () => new RainScene(),
        () => new CityCoastScene(),
        () => new GlitchSpiderScene(),
        () => new GlitchElephantScene(),
        () => new NeonCityScene(),
        () => new NeonCatScene(),
        () => new NeonLionScene(),
        () => new NeonSpiderScene(),
        () => new PlasmaScene(),
        () => new WavesScene(),
        () => new ParticlesScene(),
        () => new AuroraScene(),
        () => new PaperWavesScene(),
        () => new PixelLakeScene(),
        () => new GalaxyScene(),
        () => new SynthwaveScene(),
        () => new BlackHoleScene(),
        () => new WinterCabinScene(),
        () => new MeadowScene(false),
        () => new MeadowScene(true),
        () => new SamuraiScene(false),
        () => new SamuraiScene(true),
        () => new NeonFallsScene(),
        () => new AnimeScene(0),
        () => new AnimeScene(1),
        () => new AnimeScene(2),
        () => new AnimeScene(3),
        () => new AnimeScene(4),
        () => new MillScene(false),
        () => new MillScene(true),
    };

    private static List<(string Id, string Name)> _list;

    /// <summary>Id i hrvatski naziv svake scene.</summary>
    public static IReadOnlyList<(string Id, string Name)> All
    {
        get
        {
            if (_list != null) return _list;
            _list = Makers.Select(m => { var s = m(); return (s.Id, s.Name); }).ToList();
            return _list;
        }
    }

    public static Scene Create(string id)
    {
        foreach (var m in Makers)
        {
            var s = m();
            if (s.Id == id) return s;
        }
        return null;
    }

    public static string DefaultId => All[0].Id;

    /// <summary>Scena uklonjena iz programa → najsličnija koja je ostala (za spremljene postavke); ostale vrati nepromijenjene.</summary>
    public static string Replacement(string id) => id switch
    {
        "samuraj-tresnja" => "samuraj-lanac",
        "kisna-ulica" => "kisna-ulica-tamno",
        "pas-psihodelija" => "pas-grafiti",
        _ => id
    };
}

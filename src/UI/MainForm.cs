using System.Diagnostics;

namespace Svitac;

public sealed partial class MainForm : Form
{
    private readonly AppController _c;
    private bool _loading;

    // zajedničko
    private ComboBox _profileCombo;
    private ToolStripStatusLabel _stDevice, _stProfile, _stBank, _stInfo;
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 33 };
    private readonly Color[] _snapshot = new Color[KeyLayouts.ZoneCount];
    private int _tick;

    // okvir (bočni izbornik, zaglavlje)
    private readonly List<(NavButton Nav, Control Page, string Title, string Subtitle)> _pages = new();
    private Panel _host;
    private Panel _header;
    private FlowLayoutPanel _headerRight, _headerProf;
    private string _titleText = "", _subtitleText = "";
    private readonly HexButton[] _sideBank = new HexButton[3];
    private TeleBox _tFps, _tPackets, _tSend, _tBusy;
    private TeleBox _tHdrCpu, _tHdrGpu;   // temperature u zaglavlju, samo kad su ventilatori uključeni i očitani
    private int _titleRight;              // desni rub naslova u zaglavlju (za raspored telemetrije)
    private DeviceChip _chipKb, _chipMouse, _chipPc, _chipRam, _chipWled, _chipHa;
    private readonly List<EffectTile> _tiles = new();
    private FlowLayoutPanel _fxGrid, _fxChips;
    private string _fxCat = "Sve";

    // miš
    private MousePage _mousePage;
    internal MousePage MousePageForScreenshots => _mousePage;
    private FansPage _fansPage;
    internal FansPage FansPageForScreenshots => _fansPage;
    private WledPage _wledPage;
    internal WledPage WledPageForScreenshots => _wledPage;
    private HaPage _haPage;
    internal HaPage HaPageForScreenshots => _haPage;
    private WallpaperPage _wallPage;
    internal WallpaperPage WallpaperPageForScreenshots => _wallPage;
    private MatterPage _matterPage;
    internal MatterPage MatterPageForScreenshots => _matterPage;

    // osvjetljenje
    private KeyboardView _kbView;
    internal KeyboardView KeyboardViewForScreenshots => _kbView;
    private ComboBox _effectCombo;
    private SegmentBar _dirCombo;
    private Dial _speed, _bright;
    private readonly Button[] _colBtns = new Button[8];
    private Button _bgBtn, _brushBtn;
    private FlowLayoutPanel _countRow;
    private SegmentBar _countSeg;
    private SegmentBar _countSeg1;   // isto, ali s jednom bojom (Statično, Disanje)

    // palete boja
    private FlowLayoutPanel _palGrid, _palChips;
    private SegmentBar _palTarget;
    private Label _palStatus;
    private string _palCat = "Sve";
    private Control _palCard;
    private Color _brush = Color.FromArgb(255, 40, 40);
    private Label _effectHelp, _selInfo, _colorsTitle, _colorsNote, _speedLbl, _dirLbl;
    private CheckBox _rainbowChk;
    private FlowLayoutPanel _tickerRow;
    private TextBox _tickerBox;
    private ComboBox _fontCombo;
    private TrackBar _spacingBar;
    private FlowLayoutPanel _sensRow;
    private TrackBar _sensBar;
    private Label _sensLbl;
    private Label _spacingLbl;
    private FlowLayoutPanel _pictureRow;
    private ComboBox _pictureCombo;
    private FlowLayoutPanel _lightsRow;
    private ComboBox _lightsCombo;

    // makroi
    private SegmentBar _bankSeg;
    private readonly MacroChip[] _gChips = new MacroChip[5];
    private FlowLayoutPanel _mouseChipRow;
    private readonly List<MacroChip> _mouseChips = new();
    private Label _editorTitle, _editorNote;
    private Button _assignBtn;
    private bool _mouseSel;          // uređuje se makro tipke miša (inače G tipka tipkovnice)
    private int _selG = 1;
    private string _selRole = "G4";
    private ListBox _steps;
    private TextBox _macroName, _recSink;
    private ComboBox _modeCombo, _actionCombo;
    private FlowLayoutPanel _stepTools;
    private Label _actionHint;
    private Button _recBtn;
    private CheckBox _recDelays;
    private Label _recInfo;
    private int _editBank = 1;

    // profili
    private ListBox _profList, _appList;
    private CheckBox _autoSwitch;
    private Label _effLabel;

    // postavke
    private CheckBox _autostart, _zoneTest, _lightsOffOnExit, _lightsOffWithDisplays, _bankLedsOff;
    private List<KeyDef> _shownKeys;
    private ComboBox _layoutCombo, _zoneKey, _langCombo, _themeCombo;
    private Label _themeHelp;

    private static readonly (ThemeKind Kind, string Name, string Help)[] Themes =
    {
        (ThemeKind.Hud, L.N("HUD (izvorni)"), L.N("Tamna zapovjedna ploča s odrezanim kutovima.")),
        (ThemeKind.Staklo, L.N("Staklo"), L.N("Izgled Windowsa 11: zaobljene kartice i mirne boje.")),
        (ThemeKind.Grafit, L.N("Grafit"), L.N("Uska traka s ikonama i više mjesta za sadržaj.")),
        (ThemeKind.Aurora, L.N("Aurora"), L.N("Izbornik na vrhu; sjaj u zaglavlju prati boje palete.")),
        (ThemeKind.Studio, L.N("Studio"), L.N("Svijetla tema s bijelim karticama.")),
    };
    private NumericUpDown _fps, _zoneNum;
    private Label _devInfo;
    private CheckBox _zoneAuto;
    private CheckBox _mouseEnable, _mouseHost;
    private RadioButton _mouseFollow, _mouseSolid;
    private Button _mouseColorBtn;
    private Label _mouseStatus;
    private CheckBox _pcEnable, _pcSwap;
    private RadioButton _pcFollow, _pcSolid;
    private Button _pcColorBtn;
    private Label _pcStatus;
    private ComboBox _pcChannel;
    private NumericUpDown _pcLeds;
    private Button _pcWrite;
    private CheckBox _ramEnable;
    private Label _ramStatus;
    private CheckBox _arrangeChk, _devVertical, _devReverse, _devMirror, _devLinear;
    private ComboBox _devCombo, _devShape;
    private NumericUpDown _devSize;

    private sealed record DeviceItem(string Id, string Name)
    {
        public override string ToString() => Name;
    }
    private readonly System.Windows.Forms.Timer _zoneTimer = new() { Interval = 1000 };

    // koje boje i postavke koristi pojedini efekt (null = ne koristi)
    private static readonly Dictionary<EffectType, (string C1, string C2, string Bg, bool RainbowOpt, bool Speed, bool Dir, string Note)> Slots = new()
    {
        [EffectType.Static] = (L.N("Zadana boja tipki"), L.N("Boja 2"), null, false, false, true, L.N("Više boja = preljev preko tipkovnice u odabranom smjeru. Boje pojedinih tipki mijenjaš kistom; obojene tipke zadržavaju svoju boju.")),
        [EffectType.Breathing] = (L.N("Zadana boja tipki"), L.N("Boja 2"), null, false, true, true, L.N("Više boja = preljev preko tipkovnice u odabranom smjeru. Kistom obojene tipke zadržavaju svoju boju.")),
        [EffectType.Wave] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, true, null),
        [EffectType.ColorCycle] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, false, null),
        [EffectType.Reactive] = (L.N("Osnovna boja"), L.N("Boja pritiska"), null, false, true, false, null),
        [EffectType.Ripple] = (L.N("Osnovna boja"), L.N("Boja vala"), null, false, true, false, null),
        [EffectType.Audio] = (L.N("Tiho"), L.N("Glasno"), L.N("Pozadina"), false, true, true, L.N("Brzina = koliko brzo razina pada. Smjer: ↑ i ↓ = okomito (razina raste odozdo ili odozgo), ostalo = vodoravno iz sredine prema rubovima. Lijeva polovica tipkovnice je lijevi kanal, desna desni.")),
        [EffectType.Screen] = (null, null, null, false, false, false, L.N("Boje dolaze sa zaslona.")),
        [EffectType.Off] = (null, null, null, false, false, false, L.N("Sve tipke su ugašene.")),
        [EffectType.Spectrum] = (L.N("Dno stupca"), L.N("Vrh stupca"), L.N("Pozadina"), false, true, false, L.N("Brzina = koliko brzo stupci padaju.")),
        [EffectType.BassPulse] = (L.N("Udarac 1"), L.N("Udarac 2"), L.N("Pozadina"), false, true, false, L.N("Brzina = koliko brzo bljesak nestaje. Osjetljivost = koliko slab udarac basa još bljesne.")),
        [EffectType.Swirl] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, false, null),
        [EffectType.RadialRainbow] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, false, null),
        [EffectType.GradientWave] = (L.N("Boja A"), L.N("Boja B"), null, false, true, true, null),
        [EffectType.Starry] = (L.N("Zvijezda 1"), L.N("Zvijezda 2"), L.N("Nebo"), false, true, false, null),
        [EffectType.Rain] = (L.N("Kapi"), L.N("Vrh kapi"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Fire] = (L.N("Plamen"), L.N("Vrhovi plamena"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Visor] = (L.N("Traka"), L.N("Trag"), L.N("Pozadina"), false, true, true, null),
        [EffectType.Lightning] = (L.N("Munja"), L.N("Odsjaj"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Mosaic] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, false, L.N("Uključena duga = nasumične boje; isključena = nijanse između Boje 1 i Boje 2.")),
        [EffectType.Aurora] = (L.N("Boja 1"), L.N("Boja 2"), L.N("Nebo"), false, true, false, L.N("Zavjese prolaze kroz sve odabrane boje.")),
        [EffectType.Plasma] = (L.N("Boja 1"), L.N("Boja 2"), null, true, true, false, null),
        [EffectType.Heartbeat] = (L.N("Srce"), L.N("Vrh otkucaja"), L.N("Pozadina"), false, true, false, L.N("Brzina 50 = 60 otkucaja u minuti.")),
        [EffectType.Fireworks] = (L.N("Iskre 1"), L.N("Iskre 2"), L.N("Nebo"), true, true, false, L.N("Brzina = koliko često polijeću rakete.")),
        [EffectType.TypingHeatmap] = (L.N("Hladno"), L.N("Toplije"), null, false, true, false, L.N("Boje idu od hladnog (Boja 1) do najtoplijeg (zadnja boja). Brzina = koliko brzo se tipke hlade.")),
        [EffectType.Timer] = (L.N("Početak"), L.N("Kraj"), L.N("Pozadina"), false, true, false, L.N("Brzina = trajanje u minutama (25 = 25 min). Odbrojavanje kreće kad odabereš efekt ili promijeniš trajanje; na kraju tri bljeska, pa ispočetka.")),
        [EffectType.Police] = (L.N("Lijeva strana"), L.N("Desna strana"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Snake] = (L.N("Zmija"), L.N("Jabuka"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Life] = (L.N("Živa stanica"), L.N("Rođena stanica"), L.N("Pozadina"), false, true, false, L.N("Brzina = generacije u sekundi.")),
        [EffectType.CpuTemp] = (L.N("Hladno (40 °C)"), L.N("Toplije"), L.N("Pozadina"), false, false, false, L.N("Boje idu od 40 °C (Boja 1) do 90 °C (zadnja boja). Temperatura dolazi iz modula Ventilatori; ako je isključen, boja prati opterećenje CPU-a. Gornji red pokazuje opterećenje.")),
        [EffectType.Ticker] = (L.N("Boja teksta"), null, L.N("Pozadina"), true, true, false, null),
        [EffectType.Glutton] = (L.N("Stvorić"), L.N("Točkice"), L.N("Pozadina"), false, true, false, null),
        [EffectType.Picture] = (null, null, null, false, true, false, L.N("Svaka tipka je jedan piksel slike. Brzina = brzina malih pokreta (zvijezde, plamen, valovi).")),
        [EffectType.ChristmasLights] = (L.N("Boja 1"), L.N("Boja 2"), null, false, true, false, L.N("Žaruljice redom imaju odabrane boje. Način odaberi ispod.")),
        [EffectType.Snowfall] = (L.N("Pahulje"), L.N("Nanos"), L.N("Nebo"), false, true, false, L.N("Pahulje koje padnu na donji red ostaju kao nanos i polako se tope.")),
        [EffectType.ChristmasTree] = (L.N("Bor"), L.N("Zvijezda"), L.N("Pozadina"), false, true, false, L.N("Boja 1 = bor, Boja 2 = zvijezda i vrpce poklona, ostale boje = kuglice i pokloni. Paleta mijenja samo kuglice.")),
        [EffectType.CandyCane] = (L.N("Boja 1"), L.N("Boja 2"), null, false, true, true, L.N("Pruge idu redom kroz odabrane boje. Smjer mijenja smjer klizanja.")),
        [EffectType.Advent] = (L.N("Svijeće"), L.N("Treća svijeća"), L.N("Pozadina"), false, true, false, L.N("Broj upaljenih svijeća ide po nedjeljama došašća; izvan došašća gore sve četiri. Brzina = treperenje plamena.")),
        [EffectType.Comet] = (L.N("Zvijezda"), L.N("Rep"), L.N("Nebo"), false, true, false, L.N("Boja 1 = zvijezda, ostale boje = iskre u repu.")),
        [EffectType.SnowflakeTyping] = (L.N("Bljesak"), L.N("Pahulja"), L.N("Pozadina"), false, true, false, L.N("Brzina = koliko brzo se pahulja širi i nestaje.")),
    };

    /// <summary>Efekti s prevedenim imenima, redom kao u izborniku (za druge stranice).</summary>
    internal static IEnumerable<(EffectType Type, string Name)> EffectList => Effects.Select(e => (e.Type, L.T(e.Name)));

    private static readonly (EffectType Type, string Name, string Help)[] Effects =
    {
        (EffectType.Static, L.N("Statično (boje po tipkama)"), L.N("Svaka tipka ima svoju boju (Boja 1 je zadana, a s više boja preljev u odabranom smjeru). Oboji tipke dolje.")),
        (EffectType.Breathing, L.N("Disanje"), L.N("Boje po tipkama polako se pale i gase (s više boja preljev u odabranom smjeru). Brzina = tempo.")),
        (EffectType.Wave, L.N("Duga – val"), L.N("Dugin val preko tipkovnice. Odaberi smjer i brzinu.")),
        (EffectType.ColorCycle, L.N("Izmjena boja"), L.N("Cijela tipkovnica mijenja boju kroz spektar.")),
        (EffectType.Reactive, L.N("Reakcija na pritisak"), L.N("Pritisnuta tipka zasvijetli Bojom 2 i polako se vrati na svoju boju.")),
        (EffectType.Ripple, L.N("Valovi od pritiska"), L.N("Svaki pritisak šalje krug Boje 2 preko tipkovnice.")),
        (EffectType.Audio, L.N("Zvuk (VU metar)"), L.N("Glasnoća zvuka sa zvučnika: od sredine prema rubovima, prijelaz Boja 1 → Boja 2, ostalo Pozadina.")),
        (EffectType.Screen, L.N("Boje sa zaslona"), L.N("Tipke preuzimaju boje odgovarajućeg dijela glavnog zaslona.")),
        (EffectType.Off, L.N("Isključeno"), L.N("Sve tipke ugašene.")),
        (EffectType.Spectrum, L.N("Spektar zvuka"), L.N("Stupci prate frekvencije glazbe (lijevo bas, desno visoki tonovi). Boja 1 dolje → Boja 2 gore, ostalo Pozadina.")),
        (EffectType.BassPulse, L.N("Bas puls"), L.N("Na svaki udarac basa tipkovnica bljesne, redom svim odabranim bojama. Brzina = koliko brzo se gasi.")),
        (EffectType.Swirl, L.N("Spiralna duga"), L.N("Duga se okreće oko središta tipkovnice.")),
        (EffectType.RadialRainbow, L.N("Radijalna duga"), L.N("Dugini krugovi šire se iz središta.")),
        (EffectType.GradientWave, L.N("Gradijentni val"), L.N("Val koji prelijeva Boju 1 u Boju 2. Odaberi smjer i brzinu.")),
        (EffectType.Starry, L.N("Zvjezdano nebo"), L.N("Nasumične tipke polako zasvijetle, svaka u jednoj od odabranih boja, na Pozadini.")),
        (EffectType.Rain, L.N("Kiša / Matrix"), L.N("Kapi Boje 1 padaju niz tipkovnicu i ostavljaju trag. Paleta postavlja i Pozadinu na svoju najtamniju boju.")),
        (EffectType.Fire, L.N("Vatra"), L.N("Plamen se diže od donjeg reda prema gore.")),
        (EffectType.Visor, L.N("Skener"), L.N("Traka Boje 1 putuje lijevo-desno ili gore-dolje (Smjer) preko svih uređaja i ostavlja trag, na Pozadini.")),
        (EffectType.Lightning, L.N("Munja"), L.N("Nasumični bljeskovi Boje 1 preko cijele tipkovnice.")),
        (EffectType.Mosaic, L.N("Mozaik"), L.N("Svaka tipka povremeno glatko prijeđe u novu nasumičnu boju.")),
        (EffectType.Aurora, L.N("Polarna svjetlost"), L.N("Zavjese svjetlosti polako se valovito miču preko tipkovnice, kao aurora.")),
        (EffectType.Plasma, L.N("Plazma"), L.N("Mekane mrlje boja stapaju se i razdvajaju kao u lava lampi.")),
        (EffectType.Heartbeat, L.N("Otkucaj srca"), L.N("Dvostruki puls kreće iz središta i razlije se prema rubovima.")),
        (EffectType.Fireworks, L.N("Vatromet"), L.N("Rakete polijeću odozdo i rasprsnu se u iskre koje padaju i gase se.")),
        (EffectType.TypingHeatmap, L.N("Toplinska karta tipkanja"), L.N("Tipke koje češće pritišćeš postaju toplije boje, a s vremenom se ohlade.")),
        (EffectType.Timer, L.N("Tajmer (Pomodoro)"), L.N("Tipkovnica se puni slijeva nadesno kako prolazi zadano vrijeme, a na kraju bljesne.")),
        (EffectType.Police, L.N("Rotirka"), L.N("Lijeva strana dvaput bljesne Bojom 1, zatim desna dvaput Bojom 2.")),
        (EffectType.Snake, L.N("Zmija"), L.N("Zmija sama puzi po tipkama, lovi jabuku i raste.")),
        (EffectType.Life, L.N("Igra života"), L.N("Svaka tipka je stanica koja živi ili umire prema broju živih susjeda.")),
        (EffectType.CpuTemp, L.N("Temperatura sustava"), L.N("Boja prati temperaturu procesora, a gornji red pokazuje opterećenje.")),
        (EffectType.Ticker, L.N("Tekst koji prolazi"), L.N("Upisani tekst putuje zdesna nalijevo preko tipkovnice.")),
        (EffectType.Glutton, L.N("Proždirač"), L.N("Svjetleći stvorić red po red jede točkice; velike kugle tipkovnicu bljesnu.")),
        (EffectType.Picture, L.N("Slika (pixel art)"), L.N("Na tipkovnici se prikazuje odabrana slika od piksela.")),
        (EffectType.ChristmasLights, L.N("Božićne lampice"), L.N("Tipke su žaruljice na žici: trepere, jure duž žice ili se pale naizmjence.")),
        (EffectType.Snowfall, L.N("Snijeg"), L.N("Pahulje polako padaju i zanose, a na donjem redu nastaje nanos koji se topi.")),
        (EffectType.ChristmasTree, L.N("Bor"), L.N("Okićeni bor sa zvijezdom, kuglicama koje trepere i girlandom svjetla; na brojčaniku su pokloni.")),
        (EffectType.CandyCane, L.N("Slatki štapić"), L.N("Kose pruge klize preko tipkovnice, uz odsjaj koji povremeno preleti.")),
        (EffectType.Advent, L.N("Adventski vijenac"), L.N("Četiri svijeće s plamenom koji treperi; gori ih onoliko koja je nedjelja došašća.")),
        (EffectType.Comet, L.N("Zvijezda repatica"), L.N("Zvijezda leti u luku preko tipkovnice i ostavlja rep od iskrica.")),
        (EffectType.SnowflakeTyping, L.N("Snježni otisak"), L.N("Pritisnuta tipka bljesne, a od nje se raširi pahulja sa šest krakova."))
    };

    public MainForm(AppController controller)
    {
        _c = controller;
        Theme.Use(Theme.Parse(_c.Settings.UiTheme));
        UpdateGlow();
        Text = "SVITAC";
        Icon = IconFactory.AppIcon;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1440, 940);
        MinimumSize = new Size(1080, 700);
        Font = Theme.UiFont();
        BackColor = Theme.Ground;
        ForeColor = Theme.Text;
        KeyPreview = true;

        BuildLayout();
        Theme.Apply(this);
        FitHeader();

        _c.StateChanged += OnStateChanged;
        _c.RgbChanged += OnRgbChanged;
        _c.EffectChangedExternally += OnEffectChangedExternally;
        _c.MacrosChanged += OnMacrosChanged;
        _c.Recorder.StepsChanged += OnRecorderSteps;
        _uiTimer.Tick += OnUiTick;
        _uiTimer.Start();

        ReloadAll();
        UpdateRecordingUi();
    }

    /// <summary>
    /// Zaglavlje je visoko koliko traže telemetrija i izbor profila (ovisno o fontu i DPI-ju),
    /// pa se donji rub padajućeg izbornika nikad ne odreže.
    /// </summary>
    private void FitHeader()
    {
        if (_header == null || _headerRight == null) return;
        if (_headerProf != null && _profileCombo != null)
        {
            // donji rub izbornika profila poravnat s donjim rubom pokazivača telemetrije
            var lbl = _headerProf.Controls[0];
            int teleH = _tFps.Height + _tFps.Margin.Top;
            int top = Math.Max(0, teleH - _profileCombo.Height - lbl.Height - 6);
            if (lbl.Margin.Top != top) lbl.Margin = new Padding(0, top, 0, 6);
            if (_profileCombo.Margin != Padding.Empty) _profileCombo.Margin = Padding.Empty;
            int h = Math.Max(teleH, lbl.Height + top + 6 + _profileCombo.Height);
            if (_headerProf.MinimumSize.Height != h) _headerProf.MinimumSize = new Size(0, h);
        }
        int need = _headerRight.GetPreferredSize(Size.Empty).Height + _header.Padding.Vertical + 2;
        _header.Height = Math.Max(Theme.TopNav ? 96 : 100, need);
        if (_glow != null)
        {
            int devH = _devStrip == null ? 0 : _devStrip.GetPreferredSize(new Size(_glow.Width, 0)).Height;
            if (_devStrip != null && _devStrip.Height != devH) _devStrip.Height = devH;
            _glow.Height = _navBand.Height + _header.Height + devH;
        }
    }

    // Aurora: gornji dio sa sjajem (izbornik, zaglavlje, uređaji)
    private GlowPanel _glow;
    private FlowLayoutPanel _navFlow;
    private Panel _navBand;
    private FlowLayoutPanel _devStrip;
    private readonly ToolTip _railTip = new();

    /// <summary>Aurora: sjaj zaglavlja prati dvije boje trenutnog efekta (iz odabrane palete). Ne animira se.</summary>
    private void UpdateGlow()
    {
        if (Theme.Kind != ThemeKind.Aurora) return;
        try
        {
            var cur = _c.ManualProfile?.Lighting?.Current;
            if (cur == null) return;
            var cols = cur.ActiveColors();
            if (Theme.SetGlow(ColorTranslator.FromHtml(cols[0]), ColorTranslator.FromHtml(cols[^1])) && _glow != null)
            {
                _glow.Invalidate(true);
                foreach (var hb in _sideBank) hb?.Invalidate();
                _host?.Invalidate(true);
            }
        }
        catch
        {
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FitHeader();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        FitHeader();
    }

    private bool _equalizing;

    private void EqualizeButtons(Control parent)
    {
        if (_equalizing) return;
        _equalizing = true;
        try
        {
            var btns = parent.Controls.OfType<Button>().ToList();
            if (btns.Count < 2) return;
            int max = btns.Max(b => Math.Max(b.Width, b.GetPreferredSize(Size.Empty).Width));
            foreach (var b in btns)
                if (b.MinimumSize.Width != max) b.MinimumSize = new Size(max, b.MinimumSize.Height);
        }
        finally
        {
            _equalizing = false;
        }
    }

    /// <summary>Za snimke zaslona: dopusti prozor veći od zaslona.</summary>
    internal bool AllowOversize { get; set; }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (AllowOversize && m.Msg == 0x0024 /* WM_GETMINMAXINFO */)
        {
            // MINMAXINFO: ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize (po 2 inta)
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 8, 4000);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 12, 4000);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 32, 4000);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 36, 4000);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(this);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _uiTimer.Stop();
        _uiTimer.Dispose();
        _zoneTimer.Stop();
        _zoneTimer.Dispose();
        _c.StateChanged -= OnStateChanged;
        _c.RgbChanged -= OnRgbChanged;
        _c.EffectChangedExternally -= OnEffectChangedExternally;
        _c.MacrosChanged -= OnMacrosChanged;
        _c.Recorder.StepsChanged -= OnRecorderSteps;
        if (_c.Recorder.IsRecording && !_c.HardwareRecording) _c.StopUiRecording();
        _c.Engine.TestZone = -1;
        base.OnFormClosed(e);
    }

    /// <summary>Dok traje snimanje iz sučelja, tipke ne smiju aktivirati gumbe u ovom prozoru.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_c.Recorder.IsRecording) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private Profile P => _c.ManualProfile;

    private static Button Primary(Button b)
    {
        b.Tag = "primary";
        return b;
    }

    // ================================================================= izgled

    private void BuildLayout()
    {
        // ---- bočni izbornik (HUD, Staklo, Studio), uska traka s ikonama (Grafit) ili izbornik na vrhu (Aurora)
        bool rail = Theme.IconRail, top = Theme.TopNav;
        var side = new Panel { Dock = DockStyle.Left, Width = rail ? 72 : 244, BackColor = Theme.Sidebar, Padding = rail ? new Padding(14, 16, 14, 12) : new Padding(16, 18, 16, 16) };
        side.Paint += (_, e) =>
        {
            using var p = new Pen(Theme.BorderSoft);
            e.Graphics.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height);
        };
        string version = "v" + typeof(MainForm).Assembly.GetName().Version?.ToString(3);
        var brand = new Panel { Dock = top ? DockStyle.Left : DockStyle.Top, Height = rail ? 52 : 66, Width = 190, BackColor = top ? Color.Transparent : Theme.Sidebar };
        brand.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (rail)
            {
                g.DrawIcon(IconFactory.LogoIcon(32), new Rectangle((brand.Width - 36) / 2, 2, 36, 36));
                return;
            }
            int iy = top ? (brand.Height - 40) / 2 : 4, isz = top ? 40 : 44;
            g.DrawIcon(IconFactory.LogoIcon(isz), new Rectangle(0, iy, isz, isz));
            using var f1 = Theme.Heading(top ? 14f : 15f);
            using var f2 = Theme.Mono(7.5f);
            float tx = isz + 10, ty = top ? iy + 1 : 6;
            if (Theme.Hud) Theme.DrawSpaced(g, "SVITAC", f1, Theme.Text, new PointF(tx, ty), 2.5f);
            else TextRenderer.DrawText(g, "SVITAC", f1, new Point((int)tx, (int)ty), Theme.Text, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, version + " · RGB", f2, new Point((int)tx + 2, (int)ty + 26), Theme.Muted);
        };

        var nav = new FlowLayoutPanel
        {
            Dock = top ? DockStyle.None : DockStyle.Top,
            FlowDirection = top ? FlowDirection.LeftToRight : FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = top ? Color.Transparent : Theme.Sidebar,
            Padding = top ? new Padding(4) : new Padding(0, 10, 0, 0)
        };
        if (top)
            nav.Paint += (_, e) =>
            {
                // podloga izbornika u obliku pilule
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, nav.Width - 1.5f, nav.Height - 1.5f);
                using var path = Theme.Rounded(r, r.Height / 2f);
                using (var b = new SolidBrush(Color.FromArgb(22, 255, 255, 255))) g.FillPath(b, path);
                using (var p = new Pen(Color.FromArgb(34, 255, 255, 255))) g.DrawPath(p, path);
            };
        _navFlow = nav;

        // stanje uređaja
        var devices = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = rail ? FlowDirection.LeftToRight : FlowDirection.TopDown,
            WrapContents = rail,
            AutoSize = true,
            BackColor = Theme.Sidebar,
            Padding = new Padding(0, 0, 0, 10)
        };
        if (rail) devices.MaximumSize = new Size(44, 0);
        string devCaption = Theme.Caps ? L.T("Uređaji").ToUpperInvariant() : L.T("Uređaji");
        if (!rail) devices.Controls.Add(new Label { Text = devCaption, AutoSize = true, Font = Theme.Hud ? Theme.Mono(7.5f) : Theme.UiFont(8.5f), ForeColor = Theme.Muted, Margin = new Padding(0, 0, 0, 6) });
        _chipKb = new DeviceChip("G815");
        _chipMouse = new DeviceChip(L.T("Miš"));
        _chipPc = new DeviceChip("ASRock RGB");
        _chipRam = new DeviceChip("Kingston Fury");
        _chipWled = new DeviceChip("WLED");
        _chipHa = new DeviceChip("Home Assistant");
        var chips = new[] { _chipKb, _chipMouse, _chipPc, _chipRam, _chipWled, _chipHa };
        foreach (var ch in chips)
        {
            if (rail)
            {
                ch.DotOnly = true;
                var chip = ch;
                ch.MouseEnter += (_, _) => _railTip.SetToolTip(chip, chip.Text + ": " + chip.Detail);
            }
            else if (top)
            {
                ch.Pill = true;
                ch.Margin = new Padding(0, 0, 8, 0);
                ch.FitPill();
            }
        }
        if (!top) devices.Controls.AddRange(chips);

        int bankStep = rail ? 34 : Theme.Hud ? 64 : 62;
        var bankCard = new Panel { Dock = top ? DockStyle.Right : DockStyle.Bottom, Height = rail ? 3 * bankStep + 22 : 84, Width = 3 * bankStep + 8, BackColor = top ? Color.Transparent : Theme.Sidebar };
        if (!rail && !top)
            bankCard.Paint += (_, e) =>
            {
                using var f = Theme.Hud ? Theme.Mono(7.5f) : Theme.UiFont(8.5f);
                string cap = Theme.Caps ? L.T("Aktivna banka").ToUpperInvariant() : L.T("Aktivna banka");
                TextRenderer.DrawText(e.Graphics, cap, f, new Point(0, 4), Theme.Muted);
            };
        for (int i = 0; i < 3; i++)
        {
            int bank = i + 1;
            var btn = new HexButton("M" + bank);
            btn.Location = rail ? new Point(2, 14 + i * bankStep) : top ? new Point(i * bankStep, 9) : new Point(i * bankStep, Theme.Hud ? 26 : 30);
            btn.Click += (_, _) => _c.SetBank(bank);
            if (rail || top) _railTip.SetToolTip(btn, L.T("Aktivna banka") + ": M" + bank);
            _sideBank[i] = btn;
            bankCard.Controls.Add(btn);
        }

        if (top)
        {
            // Aurora: traka na vrhu (logo, izbornik u sredini, banke desno)
            _navBand = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.Transparent, Padding = new Padding(28, 12, 28, 0) };
            _navBand.Controls.Add(nav);
            _navBand.Controls.Add(brand);
            _navBand.Controls.Add(bankCard);
            bool fitting = false;
            void PlaceNav()
            {
                if (fitting) return;
                fitting = true;
                try
                {
                    // ako sve stavke ne stanu između naziva i banki, pilule se zbiju, a na kraju ostanu samo ikone
                    var btns = nav.Controls.OfType<NavButton>().ToList();
                    int room = bankCard.Left - 12 - (brand.Right + 12);
                    int extra = nav.Padding.Horizontal + btns.Sum(b => b.Margin.Horizontal);
                    for (int d = 0; d <= 2; d++)
                    {
                        int total = extra + btns.Sum(b => { b.Density = d; return b.PillWidth(); });
                        if (total <= room || d == 2) break;
                    }
                    foreach (var b in btns)
                    {
                        int w = b.PillWidth();
                        if (b.Width != w) { b.Width = w; b.Invalidate(); }
                        _railTip.SetToolTip(b, b.Density >= 2 ? b.Text : null);
                    }
                    nav.PerformLayout();
                }
                finally { fitting = false; }
                int avail = _navBand.ClientSize.Width;
                int x = Math.Max(brand.Right + 12, (avail - nav.Width) / 2);
                if (x + nav.Width > bankCard.Left - 12) x = Math.Max(brand.Right + 12, bankCard.Left - 12 - nav.Width);
                nav.Location = new Point(x, 12 + (_navBand.ClientSize.Height - 12 - nav.Height) / 2);
            }
            _navBand.Resize += (_, _) => PlaceNav();
            nav.SizeChanged += (_, _) => PlaceNav();
            _devStrip = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = false, WrapContents = true, BackColor = Color.Transparent, Padding = new Padding(30, 0, 24, 14) };
            _devStrip.Controls.AddRange(chips);
        }
        else
        {
            side.Controls.Add(nav);
            side.Controls.Add(brand);
            side.Controls.Add(devices);
            side.Controls.Add(bankCard);
            // u niskom prozoru uređaji prelaze u jedan redak, da se ne preklapaju s izbornikom
            if (!rail)
                side.Resize += (_, _) =>
                {
                    int full = 20 + chips.Length * 50 + 10;
                    int free = side.ClientSize.Height - side.Padding.Vertical - brand.Height - nav.Height - bankCard.Height;
                    bool compact = free < full;
                    foreach (var ch in chips) ch.Compact = compact;
                };
        }

        // ---- zaglavlje: naslov, telemetrija, profil
        var headerBack = top ? Color.Transparent : Theme.Ground;
        _header = new Panel { Dock = DockStyle.Top, Height = 100, BackColor = headerBack, Padding = new Padding(32, top ? 8 : 20, 24, 10) };
        _header.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int titleRight;
            int subY;
            if (Theme.Hud)
            {
                using var tf = Theme.Heading(21f);
                titleRight = (int)Math.Ceiling(Theme.DrawSpaced(g, _titleText.ToUpperInvariant(), tf, Theme.Text, new PointF(30, 18), 3f));
                subY = 60;
            }
            else
            {
                float size = Theme.Kind switch { ThemeKind.Grafit => 15f, ThemeKind.Aurora => 25f, _ => 20f };
                using var tf = Theme.Heading(size);
                var at = new Point(30, Theme.Kind switch { ThemeKind.Grafit => 24, ThemeKind.Aurora => 6, _ => 16 });
                TextRenderer.DrawText(g, _titleText, tf, at, Theme.Text, TextFormatFlags.NoPrefix);
                var sz = TextRenderer.MeasureText(_titleText, tf, Size.Empty, TextFormatFlags.NoPrefix);
                titleRight = at.X + sz.Width;
                subY = at.Y + sz.Height + (Theme.Kind == ThemeKind.Grafit ? 0 : 2);
            }
            if (titleRight != _titleRight) { _titleRight = titleRight; BeginInvoke(ArrangeHeader); }
            using var sf = Theme.UiFont(10f);
            int subW = _headerRight != null ? _headerRight.Left - 32 - 16 : _header.Width - 620;
            TextRenderer.DrawText(g, _subtitleText, sf, new Rectangle(32, subY, Math.Max(100, subW), 22), Theme.TextSoft, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (Theme.Hud || Theme.IconRail)
            {
                using var p = new Pen(Theme.BorderSoft);
                int x0 = Theme.Hud ? 24 : 0, x1 = Theme.Hud ? _header.Width - 24 : _header.Width;
                g.DrawLine(p, x0, _header.Height - 1, x1, _header.Height - 1);
            }
            if (Theme.Hud) Theme.GlowLine(g, new PointF(24, _header.Height - 1), new PointF(110, _header.Height - 1), Theme.Accent, 1);
        };
        var right = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = headerBack, Padding = new Padding(0, 4, 0, 0) };
        _tFps = new TeleBox("FPS", 104) { Spark = true, Template = "00" };
        _tPackets = new TeleBox(L.T("Paketa"), 92) { Template = "00.0" };
        _tSend = new TeleBox(L.T("Slanje"), 92) { Template = "00.0 ms" };
        _tBusy = new TeleBox(L.T("Zauzeto"), 92) { Template = "0000×" };
        _tHdrCpu = new TeleBox("CPU", 84) { Template = "100 °C", Visible = false };
        _tHdrGpu = new TeleBox("GPU", 84) { Template = "100 °C", Visible = false };
        foreach (var t in new[] { _tHdrCpu, _tHdrGpu, _tFps, _tPackets, _tSend, _tBusy }) t.Fit();
        _tHdrGpu.Margin = new Padding(0, 0, 14, 0);   // malo razmaka između temperatura i telemetrije tipkovnice
        right.Controls.AddRange(new Control[] { _tHdrCpu, _tHdrGpu, _tFps, _tPackets, _tSend, _tBusy });
        var prof = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = headerBack, Margin = new Padding(12, 0, 0, 0) };
        prof.Controls.Add(new Label { Text = Theme.Caps ? L.T("Profil").ToUpperInvariant() : L.T("Profil"), AutoSize = true, Font = Theme.Hud ? Theme.Mono(7.5f) : Theme.UiFont(8.5f), ForeColor = Theme.Muted, Margin = new Padding(0, 4, 0, 6) });
        _profileCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(0, 0, 0, 3) };
        _profileCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _profileCombo.SelectedItem is not string name) return;
            _c.SetActiveProfile(name);
            ReloadAll();
        };
        prof.Controls.Add(_profileCombo);
        right.Controls.Add(prof);
        _headerProf = prof;
        // ComboBox dobije pravu visinu tek kad se stvori (crtanje stavki), pa se zaglavlje tada ponovno prilagodi
        _profileCombo.SizeChanged += (_, _) => FitHeader();
        _header.Controls.Add(right);
        _headerRight = right;
        _header.Resize += (_, _) => ArrangeHeader();
        if (top)
        {
            _glow = new GlowPanel { Dock = DockStyle.Top, Height = 220 };
            _glow.Controls.Add(_devStrip);
            _glow.Controls.Add(_header);
            _glow.Controls.Add(_navBand);
            _glow.Resize += (_, _) => FitHeader();
        }

        // ---- stranice
        // Aurora: stranice centrirane, s nešto više slobodnog prostora lijevo i desno
        int hostX = Theme.Kind == ThemeKind.Aurora ? 30 : 24;
        _host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ground, Padding = new Padding(hostX, 12, hostX, 12) };
        AddPage(nav, L.T("Osvjetljenje"), "\uE706", L.T("Klikni ili povuci preko tipki za odabir, zatim ih oboji kistom."), BuildLightingTab());
        _mousePage = new MousePage(_c, ShowPage);
        AddPage(nav, L.T("Miš"), "\uE962", L.T("DPI, odziv i tipke, upisani u memoriju miša."), _mousePage);
        _fansPage = new FansPage(_c);
        AddPage(nav, L.T("Ventilatori"), "\uE9CA", L.T("Okretaji ventilatora na ploči i temperature procesora, ploče i grafičke."), _fansPage);
        _wledPage = new WledPage(_c);
        AddPage(nav, "WLED", "\uE701", L.T("LED trake s WLED kontrolerom na mreži: otkrivanje, efekti SVITCA ili vlastiti efekti."), _wledPage);
        _haPage = new HaPage(_c);
        AddPage(nav, L.T("Lampe"), "\uE82F", L.T("Lampe iz Home Assistanta u bojama teme SVITCA."), _haPage);
        _wallPage = new WallpaperPage(_c);
        AddPage(nav, L.T("Video pozadina"), "\uE7F4", L.T("Video kao pozadina radne površine, u bojama efekta SVITCA, preko jednog ili svih ekrana."), _wallPage);
        _matterPage = new MatterPage(_c);
        AddPage(nav, "Google Home", "\uE80F", L.T("SVITAC kao Matter uređaj u Google Homeu: svjetlo u boji i prekidači za efekte, glasom ili iz aplikacije."), _matterPage);
        AddPage(nav, L.T("Makroi"), "\uE765", L.T("G1–G5 tipkovnice u tri banke (M1, M2, M3) i vlastiti makro za svaku tipku miša."), BuildMacroTab());
        AddPage(nav, L.T("Profili"), "\uE8FD", L.T("Svaki profil ima svoje boje i makroe; može se paliti sam prema aplikaciji."), BuildProfilesTab());
        AddPage(nav, L.T("Postavke"), "\uE713", L.T("Pokretanje, jezik, raspored, uređaji i ispravak zona."), BuildSettingsTab());

        // ---- statusna traka
        var status = new StatusStrip { BackColor = Theme.Sidebar, ForeColor = Theme.TextSoft, Renderer = new DarkRenderer(), SizingGrip = false, Font = Theme.Mono(8f) };
        _stDevice = new ToolStripStatusLabel { AutoSize = true };
        _stProfile = new ToolStripStatusLabel { AutoSize = true, Margin = new Padding(16, 3, 0, 2) };
        _stBank = new ToolStripStatusLabel { AutoSize = true, Margin = new Padding(16, 3, 0, 2) };
        _stInfo = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleRight };
        status.Items.AddRange(new ToolStripItem[] { _stDevice, _stProfile, _stBank, _stInfo });

        Controls.Add(_host);
        if (top)
            Controls.Add(_glow);
        else
        {
            Controls.Add(_header);
            Controls.Add(side);
        }
        Controls.Add(status);
        ShowPage(0);
    }

    private void AddPage(FlowLayoutPanel nav, string title, string glyph, string subtitle, Control page)
    {
        var btn = new NavButton(title, glyph) { Width = Theme.IconRail ? 44 : 206 };
        if (Theme.TopNav) btn.Width = btn.PillWidth();
        if (Theme.IconRail) _railTip.SetToolTip(btn, title);
        int index = _pages.Count;
        btn.Click += (_, _) => ShowPage(index);
        nav.Controls.Add(btn);
        page.Dock = DockStyle.Fill;
        page.Visible = false;
        _host.Controls.Add(page);
        _pages.Add((btn, page, title, subtitle));
    }

    internal int CurrentPage { get; private set; }

    internal void ShowPage(int index)
    {
        CurrentPage = index;
        for (int i = 0; i < _pages.Count; i++)
        {
            var (nav, page, _, _) = _pages[i];
            nav.Active = i == index;
            nav.Invalidate();
            page.Visible = i == index;
        }
        _titleText = _pages[index].Title;
        _subtitleText = _pages[index].Subtitle;
        _header?.Invalidate();
    }

    private Control BuildLightingTab()
    {
        var page = new Panel { Padding = new Padding(0), BackColor = Theme.Ground };
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 44));

        _kbView = new KeyboardView { Dock = DockStyle.Fill, ColorOf = k => _snapshot[k.Zone], Margin = new Padding(0, 0, 0, 8) };
        _kbView.SelectionChanged += (_, _) => UpdateSelInfo();
        _kbView.BankClicked += bank => _c.SetBank(bank);
        _kbView.DeviceMoved += (id, x, y) => _c.MoveDevice(id, x, y);
        _kbView.DeviceResized += (id, x, y, w, h) => _c.ResizeDevice(id, x, y, w, h);
        _kbView.DeviceClicked += id =>
        {
            var item = _devCombo.Items.OfType<DeviceItem>().FirstOrDefault(d => d.Id == id);
            if (item != null) _devCombo.SelectedItem = item;
        };
        split.Controls.Add(BuildCanvasHost(), 0, 0);

        var controls = new ScrollFlow { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true };
        CardLayout.Attach(controls);

        // --- efekt
        var fx = Ui.Flow(FlowDirection.TopDown);
        _effectCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Visible = false };
        foreach (var e in Effects) _effectCombo.Items.Add(L.T(e.Name));
        _effectCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_effectCombo.SelectedIndex < 0) return;
            _effectHelp.Text = L.T(Effects[_effectCombo.SelectedIndex].Help);
            _dirCombo.Enabled = Effects[_effectCombo.SelectedIndex].Type is EffectType.Wave or EffectType.GradientWave or EffectType.Visor or EffectType.Audio;
            for (int t = 0; t < _tiles.Count; t++) { _tiles[t].Selected = t == _effectCombo.SelectedIndex; _tiles[t].Invalidate(); }
            // odabrani efekt mora biti vidljiv: ako nije u odabranoj kategoriji, prijeđi na njegovu
            string effCat = EffectCategoryOf(Effects[_effectCombo.SelectedIndex].Type);
            if (_fxCat != "Sve" && _fxCat != effCat) ShowEffectCategory(effCat);
            else if (_fxGrid != null && _tiles[_effectCombo.SelectedIndex].Visible) _fxGrid.ScrollControlIntoView(_tiles[_effectCombo.SelectedIndex]);
            if (_loading) return;
            P.Lighting.Effect = Effects[_effectCombo.SelectedIndex].Type;
            LoadEffectParams();
            _c.LightingChanged(P);
        };
        _effectHelp = new Label { AutoSize = false, Width = 530, Height = 40, ForeColor = SystemColors.GrayText };
        _fxChips = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            MaximumSize = new Size(540, 0), Margin = new Padding(0, 0, 0, 4)
        };
        foreach (var cat in new[] { "Sve" }.Concat(EffectCategories))
        {
            var chip = new PaletteChip(cat, L.T(cat));
            chip.Click += (_, _) => ShowEffectCategory(chip.Key);
            _fxChips.Controls.Add(chip);
        }
        fx.Controls.Add(_fxChips);
        // mreža je visoka dva reda (najveća kategorija ima osam efekata); „Sve“ se pomiče kotačićem
        var tileGrid = _fxGrid = new FlowLayoutPanel { AutoScroll = true, WrapContents = true, Size = new Size(540, 124), Margin = new Padding(0, 4, 0, 4), BackColor = Theme.Surface };
        Color H(string h) => ColorTranslator.FromHtml(h);
        var previews = new[]
        {
            new[] { H("#ff3b5c"), H("#ff3b5c"), H("#34d0ff"), H("#34d0ff") },
            new[] { H("#0b2a3a"), H("#34d0ff"), H("#0b2a3a") },
            new[] { H("#34d0ff"), H("#8b7bff"), H("#ff3b5c"), H("#ff9f1a"), H("#ffe14d"), H("#3ddc84") },
            new[] { H("#8b7bff"), H("#ff3b5c") },
            new[] { H("#34d0ff"), H("#ff3b6b"), H("#34d0ff"), H("#34d0ff") },
            new[] { H("#34d0ff"), H("#ff3b6b"), H("#34d0ff"), H("#ff3b6b"), H("#34d0ff") },
            new[] { H("#22262e"), H("#ff4d6d"), H("#3ddc84"), H("#3ddc84"), H("#ff4d6d"), H("#22262e") },
            new[] { H("#1e3a5f"), H("#c47b3a"), H("#2f6b4f") },
            new[] { H("#22262e") },
            new[] { H("#3ddc84"), H("#3ddc84"), H("#ffe14d"), H("#ff4d6d"), H("#22262e") },
            new[] { H("#22262e"), H("#ff3b6b"), H("#ff3b6b"), H("#22262e") },
            new[] { H("#ff3b5c"), H("#ffe14d"), H("#3ddc84"), H("#34d0ff"), H("#8b7bff"), H("#ff3b5c") },
            new[] { H("#8b7bff"), H("#34d0ff"), H("#3ddc84"), H("#34d0ff"), H("#8b7bff") },
            new[] { H("#34d0ff"), H("#ff3b6b"), H("#34d0ff") },
            new[] { H("#0b0d12"), H("#ffffff"), H("#0b0d12"), H("#8b7bff"), H("#0b0d12") },
            new[] { H("#0b0d12"), H("#3ddc84"), H("#0b0d12"), H("#3ddc84"), H("#0b0d12") },
            new[] { H("#5a0000"), H("#ff1e00"), H("#ff8200"), H("#ffdc3c") },
            new[] { H("#0b0d12"), H("#0b0d12"), H("#ff3b5c"), H("#0b0d12") },
            new[] { H("#0b0d12"), H("#ffffff"), H("#0b0d12") },
            new[] { H("#ff3b5c"), H("#3ddc84"), H("#ffe14d"), H("#8b7bff"), H("#34d0ff") },
            new[] { H("#030616"), H("#28ff96"), H("#1ec8e6"), H("#9646ff"), H("#030616") },
            new[] { H("#ff288c"), H("#ff961e"), H("#28c8ff"), H("#ff288c") },
            new[] { H("#0e0003"), H("#ff1432"), H("#0e0003"), H("#ff1432"), H("#0e0003") },
            new[] { H("#020206"), H("#ffd000"), H("#020206"), H("#ff2a6d"), H("#020206") },
            new[] { H("#040828"), H("#00d2c8"), H("#fae628"), H("#ff1414") },
            new[] { H("#28e65a"), H("#28e65a"), H("#ff7814"), H("#060a08"), H("#060a08") },
            new[] { H("#ff141e"), H("#ff141e"), H("#143cff"), H("#143cff") },
            new[] { H("#020403"), H("#28ff5a"), H("#28ff5a"), H("#020403"), H("#ff283c") },
            new[] { H("#030308"), H("#468cff"), H("#030308"), H("#ffc83c"), H("#468cff") },
            new[] { H("#1446ff"), H("#28e650"), H("#ffdc1e"), H("#ff1414") },
            new[] { H("#030306"), H("#00c8ff"), H("#8b7bff"), H("#ff2a6d"), H("#030306") },
            new[] { H("#a096ff"), H("#a096ff"), H("#ffaa1e"), H("#030308"), H("#030308") },
            new[] { H("#020414"), H("#e6ff3c"), H("#2eb42e"), H("#ff8c1e"), H("#3c9cff") },
            new[] { H("#ff1e2e"), H("#2ee65a"), H("#ffc23a"), H("#2a7bff"), H("#ff1e2e"), H("#2ee65a") },
            new[] { H("#040a22"), H("#f2f8ff"), H("#040a22"), H("#bfd8ff") },
            new[] { H("#03140a"), H("#13a83c"), H("#ffc83a"), H("#13a83c"), H("#ff1e2e"), H("#13a83c") },
            new[] { H("#ff1e3c"), H("#ffffff"), H("#ff1e3c"), H("#ffffff"), H("#ff1e3c"), H("#ffffff") },
            new[] { H("#6e2a9e"), H("#ffb347"), H("#6e2a9e"), H("#e07ab8"), H("#0e5a2c") },
            new[] { H("#030519"), H("#3ad8ff"), H("#ff5a8a"), H("#ffc83a"), H("#ffe9a0"), H("#030519") },
            new[] { H("#030a1c"), H("#7cc8ff"), H("#ffffff"), H("#7cc8ff"), H("#030a1c") }
        };
        string[] shortNames = { L.T("Statično"), L.T("Disanje"), L.T("Val duge"), L.T("Izmjena boja"), L.T("Reakcija"), L.T("Valovi"), L.T("Zvuk (VU)"), L.T("Zaslon"), L.T("Isključeno"),
                                L.T("Spektar"), L.T("Bas puls"), L.T("Spirala"), L.T("Radijalna"), L.T("Gradijent"), L.T("Zvijezde"), L.T("Kiša"), L.T("Vatra"), L.T("Skener"), L.T("Munja"), L.T("Mozaik"),
                                L.T("Aurora"), L.T("Plazma"), L.T("Srce"), L.T("Vatromet"), L.T("Toplinska"), L.T("Tajmer"), L.T("Rotirka"), L.T("Zmija"), L.T("Život"), L.T("Temperatura"), L.T("Tekst"), L.T("Proždirač"), L.T("Slika"),
                                L.T("Lampice"), L.T("Snijeg"), L.T("Bor"), L.T("Štapić"), L.T("Advent"), L.T("Repatica"), L.T("Pahulja") };
        for (int i = 0; i < Effects.Length; i++)
        {
            int idx = i;
            var tile = new EffectTile(shortNames[i], previews[i]) { Size = new Size(124, 56) };
            tile.Click += (_, _) => _effectCombo.SelectedIndex = idx;
            _tiles.Add(tile);
            tileGrid.Controls.Add(tile);
        }
        fx.Controls.Add(HudScrollHost.Wrap(tileGrid));
        ShowEffectCategory(_fxCat);
        fx.Controls.Add(_effectCombo);
        fx.Controls.Add(_effectHelp);
        var param = Ui.Flow(FlowDirection.TopDown);

        var dials = Ui.Flow();
        _speed = new Dial(L.T("Brzina")) { Minimum = 1, Maximum = 100, Margin = new Padding(0, 0, 18, 0) };
        _speed.ValueChanged += (_, _) => { if (_loading) return; P.Lighting.Current.Speed = _speed.Value; _c.LightingChanged(P); };
        _bright = new Dial(L.T("Svjetlina")) { Minimum = 0, Maximum = 100, Margin = new Padding(0) };
        _bright.ValueChanged += (_, _) => { if (_loading) return; P.Lighting.Brightness = _bright.Value; _c.LightingChanged(P); };
        dials.Controls.Add(_speed);
        dials.Controls.Add(_bright);
        param.Controls.Add(dials);

        param.Controls.Add(Ui.Lbl(L.T("Smjer vala")));
        _dirCombo = new SegmentBar(new[] { "→", "←", "↓", "◎", "↑" },
            new[] { L.T("Lijevo → desno"), L.T("Desno → lijevo"), L.T("Gore → dolje"), L.T("Iz središta"), L.T("Dolje → gore") })
        { Width = 254, Margin = new Padding(3, 3, 3, 3) };
        _dirCombo.SelectedIndexChanged += (_, _) => { if (_loading) return; P.Lighting.Current.Direction = _dirCombo.SelectedIndex; _c.LightingChanged(P); };
        param.Controls.Add(_dirCombo);
        controls.Controls.Add(Ui.Group(L.T("Efekt"), fx));
        controls.Controls.Add(Ui.Group(L.T("Parametri"), param));

        // --- boje efekta
        var cols = Ui.Flow(FlowDirection.TopDown);
        _colorsTitle = new Label { AutoSize = true, Font = Theme.UiFont(10f, FontStyle.Bold), ForeColor = Theme.Text, Margin = new Padding(3, 0, 3, 8) };
        _rainbowChk = new CheckBox { Text = L.T("Duga (isključi za vlastite boje)"), AutoSize = true, Margin = new Padding(3, 2, 3, 8) };
        _rainbowChk.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            P.Lighting.Current.Rainbow = _rainbowChk.Checked;
            UpdateColorButtons();
            _c.LightingChanged(P);
        };
        _countRow = Ui.Flow();
        var countLbl = Ui.Lbl(L.T("Koristi boja:"));
        countLbl.Margin = new Padding(3, 10, 6, 3);
        _countSeg = new SegmentBar(new[] { "2", "4", "6", "8" },
            new[] { L.T("Dvije boje"), L.T("Četiri boje"), L.T("Šest boja"), L.T("Osam boja") })
        { Width = 160, Margin = new Padding(3, 3, 3, 6) };
        _countSeg.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _countSeg.SelectedIndex < 0) return;
            P.Lighting.Current.SetColorCount((_countSeg.SelectedIndex + 1) * 2);
            UpdateColorButtons();
            _c.LightingChanged(P);
        };
        _countSeg1 = new SegmentBar(new[] { "1", "2", "4", "6", "8" },
            new[] { L.T("Jedna boja"), L.T("Dvije boje"), L.T("Četiri boje"), L.T("Šest boja"), L.T("Osam boja") })
        { Width = 200, Margin = new Padding(3, 3, 3, 6) };
        _countSeg1.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _countSeg1.SelectedIndex < 0) return;
            P.Lighting.Current.SetColorCount(_countSeg1.SelectedIndex == 0 ? 1 : _countSeg1.SelectedIndex * 2);
            UpdateColorButtons();
            _c.LightingChanged(P);
        };
        _countRow.Controls.Add(countLbl);
        _countRow.Controls.Add(_countSeg);
        _countRow.Controls.Add(_countSeg1);
        var colGrid = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            MaximumSize = new Size(256, 0), Margin = new Padding(0)
        };
        for (int i = 0; i < _colBtns.Length; i++)
        {
            int idx = i;
            _colBtns[i] = Ui.Btn(L.F("Boja {0}", i + 1), (_, _) => PickConfigColor(idx), 122);
            colGrid.Controls.Add(_colBtns[i]);
        }
        _bgBtn = Ui.Btn(L.T("Pozadina"), (_, _) => PickConfigColor(-1), 250);
        _colorsNote = new Label { AutoSize = true, MaximumSize = new Size(250, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 0) };
        cols.Controls.Add(_colorsTitle);
        cols.Controls.Add(_rainbowChk);
        cols.Controls.Add(_countRow);
        cols.Controls.Add(colGrid);
        cols.Controls.Add(_bgBtn);
        cols.Controls.Add(_colorsNote);
        _tickerRow = Ui.Flow(FlowDirection.TopDown);
        _tickerRow.Margin = new Padding(0, 6, 0, 0);
        _tickerRow.Controls.Add(Ui.Lbl(L.T("Tekst:")));
        _tickerBox = new TextBox { Width = 250, MaxLength = 120, Margin = new Padding(3, 3, 3, 3) };
        _tickerBox.TextChanged += (_, _) =>
        {
            if (_loading) return;
            P.Lighting.Current.Text = _tickerBox.Text;
            _c.LightingChanged(P);
        };
        _tickerRow.Controls.Add(_tickerBox);
        _tickerRow.Controls.Add(Ui.Lbl(L.T("Font:")));
        _fontCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Margin = new Padding(3, 3, 3, 3) };
        foreach (var f in PixelFont.Fonts) _fontCombo.Items.Add(L.T(f.Name));
        _fontCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _fontCombo.SelectedIndex < 0) return;
            P.Lighting.Current.Font = PixelFont.Fonts[_fontCombo.SelectedIndex].Id;
            _c.LightingChanged(P);
        };
        _tickerRow.Controls.Add(_fontCombo);
        _spacingLbl = Ui.Lbl(L.F("Razmak između slova: {0}", PixelFont.DefaultSpacing));
        _tickerRow.Controls.Add(_spacingLbl);
        _spacingBar = new TrackBar { Width = 250, Minimum = 0, Maximum = 6, TickFrequency = 1, SmallChange = 1, LargeChange = 1, Margin = new Padding(0, 2, 0, 2) };
        _spacingBar.ValueChanged += (_, _) =>
        {
            _spacingLbl.Text = L.F("Razmak između slova: {0}", _spacingBar.Value);
            if (_loading) return;
            P.Lighting.Current.LetterSpacing = _spacingBar.Value;
            _c.LightingChanged(P);
        };
        _tickerRow.Controls.Add(_spacingBar);
        cols.Controls.Add(_tickerRow);
        _sensRow = Ui.Flow(FlowDirection.TopDown);
        _sensRow.Margin = new Padding(0, 6, 0, 0);
        _sensLbl = Ui.Lbl(L.F("Osjetljivost na bas: {0}", 50));
        _sensRow.Controls.Add(_sensLbl);
        _sensBar = new TrackBar { Width = 250, Minimum = 1, Maximum = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10, Value = 50, Margin = new Padding(0, 2, 0, 2) };
        _sensBar.ValueChanged += (_, _) =>
        {
            _sensLbl.Text = L.F("Osjetljivost na bas: {0}", _sensBar.Value);
            if (_loading) return;
            P.Lighting.Current.Sensitivity = _sensBar.Value;
            _c.LightingChanged(P);
        };
        _sensRow.Controls.Add(_sensBar);
        cols.Controls.Add(_sensRow);
        _pictureRow = Ui.Flow(FlowDirection.TopDown);
        _pictureRow.Margin = new Padding(0, 6, 0, 0);
        _pictureRow.Controls.Add(Ui.Lbl(L.T("Slika:")));
        _pictureCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Margin = new Padding(3, 3, 3, 3) };
        foreach (var art in PixelArt.All) _pictureCombo.Items.Add(L.T(art.Name));
        _pictureCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _pictureCombo.SelectedIndex < 0) return;
            P.Lighting.Current.Picture = PixelArt.All[_pictureCombo.SelectedIndex].Id;
            _c.LightingChanged(P);
        };
        _pictureRow.Controls.Add(_pictureCombo);
        cols.Controls.Add(_pictureRow);
        _lightsRow = Ui.Flow(FlowDirection.TopDown);
        _lightsRow.Margin = new Padding(0, 6, 0, 0);
        _lightsRow.Controls.Add(Ui.Lbl(L.T("Način lampica:")));
        _lightsCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Margin = new Padding(3, 3, 3, 3) };
        foreach (var m in EffectRenderer.LightsModes) _lightsCombo.Items.Add(L.T(m));
        _lightsCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _lightsCombo.SelectedIndex < 0) return;
            P.Lighting.Current.LightsMode = _lightsCombo.SelectedIndex;
            _c.LightingChanged(P);
        };
        _lightsRow.Controls.Add(_lightsCombo);
        cols.Controls.Add(_lightsRow);
        cols.Controls.Add(Ui.Btn(L.T("Zadane boje ovog efekta"), (_, _) => ResetEffectColors(false), 250));
        cols.Controls.Add(Ui.Btn(L.T("Zadane boje svih efekata"), (_, _) => ResetEffectColors(true), 250));
        controls.Controls.Add(Ui.Group(L.T("Boje efekta"), cols));
        _palCard = Ui.Group(L.T("Palete boja"), BuildPaletteCard());
        controls.Controls.Add(_palCard);

        // --- bojanje tipki
        var paint = Ui.Flow(FlowDirection.TopDown);
        _brushBtn = Ui.Btn(L.T("Kist: odaberi boju…"), (_, _) =>
        {
            var c = Ui.PickColor(this, _brush);
            if (c.HasValue) { _brush = c.Value; Ui.PaintSwatch(_brushBtn, _brush); }
        }, 250);
        Ui.PaintSwatch(_brushBtn, _brush);
        paint.Controls.Add(_brushBtn);
        paint.Controls.Add(Primary(Ui.Btn(L.T("Oboji odabrane tipke"), (_, _) => PaintSelected(_brush), 250)));
        paint.Controls.Add(Ui.Btn(L.T("Vrati odabrane na Boju 1"), (_, _) => PaintSelected(null), 250));
        paint.Controls.Add(Ui.Btn(L.T("Oboji SVE tipke kistom"), (_, _) =>
        {
            foreach (var k in _c.Keys) P.Lighting.KeyColors[k.Id] = ColorUtil.ToHex(_brush);
            _c.LightingChanged(P);
        }, 250));
        paint.Controls.Add(Ui.Btn(L.T("Obriši sve boje po tipkama"), (_, _) =>
        {
            P.Lighting.KeyColors.Clear();
            _c.LightingChanged(P);
        }, 250));
        _selInfo = new Label { AutoSize = false, Width = 250, Height = 36, ForeColor = SystemColors.GrayText };
        paint.Controls.Add(_selInfo);
        controls.Controls.Add(Ui.Group(L.T("Boje po tipkama"), paint));

        // --- brzi odabir
        var quick = Ui.Flow(FlowDirection.TopDown);
        quick.Controls.Add(Ui.Lbl(L.T("Klik = jedna tipka, povlačenje = više,\nCtrl+klik = dodaj/makni.")));
        void Q(string text, Func<KeyDef, bool> pred) =>
            quick.Controls.Add(Ui.Btn(text, (_, _) => _kbView.SelectWhere(pred, (ModifierKeys & Keys.Control) != 0), 200));
        Q(L.T("Sve"), _ => true);
        Q("Slova", k => k.Group == "letters");
        Q("Brojevi", k => k.Group == "num");
        Q("F tipke + Esc", k => k.Group == "f");
        Q("WASD", k => k.Id is "U1A" or "U04" or "U16" or "U07");
        Q("Strelice", k => k.Group == "arrows");
        Q("Numerička", k => k.Group == "numpad");
        Q("Navigacija", k => k.Group == "nav");
        Q("Modifikatori", k => k.Group == "mods");
        Q("G tipke + logo", k => k.Group is "g" or "logo");
        Q("Mediji i gornje tipke", k => k.Group is "media" or "top");
        Q("Miš", k => k.Group == "mouse");
        Q("Računalo", k => k.Group == "pc");
        Q("Memorija", k => k.Group == "ram");
        Q("WLED", k => k.Group == "wled");
        Q(L.T("Ostali RGB"), k => k.Group == "rgb");
        quick.Controls.Add(Ui.Btn(L.T("Poništi odabir"), (_, _) => _kbView.ClearSelection(), 200));
        controls.Controls.Add(Ui.Group(L.T("Brzi odabir (Ctrl = dodaj)"), quick));

        // --- raspored uređaja: položaj, oblik i smjer (o tome ovisi kako efekti prelaze s uređaja na uređaj)
        var layCard = Ui.Flow(FlowDirection.TopDown);
        layCard.Controls.Add(BuildCanvasModeRow());
        var lay = Ui.Flow(FlowDirection.TopDown);
        _lay2d = lay;
        layCard.Controls.Add(lay);
        _lay3d = Build3DControls();
        layCard.Controls.Add(_lay3d);
        _arrangeChk = new CheckBox { Text = L.T("Pomiči uređaje mišem po slici"), AutoSize = true };
        _arrangeChk.CheckedChanged += (_, _) =>
        {
            _kbView.ArrangeMode = _arrangeChk.Checked;
            _kbView.HighlightDevice = _arrangeChk.Checked ? (_devCombo.SelectedItem as DeviceItem)?.Id : null;
        };
        lay.Controls.Add(_arrangeChk);
        _devCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
        _devCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_arrangeChk.Checked) { _kbView.HighlightDevice = (_devCombo.SelectedItem as DeviceItem)?.Id; _kbView.Invalidate(); }
            LoadDevicePlacement();
        };
        lay.Controls.Add(_devCombo);
        var shapeRow = Ui.Flow();
        _devShape = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Margin = new Padding(3, 3, 6, 3) };
        _devShape.Items.AddRange(new object[] { L.T("Traka"), L.T("Krug") });
        _devShape.SelectedIndexChanged += (_, _) => SaveDevicePlacement(shapeChanged: true);
        _devVertical = new CheckBox { Text = L.T("Okomito"), AutoSize = true, Margin = new Padding(3, 6, 6, 3) };
        _devVertical.CheckedChanged += (_, _) => SaveDevicePlacement();
        shapeRow.Controls.Add(_devShape);
        shapeRow.Controls.Add(_devVertical);
        lay.Controls.Add(shapeRow);
        _devLinear = new CheckBox { Text = L.T("Krug svijetli linearno (redom LED-ica)"), AutoSize = true };
        _devLinear.CheckedChanged += (_, _) => SaveDevicePlacement();
        lay.Controls.Add(_devLinear);
        _devReverse = new CheckBox { Text = L.T("Obrnuti smjer LED-ica"), AutoSize = true };
        _devReverse.CheckedChanged += (_, _) => SaveDevicePlacement();
        lay.Controls.Add(_devReverse);
        _devMirror = new CheckBox { Text = L.T("Zrcalno (druga polovica ponavlja prvu)"), AutoSize = true };
        _devMirror.CheckedChanged += (_, _) => SaveDevicePlacement();
        lay.Controls.Add(_devMirror);
        var sizeRow = Ui.Flow();
        sizeRow.Controls.Add(new Label { Text = L.T("Veličina (0 = zadano):"), AutoSize = true, Margin = new Padding(3, 6, 6, 3) });
        _devSize = new NumericUpDown { Minimum = 0, Maximum = 40, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
        _devSize.ValueChanged += (_, _) => SaveDevicePlacement();
        sizeRow.Controls.Add(_devSize);
        lay.Controls.Add(sizeRow);
        lay.Controls.Add(Ui.Btn(L.T("Vrati zadani raspored"), (_, _) =>
        {
            // raspored se slaže ručno i dugo, pa se ne briše jednim slučajnim klikom
            if (MessageBox.Show(this, L.T("Vratiti sve uređaje na zadana mjesta, oblike i veličine? Trenutni raspored bit će izgubljen."),
                    L.T("Vrati zadani raspored"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                _c.ResetPlacements();
        }, 200));
        lay.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(260, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Postavi uređaje na slici kao što stoje u kućištu (ventilatori kao krug). Efekti poput vala i skenera tada glatko prelaze preko svih uređaja lijevo-desno ili gore-dolje.") + "\n" + L.T("WLED traka oko stola rasteže se za ručke na rubovima i kutovima okvira.")
        });
        controls.Controls.Add(Ui.Group(L.T("Raspored uređaja"), layCard));
        ApplyCanvasMode();

        split.Controls.Add(HudScrollHost.Wrap(controls), 0, 1);
        page.Controls.Add(split);
        _lightSplit = split;
        split.Resize += (_, _) => FitLightingSplit();
        return page;
    }

    private TableLayoutPanel _lightSplit;

    /// <summary>
    /// Slika uređaja dobiva najviše 56 % visine, ali ne više nego što joj treba pri trenutnoj širini.
    /// Na okomitom monitoru (uzak, visok prozor) tako ne ostaje prazan prostor oko slike, a kontrole dobiju ostatak.
    /// </summary>
    private void FitLightingSplit()
    {
        var split = _lightSplit;
        if (split == null || _kbView == null || split.Height <= 0) return;
        var host = _canvasHost ?? (Control)_kbView;
        int max = (int)(split.ClientSize.Height * 0.56f);
        // 3D prikaz nema prirodnu visinu: dobije najviše što smije
        int want = _view3d?.Visible == true ? max
            : _kbView.PreferredHeightFor(Math.Max(100, split.ClientSize.Width - host.Margin.Horizontal)) + host.Margin.Vertical;
        int h = want <= 0 ? max : Math.Clamp(want, Math.Min(_kbView.MinimumSize.Height, max), max);
        var row = split.RowStyles[0];
        if (row.SizeType == SizeType.Absolute && Math.Abs(row.Height - h) < 2) return;
        split.SuspendLayout();
        split.RowStyles[0] = new RowStyle(SizeType.Absolute, h);
        split.RowStyles[1] = new RowStyle(SizeType.Percent, 100);
        split.ResumeLayout();
    }

    private Size KbChipSize => new(LogicalToDeviceUnits(112), LogicalToDeviceUnits(60));
    private Size MouseChipSize => new(LogicalToDeviceUnits(92), LogicalToDeviceUnits(60));
    private const int CardChrome = 46 + 14;   // naslov i donji rub kartice (Card.Padding)

    private TableLayoutPanel _macroRoot;
    private FlowLayoutPanel _kbBankRow;
    private readonly ToolTip _chipTip = new();

    private Control BuildMacroTab()
    {
        var page = new Panel { Padding = new Padding(8), BackColor = Theme.Ground };
        _macroRoot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
        _macroRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(220)));   // pločice uređaja (visina se računa u FitMacroTop)
        _macroRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(66)));   // snimanje
        _macroRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));                          // sadržaj makroa
        _macroRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // ---- gornji red: pločica za svaki uređaj
        var devices = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        devices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
        devices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));

        // tipkovnica: banka M1–M3 i G1–G5
        var kbCard = new Card(L.T("Tipkovnica") + " · G815") { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 6) };
        var kbBody = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Surface, Margin = new Padding(0) };
        kbBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        kbBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kbBankRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 6) };
        _kbBankRow.Controls.Add(new Label { Text = L.T("Banka:"), AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 8, 8, 0) });
        _bankSeg = new SegmentBar(new[] { "M1", "M2", "M3" }, new[] { L.T("Banka M1"), L.T("Banka M2"), L.T("Banka M3") })
        {
            Size = new Size(LogicalToDeviceUnits(180), LogicalToDeviceUnits(30)), Margin = new Padding(0, 2, 12, 0)
        };
        _bankSeg.SelectedIndexChanged += (_, _) =>
        {
            if (_bankSeg.SelectedIndex < 0) return;
            _editBank = _bankSeg.SelectedIndex + 1;
            if (!_loading) _mouseSel = false;
            RefreshGList();
        };
        _kbBankRow.Controls.Add(_bankSeg);
        _chipTip.SetToolTip(_bankSeg, L.T("Na tipkovnici bankom upravljaju M1/M2/M3."));
        kbBody.Controls.Add(_kbBankRow, 0, 0);
        var gRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0) };
        for (int i = 0; i < 5; i++)
        {
            int g = i + 1;
            var ch = new MacroChip("G" + g) { Size = KbChipSize };
            ch.Click += (_, _) => SelectGMacro(g);
            _chipTip.SetToolTip(ch, L.F("Tipka G{0} na tipkovnici", g));
            _gChips[i] = ch;
            gRow.Controls.Add(ch);
        }
        kbBody.Controls.Add(gRow, 0, 1);
        kbCard.Controls.Add(kbBody);
        devices.Controls.Add(kbCard, 0, 0);

        // miš: tipke koje mogu imati vlastiti makro
        var msCard = new Card(L.T("Miš") + " · G502 X PLUS") { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 6) };
        _mouseChipRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0) };
        msCard.Controls.Add(_mouseChipRow);
        _mouseChipRow.SizeChanged += (_, _) => FitMacroTop();
        devices.Controls.Add(msCard, 1, 0);
        devices.SizeChanged += (_, _) => FitMacroTop();
        _macroRoot.Controls.Add(devices, 0, 0);

        // ---- snimanje i test
        var recCard = new Card("") { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var recRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Surface, Margin = new Padding(0) };
        _recBtn = Ui.Btn(L.T("● Snimi"), (_, _) => ToggleUiRecording(), 210);
        _recBtn.Margin = new Padding(0, 0, 10, 0);
        recRow.Controls.Add(_recBtn);
        _recDelays = new CheckBox { Text = L.T("Snimaj kašnjenja"), AutoSize = true, Margin = new Padding(6, 5, 16, 0) };
        _recDelays.CheckedChanged += (_, _) => { if (_loading) return; _c.Settings.RecordDelays = _recDelays.Checked; _c.SaveSoon(); };
        recRow.Controls.Add(_recDelays);
        var testBtn = Primary(Ui.Btn(L.T("▶ Testiraj (za 3 s)"), async (_, _) => await TestMacro(), 210));
        testBtn.Margin = new Padding(0, 0, 16, 0);
        recRow.Controls.Add(testBtn);
        foreach (var b in new[] { _recBtn, testBtn })
        {
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowOnly;
            b.MinimumSize = new Size(LogicalToDeviceUnits(210), 0);
        }
        _recInfo = new Label { AutoSize = true, ForeColor = Theme.DangerText, Margin = new Padding(0, 6, 0, 0) };
        recRow.Controls.Add(_recInfo);
        recRow.Controls.Add(new Label
        {
            Name = "recHint", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 6, 0, 0),
            Text = L.T("Na tipkovnici: MR, utipkaj slijed, pa G tipka za spremanje. Ponovni MR odustaje.")
        });
        recCard.Controls.Add(recRow);
        _macroRoot.Controls.Add(recCard, 0, 1);

        // ---- sadržaj makroa: veliki prozor ispod banki i snimanja
        var edCard = new Card(L.T("Sadržaj makroa")) { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
        var ed = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.Surface, Margin = new Padding(0) };
        ed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ed.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ed.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ed.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ed.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        ed.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var head = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 7, RowCount = 1, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 6) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _editorTitle = new Label { AutoSize = true, Font = Theme.Heading(12f), ForeColor = Theme.Accent, Margin = new Padding(0, 4, 18, 0) };
        head.Controls.Add(_editorTitle, 0, 0);
        head.Controls.Add(Ui.Lbl(L.T("Naziv:")), 1, 0);
        _macroName = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(3, 4, 12, 3) };
        _macroName.TextChanged += (_, _) =>
        {
            if (_loading || CurrentG == 0) return;
            Cur(true).Name = _macroName.Text;
            _c.SaveSoon();
            RefreshGListLabels();
        };
        head.Controls.Add(_macroName, 2, 0);
        head.Controls.Add(Ui.Lbl(L.T("Tipka radi:")), 3, 0);
        _actionCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(260), MaxDropDownItems = 12, Margin = new Padding(3, 4, 12, 3) };
        foreach (var a in MacroActions) _actionCombo.Items.Add(L.T(a.Name));
        _actionCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || CurrentG == 0 || _actionCombo.SelectedIndex < 0) return;
            Cur(true).Action = MacroActions[_actionCombo.SelectedIndex].Action;
            _c.SaveSoon();
            UpdateActionUi();
            RefreshGListLabels();
        };
        _chipTip.SetToolTip(_actionCombo, L.T("Makro izvodi korake ispod. Ostale radnje upravljaju SVITCEM i ne trebaju korake."));
        head.Controls.Add(_actionCombo, 4, 0);
        head.Controls.Add(Ui.Lbl(L.T("Način:")), 5, 0);
        _modeCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(250), Margin = new Padding(3, 4, 0, 3) };
        _modeCombo.Items.AddRange(new object[] { L.T("Jednom po pritisku"), L.T("Ponavljaj dok je tipka držana"), L.T("Uključi / isključi ponavljanje") });
        _modeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || CurrentG == 0 || _modeCombo.SelectedIndex < 0) return;
            Cur(true).Mode = (PlayMode)_modeCombo.SelectedIndex;
            _c.SaveSoon();
        };
        head.Controls.Add(_modeCombo, 6, 0);
        ed.Controls.Add(head, 0, 0);

        // napomena za tipku miša koja još ne pokreće svoj makro
        var noteRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 6), Visible = false };
        _editorNote = new Label { AutoSize = true, ForeColor = Theme.Warn, Margin = new Padding(0, 7, 12, 0) };
        noteRow.Controls.Add(_editorNote);
        _assignBtn = Ui.Btn(L.T("Dodijeli tipki na stranici Miš"), (_, _) => AssignMouseMacro());
        noteRow.Controls.Add(_assignBtn);
        ed.Controls.Add(noteRow, 0, 1);

        _steps = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Font = Theme.Mono(10.5f), SelectionMode = SelectionMode.MultiExtended, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = LogicalToDeviceUnits(36) };
        _steps.DrawItem += DrawStepItem;
        _steps.DoubleClick += (_, _) => EditStep();
        ed.Controls.Add(HudScrollHost.Wrap(_steps), 0, 3);

        _recSink = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Text = L.T("(ovdje je fokus tijekom snimanja)"), TabStop = false, Margin = new Padding(3, 6, 3, 0) };
        ed.Controls.Add(_recSink, 0, 4);

        // alatna traka s koracima iznad popisa (popis dobije punu širinu, a svi gumbi su uvijek vidljivi)
        var right = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 6) };
        _stepTools = right;
        _actionHint = new Label { AutoSize = true, ForeColor = Theme.Accent, Margin = new Padding(0, 6, 0, 6), Visible = false };
        right.Controls.Add(_actionHint);
        right.SetFlowBreak(_actionHint, true);
        right.Controls.Add(Ui.Btn(L.T("+ Tipka / kombinacija…"), (_, _) => AddKeyStep()));
        right.Controls.Add(Ui.Btn(L.T("+ Kašnjenje…"), (_, _) => AddDelayStep()));
        right.Controls.Add(Ui.Btn(L.T("+ Upiši tekst…"), (_, _) => AddTextStep()));
        right.Controls.Add(Ui.Btn(L.T("+ Pokreni program…"), (_, _) => AddRunStep()));
        right.Controls.Add(Ui.Btn(L.T("+ HTTP poziv (URL)…"), (_, _) => AddHttpStep()));
        right.Controls.Add(Ui.Btn(L.T("+ Unos vrijednosti…"), (_, _) => AddInputStep()));
        right.Controls.Add(new Label { Width = 12, Height = 4 });
        right.Controls.Add(Ui.Btn(L.T("Uredi korak"), (_, _) => EditStep()));
        right.Controls.Add(Ui.Btn(L.T("Gore"), (_, _) => MoveStep(-1)));
        right.Controls.Add(Ui.Btn(L.T("Dolje"), (_, _) => MoveStep(1)));
        right.Controls.Add(Ui.Btn(L.T("Ukloni odabrane korake"), (_, _) => RemoveSteps()));
        right.Controls.Add(Ui.Btn(L.T("Očisti makro"), (_, _) => ClearMacro()));
        foreach (var b in right.Controls.OfType<Button>())
        {
            // gumb je širok koliko mu tekst treba (prijevodi, DPI)
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(8, 2, 8, 2);
            b.Margin = new Padding(0, 0, 6, 6);
        }
        ed.Controls.Add(right, 0, 2);
        edCard.Controls.Add(ed);
        _macroRoot.Controls.Add(edCard, 0, 2);

        page.Controls.Add(_macroRoot);
        // na povratku na stranicu osvježi tipke miša (možda su na stranici Miš upravo upisane nove radnje)
        page.VisibleChanged += (_, _) =>
        {
            if (!page.Visible) return;
            RefreshGList(keepSelection: true);
            BeginInvoke(new Action(FitMacroTop));   // nakon rasporeda, kad su širine stvarne
        };
        return page;
    }

    /// <summary>Visina gornjeg reda prema broju redaka pločica miša (ovisi o širini prozora i DPI-ju).</summary>
    private void FitMacroTop()
    {
        var ms = MouseChipSize;
        // dok stranica još nije raspoređena širine su lažne (premale), pa bi gornji red narastao preko cijele stranice
        if (_macroRoot == null || !_macroRoot.Visible || _mouseChipRow.Width < ms.Width + 8 || (_gChips[0].Parent?.Width ?? 0) < LogicalToDeviceUnits(200)) return;
        int step = ms.Width + 8;
        int perRow = Math.Max(1, (_mouseChipRow.Width + 8) / step);
        int rows = Math.Max(1, (int)Math.Ceiling(Math.Max(1, _mouseChips.Count) / (double)perRow));
        int mouseH = rows * (ms.Height + 8);
        var ks = KbChipSize;
        int gRowW = Math.Max(1, _gChips[0].Parent?.Width ?? 1);
        // pet G pločica u jednom redu kad god stanu bar 80 px široke
        int kw = Math.Clamp((gRowW - 5 * 8 - 2) / 5, LogicalToDeviceUnits(80), ks.Width);
        ks = new Size(kw, ks.Height);
        foreach (var ch in _gChips) if (ch.Width != kw) ch.Width = kw;
        int kbRows = Math.Max(1, (int)Math.Ceiling(5 / (double)Math.Max(1, (gRowW + 8) / (ks.Width + 8))));
        int kbH = _kbBankRow.GetPreferredSize(Size.Empty).Height + _kbBankRow.Margin.Vertical + kbRows * (ks.Height + 8);
        int h = Math.Max(mouseH, kbH) + LogicalToDeviceUnits(CardChrome) + 6;
        if (Math.Abs(_macroRoot.RowStyles[0].Height - h) > 1) _macroRoot.RowStyles[0].Height = h;
    }

    private Control BuildProfilesTab()
    {
        var page = new Panel { Padding = new Padding(8), BackColor = Theme.Ground };
        // dvije pločice jedna do druge, visoke koliko treba (popisi imaju stalnu visinu, ne idu do dna)
        var row = new ScrollFlow { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, BackColor = Theme.Ground };
        CardLayout.Attach(row);

        // Aurora ima cijelu širinu prozora (izbornik je gore), pa popisi mogu biti širi
        bool wide = Theme.Kind == ThemeKind.Aurora;
        var left = Ui.Flow(FlowDirection.TopDown);
        _profList = new ListBox { Size = new Size(wide ? 500 : 440, 300), IntegralHeight = false, Margin = new Padding(3, 3, 3, 8) };
        _profList.SelectedIndexChanged += (_, _) => RefreshApps();
        var profHost = HudScrollHost.Wrap(_profList);
        left.Controls.Add(profHost);
        var pb = Ui.Flow();
        pb.MaximumSize = new Size(452, 0);
        pb.Controls.Add(Ui.Btn(L.T("Novi"), (_, _) => NewProfile(false)));
        pb.Controls.Add(Ui.Btn(L.T("Dupliciraj"), (_, _) => NewProfile(true)));
        pb.Controls.Add(Ui.Btn(L.T("Preimenuj"), (_, _) => RenameProfile()));
        pb.Controls.Add(Ui.Btn(L.T("Obriši"), (_, _) => DeleteProfile()));
        pb.Controls.Add(Ui.Btn(L.T("Koristi i uređuj ovaj"), (_, _) =>
        {
            if (SelectedProfile is { } sp) { _c.SetActiveProfile(sp.Name); ReloadAll(); }
        }));
        left.Controls.Add(pb);
        var leftCard = Ui.Group(L.T("Profili"), left);
        row.Controls.Add(leftCard);

        var right = Ui.Flow(FlowDirection.TopDown);
        _autoSwitch = new CheckBox { Text = L.T("Automatski mijenjaj profil prema aktivnoj aplikaciji"), AutoSize = true };
        _autoSwitch.CheckedChanged += (_, _) => { if (_loading) return; _c.Settings.AutoSwitch = _autoSwitch.Checked; _c.SaveSoon(); };
        right.Controls.Add(_autoSwitch);
        _effLabel = new Label { AutoSize = true, MaximumSize = new Size(wide ? 640 : 520, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 10) };
        right.Controls.Add(_effLabel);
        right.Controls.Add(Ui.Lbl(L.T("Aplikacije koje uključuju odabrani profil:")));
        _appList = new ListBox { Size = new Size(wide ? 640 : 520, 200), IntegralHeight = false, Margin = new Padding(3, 3, 3, 8) };
        var appHost = HudScrollHost.Wrap(_appList);
        right.Controls.Add(appHost);
        var ab = Ui.Flow();
        ab.Controls.Add(Ui.Btn(L.T("Dodaj iz pokrenutih…"), (_, _) => AddAppFromRunning()));
        ab.Controls.Add(Ui.Btn(L.T("Dodaj .exe…"), (_, _) => AddAppFromFile()));
        ab.Controls.Add(Ui.Btn(L.T("Ukloni"), (_, _) => RemoveApp()));
        right.Controls.Add(ab);
        var rightCard = Ui.Group(L.T("Aplikacije"), right);
        row.Controls.Add(rightCard);

        // obje pločice iste visine: popis aplikacija nadoknadi razliku
        bool fitting = false;
        row.Layout += (_, _) =>
        {
            if (fitting) return;
            fitting = true;
            try
            {
                int d = leftCard.Height - rightCard.Height;
                if (d != 0 && appHost.Height + d >= 120) appHost.Height += d;
            }
            finally
            {
                fitting = false;
            }
        };

        page.Controls.Add(HudScrollHost.Wrap(row));
        return page;
    }

    // ---- tipkovnica nakon izlaza
    private ComboBox _exitMode, _exitPalette, _exitEffect;
    private Button _exitColorBtn;
    private NumericUpDown _exitSpeed;
    private Label _exitSpeedLbl, _exitNote, _exitLbl;
    private static readonly Padding SettingsComboMargin = new(3, 3, 3, 5);
    private static readonly string[] ExitModes = { "dark", "onboard", "color", "palette", "effect" };
    private List<(string Id, string Name)> _exitPalettes = new();

    private Control BuildExitKeyboardRow()
    {
        var box = Ui.Flow(FlowDirection.TopDown);
        var row = Ui.Flow(FlowDirection.LeftToRight);
        row.Margin = new Padding(0, 4, 0, 2);
        _exitLbl = Ui.Lbl(L.T("Tipkovnica nakon izlaza:"));
        row.Controls.Add(_exitLbl);
        _exitMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Margin = SettingsComboMargin };
        _exitMode.Items.AddRange(new object[]
        {
            L.T("ugašena"), L.T("ugrađeni profil tipkovnice"), L.T("jedna boja"), L.T("paleta boja"), L.T("ugrađeni efekt tipkovnice")
        });
        _exitMode.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _exitMode.SelectedIndex < 0) return;
            _c.Settings.ExitKeyboard = ExitModes[_exitMode.SelectedIndex];
            _c.SaveSoon();
            UpdateExitRow();
        };
        row.Controls.Add(_exitMode);

        _exitColorBtn = Ui.Btn(L.T("Boja"), (_, _) =>
        {
            var c = Ui.PickColor(this, ColorUtil.Parse(_c.Settings.ExitColor));
            if (!c.HasValue) return;
            _c.Settings.ExitColor = ColorUtil.ToHex(c.Value);
            Ui.PaintSwatch(_exitColorBtn, c.Value);
            _c.SaveSoon();
        }, 90);
        row.Controls.Add(_exitColorBtn);

        _exitPalette = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        _exitPalette.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _exitPalette.SelectedIndex < 0) return;
            _c.Settings.ExitPalette = _exitPalettes[_exitPalette.SelectedIndex].Id;
            _c.SaveSoon();
        };
        row.Controls.Add(_exitPalette);

        _exitEffect = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        _exitEffect.Items.AddRange(new object[] { L.T("izmjena boja (duga)"), L.T("disanje odabranom bojom") });
        _exitEffect.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _exitEffect.SelectedIndex < 0) return;
            _c.Settings.ExitEffect = _exitEffect.SelectedIndex == 1 ? "breathe" : "cycle";
            _c.SaveSoon();
            UpdateExitRow();
        };
        row.Controls.Add(_exitEffect);
        _exitSpeedLbl = new Label { AutoSize = true, Margin = new Padding(8, 7, 3, 3), Text = L.T("Trajanje kruga (s):") };
        row.Controls.Add(_exitSpeedLbl);
        _exitSpeed = new NumericUpDown { Minimum = 1, Maximum = 20, Width = 56 };
        _exitSpeed.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.ExitEffectSeconds = (int)_exitSpeed.Value;
            _c.SaveSoon();
        };
        row.Controls.Add(_exitSpeed);
        box.Controls.Add(row);

        _exitNote = new Label { AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) };
        box.Controls.Add(_exitNote);
        return box;
    }

    private void LoadExitKeyboard()
    {
        var s = _c.Settings;
        _exitPalettes = Palettes.All.Select(p => (p.Id, L.T(p.Name)))
            .Concat(s.CustomPalettes.Where(p => p != null).Select(p => (p.Id, p.Name)))
            .ToList();
        _exitPalette.Items.Clear();
        foreach (var p in _exitPalettes) _exitPalette.Items.Add(p.Name);
        _exitPalette.SelectedIndex = Math.Max(0, _exitPalettes.FindIndex(p => p.Id == s.ExitPalette));
        _exitMode.SelectedIndex = Math.Max(0, Array.IndexOf(ExitModes, s.ExitKeyboard));
        _exitEffect.SelectedIndex = s.ExitEffect == "breathe" ? 1 : 0;
        _exitSpeed.Value = Math.Clamp(s.ExitEffectSeconds, 1, 20);
        Ui.PaintSwatch(_exitColorBtn, ColorUtil.Parse(s.ExitColor));
        UpdateExitRow();
    }

    private void UpdateExitRow()
    {
        string m = _c.Settings.ExitKeyboard;
        bool breathe = _c.Settings.ExitEffect == "breathe";
        _exitColorBtn.Visible = m == "color" || (m == "effect" && breathe);
        _exitPalette.Visible = m == "palette";
        _exitEffect.Visible = _exitSpeed.Visible = _exitSpeedLbl.Visible = m == "effect";
        _exitNote.Text = m switch
        {
            "onboard" => L.T("Tipkovnica se vraća na efekt spremljen u njoj (npr. iz G HUB-a)."),
            "color" => L.T("Sve tipke ostaju svijetliti odabranom bojom dok se računalo ne ugasi."),
            "palette" => L.T("Tipke ostaju u prijelazu boja palete, slijeva nadesno."),
            "effect" => L.T("Efekt izvodi sama tipkovnica, pa radi i kad SVITAC nije pokrenut. Ako ga tipkovnica ne prihvati, ostaje odabrana boja (detalji u log.txt)."),
            _ => L.T("Sve tipke se ugase. SVITAC čeka da tipkovnica potvrdi crnu sliku prije zatvaranja."),
        };
    }

    private ComboBox _audioCombo;
    private List<string> _audioIds = new();

    /// <summary>Puni izbornik izlaza zvuka (popis se osvježava pri svakom otvaranju).</summary>
    private void FillAudioDevices()
    {
        if (_audioCombo == null) return;
        bool was = _loading;
        _loading = true;
        try
        {
            var devs = AudioDevices.List();
            string sel = _c.Settings.AudioDevice;
            _audioCombo.BeginUpdate();
            _audioCombo.Items.Clear();
            _audioIds = devs.Select(d => d.Id).ToList();
            _audioCombo.Items.Add(L.T("Zadani izlaz u Windowsima"));
            foreach (var d in devs) _audioCombo.Items.Add(d.Input ? L.F("Ulaz: {0}", d.Name) : d.Name);
            int idx = sel == null ? 0 : _audioIds.IndexOf(sel) + 1;
            if (sel != null && idx == 0)
            {
                // odabrani uređaj trenutno nije spojen: ostaje odabran, ali se vidi da ga nema
                _audioIds.Add(sel);
                _audioCombo.Items.Add(L.T("Odabrani uređaj (nije spojen)"));
                idx = _audioCombo.Items.Count - 1;
            }
            _audioCombo.SelectedIndex = idx;
            _audioCombo.EndUpdate();
        }
        finally { _loading = was; }
    }

    private Control BuildSettingsTab()
    {
        var page = new Panel { Padding = new Padding(8), BackColor = Theme.Ground };
        var flow = new ScrollFlow { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };

        var general = Ui.Flow(FlowDirection.TopDown);
        _autostart = new CheckBox { Text = L.T("Pokreni s Windowsima (u trayu)"), AutoSize = true };
        _autostart.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            try { Autostart.Set(_autostart.Checked); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Autostart", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        general.Controls.Add(_autostart);
        _lightsOffOnExit = new CheckBox { Text = L.T("Pri izlazu ugasi LED-ice miša, računala i memorije"), AutoSize = true };
        _lightsOffOnExit.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.LightsOffOnExit = _lightsOffOnExit.Checked;
            _c.SaveSoon();
        };
        general.Controls.Add(_lightsOffOnExit);
        general.Controls.Add(BuildExitKeyboardRow());
        _lightsOffWithDisplays = new CheckBox { Text = L.T("Ugasi rasvjetu kad se monitori ugase (štednja energije) i upali je kad se upale"), AutoSize = true };
        _lightsOffWithDisplays.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.LightsOffWithDisplays = _lightsOffWithDisplays.Checked;
            _c.DisplaySettingsChanged();
        };
        general.Controls.Add(_lightsOffWithDisplays);
        _bankLedsOff = new CheckBox { Text = L.T("Ugasi lampice M1–M3 na tipkovnici (MR svijetli samo dok se snima makro)"), AutoSize = true };
        _bankLedsOff.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.BankLedsOff = _bankLedsOff.Checked;
            _c.ApplyBankLeds();
            _c.SaveSoon();
        };
        general.Controls.Add(_bankLedsOff);

        var langRow = Ui.Flow();
        langRow.Margin = new Padding(0, 4, 0, 4);
        var langLbl = Ui.Lbl(L.T("Jezik / Language:"));
        langRow.Controls.Add(langLbl);
        _langCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = SettingsComboMargin };
        _langCombo.Items.Add(L.T("Prema Windowsima") + $" ({L.Languages.First(x => x.Code == L.SystemLanguage).Name})");
        foreach (var (_, name) in L.Languages) _langCombo.Items.Add(name);
        _langCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _langCombo.SelectedIndex < 0) return;
            string code = _langCombo.SelectedIndex == 0 ? "" : L.Languages[_langCombo.SelectedIndex - 1].Code;
            if (code == _c.Settings.Language) return;
            _c.Settings.Language = code;
            _c.SaveSoon();
            L.Init(code);
            // prozor se ponovno složi na novom jeziku
            BeginInvoke(() => TrayContext.Current?.ReopenForm());
        };
        langRow.Controls.Add(_langCombo);
        general.Controls.Add(langRow);

        var themeRow = Ui.Flow();
        themeRow.Margin = new Padding(0, 4, 0, 4);
        var themeLbl = Ui.Lbl(L.T("Izgled:"));
        themeRow.Controls.Add(themeLbl);
        _themeCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = SettingsComboMargin };
        foreach (var (_, name, _) in Themes) _themeCombo.Items.Add(L.T(name));
        _themeHelp = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(8, 8, 0, 0) };
        _themeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_themeCombo.SelectedIndex < 0) return;
            _themeHelp.Text = L.T(Themes[_themeCombo.SelectedIndex].Help);
            if (_loading) return;
            var kind = Themes[_themeCombo.SelectedIndex].Kind;
            string id = Theme.Id(kind);
            if (id == (string.IsNullOrEmpty(_c.Settings.UiTheme) ? "hud" : _c.Settings.UiTheme)) return;
            _c.Settings.UiTheme = id;
            _c.SaveSoon();
            Theme.Use(kind);
            // prozor se ponovno složi u novom izgledu
            BeginInvoke(() => TrayContext.Current?.ReopenForm());
        };
        themeRow.Controls.Add(_themeCombo);
        themeRow.Controls.Add(_themeHelp);
        general.Controls.Add(themeRow);

        var row = Ui.Flow();
        row.Margin = new Padding(0, 4, 0, 6);
        var layoutLbl = Ui.Lbl(L.T("Raspored tipkovnice:"));
        row.Controls.Add(layoutLbl);
        _layoutCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = SettingsComboMargin };
        _layoutCombo.Items.AddRange(new object[] { L.T("ISO (hrvatski / EU)"), L.T("ANSI (US)") });
        _layoutCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.Layout = _layoutCombo.SelectedIndex == 1 ? "ANSI" : "ISO";
            _c.RebuildKeys();
            _c.SaveSoon();
            ReloadKeys();
        };
        row.Controls.Add(_layoutCombo);
        row.Controls.Add(Ui.Lbl(L.T("   Osvježavanje (FPS):")));
        _fps = new NumericUpDown { Minimum = 5, Maximum = 60, Width = 60, Margin = new Padding(3, 5, 3, 3) };
        _fps.ValueChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.Fps = (int)_fps.Value;
            _c.Engine.Fps = _c.Settings.Fps;
            _c.SaveSoon();
        };
        row.Controls.Add(_fps);
        general.Controls.Add(row);

        // izlaz zvuka s kojeg Zvuk (VU metar), Spektar i Bas puls hvataju zvuk
        var audioRow = Ui.Flow();
        audioRow.Margin = new Padding(0, 4, 0, 6);
        var audioLbl = Ui.Lbl(L.T("Zvuk za zvučne efekte:"));
        audioRow.Controls.Add(audioLbl);
        _audioCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, Margin = SettingsComboMargin };
        _audioCombo.DropDown += (_, _) => FillAudioDevices();
        _audioCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _audioCombo.SelectedIndex < 0) return;
            string id = _audioCombo.SelectedIndex == 0 ? null : _audioIds[_audioCombo.SelectedIndex - 1];
            if (id == _c.Settings.AudioDevice) return;
            _c.Settings.AudioDevice = id;
            AudioDevices.SelectedId = id;
            Log.Write("Zvuk: izlaz za zvučne efekte → " + (id == null ? "zadani izlaz u Windowsima" : _audioCombo.Text));
            _c.SaveSoon();
        };
        audioRow.Controls.Add(_audioCombo);
        general.Controls.Add(audioRow);
        general.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6),
            Text = L.T("Uređaj na kojem svira glazba (zvučnici, slušalice …). Zvuk (VU metar), Spektar i Bas puls slušaju zvuk koji ide na njega. Neki virtualni izlazi (npr. Voicemeeter VAIO) ne daju zvuk za snimanje: tada odaberi stvarne zvučnike ili ulaz (npr. „Ulaz: Voicemeeter Out B1“). Ako odabrani uređaj nije spojen, koristi se zadani izlaz u Windowsima.")
        });
        // padajući izbornici poravnati po lijevom rubu: sve oznake u stupcu iste širine
        var rowLabels = new[] { _exitLbl, langLbl, themeLbl, layoutLbl, audioLbl };
        void AlignLabels()
        {
            int w = rowLabels.Max(l => l.PreferredWidth) + 6;
            foreach (var l in rowLabels) if (l.MinimumSize.Width != w) l.MinimumSize = new Size(w, 0);
        }
        AlignLabels();
        general.HandleCreated += (_, _) => AlignLabels();
        flow.Controls.Add(Ui.Group(L.T("Općenito"), general));

        var dev = Ui.Flow(FlowDirection.TopDown);
        _devInfo = new Label { AutoSize = true, MaximumSize = new Size(900, 0) };
        dev.Controls.Add(_devInfo);
        var devBtns = Ui.Flow();
        devBtns.Controls.Add(Ui.Btn(L.T("Ponovno spoji"), (_, _) => _c.Reconnect()));
        devBtns.Controls.Add(Ui.Btn(L.T("Otvori mapu s postavkama i logom"), (_, _) =>
        {
            Directory.CreateDirectory(SettingsStore.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{SettingsStore.Folder}\"") { UseShellExecute = true });
        }));
        dev.Controls.Add(devBtns);
        dev.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Logitech G HUB mora biti potpuno zatvoren (i iz traya) jer inače preuzima tipkovnicu. Kad se SVITAC zatvori, tipkovnica se vraća na svoje ugrađene postavke.")
        });
        flow.Controls.Add(Ui.Group(L.T("Uređaj"), dev));

        var zones = Ui.Flow(FlowDirection.TopDown);
        zones.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0),
            Text = L.T("Ako neka tipka ne svijetli ili svijetli kriva: uključi ispitivač, mijenjaj broj zone dok ne zasvijetli željena tipka (samo ona će svijetliti bijelo), odaberi tu tipku na popisu i klikni \"Pridruži\".")
        });
        var zr = Ui.Flow();
        _zoneTest = new CheckBox { Text = L.T("Ispitivač zona uključen"), AutoSize = true, Margin = new Padding(3, 7, 10, 3) };
        _zoneTest.CheckedChanged += (_, _) => _c.Engine.TestZone = _zoneTest.Checked ? (int)_zoneNum.Value : -1;
        zr.Controls.Add(_zoneTest);
        zr.Controls.Add(Ui.Lbl(L.T("Zona:")));
        _zoneNum = new NumericUpDown { Minimum = 0, Maximum = 255, Hexadecimal = true, Width = 70 };
        _zoneNum.ValueChanged += (_, _) => { if (_zoneTest.Checked) _c.Engine.TestZone = (int)_zoneNum.Value; };
        zr.Controls.Add(_zoneNum);
        zr.Controls.Add(Ui.Lbl("  Tipka:"));
        _zoneKey = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        zr.Controls.Add(_zoneKey);
        zr.Controls.Add(Ui.Btn(L.T("Pridruži"), (_, _) =>
        {
            if (_zoneKey.SelectedItem is not KeyDef k) return;
            _c.Settings.ZoneOverrides[k.Id] = (int)_zoneNum.Value;
            _c.RebuildKeys();
            _c.SaveSoon();
            ReloadKeys();
        }));
        zr.Controls.Add(Ui.Btn(L.T("Vrati sve zone na zadano"), (_, _) =>
        {
            _c.Settings.ZoneOverrides.Clear();
            _c.RebuildKeys();
            _c.SaveSoon();
            ReloadKeys();
        }));
        zones.Controls.Add(zr);

        // pomoćnik: prolaz kroz zone koje još nisu pridružene nijednoj tipki
        var zr2 = Ui.Flow();
        zr2.Controls.Add(Ui.Btn(L.T("◀ Prethodna slobodna"), (_, _) => StepZone(-1)));
        zr2.Controls.Add(Ui.Btn(L.T("Sljedeća slobodna ▶"), (_, _) => StepZone(1)));
        _zoneAuto = new CheckBox { Text = L.T("Automatski prolaz (1 s po zoni)"), AutoSize = true, Margin = new Padding(12, 9, 10, 3) };
        _zoneAuto.CheckedChanged += (_, _) =>
        {
            if (_zoneAuto.Checked) { _zoneTest.Checked = true; _zoneTimer.Start(); }
            else _zoneTimer.Stop();
        };
        zr2.Controls.Add(_zoneAuto);
        zones.Controls.Add(zr2);
        zones.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Za medijske tipke, tipku za svjetlinu i tipku za igre: odaberi tipku na popisu, uključi automatski prolaz i kad ta tipka zasvijetli bijelo, isključi prolaz (po potrebi vrati se korak gumbom ◀) pa klikni \"Pridruži\".")
        });
        _zoneTimer.Tick += (_, _) => StepZone(1);
        flow.Controls.Add(Ui.Group(L.T("Ispitivač i ispravak zona"), zones));

        // ---- miš
        var mouse = Ui.Flow(FlowDirection.TopDown);
        _mouseEnable = new CheckBox { Text = L.T("Upravljaj osvjetljenjem Logitech miša (LIGHTSPEED ili kabel)"), AutoSize = true };
        _mouseEnable.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.MouseEnabled = _mouseEnable.Checked;
            _c.MouseSettingsChanged();
        };
        mouse.Controls.Add(_mouseEnable);
        var mr = Ui.Flow();
        _mouseFollow = new RadioButton { Text = L.T("Prati efekt tipkovnice"), AutoSize = true, Margin = new Padding(3, 9, 16, 3) };
        _mouseSolid = new RadioButton { Text = L.T("Jedna boja:"), AutoSize = true, Margin = new Padding(3, 9, 6, 3) };
        _mouseFollow.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.MouseFollow = _mouseFollow.Checked;
            _c.MouseSettingsChanged();
        };
        _mouseColorBtn = Ui.Btn(L.T("Boja miša"), (_, _) =>
        {
            var col = Ui.PickColor(this, ColorUtil.Parse(_c.Settings.MouseColor));
            if (!col.HasValue) return;
            _c.Settings.MouseColor = ColorUtil.ToHex(col.Value);
            Ui.PaintSwatch(_mouseColorBtn, col.Value);
            _mouseSolid.Checked = true;
            _c.Settings.MouseFollow = false;
            _c.MouseSettingsChanged();
        }, 140);
        mr.Controls.Add(_mouseFollow);
        mr.Controls.Add(_mouseSolid);
        mr.Controls.Add(_mouseColorBtn);
        mouse.Controls.Add(mr);
        _mouseHost = new CheckBox
        {
            Text = L.T("Potpuna kontrola (host način) – uključi ako miš ne mijenja boju. Dok program radi, DPI i tipke miša rade po tvorničkim postavkama."),
            AutoSize = true, MaximumSize = new Size(900, 0), Margin = new Padding(3, 8, 3, 3)
        };
        _mouseHost.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.MouseHostMode = _mouseHost.Checked;
            _c.MouseSettingsChanged();
        };
        mouse.Controls.Add(_mouseHost);
        _mouseStatus = new Label { AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3) };
        mouse.Controls.Add(_mouseStatus);
        mouse.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Kad miš prati efekt, nalazi se „desno od numeričke tipkovnice“, pa val, vatra ili spektar prelaze i na njega. DPI i tipke miša ostaju kako su namješteni u samom mišu. G HUB mora biti zatvoren.")
        });
        flow.Controls.Add(Ui.Group(L.T("Miš"), mouse));

        // ---- računalo (ASRock RGB na matičnoj ploči)
        var pc = Ui.Flow(FlowDirection.TopDown);
        _pcEnable = new CheckBox { Text = L.T("Upravljaj RGB osvjetljenjem računala (ASRock Polychrome, ARGB i RGB headeri na ploči)"), AutoSize = true };
        _pcEnable.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.PcEnabled = _pcEnable.Checked;
            _c.PcSettingsChanged();
        };
        pc.Controls.Add(_pcEnable);
        var pr = Ui.Flow();
        _pcFollow = new RadioButton { Text = L.T("Prati efekt tipkovnice"), AutoSize = true, Margin = new Padding(3, 9, 16, 3) };
        _pcSolid = new RadioButton { Text = L.T("Jedna boja:"), AutoSize = true, Margin = new Padding(3, 9, 6, 3) };
        _pcFollow.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.PcFollow = _pcFollow.Checked;
            _c.PcSettingsChanged();
        };
        _pcColorBtn = Ui.Btn(L.T("Boja računala"), (_, _) =>
        {
            var col = Ui.PickColor(this, ColorUtil.Parse(_c.Settings.PcColor));
            if (!col.HasValue) return;
            _c.Settings.PcColor = ColorUtil.ToHex(col.Value);
            Ui.PaintSwatch(_pcColorBtn, col.Value);
            _pcSolid.Checked = true;
            _c.Settings.PcFollow = false;
            _c.PcSettingsChanged();
        }, 140);
        pr.Controls.Add(_pcFollow);
        pr.Controls.Add(_pcSolid);
        pr.Controls.Add(_pcColorBtn);
        pc.Controls.Add(pr);
        _pcSwap = new CheckBox { Text = L.T("Zamijeni crvenu i zelenu (ako ventilatori pokazuju zeleno umjesto crvenog)"), AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        _pcSwap.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.PcSwapRG = _pcSwap.Checked;
            _c.PcSettingsChanged();
        };
        pc.Controls.Add(_pcSwap);
        var lr = Ui.Flow();
        lr.Controls.Add(new Label { Text = L.T("Broj LED-ica na izlazu:"), AutoSize = true, Margin = new Padding(3, 9, 6, 3) });
        _pcChannel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = new Padding(3, 5, 6, 3) };
        _pcLeds = new NumericUpDown { Minimum = 0, Maximum = 100, Width = 70, Margin = new Padding(3, 5, 6, 3) };
        _pcChannel.SelectedIndexChanged += (_, _) =>
        {
            if (_pcChannel.SelectedItem is not AsrockChannel ch) return;
            _pcLeds.Value = Math.Clamp(ch.LedCount, 0, 100);
            _pcLeds.Enabled = _pcWrite.Enabled = ch.Addressable;
        };
        lr.Controls.Add(_pcChannel);
        lr.Controls.Add(_pcLeds);
        _pcWrite = Ui.Btn(L.T("Upiši u kontroler"), (_, _) =>
        {
            if (_pcChannel.SelectedItem is not AsrockChannel ch || !ch.Addressable) return;
            _c.SetPcLedCount(ch.ZoneType, (int)_pcLeds.Value);
        }, 160);
        lr.Controls.Add(_pcWrite);
        pc.Controls.Add(lr);
        _pcStatus = new Label { AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3) };
        pc.Controls.Add(_pcStatus);
        pc.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Svaki izlaz kontrolera crta se sa svim svojim LED-icama, pa efekti glatko prelaze i na ventilatore i LED trake. Položaj, oblik (traka ili krug) i smjer namještaju se na kartici Osvjetljenje → Raspored uređaja. Broj LED-ica mijenja se samo za ARGB izlaze: upisuje se u kontroler na ploči i vrijedi i za ASRockov program. Pri izlazu iz programa ploča se vraća na svoje prijašnje osvjetljenje. ASRock Polychrome Sync mora biti zatvoren.")
        });
        // ---- memorija (Kingston Fury) – zasad samo dijagnostika, bez upisa
        var ram = Ui.Flow(FlowDirection.TopDown);
        _ramEnable = new CheckBox { Text = L.T("Upravljaj osvjetljenjem memorije (Kingston Fury) – prati efekte"), AutoSize = true };
        _ramEnable.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            _c.Settings.RamEnabled = _ramEnable.Checked;
            _c.RamSettingsChanged();
        };
        ram.Controls.Add(_ramEnable);
        _ramStatus = new Label { AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3) };
        ram.Controls.Add(_ramStatus);
        var ramStatus = new Label { AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3), Text = L.T("Nije ispitano.") };
        Button ramBtn = null;
        ramBtn = Ui.Btn(L.T("Ispitaj RAM (samo čitanje)"), async (_, _) =>
        {
            ramBtn.Enabled = false;
            ramStatus.Text = L.T("Ispitujem SMBus…");
            try { ramStatus.Text = await Task.Run(RamProbe.Run) + L.T("  Detalji su u log.txt."); }
            catch (Exception ex) { ramStatus.Text = L.T("Greška: ") + ex.Message; }
            finally { ramBtn.Enabled = true; }
        }, 220);
        ram.Controls.Add(ramBtn);
        Button reviveBtn = null;
        reviveBtn = Ui.Btn(L.T("Oživi tamni modul"), async (_, _) =>
        {
            reviveBtn.Enabled = false;
            ramStatus.Text = L.T("Tražim module s više pokušaja…");
            try { ramStatus.Text = await _c.ReviveRamAsync() + L.T("  Detalji su u log.txt."); }
            catch (Exception ex) { ramStatus.Text = L.T("Greška: ") + ex.Message; }
            finally { reviveBtn.Enabled = true; }
        }, 220);
        ram.Controls.Add(reviveBtn);
        Button dumpBtn = null;
        dumpBtn = Ui.Btn(L.T("Snimi RGB registre (samo čitanje)"), async (_, _) =>
        {
            dumpBtn.Enabled = false;
            ramStatus.Text = L.T("Čitam RGB registre memorije…");
            try { ramStatus.Text = await Task.Run(RamProbe.DumpRgb); }
            catch (Exception ex) { ramStatus.Text = L.T("Greška: ") + ex.Message; }
            finally { dumpBtn.Enabled = true; }
        }, 260);
        ram.Controls.Add(dumpBtn);
        if (!PawnIoHost.IsElevated)
        {
            ram.Controls.Add(Ui.Btn(L.T("Ponovno pokreni kao administrator"), (_, _) =>
            {
                if (PawnIoHost.RestartElevated()) { if (TrayContext.Current != null) TrayContext.Current.RequestExit(); else Application.Exit(); }
            }, 260));
        }
        ram.Controls.Add(ramStatus);
        ram.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = SystemColors.GrayText,
            Text = L.T("Memorija se ne vidi kao USB uređaj, nego preko SMBus-a na ploči, za što treba drajver PawnIO (pawnio.eu). Program ga nosi u sebi: kad zatreba, privremeno ga instalira, a pri izlazu ga ukloni (ako ga nisi imao od prije). Program pritom mora raditi kao administrator. Dok SVITAC upravlja memorijom, SignalRGB, OpenRGB i slični programi ne smiju raditi. „Ispitaj RAM“ samo čita adrese i zapisuje ih u log. „Oživi tamni modul“ ponovno traži module s više pokušaja i tamnom modulu vraća izgled ostalih; upisuje samo u RGB čip, nikad u SPD (podatke o memoriji).")
        });
        flow.Controls.Add(Ui.Group(L.T("Računalo (ASRock RGB)"), pc));
        flow.Controls.Add(Ui.Group(L.T("Memorija (Kingston Fury)"), ram));
        BuildRgbCards(flow);

        // sve pločice iste širine (najšira određuje širinu ostalih)
        CardLayout.Attach(flow);
        page.Controls.Add(HudScrollHost.Wrap(flow));
        return page;
    }

    // ================================================================= punjenje

    internal void ReloadAll()
    {
        _loading = true;
        try
        {
            _profileCombo.Items.Clear();
            foreach (var p in _c.Settings.Profiles) _profileCombo.Items.Add(p.Name);
            _profileCombo.SelectedItem = P.Name;

            var lc = P.Lighting;
            int fi = Array.FindIndex(Effects, e => e.Type == lc.Effect);
            _effectCombo.SelectedIndex = Math.Max(0, fi);
            _effectHelp.Text = L.T(Effects[_effectCombo.SelectedIndex].Help);
            _bright.Value = Math.Clamp(lc.Brightness, _bright.Minimum, _bright.Maximum);
            LoadEffectParams();

            _recDelays.Checked = _c.Settings.RecordDelays;
            _bankSeg.SelectedIndex = _editBank - 1;

            _autoSwitch.Checked = _c.Settings.AutoSwitch;
            _profList.Items.Clear();
            foreach (var p in _c.Settings.Profiles) _profList.Items.Add(p.Name);
            _profList.SelectedItem = P.Name;

            _autostart.Checked = Autostart.IsEnabled;
            _lightsOffOnExit.Checked = _c.Settings.LightsOffOnExit;
            LoadExitKeyboard();
            _lightsOffWithDisplays.Checked = _c.Settings.LightsOffWithDisplays;
            _bankLedsOff.Checked = _c.Settings.BankLedsOff;
            _mouseEnable.Checked = _c.Settings.MouseEnabled;
            _mouseHost.Checked = _c.Settings.MouseHostMode;
            _mouseFollow.Checked = _c.Settings.MouseFollow;
            _mouseSolid.Checked = !_c.Settings.MouseFollow;
            Ui.PaintSwatch(_mouseColorBtn, ColorUtil.Parse(_c.Settings.MouseColor));
            _pcEnable.Checked = _c.Settings.PcEnabled;
            _ramEnable.Checked = _c.Settings.RamEnabled;
            _pcFollow.Checked = _c.Settings.PcFollow;
            _pcSolid.Checked = !_c.Settings.PcFollow;
            _pcSwap.Checked = _c.Settings.PcSwapRG;
            Ui.PaintSwatch(_pcColorBtn, ColorUtil.Parse(_c.Settings.PcColor));
            _layoutCombo.SelectedIndex = _c.IsIso ? 0 : 1;
            int li = Array.FindIndex(L.Languages, x => x.Code == _c.Settings.Language);
            _langCombo.SelectedIndex = string.IsNullOrEmpty(_c.Settings.Language) || li < 0 ? 0 : li + 1;
            _themeCombo.SelectedIndex = Math.Max(0, Array.FindIndex(Themes, t => t.Kind == Theme.Kind));
            _fps.Value = Math.Clamp(_c.Settings.Fps, 5, 60);
            FillAudioDevices();
        }
        finally
        {
            _loading = false;
        }
        ReloadKeys();
        RefreshGList();
        RefreshApps();
        UpdateStatus();
    }

    private void ReloadKeys()
    {
        _shownKeys = _c.Keys;
        _kbView.SetKeys(_c.Keys);
        _view3d?.SetKeys(_c.Keys);
        Refresh3DDevices();
        FitLightingSplit();
        object sel = _zoneKey.SelectedItem;
        string selId = (sel as KeyDef)?.Id;
        _zoneKey.Items.Clear();
        foreach (var k in _c.Keys.Where(k => k.Zone < 0x100)) _zoneKey.Items.Add(k);
        if (selId != null) _zoneKey.SelectedItem = _c.Keys.FirstOrDefault(k => k.Id == selId);
        RefreshDeviceList();
        UpdateSelInfo();
    }

    private void RefreshDeviceList()
    {
        var items = _c.Keys.Where(k => k.Device != null).GroupBy(k => k.Device)
            .Select(g => new DeviceItem(g.Key, g.First().DeviceName ?? g.Key)).ToList();
        string selId = (_devCombo.SelectedItem as DeviceItem)?.Id;
        bool was = _loading;
        _loading = true;
        try
        {
            if (!items.SequenceEqual(_devCombo.Items.OfType<DeviceItem>()))
            {
                _devCombo.Items.Clear();
                foreach (var it in items) _devCombo.Items.Add(it);
            }
            var sel = items.FirstOrDefault(i => i.Id == selId) ?? items.FirstOrDefault();
            if (sel != null) _devCombo.SelectedItem = _devCombo.Items.OfType<DeviceItem>().First(i => i.Id == sel.Id);
        }
        finally { _loading = was; }
        LoadDevicePlacement();
    }

    private void LoadDevicePlacement()
    {
        var item = _devCombo.SelectedItem as DeviceItem;
        bool pc = item != null && IsStripDevice(item.Id);
        bool was = _loading;
        _loading = true;
        try
        {
            _c.Settings.Placements.TryGetValue(item?.Id ?? "", out var p);
            bool ring = p?.Shape == "ring";
            _devShape.SelectedIndex = ring ? 1 : 0;
            _devVertical.Checked = p?.Vertical == true;
            _devLinear.Checked = p?.Linear == true;
            _devReverse.Checked = p?.Reverse == true;
            _devMirror.Checked = p?.Mirror == true;
            _devSize.Value = Math.Clamp((decimal)(p?.Size ?? 0), _devSize.Minimum, _devSize.Maximum);
            _devShape.Enabled = _devSize.Enabled = pc;
            _devReverse.Enabled = _devMirror.Enabled = item != null;   // smjer i zrcalo na svim uređajima osim tipkovnice
            _devVertical.Enabled = pc && !ring;
            _devLinear.Enabled = pc && ring;
        }
        finally { _loading = was; }
    }

    /// <summary>Uređaj s oblikom trake ili kruga: izlazi računala, ostali RGB i WLED trake.</summary>
    private static bool IsStripDevice(string id) =>
        id.StartsWith("pc:", StringComparison.Ordinal) || id.StartsWith("rgb:", StringComparison.Ordinal) || id.StartsWith("wled:", StringComparison.Ordinal);

    private void SaveDevicePlacement(bool shapeChanged = false)
    {
        if (_loading || _devCombo.SelectedItem is not DeviceItem item) return;
        var p = _c.GetPlacement(item.Id);
        if (!IsStripDevice(item.Id))
        {
            p.Reverse = _devReverse.Checked;    // miš i memorija: smjer, zrcalo (i položaj povlačenjem)
            p.Mirror = _devMirror.Checked;
            _c.PlacementChanged();
            return;
        }
        p.Shape = _devShape.SelectedIndex == 1 ? "ring" : "line";
        if (shapeChanged)
        {
            p.Size = 0;                 // zadana veličina za novi oblik
            bool was = _loading;
            _loading = true;
            _devSize.Value = 0;
            _loading = was;
        }
        else
        {
            float ns = (float)_devSize.Value;
            if (ns != p.Size) p.Width = p.Height = 0;   // nova veličina WLED okvira poništava rastezanje mišem
            p.Size = ns;
        }
        p.Vertical = p.Shape == "line" && _devVertical.Checked;
        p.Linear = p.Shape == "ring" && _devLinear.Checked;
        p.Reverse = _devReverse.Checked;
        p.Mirror = _devMirror.Checked;
        _devVertical.Enabled = p.Shape == "line";
        _devLinear.Enabled = p.Shape == "ring";
        _c.PlacementChanged();
    }

    private void OnStateChanged()
    {
        if (IsDisposed) return;
        if ((_profileCombo.SelectedItem as string) != P.Name ||_profileCombo.Items.Count != _c.Settings.Profiles.Count)
            ReloadAll();
        else
            UpdateStatus();
        // miš ili ASRock su se spojili nakon otvaranja prozora: raspored tipki je nov, pa ga treba ponovno nacrtati
        if (!ReferenceEquals(_shownKeys, _c.Keys)) ReloadKeys();
        UpdateRecordingUi();
    }

    private void OnEffectChangedExternally()
    {
        if (!IsDisposed) ReloadAll();
    }

    private void OnMacrosChanged()
    {
        if (IsDisposed) return;
        RefreshGList(keepSelection: true);
    }

    private void OnUiTick(object sender, EventArgs e)
    {
        _c.Engine.CopySnapshot(_snapshot);
        if (_view3d?.Visible == true) _view3d.Invalidate();
        else _kbView.Invalidate();
        _tick++;
        if (_tick % 15 == 0) UpdateGlow();
        // pregledi na pločicama efekata polako teku (samo kad je kartica Osvjetljenje vidljiva)
        if (_tick % 2 == 0 && _pages.Count > 0 && _pages[0].Page.Visible)
            foreach (var t in _tiles)
            {
                t.Phase += t.Selected ? 0.012f : 0.004f;
                t.Invalidate();
            }
        if (_tick % 15 == 0) UpdateTelemetry();
        if (_tick % 30 == 0) UpdateStatus();
    }

    private void UpdateTelemetry()
    {
        var kb = _c.Keyboard;
        var eng = _c.Engine;
        bool live = kb.IsConnected && eng.MeasuredFps > 0;
        _tFps.Set(live ? eng.MeasuredFps.ToString("0") : "—", live ? (float)eng.MeasuredFps : 0f);
        _tFps.SparkMax = Math.Max(30, _c.Settings.Fps * 1.25f);
        _tPackets.Set(live ? eng.PacketsPerFrame.ToString("0.#") : "—");
        _tSend.Set(live ? eng.SendMs.ToString("0.0") + " ms" : "—");
        _tBusy.Set(kb.IsConnected ? kb.BusyRetries + "×" : "—");
        _tBusy.ValueColor = kb.BusyRetries > 0 ? Theme.Warn : Theme.Text;

        // temperature procesora i grafičke: samo kad su ventilatori uključeni i ima očitanja
        var fs = _c.Settings.FansEnabled && PawnIoHost.IsElevated ? _c.Fans.Snapshot : null;
        if (fs != null)
        {
            _tHdrCpu.Set(fs.CpuTemp is float ct ? $"{ct:0} °C" : "—");
            _tHdrCpu.ValueColor = HeaderTempColor(fs.CpuTemp);
            _tHdrGpu.Set(fs.GpuTemp is float gt ? $"{gt:0} °C" : "—");
            _tHdrGpu.ValueColor = HeaderTempColor(fs.GpuTemp);
        }
        ArrangeHeader();
    }

    private static Color HeaderTempColor(float? t) =>
        t is not float v ? Theme.Text : v >= 85 ? Theme.Danger : v >= 70 ? Theme.Warn : Theme.Text;

    /// <summary>
    /// Što stane u zaglavlje: temperature CPU i GPU (kad su ventilatori uključeni), FPS i slanje uvijek,
    /// a „Paketa“ i „Zauzeto“ samo ako ima mjesta pored naslova stranice.
    /// </summary>
    private void ArrangeHeader()
    {
        if (_header == null || _headerRight == null || IsDisposed) return;
        var fs = _c.Settings.FansEnabled && PawnIoHost.IsElevated ? _c.Fans.Snapshot : null;
        bool temps = fs != null && (fs.CpuTemp != null || fs.GpuTemp != null);
        int W(params Control[] cs) => cs.Sum(c => c.Width + c.Margin.Horizontal);
        int need = _headerRight.Padding.Horizontal + W(_tFps, _tSend, _headerProf) + (temps ? W(_tHdrCpu, _tHdrGpu) : 0);
        int room = _header.ClientSize.Width - _header.Padding.Right - Math.Max(_titleRight, 200) - 24;
        bool extra = need + W(_tPackets, _tBusy) <= room;
        if (_tHdrCpu.Visible != temps) { _tHdrCpu.Visible = temps; _tHdrGpu.Visible = temps; }
        if (_tPackets.Visible != extra) { _tPackets.Visible = extra; _tBusy.Visible = extra; }
    }

    private void UpdateStatus()
    {
        var kb = _c.Keyboard;
        _stDevice.Text = kb.IsConnected ? "● " + kb.DeviceName : "○ " + L.T("Nije spojeno") + (string.IsNullOrEmpty(_c.LastConnectError) ? "" : " – " + L.T(_c.LastConnectError));
        _stProfile.Text = L.T("Aktivni profil:") + " " + _c.EffectiveProfile?.Name;
        _stBank.Text = L.T("Banka:") + " M" + _c.Bank + (_c.HardwareRecording ? "  ● " + L.T("SNIMANJE (MR)") : "");
        var eng = _c.Engine;
        _stInfo.Text = eng.LastError is { } err
            ? L.T("Osvjetljenje:") + " " + L.T(err)
            : kb.IsConnected && eng.MeasuredFps > 0
                ? L.F("Osvjetljenje: {0:0} FPS · {1:0} paketa · {2:0.0} ms/okvir · zauzeto: {3}×", eng.MeasuredFps, eng.PacketsPerFrame, eng.SendMs, kb.BusyRetries)
                : "";

        _devInfo.Text = kb.IsConnected
            ? L.F("Spojeno: {0}\nHID++ značajke: {1}\nG tipke preusmjerene: {2}", kb.DeviceName, kb.FeatureSummary, kb.HasGKeys ? L.T("da") : L.T("ne"))
            : L.T("Nije spojeno.") + " " + L.T(_c.LastConnectError ?? L.T("Tražim tipkovnicu…"));

        for (int i = 0; i < 3; i++)
        {
            bool on = _c.Bank == i + 1;
            if (_sideBank[i].Checked != on) { _sideBank[i].Checked = on; _sideBank[i].Invalidate(); }
        }
        _kbView.Bank = _c.Bank;
        _kbView.Recording = _c.HardwareRecording;
        _stDevice.ForeColor = kb.IsConnected ? Theme.Good : Theme.DangerText;

        // stanje uređaja u lijevoj traci
        _chipKb.Set(kb.IsConnected ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            kb.IsConnected ? L.T("USB · upravlja SVITAC") : L.T("nije spojena"));
        _chipMouse.Set(!_c.Settings.MouseEnabled ? DeviceChip.State.Off : _c.Mouse.IsConnected ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            !_c.Settings.MouseEnabled ? L.T("isključeno") : _c.Mouse.IsConnected
                ? _c.Mouse.Name + (_c.Mouse.Battery >= 0 ? $" · {_c.Mouse.Battery} %" : "") : L.T("nije pronađen"));
        _chipPc.Set(!_c.Settings.PcEnabled ? DeviceChip.State.Off : _c.Pc.IsConnected ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            !_c.Settings.PcEnabled ? L.T("isključeno") : _c.Pc.IsConnected ? L.F("{0} izlaza", _c.Pc.Channels.Count()) : L.T("nije pronađen"));
        int wledAll = _c.Wled.Devices.Count, wledOn = _c.Wled.Devices.Count(d => d.Online);
        _chipWled.Set(!_c.Settings.WledEnabled || wledAll == 0 ? DeviceChip.State.Off : wledOn > 0 ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            !_c.Settings.WledEnabled ? L.T("isključeno") : wledAll == 0 ? L.T("nema uređaja") : L.F("{0} / {1} na mreži", wledOn, wledAll));
        int haLamps = _c.Settings.HaLamps.Count(l => l.Follow);
        _chipHa.Set(!_c.Settings.HaEnabled ? DeviceChip.State.Off : _c.Ha.Connected ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            !_c.Settings.HaEnabled ? L.T("isključeno") : !_c.Ha.Connected ? L.T("nije spojen") : L.F("{0} lampi prati temu", haLamps));
        _chipRam.Set(!_c.Settings.RamEnabled ? DeviceChip.State.Off : _c.Ram.IsConnected ? DeviceChip.State.Ok : DeviceChip.State.Missing,
            !_c.Settings.RamEnabled ? L.T("isključeno") : _c.Ram.IsConnected ? L.F("{0} modula", _c.Ram.StickCount) : L.T("nije spojena"));
        if (_devStrip != null) FitHeader();

        _mouseStatus.Text = !_c.Settings.MouseEnabled ? L.T("Isključeno.") : L.T(_c.Mouse.Status);
        _pcStatus.Text = !_c.Settings.PcEnabled ? L.T("Isključeno.") : L.T(_c.Pc.Status);
        _ramStatus.Text = L.T(_c.RamStatus);
        RefreshPcChannels();
        RefreshRgbStatus();

        string fg = _c.ForegroundApp ?? "?";
        _effLabel.Text = L.F("Sada aktivan: {0}   (zadnja aplikacija u fokusu: {1})", _c.EffectiveProfile?.Name, fg);
    }

    private void RefreshPcChannels()
    {
        var chans = _c.Pc.IsConnected ? _c.Pc.Channels.ToList() : new List<AsrockChannel>();
        string key = string.Join("|", chans.Select(c => c.ToString()));
        if ((string)_pcChannel.Tag == key) return;
        int sel = _pcChannel.SelectedIndex;
        _pcChannel.Tag = key;
        _pcChannel.Items.Clear();
        foreach (var ch in chans) _pcChannel.Items.Add(ch);
        if (chans.Count > 0) _pcChannel.SelectedIndex = Math.Clamp(sel, 0, chans.Count - 1);
    }

    /// <summary>Pomiče ispitivač na sljedeću zonu koju ne koristi nijedna druga tipka.</summary>
    private void StepZone(int dir)
    {
        var selected = _zoneKey.SelectedItem as KeyDef;
        var used = new HashSet<int>(_c.Keys.Where(k => k != selected).Select(k => (int)k.Zone));
        int z = (int)_zoneNum.Value;
        for (int i = 0; i < 256; i++)
        {
            z = (z + dir + 256) % 256;
            if (z != 0 && !used.Contains(z)) break;
        }
        _zoneNum.Value = z;
        if (!_zoneTest.Checked) _zoneTest.Checked = true;
    }

    private void UpdateSelInfo()
    {
        if (_selInfo == null) return;
        int n = _kbView.Selected.Count;
        _selInfo.Text = n == 0 ? L.T("Nijedna tipka nije odabrana.") : L.F("Odabrano tipki: {0}", n);
    }

    // ================================================================= osvjetljenje

    /// <summary>Odabir boje efekta: 0–7 = Boja 1–8, -1 = pozadina.</summary>
    private void PickConfigColor(int which)
    {
        var ep = P.Lighting.Current;
        string cur = which < 0 ? ep.Background : ep.GetColor(which) ?? (which >= 2 ? EffectParams.ExtraDefaults[which - 2] : "#00C8FF");
        var c = Ui.PickColor(this, ColorUtil.Parse(cur));
        if (!c.HasValue) return;
        string hex = ColorUtil.ToHex(c.Value);
        if (which < 0) ep.Background = hex;
        else
        {
            ep.SetColor(which, hex);
            ep.Palette = null;                          // vlastita izmjena: paleta više nije ista
        }
        UpdateColorButtons();
        UpdatePaletteSelection();
        _c.LightingChanged(P);
    }

    /// <summary>Vraća zadane boje (i dugu) odabranom efektu ili svim efektima; brzina i smjer ostaju.</summary>
    private void ResetEffectColors(bool all)
    {
        var lc = P.Lighting;
        foreach (var e in all ? Enum.GetValues<EffectType>() : new[] { lc.Effect })
        {
            var ep = lc.For(e);
            var d = EffectParams.DefaultFor(e, null);
            ep.CopyColorsFrom(d);
        }
        LoadEffectParams();
        _c.LightingChanged(P);
    }

    /// <summary>Učitava boje, brzinu i smjer odabranog efekta u kontrole (svaki efekt ima svoje).</summary>
    private void LoadEffectParams()
    {
        var lc = P.Lighting;
        var ep = lc.Current;
        // Kiša s paletom odabranom prije 2.20.0: pozadina još crna → najtamnija boja te palete
        if (lc.Effect == EffectType.Rain && string.Equals(ep.Background, "#000000", StringComparison.OrdinalIgnoreCase)
            && DarkestColor(PaletteColorsById(ep.Palette)) is string dark && !string.Equals(dark, "#000000", StringComparison.OrdinalIgnoreCase))
        {
            ep.Background = dark;
            _c.LightingChanged(P);
        }
        var slot = Slots.TryGetValue(lc.Effect, out var sl) ? sl : (L.T("Boja 1"), L.T("Boja 2"), L.T("Pozadina"), false, true, false, null);
        bool was = _loading;
        _loading = true;
        try
        {
            string name = L.T(Effects.FirstOrDefault(e => e.Type == lc.Effect).Name) ?? lc.Effect.ToString();
            _colorsTitle.Text = name;
            _rainbowChk.Visible = slot.RainbowOpt;
            _rainbowChk.Checked = ep.Rainbow;
            _speed.Value = Math.Clamp(ep.Speed, _speed.Minimum, _speed.Maximum);
            _speed.Enabled = slot.Speed;
            _dirCombo.SelectedIndex = Math.Clamp(ep.Direction, 0, 4);
            _dirCombo.Enabled = slot.Dir;
            _colorsNote.Text = L.T(slot.Note) ?? "";
            _colorsNote.Visible = !string.IsNullOrEmpty(slot.Note);
            _tickerRow.Visible = lc.Effect == EffectType.Ticker;
            if (lc.Effect == EffectType.Ticker)
            {
                _tickerBox.Text = ep.Text ?? "SVITAC";
                _fontCombo.SelectedIndex = Math.Max(0, Array.FindIndex(PixelFont.Fonts, f => f.Id == ep.Font));
                _spacingBar.Value = Math.Clamp(ep.LetterSpacing, _spacingBar.Minimum, _spacingBar.Maximum);
                _spacingLbl.Text = L.F("Razmak između slova: {0}", _spacingBar.Value);
            }
            _sensRow.Visible = lc.Effect == EffectType.BassPulse;
            if (lc.Effect == EffectType.BassPulse)
            {
                _sensBar.Value = Math.Clamp(ep.Sensitivity <= 0 ? 50 : ep.Sensitivity, _sensBar.Minimum, _sensBar.Maximum);
                _sensLbl.Text = L.F("Osjetljivost na bas: {0}", _sensBar.Value);
            }
            _pictureRow.Visible = lc.Effect == EffectType.Picture;
            if (lc.Effect == EffectType.Picture) _pictureCombo.SelectedIndex = Math.Max(0, Array.FindIndex(PixelArt.All, a => a.Id == ep.Picture));
            _lightsRow.Visible = lc.Effect == EffectType.ChristmasLights;
            if (lc.Effect == EffectType.ChristmasLights) _lightsCombo.SelectedIndex = Math.Clamp(ep.LightsMode, 0, EffectRenderer.LightsModes.Length - 1);
        }
        finally
        {
            _loading = was;
        }
        UpdateColorButtons();
        UpdatePaletteSelection();
    }

    private void UpdateColorButtons()
    {
        var lc = P.Lighting;
        var ep = lc.Current;
        var slot = Slots.TryGetValue(lc.Effect, out var sl) ? sl : (L.T("Boja 1"), L.T("Boja 2"), L.T("Pozadina"), false, true, false, null);
        bool custom = !slot.RainbowOpt || !ep.Rainbow;
        void Set(Button b, string label, string hex, bool enabled)
        {
            b.Visible = label != null;
            if (label == null) return;
            b.Text = L.T(label);
            b.Enabled = enabled;
            Ui.PaintSwatch(b, enabled ? ColorUtil.Parse(hex) : Theme.ControlBg);
            if (!enabled) b.ForeColor = Theme.Muted;
        }
        bool multi = EffectParams.SupportsMultiColors(lc.Effect) && slot.C2 != null;
        int count = ep.ColorCount();
        bool was = _loading;
        _loading = true;
        bool one = EffectParams.AllowsOneColor(lc.Effect);
        _countRow.Visible = multi;
        _countSeg.Visible = !one;
        _countSeg1.Visible = one;
        if (one) _countSeg1.SelectedIndex = count <= 1 ? 0 : count / 2;
        else _countSeg.SelectedIndex = Math.Max(2, count) / 2 - 1;
        _countSeg.Enabled = _countSeg1.Enabled = custom;
        // Statično i Disanje: smjer preljeva ima smisla tek s više boja
        if (one) _dirCombo.Enabled = count > 1;
        _loading = was;
        for (int i = 0; i < _colBtns.Length; i++)
        {
            var b = _colBtns[i];
            string label = multi ? (count == 1 && i == 0 ? slot.C1 : L.F("Boja {0}", i + 1)) : i == 0 ? slot.C1 : i == 1 ? slot.C2 : null;
            if (label == null) { b.Visible = false; continue; }
            b.Width = multi ? 122 : 250;
            string hex = ep.GetColor(i) ?? (i >= 2 ? EffectParams.ExtraDefaults[i - 2] : "#00C8FF");
            bool used = !multi || i < count;
            Set(b, label, hex, custom && used);
            if (!(custom && used)) Ui.PaintSwatch(b, Theme.Lerp(ColorUtil.Parse(hex), Theme.ControlBg, used ? 0.85f : 0.75f));
            if (!(custom && used)) b.ForeColor = Theme.Muted;
        }
        Set(_bgBtn, slot.Bg, ep.Background, true);
    }

    // ================================================================= kategorije efekata

    /// <summary>Kategorije efekata redom kako se prikazuju (čipovi iznad pločica efekata).</summary>
    private static readonly string[] EffectCategories =
        { L.N("Osnovno"), L.N("Pokret"), L.N("Tipkanje"), L.N("Zvuk i zaslon"), L.N("Priroda"), L.N("Igre"), L.N("Božić"), L.N("Korisno") };

    private static string EffectCategoryOf(EffectType t) => t switch
    {
        EffectType.Static or EffectType.Breathing or EffectType.ColorCycle or EffectType.GradientWave or EffectType.Picture or EffectType.Off => "Osnovno",
        EffectType.Wave or EffectType.Swirl or EffectType.RadialRainbow or EffectType.Visor or EffectType.Plasma or EffectType.Mosaic
            or EffectType.Heartbeat or EffectType.Police => "Pokret",
        EffectType.Reactive or EffectType.Ripple or EffectType.TypingHeatmap => "Tipkanje",
        EffectType.Audio or EffectType.Spectrum or EffectType.BassPulse or EffectType.Screen => "Zvuk i zaslon",
        EffectType.Starry or EffectType.Rain or EffectType.Fire or EffectType.Lightning or EffectType.Aurora or EffectType.Fireworks => "Priroda",
        EffectType.Snake or EffectType.Life or EffectType.Glutton => "Igre",
        EffectType.ChristmasLights or EffectType.Snowfall or EffectType.ChristmasTree or EffectType.CandyCane or EffectType.Advent
            or EffectType.Comet or EffectType.SnowflakeTyping => "Božić",
        _ => "Korisno",
    };

    /// <summary>Prikaže samo pločice efekata iz kategorije (ili sve) i označi njen čip.</summary>
    private void ShowEffectCategory(string cat)
    {
        _fxCat = cat;
        if (_fxGrid == null) return;
        _fxGrid.SuspendLayout();
        for (int i = 0; i < _tiles.Count && i < Effects.Length; i++)
            _tiles[i].Visible = cat == "Sve" || EffectCategoryOf(Effects[i].Type) == cat;
        _fxGrid.ResumeLayout();
        _fxGrid.AutoScrollPosition = Point.Empty;
        // u „Sve“ pomakni mrežu do odabranog efekta
        var sel = _tiles.FirstOrDefault(t => t.Selected && t.Visible);
        if (sel != null) _fxGrid.ScrollControlIntoView(sel);
        foreach (var chip in _fxChips.Controls.OfType<PaletteChip>())
        {
            chip.Selected = chip.Key == cat;
            chip.Invalidate();
        }
    }

    // ================================================================= palete boja

    private Control BuildPaletteCard()
    {
        var pal = Ui.Flow(FlowDirection.TopDown);
        _palChips = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            MaximumSize = new Size(540, 0), Margin = new Padding(0, 0, 0, 4)
        };
        foreach (var cat in new[] { "Sve" }.Concat(Palettes.Categories).Append("Vlastite"))
        {
            var chip = new PaletteChip(cat, L.T(cat));
            chip.Click += (_, _) => { _palCat = chip.Key; BuildPaletteGrid(); };
            _palChips.Controls.Add(chip);
        }
        pal.Controls.Add(_palChips);

        var target = Ui.Flow();
        var tl = Ui.Lbl(L.T("Primijeni na:"));
        tl.Margin = new Padding(3, 10, 6, 3);
        _palTarget = new SegmentBar(new[] { L.T("Ovaj efekt"), L.T("Sve efekte") },
            new[] { L.T("Paleta mijenja boje samo odabranog efekta"), L.T("Paleta mijenja boje svih efekata odjednom") })
        { Width = 250, Margin = new Padding(3, 3, 3, 3) };
        _palTarget.SelectedIndex = 0;
        target.Controls.Add(tl);
        target.Controls.Add(_palTarget);
        pal.Controls.Add(target);

        _palGrid = new FlowLayoutPanel { AutoScroll = true, WrapContents = true, Size = new Size(540, 272), Margin = new Padding(0, 4, 0, 4), BackColor = Theme.Surface };
        pal.Controls.Add(HudScrollHost.Wrap(_palGrid));

        var actions = Ui.Flow();
        actions.MaximumSize = new Size(540, 0);
        actions.Controls.Add(Ui.Btn(L.T("Spremi kao paletu"), (_, _) => SaveCurrentAsPalette()));
        actions.Controls.Add(Ui.Btn(L.T("Obrni redoslijed"), (_, _) => ReverseEffectColors()));
        actions.Controls.Add(Ui.Btn(L.T("Nasumična paleta"), (_, _) => RandomPalette()));
        pal.Controls.Add(actions);
        _palStatus = new Label { AutoSize = true, MaximumSize = new Size(530, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 0), Text = L.T("Klikni paletu da je primijeniš. Desni klik na vlastitu paletu: preimenuj ili obriši.") };
        pal.Controls.Add(_palStatus);
        BuildPaletteGrid();
        return pal;
    }

    private IEnumerable<(string Id, string Name, string[] Colors, bool Custom)> PaletteList()
    {
        if (_palCat == "Vlastite")
            return _c.Settings.CustomPalettes.Select(cp => (cp.Id, cp.Name, cp.Colors, true));
        return Palettes.All.Where(p => _palCat == "Sve" || p.Category == _palCat).Select(p => (p.Id, L.T(p.Name), p.Colors, false));
    }

    private void BuildPaletteGrid()
    {
        if (_palGrid == null) return;
        _palGrid.SuspendLayout();
        var old = _palGrid.Controls.Cast<Control>().ToList();
        _palGrid.Controls.Clear();
        foreach (var c in old) c.Dispose();
        foreach (var (id, name, colors, custom) in PaletteList())
        {
            var tile = new PaletteTile(id, name, colors);
            string[] cols = colors;
            string nm = name;
            tile.Click += (_, _) => ApplyPalette(id, nm, cols);
            if (custom)
            {
                var menu = new ContextMenuStrip { Renderer = new DarkRenderer(), BackColor = Theme.Surface, ForeColor = Theme.TextSoft, Font = Theme.UiFont(10f) };
                menu.Items.Add(L.T("Preimenuj paletu…"), null, (_, _) => RenameCustomPalette(id));
                menu.Items.Add(L.T("Obriši paletu"), null, (_, _) => DeleteCustomPalette(id));
                tile.ContextMenuStrip = menu;
                tile.Disposed += (_, _) => menu.Dispose();
            }
            _palGrid.Controls.Add(tile);
        }
        if (_palGrid.Controls.Count == 0)
            _palGrid.Controls.Add(new Label
            {
                AutoSize = false, Size = new Size(500, 60), ForeColor = Theme.Muted, BackColor = Color.Transparent,
                Text = L.T("Još nemaš vlastitih paleta. Namjesti boje efekta i klikni „Spremi kao paletu“.")
            });
        _palGrid.ResumeLayout();
        _palGrid.AutoScrollPosition = Point.Empty;
        foreach (var chip in _palChips.Controls.OfType<PaletteChip>())
        {
            chip.Selected = chip.Key == _palCat;
            chip.Invalidate();
        }
        UpdatePaletteSelection();
    }

    private void UpdatePaletteSelection()
    {
        if (_palGrid == null) return;
        string cur = P.Lighting.Current.Palette;
        foreach (var t in _palGrid.Controls.OfType<PaletteTile>())
        {
            bool sel = cur != null && t.PaletteId == cur;
            if (t.Selected == sel) continue;
            t.Selected = sel;
            t.Invalidate();
        }
    }

    /// <summary>Za snimke zaslona: primijeni paletu i pomakni popis do kartice paleta.</summary>
    internal void ShowPalettesForScreenshots(string paletteId, string category)
    {
        ShowPage(0);
        _palCat = category;
        BuildPaletteGrid();
        var p = Palettes.All.First(x => x.Id == paletteId);
        ApplyPalette(p.Id, L.T(p.Name), p.Colors);
        if (_palCard?.Parent is ScrollFlow sf) sf.Reveal(_palCard);
        else if (_palCard?.Parent is ScrollableControl sc) sc.ScrollControlIntoView(_palCard);
    }

    private string EffectName(EffectType e) => L.T(Effects.FirstOrDefault(x => x.Type == e).Name) ?? e.ToString();

    private void ApplyPalette(string id, string name, string[] colors)
    {
        if (colors == null || colors.Length == 0) return;
        var lc = P.Lighting;
        bool all = _palTarget.SelectedIndex == 1;
        var targets = all
            ? Enum.GetValues<EffectType>().Where(e => Slots.TryGetValue(e, out var sl) && sl.C1 != null).ToArray()
            : new[] { lc.Effect };
        if (!all && (!Slots.TryGetValue(lc.Effect, out var cs) || cs.C1 == null))
        {
            _palStatus.Text = L.T("Ovaj efekt ne koristi boje – odaberi drugi efekt ili „Sve efekte“.");
            return;
        }
        foreach (var e in targets) ApplyPaletteTo(lc.For(e), e, colors, id);
        LoadEffectParams();
        _c.LightingChanged(P);
        _palStatus.Text = all
            ? L.F("Paleta „{0}“ primijenjena na sve efekte.", name)
            : L.F("Paleta „{0}“ primijenjena na efekt {1}.", name, EffectName(lc.Effect));
    }

    /// <summary>Koristi li efekt boje (pa mu se može dati paleta).</summary>
    internal static bool UsesColors(EffectType e) => Slots.TryGetValue(e, out var sl) && sl.C1 != null;

    internal static void ApplyPaletteTo(EffectParams ep, EffectType e, string[] colors, string id)
    {
        var slot = Slots.TryGetValue(e, out var sl) ? sl : default;
        if (e == EffectType.ChristmasTree)
        {
            // bor ostaje bor: paleta mijenja samo kuglice i poklone (Boja 3 … Boja 8)
            for (int i = 2; i < 8; i++) ep.SetColor(i, colors[Math.Min(i - 2, colors.Length - 1)]);
            ep.Colors = 8;
            ep.Palette = id;
            return;
        }
        if (EffectParams.SupportsMultiColors(e) && slot.C2 != null && ep.ColorCount() == 1)
        {
            ep.Color1 = PickPair(colors).Item1;         // jedna boja (Statično, Disanje): najživlja boja palete
        }
        else if (EffectParams.SupportsMultiColors(e) && slot.C2 != null)
        {
            int n = colors.Length >= 8 ? 8 : colors.Length >= 6 ? 6 : colors.Length >= 4 ? 4 : 2;
            for (int i = 0; i < 8; i++) ep.SetColor(i, colors[Math.Min(i, colors.Length - 1)]);
            ep.Colors = n;
            ep.Rainbow = false;                         // paleta zamjenjuje dugu
        }
        else
        {
            var (a, b) = PickPair(colors);
            ep.Color1 = a;
            if (slot.C2 != null) ep.Color2 = b;
            if (slot.RainbowOpt) ep.Rainbow = false;
        }
        // Kiša / Matrix: pozadina = najtamnija boja palete
        if (e == EffectType.Rain) ep.Background = DarkestColor(colors) ?? ep.Background;
        ep.Palette = id;
    }

    /// <summary>Najtamnija boja palete (po svjetlini), ili null ako paleta nema ispravnih boja.</summary>
    internal static string DarkestColor(string[] colors)
    {
        string best = null;
        double bl = double.MaxValue;
        foreach (var h in colors ?? Array.Empty<string>())
        {
            var c = ColorUtil.Parse(h, Color.Empty);
            if (c.IsEmpty) continue;
            double l = 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            if (l < bl) { bl = l; best = ColorUtil.ToHex(c); }
        }
        return best;
    }

    /// <summary>Boje palete po oznaci (ugrađene ili vlastite), ili null.</summary>
    private string[] PaletteColorsById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return Palettes.All.FirstOrDefault(p => p.Id == id)?.Colors
            ?? _c.Settings.CustomPalettes.FirstOrDefault(p => p.Id == id)?.Colors;
    }

    /// <summary>Za efekte s dvije boje: najživlja boja palete i boja koja se od nje najviše razlikuje.</summary>
    private static (string, string) PickPair(string[] colors)
    {
        var cs = colors.Select(h => ColorUtil.Parse(h, Color.Black)).ToArray();
        int Vivid(Color c) => (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) * 2 + Math.Max(c.R, Math.Max(c.G, c.B));
        int ia = 0;
        for (int i = 1; i < cs.Length; i++) if (Vivid(cs[i]) > Vivid(cs[ia])) ia = i;
        int ib = ia;
        double best = -1;
        for (int i = 0; i < cs.Length; i++)
        {
            double d = Math.Pow(cs[i].R - cs[ia].R, 2) + Math.Pow(cs[i].G - cs[ia].G, 2) + Math.Pow(cs[i].B - cs[ia].B, 2);
            if (d > best) { best = d; ib = i; }
        }
        return (ColorUtil.ToHex(cs[ia]), ColorUtil.ToHex(cs[ib]));
    }

    private string[] CurrentEffectColors()
    {
        var lc = P.Lighting;
        var ep = lc.Current;
        var slot = Slots.TryGetValue(lc.Effect, out var sl) ? sl : default;
        if (EffectParams.SupportsMultiColors(lc.Effect) && slot.C2 != null) return ep.ActiveColors();
        return new[] { ep.Color1 ?? "#00C8FF", ep.Color2 ?? ep.Color1 ?? "#FF2A6D" };
    }

    private void SaveCurrentAsPalette()
    {
        var list = _c.Settings.CustomPalettes;
        int n = 1;
        while (list.Any(p => p.Name == L.F("Moja paleta {0}", n))) n++;
        var cp = new CustomPalette { Id = "moja-" + Guid.NewGuid().ToString("N")[..8], Name = L.F("Moja paleta {0}", n), Colors = CurrentEffectColors() };
        list.Add(cp);
        P.Lighting.Current.Palette = cp.Id;
        _c.SaveSoon();
        _palCat = "Vlastite";
        BuildPaletteGrid();
        _palStatus.Text = L.F("Spremljeno kao „{0}“.", cp.Name);
    }

    private void RenameCustomPalette(string id)
    {
        var cp = _c.Settings.CustomPalettes.FirstOrDefault(p => p.Id == id);
        if (cp == null) return;
        string name = PromptDialog.Show(this, L.T("Preimenuj paletu"), L.T("Naziv palete:"), cp.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        cp.Name = name.Trim();
        _c.SaveSoon();
        BuildPaletteGrid();
    }

    private void DeleteCustomPalette(string id)
    {
        int removed = _c.Settings.CustomPalettes.RemoveAll(p => p.Id == id);
        if (removed == 0) return;
        _c.SaveSoon();
        BuildPaletteGrid();
        _palStatus.Text = L.T("Paleta obrisana.");
    }

    private void ReverseEffectColors()
    {
        var lc = P.Lighting;
        var ep = lc.Current;
        var slot = Slots.TryGetValue(lc.Effect, out var sl) ? sl : default;
        if (slot.C1 == null) return;
        if (EffectParams.SupportsMultiColors(lc.Effect) && slot.C2 != null)
        {
            var act = ep.ActiveColors();
            ep.Colors = act.Length;
            for (int i = 0; i < act.Length; i++) ep.SetColor(i, act[act.Length - 1 - i]);
        }
        else if (slot.C2 != null) (ep.Color1, ep.Color2) = (ep.Color2, ep.Color1);
        ep.Palette = null;
        LoadEffectParams();
        _c.LightingChanged(P);
        _palStatus.Text = L.T("Redoslijed boja je obrnut.");
    }

    private void RandomPalette()
    {
        var p = Palettes.All[Random.Shared.Next(Palettes.All.Length)];
        if (_palCat != "Sve" && _palCat != p.Category)
        {
            _palCat = "Sve";
            BuildPaletteGrid();
        }
        ApplyPalette(p.Id, L.T(p.Name), p.Colors);
        var tile = _palGrid.Controls.OfType<PaletteTile>().FirstOrDefault(t => t.PaletteId == p.Id);
        if (tile != null) _palGrid.ScrollControlIntoView(tile);
        _palStatus.Text = L.F("Nasumično: {0}", L.T(p.Name)) + "  ·  " + _palStatus.Text;
    }

    private void PaintSelected(Color? color)
    {
        if (_kbView.Selected.Count == 0)
        {
            MessageBox.Show(this, L.T("Najprije odaberi tipke na slici tipkovnice."), "SVITAC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        foreach (var id in _kbView.Selected)
        {
            if (color.HasValue) P.Lighting.KeyColors[id] = ColorUtil.ToHex(color.Value);
            else P.Lighting.KeyColors.Remove(id);
        }
        if (P.Lighting.Effect is EffectType.Off or EffectType.Wave or EffectType.ColorCycle or EffectType.Audio or EffectType.Screen)
        {
            _stInfo.Text = L.T("Napomena: boje po tipkama vide se u efektima Statično, Disanje, Reakcija i Valovi.");
        }
        _c.LightingChanged(P);
    }

    // ================================================================= makroi

    // 0 bi značilo da ništa nije odabrano; uvijek je odabrana G tipka ili tipka miša
    private int CurrentG => _mouseSel ? -1 : _selG;

    private Macro Cur(bool create) =>
        _mouseSel
            ? create ? _c.GetOrCreateMouseMacro(P, _selRole) : _c.GetMouseMacro(P, _selRole)
            : create ? _c.GetOrCreateMacro(P, _editBank, _selG) : _c.GetMacro(P, _editBank, _selG);

    /// <summary>Radnje koje tipka može imati umjesto koraka makroa.</summary>
    private static readonly (MacroAction Action, string Name, string Hint)[] MacroActions =
    {
        (MacroAction.Steps, L.N("Makro (koraci ispod)"), null),
        (MacroAction.NextEffect, L.N("Sljedeći efekt"), L.N("Svaki pritisak uključi sljedeći efekt; nakon zadnjeg kreće ispočetka.")),
        (MacroAction.NextPalette, L.N("Sljedeća paleta boja"), L.N("Svaki pritisak oboji efekt koji svijetli sljedećom paletom (ugrađene, pa vlastite), u krug.")),
        (MacroAction.NextScene, L.N("3D scena: naprijed / natrag"), L.N("Jedan pritisak uključi sljedeću generiranu 3D scenu pozadine, dva brza pritiska vrate prethodnu (u krug). Ugašena pozadina se prvim pritiskom upali.")),
        (MacroAction.Device, L.N("Uređaj: odabir i gašenje"), L.N("Jedan pritisak odabere sljedeći uređaj i on brzo zadiše (i kad je ugašen). Dva brza pritiska ugase ili upale odabrani uređaj.")),
        (MacroAction.Brightness, L.N("Svjetlina: gore / dolje"), L.N("Jedan pritisak pojača svjetlinu za 10 %, dva brza pritiska je smanje za 10 %."))
    };

    private static string ActionName(MacroAction a) => L.T(MacroActions.FirstOrDefault(x => x.Action == a).Name ?? a.ToString());

    /// <summary>Tipka nema ni korake ni radnju.</summary>
    private static bool MacroEmpty(Macro m) => m == null || (m.Action == MacroAction.Steps && m.Steps.Count == 0);

    /// <summary>Radnja tipke: koraci i način ponavljanja vrijede samo za obični makro.</summary>
    private void UpdateActionUi()
    {
        var a = Cur(false)?.Action ?? MacroAction.Steps;
        bool steps = a == MacroAction.Steps;
        string hint = MacroActions.FirstOrDefault(x => x.Action == a).Hint;
        _actionHint.Text = steps ? "" : L.T(hint) + "  " + L.T("Koraci ispod se ne izvode dok je odabrana ova radnja.");
        _actionHint.Visible = !steps;
        _modeCombo.Enabled = steps;
        foreach (var b in _stepTools.Controls.OfType<Button>()) b.Enabled = steps;
        _steps.Enabled = steps;
    }

    private static string MacroDesc(Macro m) =>
        m != null && m.Action != MacroAction.Steps
            ? "⚡ " + ActionName(m.Action)
            : m == null || m.Steps.Count == 0
            ? L.T("(prazno)")
            : L.F("{0}  ·  {1} kor.", string.IsNullOrWhiteSpace(m.Name) ? L.T("bez naziva") : m.Name, m.Steps.Count);

    private MouseButtonAction MouseAct(string role)
    {
        MouseButtonAction a = null;
        _c.Settings.MouseSetup?.Buttons?.TryGetValue(role, out a);
        return a;
    }

    /// <summary>Tipka miša je u mišu upisana s radnjom „makro ove tipke“.</summary>
    private bool MouseRunsOwnMacro(string role) =>
        MouseAct(role) is { Kind: MouseActionKind.Svitac, Code: AppController.ActMouseMacro };

    private void SelectGMacro(int g)
    {
        _mouseSel = false;
        _selG = g;
        RefreshGListLabels();
        LoadMacro();
    }

    private void SelectMouseMacro(string role)
    {
        _mouseSel = true;
        _selRole = role;
        RefreshGListLabels();
        LoadMacro();
    }

    private void AssignMouseMacro()
    {
        if (!_mouseSel || _mousePage == null) return;
        _mousePage.AssignMacro(_selRole);
        int i = _pages.FindIndex(p => ReferenceEquals(p.Page, _mousePage));
        if (i >= 0) ShowPage(i);
    }

    private void RefreshGList(bool keepSelection = false)
    {
        RebuildMouseChips();
        RefreshGListLabels();
        LoadMacro();
    }

    private void RebuildMouseChips()
    {
        var roles = _mousePage?.MacroRoles() ?? new List<string>();
        if (!roles.SequenceEqual(_mouseChips.Select(ch => (string)ch.Tag)))
        {
            _mouseChipRow.SuspendLayout();
            foreach (var ch in _mouseChips) ch.Dispose();
            _mouseChips.Clear();
            foreach (var r in roles)
            {
                string role = r;
                var ch = new MacroChip(MousePage.RoleLabel(r)) { Tag = r, Size = MouseChipSize };
                ch.Click += (_, _) => SelectMouseMacro(role);
                _chipTip.SetToolTip(ch, MousePage.RoleName(r) + "\n" + L.T("Svaka tipka miša ima svoj makro, neovisno o banci. Radi dok je SVITAC pokrenut."));
                _mouseChips.Add(ch);
                _mouseChipRow.Controls.Add(ch);
            }
            _mouseChipRow.ResumeLayout();
            FitMacroTop();
        }
        if (!roles.Contains(_selRole))
        {
            _selRole = roles.FirstOrDefault() ?? "G4";
            if (roles.Count == 0) _mouseSel = false;
        }
    }

    private void LoadMacro()
    {
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            var m = Cur(false);
            if (!_macroName.Focused) _macroName.Text = m?.Name ?? "";
            _modeCombo.SelectedIndex = (int)(m?.Mode ?? PlayMode.Once);
            _actionCombo.SelectedIndex = Math.Max(0, Array.FindIndex(MacroActions, x => x.Action == (m?.Action ?? MacroAction.Steps)));
            UpdateActionUi();
            _steps.BeginUpdate();
            _steps.Items.Clear();
            if (m != null) foreach (var s in m.Steps) _steps.Items.Add(s);
            _steps.EndUpdate();
            UpdateEditorHeader();
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    private void UpdateEditorHeader()
    {
        _editorTitle.Text = _mouseSel
            ? $"{L.T("Miš").ToUpperInvariant()} · {MousePage.RoleLabel(_selRole)}  {MousePage.RoleName(_selRole)}"
            : $"{L.T("Tipkovnica").ToUpperInvariant()} · M{_editBank} · G{_selG}";
        bool warn = _mouseSel && !MouseRunsOwnMacro(_selRole);
        if (warn)
        {
            var a = MouseAct(_selRole);
            string key = MousePage.RoleLabel(_selRole);
            _editorNote.Text = a is { Kind: MouseActionKind.Svitac, Code: >= 1 and <= 5 }
                ? L.F("Tipka {0} sada pokreće makro G{1} tipkovnice. Da pokreće ovaj makro, dodijeli joj radnju „SVITAC: makro ove tipke“.", key, a.Code)
                : L.F("Tipka {0} još ne pokreće ovaj makro: na stranici Miš dodijeli joj radnju „SVITAC: makro ove tipke“ i klikni Primijeni.", key);
        }
        if (_editorNote.Parent.Visible != warn) _editorNote.Parent.Visible = warn;
    }

    private void StepsEdited(int selectIndex = -1)
    {
        _c.SaveSoon();
        var m = Cur(false);
        _steps.BeginUpdate();
        _steps.Items.Clear();
        if (m != null) foreach (var s in m.Steps) _steps.Items.Add(s);
        _steps.EndUpdate();
        if (selectIndex >= 0 && selectIndex < _steps.Items.Count)
        {
            _steps.ClearSelected();
            _steps.SelectedIndex = selectIndex;
        }
        RefreshGListLabels();
    }

    /// <summary>Nazivi makroa, oznake dodjele i odabir na pločicama obaju uređaja.</summary>
    private void RefreshGListLabels()
    {
        for (int g = 1; g <= 5; g++)
        {
            var m = _c.GetMacro(P, _editBank, g);
            var ch = _gChips[g - 1];
            ch.Desc = MacroDesc(m);
            ch.Empty = MacroEmpty(m);
            ch.Note = "M" + _editBank;
            ch.Selected = !_mouseSel && _selG == g;
        }
        foreach (var ch in _mouseChips)
        {
            string role = (string)ch.Tag;
            var m = _c.GetMouseMacro(P, role);
            bool empty = MacroEmpty(m);
            ch.Desc = MacroDesc(m);
            ch.Empty = empty;
            var a = MouseAct(role);
            bool own = MouseRunsOwnMacro(role);
            ch.Note = own ? L.T("aktivno")
                : a is { Kind: MouseActionKind.Svitac, Code: >= 1 and <= 5 } ? "→ G" + a.Code
                : L.T("neaktivno");
            ch.Warn = !own && !empty;
            ch.Selected = _mouseSel && _selRole == role;
        }
    }

    /// <summary>Korak makroa kao točka na vremenskoj crti: vrsta koraka u boji naglaska, zatim vrijednost.</summary>
    private void DrawStepItem(object sender, DrawItemEventArgs e)
    {
        var g = e.Graphics;
        var r = e.Bounds;
        bool sel = e.Index >= 0 && (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(sel ? Theme.AccentBg : Theme.Input)) g.FillRectangle(bg, r);
        if (e.Index < 0) return;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int n = Math.Max(1, _steps.Items.Count - 1);
        var lineCol = Theme.Lerp(Theme.Accent, Theme.Plasma, e.Index / (float)n);
        using (var lp = new Pen(lineCol, 1)) g.DrawLine(lp, r.X + 16, r.Y, r.X + 16, r.Bottom);
        var c = new PointF(r.X + 16, r.Y + r.Height / 2f);
        var diamond = new[] { new PointF(c.X, c.Y - 5), new PointF(c.X + 5, c.Y), new PointF(c.X, c.Y + 5), new PointF(c.X - 5, c.Y) };
        using (var db = new SolidBrush(sel ? lineCol : Theme.Ground)) g.FillPolygon(db, diamond);
        using (var dp = new Pen(lineCol)) g.DrawPolygon(dp, diamond);
        string text = _steps.Items[e.Index]?.ToString() ?? "";
        int cut = text.IndexOf("  ", StringComparison.Ordinal);
        string kind = cut > 0 ? text[..cut] : text, value = cut > 0 ? text[(cut + 2)..] : "";
        using var kf = Theme.Mono(8.5f);
        int kindW = LogicalToDeviceUnits(160), vx = r.X + 32 + kindW + 8;
        TextRenderer.DrawText(g, $"{e.Index + 1,2}  " + kind.ToUpperInvariant(), kf, new Rectangle(r.X + 32, r.Y, kindW, r.Height), Theme.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, value, _steps.Font, new Rectangle(vx, r.Y, r.Right - vx - 6, r.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        using (var sp = new Pen(Theme.BorderSoft)) g.DrawLine(sp, r.X + 32, r.Bottom - 1, r.Right, r.Bottom - 1);
    }

    private int InsertIndex(Macro m) =>
        _steps.SelectedIndices.Count > 0 ? _steps.SelectedIndices.Cast<int>().Max() + 1 : m.Steps.Count;

    private void Insert(params MacroStep[] steps)
    {
        if (CurrentG == 0) return;
        var m = Cur(true);
        int at = InsertIndex(m);
        m.Steps.InsertRange(at, steps);
        StepsEdited(at + steps.Length - 1);
    }

    private void AddKeyStep()
    {
        using var d = new KeyCaptureDialog();
        if (d.ShowDialog(this) != DialogResult.OK || d.Result == Keys.None) return;
        var data = d.Result;
        var code = data & Keys.KeyCode;
        var list = new List<MacroStep>();
        var mods = new List<int>();
        bool isMod = code is Keys.ShiftKey or Keys.ControlKey or Keys.Menu;
        if (!isMod)
        {
            if ((data & Keys.Control) != 0) mods.Add(0xA2);
            if ((data & Keys.Shift) != 0) mods.Add(0xA0);
            if ((data & Keys.Alt) != 0) mods.Add(0xA4);
        }
        int vk = code switch { Keys.ShiftKey => 0xA0, Keys.ControlKey => 0xA2, Keys.Menu => 0xA4, _ => (int)code };
        foreach (int mv in mods) list.Add(KeyStep(StepType.KeyDown, mv));
        list.Add(KeyStep(StepType.KeyPress, vk));
        for (int i = mods.Count - 1; i >= 0; i--) list.Add(KeyStep(StepType.KeyUp, mods[i]));
        Insert(list.ToArray());
    }

    private static MacroStep KeyStep(StepType t, int vk) => new()
    {
        Type = t,
        Vk = vk,
        Scan = NativeInput.ScanFromVk(vk),
        Extended = NativeInput.IsExtendedVk(vk)
    };

    private void AddDelayStep()
    {
        string s = PromptDialog.Show(this, L.T("Kašnjenje"), L.T("Trajanje u milisekundama:"), "100");
        if (s == null) return;
        if (!int.TryParse(s.Trim(), out int ms) || ms < 0 || ms > 600000)
        {
            MessageBox.Show(this, L.T("Upiši broj između 0 i 600000."), L.T("Kašnjenje"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Insert(new MacroStep { Type = StepType.Delay, DelayMs = ms });
    }

    private void AddTextStep()
    {
        string s = PromptDialog.Show(this, L.T("Upiši tekst"), L.T("Tekst koji će makro utipkati (podržava i hrvatske znakove):"), "", true);
        if (string.IsNullOrEmpty(s)) return;
        Insert(new MacroStep { Type = StepType.Text, Text = s });
    }

    private void AddRunStep()
    {
        using var ofd = new OpenFileDialog { Title = L.T("Program ili datoteka za pokretanje"), Filter = L.T("Programi|*.exe;*.bat;*.cmd;*.lnk|Sve datoteke|*.*") };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        string args = PromptDialog.Show(this, L.T("Argumenti"), L.T("Argumenti naredbenog retka (može ostati prazno):"), "") ?? "";
        Insert(new MacroStep { Type = StepType.Run, Path = ofd.FileName, Args = args });
    }

    private void AddHttpStep()
    {
        if (CurrentG == 0) return;
        var step = new MacroStep { Type = StepType.Http, Method = "GET", Url = "https://" };
        using var d = new HttpStepDialog(step);
        if (d.ShowDialog(this) == DialogResult.OK) Insert(step);
    }

    private void AddInputStep()
    {
        if (CurrentG == 0) return;
        var step = new MacroStep { Type = StepType.Input, Variable = L.T("vrijednost") };
        using var d = new InputStepDialog(step);
        if (d.ShowDialog(this) == DialogResult.OK) Insert(step);
    }

    private void EditStep()
    {
        var m = Cur(false);
        if (m == null || _steps.SelectedIndex < 0) return;
        var s = m.Steps[_steps.SelectedIndex];
        switch (s.Type)
        {
            case StepType.Delay:
                string d = PromptDialog.Show(this, L.T("Kašnjenje"), L.T("Trajanje u milisekundama:"), s.DelayMs.ToString());
                if (d != null && int.TryParse(d.Trim(), out int ms) && ms >= 0) s.DelayMs = ms;
                break;
            case StepType.Text:
                string t = PromptDialog.Show(this, L.T("Tekst"), L.T("Tekst:"), s.Text, true);
                if (t != null) s.Text = t;
                break;
            case StepType.Http:
            {
                using var hd = new HttpStepDialog(s);
                hd.ShowDialog(this);
                break;
            }
            case StepType.Input:
            {
                using var idlg = new InputStepDialog(s);
                idlg.ShowDialog(this);
                break;
            }
            case StepType.Run:
                string a = PromptDialog.Show(this, L.T("Argumenti"), L.F("Argumenti za {0}:", Path.GetFileName(s.Path)), s.Args);
                if (a != null) s.Args = a;
                break;
            default:
            {
                using var dlg = new KeyCaptureDialog();
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var code = dlg.Result & Keys.KeyCode;
                int vk = code switch { Keys.ShiftKey => 0xA0, Keys.ControlKey => 0xA2, Keys.Menu => 0xA4, _ => (int)code };
                s.Vk = vk;
                s.Scan = NativeInput.ScanFromVk(vk);
                s.Extended = NativeInput.IsExtendedVk(vk);
                break;
            }
        }
        StepsEdited(_steps.SelectedIndex);
    }

    private void MoveStep(int dir)
    {
        var m = Cur(false);
        if (m == null || _steps.SelectedIndex < 0) return;
        int i = _steps.SelectedIndex, j = i + dir;
        if (j < 0 || j >= m.Steps.Count) return;
        (m.Steps[i], m.Steps[j]) = (m.Steps[j], m.Steps[i]);
        StepsEdited(j);
    }

    private void RemoveSteps()
    {
        var m = Cur(false);
        if (m == null || _steps.SelectedIndices.Count == 0) return;
        foreach (int i in _steps.SelectedIndices.Cast<int>().OrderByDescending(x => x)) m.Steps.RemoveAt(i);
        StepsEdited(-1);
    }

    private void ClearMacro()
    {
        if (CurrentG == 0) return;
        string question = _mouseSel
            ? L.F("Obrisati makro tipke miša {0}?", MousePage.RoleLabel(_selRole))
            : L.F("Obrisati makro na M{0} / G{1}?", _editBank, CurrentG);
        if (MessageBox.Show(this, question, L.T("Očisti"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        P.Macros.Remove(_mouseSel ? Profile.MouseMacroKey(_selRole) : Profile.MacroKey(_editBank, CurrentG));
        _c.SaveSoon();
        RefreshGList(keepSelection: true);
    }

    private void ToggleUiRecording()
    {
        if (CurrentG == 0) return;
        if (!_c.Recorder.IsRecording)
        {
            if (!_c.StartUiRecording()) return;
            _recSink.Focus();
        }
        else
        {
            if (_c.HardwareRecording) return;
            var steps = _c.StopUiRecording();
            if (steps.Count > 0) Insert(steps.ToArray());
        }
        UpdateRecordingUi();
    }

    private void OnRecorderSteps() => UpdateRecordingUi();

    private void UpdateRecordingUi()
    {
        if (IsDisposed) return;
        bool rec = _c.Recorder.IsRecording;
        _recBtn.Text = rec ? L.T("■ Zaustavi snimanje") : L.T("● Snimi");
        Theme.StyleFlat(_recBtn, rec ? (Theme.Light ? Color.FromArgb(253, 226, 228) : Color.FromArgb(70, 22, 30)) : Theme.Danger, Theme.Danger);
        _recBtn.ForeColor = rec ? Theme.DangerText : Theme.Light ? Color.White : Color.FromArgb(26, 5, 8);
        _recInfo.Text = !rec ? "" :
            _c.HardwareRecording
                ? L.F("Snimam s tipkovnice (MR)… koraka: {0}. Pritisni G tipku za spremanje.", _c.Recorder.Count)
                : L.F("Snimam… koraka: {0}. Tipke koje pritišćeš ne utječu na ovaj prozor. Klikni \"Zaustavi\" mišem.", _c.Recorder.Count);
    }

    private async Task TestMacro()
    {
        var m = Cur(false);
        if (m == null || m.Steps.Count == 0) return;
        _stInfo.Text = L.T("Makro kreće za 3 sekunde – prebaci se u ciljni prozor…");
        await Task.Delay(3000);
        _c.Player.Play(m);
        _stInfo.Text = "";
    }

    // ================================================================= profili

    private Profile SelectedProfile =>
        _profList.SelectedItem is string n ? _c.Settings.Profiles.FirstOrDefault(p => p.Name == n) : null;

    private string UniqueName(string baseName)
    {
        string name = baseName;
        int i = 2;
        while (_c.Settings.Profiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            name = $"{baseName} {i++}";
        return name;
    }

    private void NewProfile(bool duplicate)
    {
        var src = SelectedProfile ?? P;
        string name = PromptDialog.Show(this, duplicate ? L.T("Dupliciraj profil") : L.T("Novi profil"), L.T("Naziv profila:"),
            UniqueName(duplicate ? src.Name + " (kopija)" : L.T("Novi profil")));
        if (string.IsNullOrWhiteSpace(name)) return;
        name = UniqueName(name.Trim());
        Profile p;
        if (duplicate)
        {
            p = SettingsStore.Clone(src);
            p.Name = name;
            p.Apps.Clear();
        }
        else
        {
            p = SettingsStore.CreateDefaultProfile();
            p.Name = name;
        }
        _c.Settings.Profiles.Add(p);
        _c.ProfilesChanged();
        ReloadAll();
        _profList.SelectedItem = name;
    }

    private void RenameProfile()
    {
        var p = SelectedProfile;
        if (p == null) return;
        string name = PromptDialog.Show(this, L.T("Preimenuj profil"), L.T("Novi naziv:"), p.Name);
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == p.Name) return;
        name = UniqueName(name.Trim());
        bool wasActive = _c.Settings.ActiveProfile == p.Name;
        p.Name = name;
        if (wasActive) _c.Settings.ActiveProfile = name;
        _c.ProfilesChanged();
        ReloadAll();
    }

    private void DeleteProfile()
    {
        var p = SelectedProfile;
        if (p == null) return;
        if (_c.Settings.Profiles.Count <= 1)
        {
            MessageBox.Show(this, L.T("Mora postojati barem jedan profil."), L.T("Obriši"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, L.F("Obrisati profil \"{0}\" sa svim bojama i makroima?", p.Name), L.T("Obriši"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _c.Settings.Profiles.Remove(p);
        if (_c.Settings.ActiveProfile == p.Name)
            _c.SetActiveProfile(_c.Settings.Profiles[0].Name);
        _c.ProfilesChanged();
        ReloadAll();
    }

    private void RefreshApps()
    {
        _appList.Items.Clear();
        var p = SelectedProfile;
        if (p == null) return;
        foreach (var a in p.Apps) _appList.Items.Add(a);
    }

    private void AddApp(string exe)
    {
        var p = SelectedProfile;
        if (p == null || string.IsNullOrWhiteSpace(exe)) return;
        exe = exe.Trim().ToLowerInvariant();
        foreach (var other in _c.Settings.Profiles) other.Apps.RemoveAll(a => a.Equals(exe, StringComparison.OrdinalIgnoreCase));
        p.Apps.Add(exe);
        _c.SaveSoon();
        RefreshApps();
    }

    private void AddAppFromRunning()
    {
        if (SelectedProfile == null) return;
        using var d = new ProcessPickerDialog();
        if (d.ShowDialog(this) == DialogResult.OK) AddApp(d.SelectedExe);
    }

    private void AddAppFromFile()
    {
        if (SelectedProfile == null) return;
        using var ofd = new OpenFileDialog { Filter = L.T("Programi (*.exe)|*.exe"), Title = L.T("Odaberi program") };
        if (ofd.ShowDialog(this) == DialogResult.OK) AddApp(Path.GetFileName(ofd.FileName));
    }

    private void RemoveApp()
    {
        var p = SelectedProfile;
        if (p == null || _appList.SelectedItem is not string a) return;
        p.Apps.Remove(a);
        _c.SaveSoon();
        RefreshApps();
    }
}

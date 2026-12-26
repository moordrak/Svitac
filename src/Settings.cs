using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Svitac;

public enum EffectType
{
    Static, Breathing, Wave, ColorCycle, Reactive, Ripple, Audio, Screen, Off,
    // efekti po uzoru na OpenRGB
    Spectrum, BassPulse, Swirl, RadialRainbow, GradientWave, Starry, Rain, Fire, Visor, Lightning, Mosaic,
    // 2.10.0
    Aurora, Plasma, Heartbeat, Fireworks, TypingHeatmap, Timer, Police, Snake, Life, CpuTemp, Ticker, Glutton,
    // 2.11.0
    Picture,
    // 2.35.0 – božićni efekti
    ChristmasLights, Snowfall, ChristmasTree, CandyCane, Advent, Comet, SnowflakeTyping
}

public sealed class LightingConfig
{
    public EffectType Effect = EffectType.Static;
    public string Color1 = "#00A0FF";
    public string Color2 = "#FF2060";
    public string Background = "#000000";
    public int Speed = 50;        // 1..100
    public int Brightness = 100;  // 0..100
    public int Direction = 0;     // val: 0 lijevo→desno, 1 desno→lijevo, 2 gore→dolje, 3 iz središta
    public Dictionary<string, string> KeyColors = new();  // KeyDef.Id -> #RRGGBB

    /// <summary>Boje, brzina i smjer posebno za svaki efekt (ključ = naziv efekta).</summary>
    public Dictionary<string, EffectParams> EffectSettings = new();

    /// <summary>Postavke zadanog efekta; ako ih još nema, stvaraju se iz zadanih vrijednosti tog efekta.</summary>
    public EffectParams For(EffectType e)
    {
        EffectSettings ??= new();
        string key = e.ToString();
        if (!EffectSettings.TryGetValue(key, out var p) || p == null)
        {
            p = EffectParams.DefaultFor(e, this);
            EffectSettings[key] = p;
        }
        p.Upgrade(e);
        return p;
    }

    public EffectParams Current => For(Effect);
}

public sealed class EffectParams
{
    public string Color1;
    public string Color2;
    public string Color3;           // neobavezne dodatne boje gradijenta (null = samo dvije boje)
    public string Color4;
    public string Color5;
    public string Color6;
    public string Color7;
    public string Color8;
    /// <summary>Koliko boja efekt koristi (1, 2, 4, 6 ili 8; 1 samo Statično i Disanje); 0 = stari zapis, broj se izvodi iz popunjenih boja.</summary>
    public int Colors;
    /// <summary>Oznaka zadnje primijenjene palete (samo za označavanje u sučelju).</summary>
    public string Palette;
    public string Background = "#000000";
    public int Speed = 50;          // 1..100
    public int Direction;           // 0 lijevo→desno, 1 desno→lijevo, 2 gore→dolje, 3 iz središta
    public bool Rainbow = true;     // kod efekata s dugom: duga ili vlastite boje (Boja 1 ↔ Boja 2)
    public string Text;             // efekt "Tekst koji prolazi"
    public string Picture;          // efekt "Slika": Id slike iz PixelArt.All
    public string Font;             // "Tekst koji prolazi": Id fonta iz PixelFont.Fonts (null = visoki tanki)
    public int LetterSpacing = 1;   // "Tekst koji prolazi": prazni stupci između slova (0..6)
    public int Sensitivity = 50;    // "Bas puls": osjetljivost na udarce basa (1..100)
    public int LightsMode;          // "Božićne lampice": 0 treperenje, 1 trk duž žice, 2 naizmjence, 3 sve redom

    /// <summary>Zamjenske boje kad dodatna boja još nije postavljena (Boja 3 … Boja 8).</summary>
    public static readonly string[] ExtraDefaults = { "#FFD000", "#00FF88", "#FF2A6D", "#7A2BFF", "#FFFFFF", "#00C8FF" };

    public string GetColor(int i) => i switch
    {
        0 => Color1, 1 => Color2, 2 => Color3, 3 => Color4, 4 => Color5, 5 => Color6, 6 => Color7, 7 => Color8, _ => null
    };

    public void SetColor(int i, string hex)
    {
        switch (i)
        {
            case 0: Color1 = hex; break;
            case 1: Color2 = hex; break;
            case 2: Color3 = hex; break;
            case 3: Color4 = hex; break;
            case 4: Color5 = hex; break;
            case 5: Color6 = hex; break;
            case 6: Color7 = hex; break;
            case 7: Color8 = hex; break;
        }
    }

    /// <summary>Broj boja koje efekt koristi: 1 (samo Statično i Disanje), 2, 4, 6 ili 8.</summary>
    public int ColorCount()
    {
        if (Colors == 1) return 1;
        if (Colors >= 2) return Math.Clamp(Colors / 2 * 2, 2, 8);
        int n = 2;                                    // stari zapis: Boja 3/4 postavljene = četiri boje
        while (n < 8 && !string.IsNullOrEmpty(GetColor(n))) n++;
        return n <= 2 ? 2 : n <= 4 ? 4 : n <= 6 ? 6 : 8;
    }

    /// <summary>Postavlja broj boja; nedostajuće boje dobiju zamjenske vrijednosti, ostale se pamte.</summary>
    public void SetColorCount(int n)
    {
        if (n <= 1) { Colors = 1; return; }
        Colors = Math.Clamp(n / 2 * 2, 2, 8);
        for (int i = 2; i < Colors; i++)
            if (string.IsNullOrEmpty(GetColor(i))) SetColor(i, ExtraDefaults[i - 2]);
    }

    /// <summary>Boje koje efekt stvarno koristi, redom (bez praznih).</summary>
    public string[] ActiveColors()
    {
        int n = ColorCount();
        var r = new string[n];
        for (int i = 0; i < n; i++)
            r[i] = string.IsNullOrEmpty(GetColor(i)) ? (i < 2 ? (i == 0 ? "#00C8FF" : "#FF2A6D") : ExtraDefaults[i - 2]) : GetColor(i);
        return r;
    }

    public void CopyColorsFrom(EffectParams d)
    {
        for (int i = 0; i < 8; i++) SetColor(i, d.GetColor(i));
        Colors = d.Colors;
        Palette = d.Palette;
        Background = d.Background;
        Rainbow = d.Rainbow;
    }

    /// <summary>Efekti koji prelijevaju boje pa mogu imati do osam boja.</summary>
    public static bool SupportsMultiColors(EffectType e) => e is EffectType.Wave or EffectType.ColorCycle or EffectType.Swirl
        or EffectType.RadialRainbow or EffectType.GradientWave or EffectType.Mosaic or EffectType.Audio or EffectType.Spectrum
        or EffectType.Aurora or EffectType.Plasma or EffectType.TypingHeatmap or EffectType.CpuTemp
        or EffectType.Static or EffectType.Breathing or EffectType.Starry or EffectType.BassPulse
        or EffectType.ChristmasLights or EffectType.ChristmasTree or EffectType.CandyCane or EffectType.Comet;

    /// <summary>Efekti koji mogu imati i samo jednu boju (više boja = preljev u odabranom smjeru).</summary>
    public static bool AllowsOneColor(EffectType e) => e is EffectType.Static or EffectType.Breathing;

    /// <summary>Zadane dodatne boje zvijezda (Boja 3 i 4) – tople i ljubičaste zvijezde uz bijele i plave.</summary>
    private static readonly string[] StarExtras = { "#FFD6A0", "#B48CFF" };

    /// <summary>Stari zapisi bez broja boja: Statično i Disanje jedna boja, Zvijezde četiri.</summary>
    public void Upgrade(EffectType e)
    {
        if (Colors != 0) return;
        if (AllowsOneColor(e)) Colors = 1;
        else if (e == EffectType.Starry)
        {
            if (string.IsNullOrEmpty(Color3)) Color3 = StarExtras[0];
            if (string.IsNullOrEmpty(Color4)) Color4 = StarExtras[1];
            Colors = 4;
        }
    }

    public static EffectParams DefaultFor(EffectType e, LightingConfig legacy)
    {
        // stari profili imaju zajedničke boje – za efekte koji su ih koristili zadrži ih
        string l1 = legacy?.Color1 ?? "#00A0FF", l2 = legacy?.Color2 ?? "#FF2060", lb = legacy?.Background ?? "#000000";
        int ls = legacy?.Speed ?? 50, ld = legacy?.Direction ?? 0;
        return e switch
        {
            EffectType.Static or EffectType.Breathing => new() { Color1 = l1, Color2 = l2, Colors = 1, Background = lb, Speed = ls },
            EffectType.Reactive or EffectType.Ripple => new() { Color1 = l1, Color2 = l2, Background = lb, Speed = ls },
            EffectType.Audio => new() { Color1 = "#3DDC84", Color2 = "#FF3B5C", Background = "#000000", Speed = 50 },
            EffectType.Spectrum => new() { Color1 = "#00C8FF", Color2 = "#FF2A6D", Background = "#000000", Speed = 50 },
            EffectType.BassPulse => new() { Color1 = "#FF2A6D", Color2 = "#00C8FF", Background = "#000000", Speed = 50 },
            EffectType.Wave or EffectType.Swirl or EffectType.RadialRainbow or EffectType.ColorCycle
                => new() { Color1 = "#00C8FF", Color2 = "#B000FF", Speed = ls, Direction = ld, Rainbow = true },
            EffectType.GradientWave => new() { Color1 = "#00C8FF", Color2 = "#FF2A6D", Speed = 50, Direction = ld, Rainbow = false },
            EffectType.Starry => new() { Color1 = "#FFFFFF", Color2 = "#7AB8FF", Color3 = "#FFD6A0", Color4 = "#B48CFF", Colors = 4, Background = "#000010", Speed = 50 },
            EffectType.Rain => new() { Color1 = "#00FF66", Color2 = "#C8FFD8", Background = "#000000", Speed = 50 },
            EffectType.Fire => new() { Color1 = "#FF2000", Color2 = "#FFC830", Background = "#000000", Speed = 50 },
            EffectType.Visor => new() { Color1 = "#FF0028", Color2 = "#FF0028", Background = "#000000", Speed = 50 },
            EffectType.Lightning => new() { Color1 = "#DDE8FF", Color2 = "#8A6CFF", Background = "#000000", Speed = 50 },
            EffectType.Mosaic => new() { Color1 = "#00C8FF", Color2 = "#FF2A6D", Speed = 50, Rainbow = true },
            EffectType.Aurora => new() { Color1 = "#28FF96", Color2 = "#1EC8E6", Color3 = "#9646FF", Colors = 4, Color4 = "#28FF96", Background = "#030616", Speed = 50, Rainbow = false },
            EffectType.Plasma => new() { Color1 = "#FF288C", Color2 = "#FF961E", Color3 = "#28C8FF", Color4 = "#7A2BFF", Colors = 4, Speed = 50, Rainbow = false },
            EffectType.Heartbeat => new() { Color1 = "#FF1432", Color2 = "#FFAAB4", Background = "#0E0003", Speed = 50 },
            EffectType.Fireworks => new() { Color1 = "#FFD000", Color2 = "#FF2A6D", Background = "#020206", Speed = 50, Rainbow = true },
            EffectType.TypingHeatmap => new() { Color1 = "#040828", Color2 = "#005AC8", Color3 = "#00D2C8", Color4 = "#FAE628", Color5 = "#FF6E00", Color6 = "#FF1414", Colors = 6, Speed = 50, Rainbow = false },
            EffectType.Timer => new() { Color1 = "#28E65A", Color2 = "#FF7814", Background = "#060A08", Speed = 25 },
            EffectType.Police => new() { Color1 = "#FF141E", Color2 = "#143CFF", Background = "#000000", Speed = 50 },
            EffectType.Snake => new() { Color1 = "#28FF5A", Color2 = "#FF283C", Background = "#020403", Speed = 50 },
            EffectType.Life => new() { Color1 = "#468CFF", Color2 = "#FFC83C", Background = "#030308", Speed = 50 },
            EffectType.CpuTemp => new() { Color1 = "#1446FF", Color2 = "#28E650", Color3 = "#FFDC1E", Color4 = "#FF1414", Colors = 4, Background = "#000000", Speed = 50, Rainbow = false },
            EffectType.Ticker => new() { Color1 = "#00C8FF", Color2 = "#FF2A6D", Background = "#030306", Speed = 50, Rainbow = true, Text = "SVITAC" },
            EffectType.Picture => new() { Speed = 50, Picture = "firefly" },
            EffectType.Glutton => new() { Color1 = "#FFAA1E", Color2 = "#A096FF", Background = "#030308", Speed = 50 },
            EffectType.ChristmasLights => new() { Color1 = "#FF1E2E", Color2 = "#2EE65A", Color3 = "#FFC23A", Color4 = "#2A7BFF", Colors = 4, Speed = 50, Rainbow = false },
            EffectType.Snowfall => new() { Color1 = "#F2F8FF", Color2 = "#BFD8FF", Background = "#040A22", Speed = 50 },
            EffectType.ChristmasTree => new() { Color1 = "#13A83C", Color2 = "#FFC83A", Color3 = "#FF1E2E", Color4 = "#2A7BFF", Color5 = "#E040FF", Color6 = "#E8EEF5", Colors = 6, Background = "#03140A", Speed = 50, Rainbow = false },
            EffectType.CandyCane => new() { Color1 = "#FF1E3C", Color2 = "#FFFFFF", Colors = 2, Speed = 50, Rainbow = false },
            EffectType.Advent => new() { Color1 = "#6E2A9E", Color2 = "#E07AB8", Background = "#020604", Speed = 50 },
            EffectType.Comet => new() { Color1 = "#FFE9A0", Color2 = "#FFC83A", Color3 = "#FF5A8A", Color4 = "#3AD8FF", Colors = 4, Background = "#030519", Speed = 50, Rainbow = false },
            EffectType.SnowflakeTyping => new() { Color1 = "#FFFFFF", Color2 = "#7CC8FF", Background = "#030A1C", Speed = 50 },
            _ => new() { Color1 = l1, Color2 = l2, Background = lb, Speed = ls }
        };
    }
}

public enum StepType { KeyPress, KeyDown, KeyUp, Delay, Text, Run, Http, Input }

public sealed class MacroStep
{
    public StepType Type;
    public int Vk;
    public int Scan;
    public bool Extended;
    public int DelayMs;
    public string Text;
    public string Path;
    public string Args;

    // HTTP poziv
    public string Method = "GET";
    public string Url;
    public string ContentType;
    public string Headers;        // jedan po retku: "Naziv: vrijednost"
    public string Body;
    public int TimeoutMs = 10000;
    public bool ShowResult = true;

    // unos vrijednosti
    public string Variable;       // naziv varijable, koristi se kao {naziv}
    public string Prompt;
    public string DefaultValue;

    public static string KeyName(int vk) => vk switch
    {
        0xA0 => "LShift", 0xA1 => "RShift", 0xA2 => "LCtrl", 0xA3 => "RCtrl", 0xA4 => "LAlt", 0xA5 => "RAlt",
        0x10 => "Shift", 0x11 => "Ctrl", 0x12 => "Alt", 0x5B => "LWin", 0x5C => "RWin",
        _ => ((Keys)vk).ToString()
    };

    public override string ToString() => Type switch
    {
        StepType.KeyPress => "⇅ " + L.T("Pritisni") + "  " + KeyName(Vk),
        StepType.KeyDown => "↓ " + L.T("Spusti") + "  " + KeyName(Vk),
        StepType.KeyUp => "↑ " + L.T("Otpusti") + "  " + KeyName(Vk),
        StepType.Delay => "⏱ " + L.T("Čekaj") + $"  {DelayMs} ms",
        StepType.Text => "✎ " + L.T("Upiši") + $"  \"{(Text ?? "").Replace("\r", "").Replace("\n", "⏎")}\"",
        StepType.Run => "▶ " + L.T("Pokreni") + $"  {System.IO.Path.GetFileName(Path ?? "")} {Args}",
        StepType.Http => $"⇄ HTTP  {Method ?? "GET"} {Url}",
        StepType.Input => "? " + L.T("Unos") + $"  {{{Variable}}}  \"{Prompt}\"",
        _ => Type.ToString()
    };
}

public enum PlayMode { Once, RepeatWhileHeld, Toggle }

/// <summary>Što G tipka (ili tipka miša s vlastitim makroom) radi: izvodi korake makroa ili upravlja SVITCEM.</summary>
public enum MacroAction
{
    /// <summary>Izvodi korake makroa.</summary>
    Steps,
    /// <summary>Svaki pritisak: sljedeći efekt (u krug).</summary>
    NextEffect,
    /// <summary>Svaki pritisak: sljedeća paleta boja na trenutnom efektu (u krug).</summary>
    NextPalette,
    /// <summary>Pritisak: sljedeća generirana 3D scena pozadine; dvostruki pritisak: prethodna (u krug).</summary>
    NextScene,
    /// <summary>Pritisak: odabir sljedećeg uređaja (brzo zadiše); dvostruki pritisak: uređaj se gasi ili pali.</summary>
    Device,
    /// <summary>Pritisak: svjetlina gore; dvostruki pritisak: svjetlina dolje.</summary>
    Brightness
}

public sealed class Macro
{
    public string Name = "";
    public PlayMode Mode = PlayMode.Once;
    /// <summary>Radnja tipke; Steps = obični makro.</summary>
    public MacroAction Action = MacroAction.Steps;
    public List<MacroStep> Steps = new();
}

public sealed class Profile
{
    public string Name = "Zadano";
    public List<string> Apps = new();   // npr. "cs2.exe"
    public LightingConfig Lighting = new();
    public Dictionary<string, Macro> Macros = new();  // "M1G1" .. "M3G5", tipke miša "MIS:G4" …

    public static string MacroKey(int bank, int g) => $"M{bank}G{g}";
    /// <summary>Vlastiti makro tipke miša (ne ovisi o banci M1–M3).</summary>
    public static string MouseMacroKey(string role) => "MIS:" + role;
}

public sealed class AppSettings
{
    public List<Profile> Profiles = new();
    public string ActiveProfile = "Zadano";
    public bool AutoSwitch = true;
    public string Layout = "ISO";
    public int Fps = 30;
    /// <summary>Izlaz zvuka s kojeg zvučni efekti hvataju zvuk (Id uređaja); null = zadani izlaz u Windowsima.</summary>
    public string AudioDevice;
    public bool RecordDelays = true;
    public Dictionary<string, int> ZoneOverrides = new();
    public int ConfigVersion;
    /// <summary>Jezik sučelja ("hr", "en", …); prazno = prema jeziku Windowsa.</summary>
    public string Language = "";
    /// <summary>Izgled sučelja: "hud", "staklo", "grafit", "aurora" ili "studio" (prazno = HUD).</summary>
    public string UiTheme = "";

    // miš (npr. G502 X PLUS)
    public bool MouseEnabled;
    public bool MouseFollow = true;       // true = prati efekt tipkovnice, false = jedna boja
    public string MouseColor = "#00C8FF";
    public bool MouseHostMode;            // miš u host načinu dok program radi
    public bool LightsOffOnExit = true;   // pri izlazu ugasi miša, računalo i memoriju (tipkovnica ima svoju postavku ispod)
    /// <summary>Što ostaje na tipkovnici nakon izlaza: "dark", "onboard", "color", "palette", "effect" (prazno = prema LightsOffOnExit).</summary>
    public string ExitKeyboard = "";
    public string ExitColor = "#FF7A00";
    public string ExitPalette = "aurora";
    public string ExitEffect = "cycle";   // "cycle" (izmjena boja) ili "breathe" (disanje bojom ExitColor)
    public int ExitEffectSeconds = 6;
    public bool BankLedsOff;              // lampice M1–M3 ne svijetle (MR svijetli samo dok se snima)
    public bool LightsOffWithDisplays = true; // kad se monitori ugase (štednja energije), ugasi svu rasvjetu; kad se upale, vrati je
    public bool PcEnabled = true;
    public bool RamEnabled;               // Kingston Fury memorija (treba PawnIO i administratorska prava)
    public bool FansEnabled;              // ventilatori i temperature (LibreHardwareMonitor + PawnIO, administratorska prava)
    public bool PcFollow = true;          // true = prati efekt tipkovnice, false = jedna boja
    public string PcColor = "#00C8FF";
    public bool PcSwapRG;                 // dodatna zamjena crvene i zelene za ventilatore s drugim redoslijedom
    /// <summary>Raspored uređaja na slici: "mouse", "ram", "pc:&lt;izlaz&gt;" → položaj, oblik i smjer.</summary>
    public Dictionary<string, DevicePlacement> Placements = new();
    /// <summary>Platno rasporeda u 3D prikazu (kućište, stol, tipkovnica i miš); false = ravna 2D slika.</summary>
    public bool LayoutView3D;
    /// <summary>3D scena: kućište s uređajima po stranicama, stol s WLED trakom, tipkovnica i miš.</summary>
    public Scene3D Scene = new();
    /// <summary>Palete boja koje je korisnik spremio.</summary>
    public List<CustomPalette> CustomPalettes = new();
    /// <summary>Napredne postavke miša (DPI, odziv, tipke) – zadnje upisane u ugrađenu memoriju miša.</summary>
    public MouseConfig MouseSetup = new();
    /// <summary>Uređaji isključeni iz efekata: "kb", "mouse", "pc", "ram", "wled", "ha", "rgb", te pojedini "wled:&lt;id&gt;" i "rgb:&lt;id&gt;".</summary>
    public List<string> ExcludedDevices = new();

    // WLED uređaji na mreži (2.4.0+)
    public bool WledEnabled = true;
    public bool WledAutoDiscover = true;  // mDNS pri pokretanju i svake minute dok neki uređaj nedostaje
    public List<WledDeviceConfig> WledDevices = new();

    // RGB uređaji drugih proizvođača (2.9.0+): podrške su po zadanom isključene
    /// <summary>Uključene podrške: "asus", "msi", "corsair", "razer".</summary>
    public List<string> RgbBrands = new();
    /// <summary>Spremljeni (konfigurirani) uređaji: pri pokretanju se spajaju samo oni, bez skeniranja.</summary>
    public List<RgbDeviceConfig> RgbDevices = new();
    /// <summary>Ako uključena marka nema nijednog spremljenog uređaja, pri pokretanju jednom potraži njene USB uređaje.</summary>
    public bool RgbScanWhenEmpty = true;
    /// <summary>Zadnji izbor u modulu „Skeniranje novih uređaja“.</summary>
    public List<string> ScanSources = new();

    // Home Assistant (2.5.0+): lampe preko REST API-ja, statične boje teme
    public bool HaEnabled;
    public string HaUrl = "";
    public string HaToken = "";           // dugotrajni pristupni token, šifriran za korisnika Windowsa ("dpapi:…")
    public bool HaSpread = true;          // svaka lampa druga boja iz efekta (inače sve dobiju Boju 1)
    public bool HaOffWhenDark = true;     // ugasi lampe kad se ugase monitori ili sva rasvjeta, poslije vrati boje
    public string HaExit = "restore";     // pri izlazu: "restore" (stanje od prije SVITCA), "off", "keep" ili "warm" (topla bijela)
    public int HaExitKelvin = 2200;       // "warm": temperatura bijele
    public int HaExitBrightness = 100;    // "warm": svjetlina u %
    /// <summary>Stanja lampi od prije SVITCA koja još nisu vraćena (entity_id → JSON iz HA); preživi rušenje i gašenje računala.</summary>
    public Dictionary<string, string> HaSnapshots = new();
    public List<HaLampConfig> HaLamps = new();

    // ventilatori (2.3.1+): profil "bios" ne dira ništa
    public string ActiveFanProfile = "bios";
    public List<FanProfile> FanProfiles = new();
    /// <summary>Kanal (indeks na čipu, kao tekst) → naziv i je li pumpa.</summary>
    public Dictionary<string, FanChannelInfo> FanChannels = new();
    /// <summary>Kad CPU dosegne ovu temperaturu (ili GPU 5 °C više), svi ventilatori pod upravljanjem idu na 100 %.</summary>
    public int FanCriticalTemp = 90;
    /// <summary>Na stranici Ventilatori sakrij kanale koji se od pokretanja nisu okrenuli (0 o/min ili bez očitanja).</summary>
    public bool FansHideIdle;

    // video pozadina radne površine (2.13.0+)
    public WallpaperSettings Wallpaper = new();

    // Google Home preko Matter mosta (2.14.0+)
    public bool MatterEnabled;
    /// <summary>Kod za uparivanje (8 znamenki), diskriminator i serijski broj; stvaraju se pri prvom uključivanju.</summary>
    public int MatterPasscode;
    public int MatterDiscriminator = -1;
    public string MatterSerial = "";
    public int MatterPort = 5540;
    /// <summary>Testni Vendor ID i Product ID (isti moraju biti u Google Home Developer Consoleu).</summary>
    public int MatterVendorId = 0xFFF1;
    public int MatterProductId = 0x8000;
    /// <summary>Ime svjetla u Google Homeu.</summary>
    public string MatterLightName = "Svitac";
    /// <summary>Efekti koji su u Google Homeu zasebni prekidači (null = zadani popis).</summary>
    public List<MatterEffectConfig> MatterEffects;
    /// <summary>Palete koje se u Google Homeu pojave kao prekidači (2.16.0+).</summary>
    public List<MatterPaletteConfig> MatterPalettes;
    /// <summary>U log.txt piši sve poruke matter.js (za traženje grešaka).</summary>
    public bool MatterDebugLog;
    /// <summary>Mrežni adapter na kojem most radi (prazno = svi).</summary>
    public string MatterInterface = "";
}

public enum FanMode { Bios, Fixed, Curve }
public enum FanSource { Cpu, Gpu, Max }

public sealed class FanPoint
{
    public int T;   // °C
    public int P;   // %
    public FanPoint() { }
    public FanPoint(int t, int p) { T = t; P = p; }
}

public sealed class FanChannelSetup
{
    public FanMode Mode = FanMode.Bios;
    public int Fixed = 50;
    public FanSource Source = FanSource.Cpu;
    public List<FanPoint> Curve = new();
}

public sealed class FanChannelInfo
{
    public string Name = "";
    public bool Pump;
    /// <summary>Ručno sakriven na stranici Ventilatori (samo prikaz; upravljanje kanalom se ne mijenja).</summary>
    public bool Hidden;
}

/// <summary>Profil ventilatora: "bios", "quiet", "normal" ili "full". Kanali koji nisu navedeni uzimaju zadanu postavku profila.</summary>
public sealed class FanProfile
{
    public string Id = "";
    public Dictionary<string, FanChannelSetup> Channels = new();

    public static readonly string[] Ids = { "bios", "quiet", "normal", "full" };

    public static string DisplayName(string id) => id switch
    {
        "quiet" => L.T("Tiho"),
        "normal" => L.T("Normalno"),
        "full" => L.T("Puna snaga"),
        _ => "BIOS",
    };

    public static FanChannelSetup DefaultSetup(string id) => id switch
    {
        "quiet" => new FanChannelSetup { Mode = FanMode.Curve, Source = FanSource.Cpu, Curve = new() { new(30, 25), new(50, 30), new(65, 45), new(75, 70), new(85, 100) } },
        "normal" => new FanChannelSetup { Mode = FanMode.Curve, Source = FanSource.Cpu, Curve = new() { new(30, 30), new(50, 40), new(65, 60), new(75, 80), new(85, 100) } },
        "full" => new FanChannelSetup { Mode = FanMode.Fixed, Fixed = 100 },
        _ => new FanChannelSetup { Mode = FanMode.Bios },
    };

    /// <summary>
    /// Postavka kanala u ovom profilu. Kanal koji korisnik još nije podesio u Tiho/Normalno ostaje na BIOS-u
    /// (na kanalu može biti pumpa vodenog hlađenja, pa SVITAC ne smije sam spustiti snagu); Puna snaga daje 100 % svima.
    /// </summary>
    public FanChannelSetup Get(int channel)
    {
        if (Id == "bios") return DefaultSetup("bios");
        if (Channels.TryGetValue(channel.ToString(), out var s) && s != null) return s;
        return Id == "full" ? DefaultSetup("full") : DefaultSetup("bios");
    }
}

/// <summary>Vrsta radnje tipke miša u ugrađenom profilu.</summary>
public enum MouseActionKind { Raw, Mouse, Special, Key, Media, Svitac, Disabled }

/// <summary>Radnja jedne tipke miša.</summary>
public sealed class MouseButtonAction
{
    public MouseActionKind Kind = MouseActionKind.Raw;
    /// <summary>Mouse: tipka 1–5; Special: HID++ kod; Key: HID usage; Media: consumer usage; Svitac: radnja programa.</summary>
    public int Code;
    /// <summary>Key: HID modifikatori (1 Ctrl, 2 Shift, 4 Alt, 8 Win).</summary>
    public int Mods;
    /// <summary>Key: Windows tipka (za prikaz); Svitac: tipka F13–F24 kojom miš javlja pritisak.</summary>
    public int Vk;
    /// <summary>Raw: 4 bajta iz miša (npr. ugrađeni makro) koji se upisuju nepromijenjeni.</summary>
    public string Raw;
}

/// <summary>Ugrađeni profil miša kako ga uređuje stranica Miš.</summary>
public sealed class MouseConfig
{
    public int Slot = 1;
    public List<int> Dpi = new() { 800, 1600, 3200, 6400, 12800 };
    public int DefaultDpi = 1;
    public int ShiftDpi;
    public int ReportRate = 1000;
    /// <summary>Uloga tipke ("L", "R", "M", "TL", "TR", "G4"…"G9", "B12") → radnja.</summary>
    public Dictionary<string, MouseButtonAction> Buttons = new();
}

/// <summary>Vlastita paleta boja (do osam boja).</summary>
public sealed class CustomPalette
{
    public string Id;
    public string Name;
    public string[] Colors = Array.Empty<string>();
}

/// <summary>Kako je uređaj postavljen na slici (o tome ovisi kako ga efekti zahvaćaju).</summary>
public sealed class DevicePlacement
{
    public float? X, Y;                   // gornji lijevi kut u jedinicama tipki; null = zadani položaj
    public string Shape = "line";         // "line" = traka, "ring" = krug (ventilator)
    public bool Vertical;                 // traka okomito
    public bool Reverse;                  // LED-ice obrnutim redom (drugi smjer)
    public bool Mirror;                   // zrcalno: druga polovica uređaja ponavlja prvu
    public bool Linear;                   // krug: efekt ide redom LED-ica kao po ravnoj traci, ne po krugu
    public float Size;                    // duljina trake / promjer kruga u jedinicama tipki; 0 = zadano
    public float Width, Height;           // WLED traka u pravokutniku: širina i visina okvira (rastezanje mišem); 0 = prema veličini
}

public static class SettingsStore
{
    /// <summary>Druga mapa za postavke (koristi se u načinu za snimke zaslona da se ne diraju prave postavke).</summary>
    public static string FolderOverride { get; set; }

    public static string Folder => FolderOverride ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVITAC");

    /// <summary>Mapa postavki iz vremena kad se program zvao G815 Studio (do verzije 1.8.1).</summary>
    public static string OldFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "G815Studio");

    /// <summary>
    /// Jednokratni prijelaz s imena G815 Studio: postavke, log i PawnIO oznaka kopiraju se u novu mapu
    /// (stara ostaje netaknuta), a autostart se prebaci na novi exe.
    /// </summary>
    public static void MigrateFromG815Studio()
    {
        if (FolderOverride != null) return;
        try
        {
            if (!Directory.Exists(Folder) && Directory.Exists(OldFolder))
            {
                foreach (var dir in Directory.GetDirectories(OldFolder, "*", SearchOption.AllDirectories))
                    Directory.CreateDirectory(dir.Replace(OldFolder, Folder));
                foreach (var file in Directory.GetFiles(OldFolder, "*", SearchOption.AllDirectories))
                    File.Copy(file, file.Replace(OldFolder, Folder), false);
                Log.Write("Postavke su prenesene iz " + OldFolder);
            }
        }
        catch (Exception ex)
        {
            Log.Write("Prijenos starih postavki nije uspio: " + ex.Message);
        }
        try { Autostart.MigrateOldName(); } catch { }
    }

    public static string FilePath => Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options);
                if (s != null) return Normalize(s);
            }
        }
        catch (Exception ex)
        {
            Log.Write("Učitavanje postavki nije uspjelo: " + ex.Message);
            try { File.Copy(FilePath, FilePath + ".pokvareno", true); } catch { }
        }
        return Normalize(new AppSettings());
    }

    private static AppSettings Normalize(AppSettings s)
    {
        s.Profiles ??= new();
        s.ZoneOverrides ??= new();
        s.Placements ??= new();
        s.Scene ??= new();
        s.Scene.Normalize();
        s.CustomPalettes ??= new();
        s.MouseSetup ??= new();
        s.ExcludedDevices ??= new();
        s.WledDevices ??= new();
        s.RgbBrands ??= new();
        s.RgbDevices ??= new();
        s.RgbDevices.RemoveAll(d => d == null || string.IsNullOrWhiteSpace(d.Id) || string.IsNullOrWhiteSpace(d.Kind));
        s.ScanSources ??= new();
        s.WledDevices.RemoveAll(w => w == null || string.IsNullOrWhiteSpace(w.Id));
        foreach (var w in s.WledDevices) { w.Sections ??= new(); w.Sections.RemoveAll(x => x == null); }
        s.Wallpaper ??= new();
        s.Wallpaper.Video ??= "";
        s.Wallpaper.Source = s.Wallpaper.Source == "scene" ? "scene" : "video";
        s.Wallpaper.Scene = Scenes.SceneCatalog.Replacement(s.Wallpaper.Scene ?? "neonski-oblici");
        s.Wallpaper.SceneRender ??= "auto";
        if (s.Wallpaper.SceneFps is not (30 or 60)) s.Wallpaper.SceneFps = 60;
        if (s.Wallpaper.SceneQuality is not (50 or 75 or 100)) s.Wallpaper.SceneQuality = 100;
        if (s.Wallpaper.SceneResolution is not (0 or 1080 or 1440 or 2160)) s.Wallpaper.SceneResolution = 0;
        if (s.Wallpaper.SceneSpeed < 25 || s.Wallpaper.SceneSpeed > 300) s.Wallpaper.SceneSpeed = 100;
        s.Wallpaper.SceneOptions ??= new();
        s.Wallpaper.SceneShift = Math.Clamp(s.Wallpaper.SceneShift, -100, 100);
        if (s.Wallpaper.SceneZoom < 25 || s.Wallpaper.SceneZoom > 200) s.Wallpaper.SceneZoom = 100;
        s.Wallpaper.Layout ??= "span";
        s.Wallpaper.Fit ??= "fill";
        s.Wallpaper.Embed ??= "auto";
        s.Wallpaper.ScreenVideos ??= new();
        s.Wallpaper.OffScreens ??= new();
        s.HaUrl ??= "";
        s.HaToken ??= "";
        s.HaLamps ??= new();
        s.HaLamps.RemoveAll(l => l == null || string.IsNullOrWhiteSpace(l.EntityId));
        foreach (var l in s.HaLamps)
        {
            l.Slot = Math.Clamp(l.Slot, 0, 8);
            l.Brightness = Math.Clamp(l.Brightness, 1, 100);
            l.Name ??= "";
            l.Effect ??= "";
            if (l.Mode is not ("static" or "cycle" or "effect")) l.Mode = "static";
            l.CycleSeconds = Math.Clamp(l.CycleSeconds, 3, 120);
        }
        if (s.HaExit is not ("restore" or "off" or "keep" or "warm")) s.HaExit = "restore";
        s.HaExitKelvin = Math.Clamp(s.HaExitKelvin, 2000, 6500);
        s.HaExitBrightness = Math.Clamp(s.HaExitBrightness, 1, 100);
        s.HaSnapshots ??= new();
        s.MatterEffects ??= new()
        {
            new() { Effect = nameof(EffectType.Wave), Name = "Duga" },
            new() { Effect = nameof(EffectType.Breathing), Name = "Disanje" },
            new() { Effect = nameof(EffectType.ColorCycle), Name = "Izmjena boja" },
            new() { Effect = nameof(EffectType.Fire), Name = "Vatra" },
            new() { Effect = nameof(EffectType.Aurora), Name = "Aurora" },
            new() { Effect = nameof(EffectType.Spectrum), Name = "Spektar" },
        };
        s.MatterEffects.RemoveAll(e => e == null || !Enum.TryParse<EffectType>(e.Effect, out var et) || et == EffectType.Off);
        foreach (var e in s.MatterEffects) { e.Name ??= ""; e.Palette ??= ""; }
        s.MatterPalettes ??= new()
        {
            new() { Palette = "suma", Name = "Šuma" },
            new() { Palette = "ocean", Name = "Ocean" },
            new() { Palette = "vatra", Name = "Vatra paleta" },
            new() { Palette = "cyberpunk", Name = "Cyberpunk" },
            new() { Palette = "aurora", Name = "Polarna svjetlost" },
        };
        s.MatterPalettes.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Palette));
        foreach (var p in s.MatterPalettes) p.Name ??= "";
        s.MatterSerial ??= "";
        s.MatterInterface ??= "";
        s.MatterLightName ??= "Svitac";
        if (s.MatterPort is < 1024 or > 65535) s.MatterPort = 5540;
        if (s.MatterVendorId is <= 0 or > 0xFFFF) s.MatterVendorId = 0xFFF1;
        if (s.MatterProductId is <= 0 or > 0xFFFF) s.MatterProductId = 0x8000;
        if (!new[] { "dark", "onboard", "color", "palette", "effect" }.Contains(s.ExitKeyboard))
            s.ExitKeyboard = s.LightsOffOnExit ? "dark" : "onboard";
        if (s.ExitEffect != "breathe") s.ExitEffect = "cycle";
        s.ExitEffectSeconds = Math.Clamp(s.ExitEffectSeconds, 1, 20);
        s.ExitPalette ??= "aurora";
        s.FanProfiles ??= new();
        s.FanChannels ??= new();
        s.FanProfiles.RemoveAll(fp => fp == null || !FanProfile.Ids.Contains(fp.Id));
        foreach (var id in FanProfile.Ids)
            if (s.FanProfiles.All(fp => fp.Id != id)) s.FanProfiles.Add(new FanProfile { Id = id });
        s.FanProfiles.Sort((a, b) => Array.IndexOf(FanProfile.Ids, a.Id).CompareTo(Array.IndexOf(FanProfile.Ids, b.Id)));
        foreach (var fp in s.FanProfiles)
        {
            fp.Channels ??= new();
            foreach (var k in fp.Channels.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) fp.Channels.Remove(k);
            foreach (var c in fp.Channels.Values)
            {
                c.Curve ??= new();
                c.Fixed = Math.Clamp(c.Fixed, 0, 100);
                if (c.Mode == FanMode.Curve && c.Curve.Count < 2) c.Curve = FanProfile.DefaultSetup("normal").Curve;
            }
        }
        if (!FanProfile.Ids.Contains(s.ActiveFanProfile)) s.ActiveFanProfile = "bios";
        s.FanCriticalTemp = Math.Clamp(s.FanCriticalTemp, 60, 100);
        s.MouseSetup.Dpi ??= new();
        s.MouseSetup.Buttons ??= new();
        foreach (var k in s.MouseSetup.Buttons.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) s.MouseSetup.Buttons.Remove(k);
        s.CustomPalettes.RemoveAll(cp => cp == null || cp.Colors == null || cp.Colors.Length < 2);
        foreach (var k in s.Placements.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) s.Placements.Remove(k);
        if (s.Profiles.Count == 0) s.Profiles.Add(CreateDefaultProfile());
        foreach (var p in s.Profiles)
        {
            p.Apps ??= new();
            p.Macros ??= new();
            p.Lighting ??= new();
            p.Lighting.KeyColors ??= new();
            p.Lighting.EffectSettings ??= new();
            foreach (var m in p.Macros.Values) m.Steps ??= new();
        }
        if (s.Profiles.All(p => p.Name != s.ActiveProfile)) s.ActiveProfile = s.Profiles[0].Name;
        s.Fps = Math.Clamp(s.Fps, 5, 60);
        if (s.ConfigVersion < 2)
        {
            // jednokratno: zone medijskih tipki su sada točne zadane vrijednosti
            foreach (var id in new[] { "MEDIA_PREV", "MEDIA_PLAY", "MEDIA_NEXT", "MEDIA_MUTE" })
                s.ZoneOverrides.Remove(id);
            s.ConfigVersion = 2;
        }
        return s;
    }

    public static Profile CreateDefaultProfile()
    {
        var p = new Profile { Name = "Zadano" };
        p.Lighting.KeyColors["LOGO"] = "#FFFFFF";
        for (int i = 1; i <= 5; i++) p.Lighting.KeyColors["G" + i] = "#FF7A00";
        return p;
    }

    public static void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(s, Options));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception ex)
        {
            Log.Write("Spremanje postavki nije uspjelo: " + ex.Message);
        }
    }

    public static T Clone<T>(T obj) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(obj, Options), Options);
}

public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SVITAC";
    private const string OldValueName = "G815Studio";

    /// <summary>Ako je bio uključen autostart starog G815 Studija, prebaci ga na SVITAC.</summary>
    public static void MigrateOldName()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (k?.GetValue(OldValueName) == null) return;
        k.DeleteValue(OldValueName, false);
        k.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
    }

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(ValueName) != null;
        }
    }

    public static void Set(bool enable)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enable) k.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
        else k.DeleteValue(ValueName, false);
    }
}

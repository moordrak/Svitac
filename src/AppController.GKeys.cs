using System.Drawing;

namespace Svitac;

/// <summary>
/// Radnje G tipki (i tipki miša s vlastitim makroom): ciklus efekata, paleta i 3D scena, odabir i gašenje
/// pojedinog uređaja te svjetlina. Uređaj i svjetlina razlikuju jedan i dvostruki brzi pritisak.
/// </summary>
public sealed partial class AppController
{
    /// <summary>Najveći razmak između dva pritiska koji se još broje kao dvostruki pritisak.</summary>
    public const int DoublePressMs = 350;
    /// <summary>Korak svjetline za jedan pritisak (u postocima).</summary>
    public const int BrightnessStep = 10;

    private readonly Dictionary<int, System.Windows.Forms.Timer> _pressTimers = new();
    private string _selDevice;
    private DateTime _selDeviceAt;

    /// <summary>Izvodi radnju tipke; vraća false ako je makro obični (koraci).</summary>
    private bool RunMacroAction(int slot, Macro m)
    {
        if (m == null || m.Action == MacroAction.Steps) return false;
        switch (m.Action)
        {
            case MacroAction.NextEffect:
                StepEffect(1);
                Log.Write("G tipke: efekt " + EffectiveProfile?.Lighting.Effect);
                ShowEffectOsd(null);
                break;
            case MacroAction.NextPalette: NextPalette(); break;
            case MacroAction.NextScene:
            case MacroAction.Device:
            case MacroAction.Brightness:
                OnPressWithDouble(slot, m.Action);
                break;
        }
        return true;
    }

    // jedan pritisak se izvodi tek kad istekne vrijeme za drugi; drugi pritisak u tom vremenu je dvostruki pritisak
    private void OnPressWithDouble(int slot, MacroAction action)
    {
        if (_pressTimers.TryGetValue(slot, out var pending))
        {
            pending.Stop();
            pending.Dispose();
            _pressTimers.Remove(slot);
            if (action == MacroAction.Device) ToggleSelectedDevice();
            else if (action == MacroAction.NextScene) NextScene(-1);
            else StepBrightness(-1);
            return;
        }
        var t = new System.Windows.Forms.Timer { Interval = DoublePressMs };
        t.Tick += (_, _) =>
        {
            t.Stop();
            t.Dispose();
            _pressTimers.Remove(slot);
            if (_disposed) return;
            if (action == MacroAction.Device) SelectNextDevice();
            else if (action == MacroAction.NextScene) NextScene(1);
            else StepBrightness(1);
        };
        _pressTimers[slot] = t;
        t.Start();
    }

    // ------------------------------------------------------------ palete i scene

    /// <summary>Sljedeća paleta (ugrađene, pa vlastite) na efektu koji upravo svijetli.</summary>
    public void NextPalette()
    {
        var p = EffectiveProfile;
        if (p == null) return;
        var fx = p.Lighting.Effect;
        if (!MainForm.UsesColors(fx))
        {
            Log.Write($"G tipke: efekt {fx} ne koristi boje, paleta nije promijenjena");
            OsdWindow.ShowInfo(EffectDisplayName(fx), L.T("Ovaj efekt ne koristi boje – paleta nije promijenjena."));
            return;
        }
        var ids = Palettes.All.Select(x => x.Id).Concat(Settings.CustomPalettes.Select(x => x.Id)).Distinct().ToList();
        if (ids.Count == 0) return;
        int i = ids.IndexOf(p.Lighting.For(fx).Palette ?? "");
        string id = ids[(i + 1) % ids.Count];
        var cols = Palettes.ColorsOf(id, Settings);
        if (cols == null) return;
        ClearMatterColor(apply: false);
        MainForm.ApplyPaletteTo(p.Lighting.For(fx), fx, cols, id);
        Log.Write($"G tipke: paleta {id} na efektu {fx}");
        LightingChanged(p);
        EffectChangedExternally?.Invoke();
        ShowEffectOsd(id);
    }

    /// <summary>Sljedeća generirana 3D scena pozadine; ugašena pozadina se upali na trenutnoj sceni.</summary>
    public void NextScene(int dir = 1)
    {
        var w = Settings.Wallpaper;
        var all = Scenes.SceneCatalog.All;
        if (all.Count == 0) return;
        if (w.Enabled && w.Source == "scene")
        {
            int i = -1;
            for (int k = 0; k < all.Count; k++) if (all[k].Id == w.Scene) i = k;
            w.Scene = all[((i < 0 ? 0 : i) + (dir < 0 ? -1 : 1) + all.Count) % all.Count].Id;
        }
        else
        {
            // prvi pritisak upali scenu koja je odabrana (ili prvu)
            if (all.All(x => x.Id != w.Scene)) w.Scene = all[0].Id;
            w.Source = "scene";
            w.Enabled = true;
        }
        Log.Write("G tipke: 3D scena " + w.Scene);
        WallpaperSettingsChanged();
        int at = 0;
        for (int k = 0; k < all.Count; k++) if (all[k].Id == w.Scene) at = k;
        OsdWindow.ShowInfo(L.T(all[at].Name), L.F("3D scena {0} / {1}", at + 1, all.Count));
    }

    private static string EffectDisplayName(EffectType e) =>
        MainForm.EffectList.FirstOrDefault(x => x.Type == e).Name ?? e.ToString();

    /// <summary>Natpis na ekranu: efekt koji svijetli, njegova paleta i boje.</summary>
    private void ShowEffectOsd(string changedPalette)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        var fx = p.Lighting.Effect;
        string name = EffectDisplayName(fx);
        if (!MainForm.UsesColors(fx))
        {
            OsdWindow.ShowInfo(name, L.T("Efekt"));
            return;
        }
        var ep = p.Lighting.For(fx);
        var cols = ep.ActiveColors().Select(h => ColorUtil.Parse(h, Color.White)).ToList();
        string pal = string.IsNullOrEmpty(ep.Palette) ? null : Palettes.NameOf(ep.Palette, Settings);
        if (changedPalette != null) OsdWindow.ShowInfo(pal ?? changedPalette, L.F("Paleta · efekt {0}", name), cols);
        else OsdWindow.ShowInfo(name, pal != null ? L.F("Efekt · paleta {0}", pal) : L.T("Efekt"), cols);
    }

    /// <summary>Natpis na ekranu: koja je banka M1–M3 aktivna i što je na G tipkama (lampice M1–M3 mogu biti ugašene).</summary>
    private void ShowBankOsd()
    {
        var p = EffectiveProfile;
        var parts = new List<string>();
        for (int g = 1; g <= 5 && p != null; g++)
        {
            var m = GetMacro(p, Bank, g);
            string what = m == null ? null : m.Action != MacroAction.Steps ? MacroActionName(m.Action)
                : m.Steps.Count > 0 ? (string.IsNullOrWhiteSpace(m.Name) ? L.T("makro") : m.Name) : null;
            parts.Add($"G{g}   {what ?? "—"}");
        }
        // popis naziva komandi, jedna G tipka po retku
        OsdWindow.ShowInfo(L.F("Banka M{0}", Bank), string.Join("\n", parts));
        Log.Write($"G tipke: banka M{Bank}");
    }

    private static string MacroActionName(MacroAction a) => a switch
    {
        MacroAction.NextEffect => L.T("Sljedeći efekt"),
        MacroAction.NextPalette => L.T("Sljedeća paleta boja"),
        MacroAction.NextScene => L.T("3D scena: naprijed / natrag"),
        MacroAction.Device => L.T("Uređaj: odabir i gašenje"),
        MacroAction.Brightness => L.T("Svjetlina: gore / dolje"),
        _ => a.ToString()
    };

    // ------------------------------------------------------------ svjetlina

    /// <summary>Svjetlina gore (+1) ili dolje (−1) za korak; najmanje 5 %, najviše 100 %.</summary>
    public void StepBrightness(int dir)
    {
        var p = EffectiveProfile;
        if (p == null) return;
        int b = Math.Clamp(p.Lighting.Brightness, 1, 100);
        int nb = dir > 0
            ? Math.Min(100, b < BrightnessStep ? BrightnessStep : (b + BrightnessStep) / BrightnessStep * BrightnessStep)
            : Math.Max(5, b <= BrightnessStep ? 5 : (b - 1) / BrightnessStep * BrightnessStep);
        Log.Write($"G tipke: svjetlina {b} % → {nb} %");
        OsdWindow.ShowInfo(L.F("Svjetlina {0} %", nb), null, null, nb);
        if (nb == b) return;
        p.Lighting.Brightness = nb;
        LightingChanged(p);
        EffectChangedExternally?.Invoke();
        StateChanged?.Invoke();
    }

    // ------------------------------------------------------------ uređaji

    /// <summary>Spojeni uređaji koje G tipka može odabrati: (Id, naziv). WLED i ostali RGB po uređaju.</summary>
    public List<(string Id, string Name)> SelectableDevices()
    {
        var r = new List<(string, string)>();
        if (Keyboard.IsConnected) r.Add(("kb", string.IsNullOrEmpty(Keyboard.DeviceName) ? "G815" : Keyboard.DeviceName));
        if (Settings.MouseEnabled && Mouse.IsConnected) r.Add(("mouse", string.IsNullOrEmpty(Mouse.Name) ? L.T("Miš") : Mouse.Name));
        if (Settings.PcEnabled && Pc.IsConnected) r.Add(("pc", "ASRock RGB"));
        if (Settings.RamEnabled && Ram.IsConnected) r.Add(("ram", "Kingston Fury"));
        if (Settings.WledEnabled)
            foreach (var d in Wled.Devices.Where(d => d.Online && d.Config.Enabled && d.Config.Follow))
                r.Add((d.LayoutId, d.DisplayName));
        if (Settings.RgbBrands.Count > 0)
            foreach (var d in Rgb.Devices.Where(d => d.Connected))
                r.Add((d.LayoutId, d.DisplayName));
        // Home Assistant: svaka lampa koja prati SVITAC (ne kad je cijeli HA isključen iz efekata)
        if (Settings.HaEnabled && Ha.Connected && !IsExcluded("ha"))
            foreach (var l in Settings.HaLamps.Where(l => l.Follow && !string.IsNullOrEmpty(l.EntityId)))
                r.Add((HaDeviceId(l.EntityId), string.IsNullOrWhiteSpace(l.Name) ? l.EntityId : l.Name));
        return r;
    }

    /// <summary>Je li uređaj ugašen (isključen iz efekata); WLED i RGB i kad je ugašena cijela skupina.</summary>
    public bool IsDeviceOff(string id)
    {
        if (IsExcluded(id)) return true;
        if (id.StartsWith("wled:", StringComparison.Ordinal)) return IsExcluded("wled");
        if (id.StartsWith("rgb:", StringComparison.Ordinal)) return IsExcluded("rgb");
        return false;
    }

    // odabir vrijedi dok se tipka koristi; nakon stanke prvi pritisak samo pokaže odabrani uređaj
    private static readonly TimeSpan SelectionFresh = TimeSpan.FromSeconds(8);

    private void SelectNextDevice()
    {
        var list = SelectableDevices();
        if (list.Count == 0)
        {
            Log.Write("G tipke: nema spojenih uređaja za odabir");
            OsdWindow.ShowInfo(L.T("Nema spojenih uređaja za odabir."), null);
            return;
        }
        int i = list.FindIndex(d => d.Id == _selDevice);
        bool fresh = DateTime.Now - _selDeviceAt < SelectionFresh;
        var next = i < 0 ? list[0] : fresh ? list[(i + 1) % list.Count] : list[i];
        _selDevice = next.Id;
        _selDeviceAt = DateTime.Now;
        if (next.Id.StartsWith(HaPrefix, StringComparison.Ordinal)) Ha.Flash(next.Id[HaPrefix.Length..]);   // HA lampa kratko bljesne (oko sekundu kasnije)
        else Engine.Highlight(next.Id);
        bool isOff = IsDeviceOff(next.Id);
        Log.Write($"G tipke: odabran uređaj {next.Id} ({next.Name}), {(isOff ? "ugašen" : "upaljen")}");
        OsdWindow.ShowInfo(next.Name, L.F("Uređaj {0} / {1} · {2} · dva brza pritiska: {3}", list.FindIndex(d => d.Id == next.Id) + 1, list.Count,
            isOff ? L.T("ugašen") : L.T("upaljen"), isOff ? L.T("upali") : L.T("ugasi")));
    }

    private void ToggleSelectedDevice()
    {
        var list = SelectableDevices();
        var dev = list.FirstOrDefault(d => d.Id == _selDevice);
        if (dev.Id == null)
        {
            // još ništa nije odabrano: dvostruki pritisak samo odabere (i pokaže) uređaj
            SelectNextDevice();
            return;
        }
        _selDeviceAt = DateTime.Now;
        bool off = !IsDeviceOff(dev.Id);
        SetDeviceOff(dev.Id, off);
        Log.Write($"G tipke: uređaj {dev.Id} ({dev.Name}) {(off ? "ugašen" : "upaljen")}");
        OsdWindow.ShowInfo(dev.Name, off ? L.T("Ugašeno") : L.T("Upaljeno"));
    }

    /// <summary>Gasi ili pali jedan uređaj (isključuje ga iz efekata).</summary>
    public void SetDeviceOff(string id, bool off)
    {
        string group = id.StartsWith("wled:", StringComparison.Ordinal) ? "wled"
            : id.StartsWith("rgb:", StringComparison.Ordinal) ? "rgb" : null;
        if (!off && group != null && IsExcluded(group))
        {
            // cijela skupina je ugašena: upali skupinu, a ostale njene uređaje ostavi ugašene
            Settings.ExcludedDevices.Remove(group);
            foreach (var d in SelectableDevices().Where(d => d.Id.StartsWith(group + ":", StringComparison.Ordinal) && d.Id != id))
                if (!Settings.ExcludedDevices.Contains(d.Id)) Settings.ExcludedDevices.Add(d.Id);
        }
        SetExcluded(id, off);
        if (id.StartsWith(HaPrefix, StringComparison.Ordinal)) UpdateHa();   // HA lampa: stvarno light.turn_off / light.turn_on
    }

    private const string HaPrefix = "ha:";

    /// <summary>Oznaka HA lampe među uređajima (i u popisu isključenih): "ha:light.xyz".</summary>
    private static string HaDeviceId(string entityId) => HaPrefix + entityId;
}

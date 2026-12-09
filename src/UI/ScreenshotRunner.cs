using System.Drawing.Imaging;

namespace Svitac;

/// <summary>
/// Pokreće se s argumentom --screenshots &lt;mapa&gt;: otvori glavni prozor s primjerima profila i makroa,
/// snimi sve ekrane u PNG i zatvori se. Koristi ga GitHub Actions za slike u README-u.
/// Prave postavke korisnika se ne diraju (koristi se privremena mapa).
/// </summary>
internal sealed class ScreenshotRunner : ApplicationContext
{
    public ScreenshotRunner(string dir)
    {
        string temp = Path.Combine(Path.GetTempPath(), "SVITAC-snimke");
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        SettingsStore.FolderOverride = temp;
        _ = Run(Path.GetFullPath(dir));
    }

    private async Task Run(string dir)
    {
        Directory.CreateDirectory(dir);
        AppController c = null;
        MainForm form = null;
        try
        {
            c = new AppController();
            Prepare(c);

            form = new MainForm(c)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(0, 0),
                AllowOversize = true
            };
            form.Show();
            // WinForms ne da prozor veći od zaslona; SetWindowPos uz WM_GETMINMAXINFO u MainFormu to dopušta
            SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, 1440, 940, 0x0004 /* SWP_NOZORDER */ | 0x0010 /* SWP_NOACTIVATE */);
            form.PerformLayout();
            form.Activate();
            await Task.Delay(2000);

            await Shot(c, form, dir, "osvjetljenje-val.png", EffectType.Wave);
            await Shot(c, form, dir, "osvjetljenje-vatra.png", EffectType.Fire);
            await Shot(c, form, dir, "osvjetljenje-zvijezde.png", EffectType.Starry);

            // 3D prikaz platna rasporeda (kućište, stol s WLED trakom, tipkovnica i miš) s valom kroz cijelu scenu
            SetEffect(c, EffectType.Wave);
            form.ReloadAll();
            form.ShowPage(0);
            var sc = c.Settings.Scene;
            sc.Items.Clear();
            sc.Items.Add(new Scene3DItem { Type = "fan", Face = "front", V = 0.25f, Len = 120, Device = "pc:2", Start = 0, Count = 12 });
            sc.Items.Add(new Scene3DItem { Type = "fan", Face = "front", V = -0.05f, Len = 120, Device = "pc:2", Start = 12, Count = 12 });
            sc.Items.Add(new Scene3DItem { Type = "fan", Face = "top", U = 0.05f, Len = 140, Device = "pc:7" });
            for (int i = 0; i < 4; i++)
                sc.Items.Add(new Scene3DItem { Type = "ram", Face = "right", U = -0.14f + i * 0.03f, V = 0.2f, Rot = 90, Len = 133, Device = "ram", Start = i * 4, Count = 4 });
            sc.Items.Add(new Scene3DItem { Type = "gpu", Face = "right", V = -0.12f, Len = 280 });
            sc.Items.Add(new Scene3DItem { Type = "strip", Face = "right", V = -0.42f, Len = 360, Device = "pc:3" });
            sc.Items.Add(new Scene3DItem { Type = "mbo", Face = "right", U = -0.2f, V = 0.38f, Len = 110, Device = "pc:6" });
            sc.Initialized = true;
            form.SetCanvas3DForScreenshots(true);
            await Task.Delay(1800);
            Save(form, dir, "osvjetljenje-3d.png");
            form.SetCanvas3DForScreenshots(true, showControls: true);
            await Task.Delay(1200);
            Save(form, dir, "osvjetljenje-3d-kontrole.png");
            form.SetCanvas3DForScreenshots(false);

            SetEffect(c, EffectType.Static);
            form.ReloadAll();
            form.ShowPage(0);
            form.KeyboardViewForScreenshots.SelectWhere(k => k.Id is "U1A" or "U04" or "U16" or "U07", false);
            await Task.Delay(1500);
            Save(form, dir, "osvjetljenje-staticno.png");
            form.KeyboardViewForScreenshots.ClearSelection();

            SetEffect(c, EffectType.Wave);
            form.ReloadAll();
            form.ShowPalettesForScreenshots("cyberpunk", "Neon");
            await Task.Delay(1800);
            Save(form, dir, "palete-boja.png");
            form.ShowPalettesForScreenshots("vatra", "Sve");
            await Task.Delay(1500);
            Save(form, dir, "palete-sve.png");

            form.MousePageForScreenshots.ShowDemo();
            form.ShowPage(1);
            await Task.Delay(1200);
            Save(form, dir, "mis.png");

            form.FansPageForScreenshots.ShowDemo();
            form.ShowPage(2);
            await Task.Delay(1200);
            Save(form, dir, "ventilatori.png");

            form.WledPageForScreenshots.ShowDemo();
            form.ShowPage(3);
            await Task.Delay(1200);
            Save(form, dir, "wled.png");

            form.HaPageForScreenshots.ShowDemo();
            form.ShowPage(4);
            await Task.Delay(1200);
            Save(form, dir, "lampe.png");

            form.WallpaperPageForScreenshots.ShowDemo();
            form.ShowPage(5);
            await Task.Delay(1200);
            Save(form, dir, "pozadina.png");

            form.MatterPageForScreenshots.ShowDemo();
            form.ShowPage(6);
            await Task.Delay(1200);
            Save(form, dir, "google-home.png");

            string[] pages = { "makroi.png", "profili.png", "postavke.png" };
            for (int i = 0; i < pages.Length; i++)
            {
                form.ShowPage(i + 7);
                await Task.Delay(1200);
                Save(form, dir, pages[i]);
            }

            // ostali izgledi: Osvjetljenje, Ventilatori i Miš u svakoj temi
            foreach (var id in new[] { "staklo", "grafit", "aurora", "studio" })
            {
                form.Close();
                c.Settings.UiTheme = id;
                SetEffect(c, EffectType.Wave);
                form = new MainForm(c) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), AllowOversize = true };
                form.Show();
                SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, 1440, 940, 0x0004 | 0x0010);
                form.PerformLayout();
                form.Activate();
                await Task.Delay(1500);
                form.ShowPage(0);
                await Task.Delay(1500);
                Save(form, dir, $"tema-{id}.png");
                form.FansPageForScreenshots.ShowDemo();
                form.ShowPage(2);
                await Task.Delay(1200);
                Save(form, dir, $"tema-{id}-ventilatori.png");
                form.MousePageForScreenshots.ShowDemo();
                form.ShowPage(1);
                await Task.Delay(1200);
                Save(form, dir, $"tema-{id}-mis.png");
                form.ShowPage(8);
                await Task.Delay(1000);
                Save(form, dir, $"tema-{id}-profili.png");
                form.ShowPage(9);
                await Task.Delay(1000);
                Save(form, dir, $"tema-{id}-postavke.png");
            }
            c.Settings.UiTheme = "";
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString());
        }
        finally
        {
            try { form?.Close(); } catch { }
            try { c?.Dispose(); } catch { }
            ExitThread();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private static async Task Shot(AppController c, MainForm form, string dir, string name, EffectType effect)
    {
        SetEffect(c, effect);
        form.ReloadAll();
        form.ShowPage(0);
        await Task.Delay(1800);
        Save(form, dir, name);
    }

    private static void SetEffect(AppController c, EffectType e)
    {
        var p = c.ManualProfile;
        p.Lighting.Effect = e;
        c.LightingChanged(p);
    }

    /// <summary>Primjeri profila i makroa da ekrani ne budu prazni.</summary>
    private static void Prepare(AppController c)
    {
        var s = c.Settings;
        // na snimkama se vidi i miš (G502 X PLUS ima 8 LED-ica), iako na runneru nije spojen
        c.PreviewMouseZones = 8;
        c.PreviewPcChannels = new() { new("pc:2", "ARGB header 1", 24), new("pc:3", "ARGB header 2", 9), new("pc:7", "ARGB header 3 / audio", 18), new("pc:6", "Ploča (PCB)", 3) };
        c.PreviewRamSticks = 4;
        c.PreviewWledChannels = new() { new("wled:demo", "Stol", 60) };
        c.RebuildKeys();
        var main = c.ManualProfile;
        var lc = main.Lighting;
        foreach (var id in new[] { "U1A", "U04", "U16", "U07" }) lc.KeyColors[id] = "#FF2A4D";
        for (int i = 0x3A; i <= 0x45; i++) lc.KeyColors["U" + i.ToString("X2")] = "#FF9F1A";
        lc.KeyColors["U29"] = "#FF9F1A";

        main.Macros[Profile.MacroKey(1, 1)] = new Macro
        {
            Name = "Kopiraj i zalijepi",
            Steps =
            {
                new MacroStep { Type = StepType.KeyDown, Vk = 0xA2 },
                new MacroStep { Type = StepType.KeyPress, Vk = 'C' },
                new MacroStep { Type = StepType.KeyUp, Vk = 0xA2 },
                new MacroStep { Type = StepType.Delay, DelayMs = 50 },
                new MacroStep { Type = StepType.KeyDown, Vk = 0xA2 },
                new MacroStep { Type = StepType.KeyPress, Vk = 'V' },
                new MacroStep { Type = StepType.KeyUp, Vk = 0xA2 }
            }
        };
        main.Macros[Profile.MacroKey(1, 2)] = new Macro
        {
            Name = "Potpis e-pošte",
            Steps = { new MacroStep { Type = StepType.Text, Text = "Lijep pozdrav,\nIvan" } }
        };
        main.Macros[Profile.MacroKey(1, 3)] = new Macro
        {
            Name = "Svjetlo u sobi",
            Steps =
            {
                new MacroStep { Type = StepType.Http, Method = "POST", Url = "http://homeassistant.local:8123/api/webhook/svjetlo", Body = "{\"stanje\":\"toggle\"}" }
            }
        };
        main.Macros[Profile.MacroKey(1, 4)] = new Macro
        {
            Name = "Vremenska prognoza",
            Steps =
            {
                new MacroStep { Type = StepType.Input, Variable = "grad", Prompt = "Za koji grad?", DefaultValue = "Zagreb" },
                new MacroStep { Type = StepType.Http, Method = "GET", Url = "https://wttr.in/{grad:url}?format=3" },
                new MacroStep { Type = StepType.Text, Text = "{odgovor}" }
            }
        };

        // makro tipke miša (G4) da se na snimci vidi i pločica miša
        main.Macros[Profile.MouseMacroKey("G4")] = new Macro
        {
            Name = "Snimka zaslona",
            Steps =
            {
                new MacroStep { Type = StepType.KeyDown, Vk = 0x5B },
                new MacroStep { Type = StepType.KeyDown, Vk = 0xA0 },
                new MacroStep { Type = StepType.KeyPress, Vk = 'S' },
                new MacroStep { Type = StepType.KeyUp, Vk = 0xA0 },
                new MacroStep { Type = StepType.KeyUp, Vk = 0x5B }
            }
        };
        s.MouseSetup.Buttons["G4"] = new MouseButtonAction { Kind = MouseActionKind.Svitac, Code = AppController.ActMouseMacro };

        var cs2 = SettingsStore.CreateDefaultProfile();
        cs2.Name = "CS2";
        cs2.Apps.Add("cs2.exe");
        cs2.Lighting.Effect = EffectType.Reactive;
        var work = SettingsStore.CreateDefaultProfile();
        work.Name = "Posao";
        work.Apps.Add("outlook.exe");
        work.Apps.Add("teams.exe");
        s.Profiles.Add(cs2);
        s.Profiles.Add(work);
        c.ProfilesChanged();
    }

    private static void Save(Form f, string dir, string name)
    {
        // prozor je veći od zaslona, pa se crta sam (ne snima se zaslon)
        var r = f.RectangleToScreen(f.ClientRectangle);
        using var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        {
            using var full = new Bitmap(f.Width, f.Height, PixelFormat.Format32bppArgb);
            f.DrawToBitmap(full, new Rectangle(0, 0, f.Width, f.Height));
            int ox = r.X - f.Left, oy = r.Y - f.Top;
            using var g = Graphics.FromImage(bmp);
            g.DrawImage(full, new Rectangle(0, 0, r.Width, r.Height), new Rectangle(ox, oy, r.Width, r.Height), GraphicsUnit.Pixel);
        }
        bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
    }

    private static bool IsBlank(Bitmap b)
    {
        var first = b.GetPixel(b.Width / 2, b.Height / 2);
        for (int i = 1; i < 60; i++)
        {
            var p = b.GetPixel(b.Width * i / 61, b.Height * ((i * 7) % 60 + 1) / 61);
            if (p.ToArgb() != first.ToArgb()) return false;
        }
        return true;
    }
}

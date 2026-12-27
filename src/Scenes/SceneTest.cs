using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Svitac.Scenes;

/// <summary>
/// <c>SVITAC.exe --render-scenes mapa [warp|gpu] [id…]</c>: nacrta svaku scenu u nekoliko trenutaka
/// (1280×720 i široko 2560×720) i spremi PNG; greške prevođenja shadera upiše u mapa/greske.txt.
/// </summary>
public static class SceneTest
{
    public static int Run(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : "scene-test";
        bool warp = !(args.Length > 1 && args[1] == "gpu");
        var only = args.Skip(2).Where(a => a != "okno").ToHashSet();
        Directory.CreateDirectory(dir);
        var report = new List<string>();
        int fails = 0;
        SceneGpu gpu;
        try { gpu = new SceneGpu(warp); }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(dir, "greske.txt"), "Uređaj: " + ex);
            return 2;
        }
        report.Add("Uređaj: " + gpu.AdapterName);
        using (gpu)
        {
            foreach (var (id, name) in SceneCatalog.All)
            {
                if (only.Count > 0 && !only.Contains(id)) continue;
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var scene = SceneCatalog.Create(id);
                    foreach (var (w, h, frac, tag) in new[] { (1280, 720, 0.15, "a"), (1280, 720, 0.55, "b"), (2560, 720, 0.35, "siroko") })
                    {
                        double sec = scene.Period * frac + (tag == "b" ? scene.Period * 3 : 0);
                        var f = SceneFrame.For(scene, sec, w, h);
                        var px = gpu.RenderToBytes(scene, f, w, h, SceneColors.Identity);
                        Save(px, w, h, Path.Combine(dir, $"{id}-{tag}.png"));
                    }
                    {
                        // korisnikov raspored (pola veličine): uspravni 1440×2560 lijevo, vodoravni 2560×1440 desno, centriran okomito;
                        // scena se smjesti na vodoravni, uspravni dobije produžetak do pune visine
                        var fd = SceneFrame.For(scene, scene.Period * 0.3, 2000, 1280, 0, 1, new RectangleF(720, 280, 1280, 720));
                        Save(gpu.RenderToBytes(scene, fd, 2000, 1280, SceneColors.Identity), 2000, 1280, Path.Combine(dir, $"{id}-ekrani.png"));
                    }
                    if (scene is AnimeScene)
                    {
                        // anime svijet: 1080p, 2K i 4K (+ izrez 4K 1:1), vjetar u dva trenutka, dva 2K ekrana (uspravni lijevo,
                        // vodoravni desno; vodoravni poravnan gore, u sredini i dolje; pola veličine)
                        foreach (var (w, h, tag) in new[] { (1920, 1080, "1080"), (2560, 1440, "1440"), (3840, 2160, "2160") })
                        {
                            var fr = SceneFrame.For(scene, 37, w, h);
                            var big = gpu.RenderToBytes(scene, fr, w, h, SceneColors.Identity);
                            Save(big, w, h, Path.Combine(dir, $"{id}-{tag}.png"));
                            if (w == 3840)
                            {
                                var crop = new byte[2560 * 1440 * 4];
                                for (int y = 0; y < 1440; y++)
                                    Buffer.BlockCopy(big, ((y + 500) * 3840 + 900) * 4, crop, y * 2560 * 4, 2560 * 4);
                                Save(crop, 2560, 1440, Path.Combine(dir, $"{id}-2160-izrez.png"));
                            }
                        }
                        foreach (double sec in new[] { 300.0, 302.5 })
                        {
                            var fr = SceneFrame.For(scene, sec, 1280, 720);
                            Save(gpu.RenderToBytes(scene, fr, 1280, 720, SceneColors.Identity), 1280, 720, Path.Combine(dir, $"{id}-vjetar-{sec:0.0}.png"));
                        }
                        foreach (var (y, tag) in new[] { (0, "gore"), (280, "sredina"), (560, "dolje") })
                        {
                            var fd = SceneFrame.For(scene, 37, 2000, 1280, 0, 1, new RectangleF(720, y, 1280, 720));
                            Save(gpu.RenderToBytes(scene, fd, 2000, 1280, SceneColors.Identity), 2000, 1280, Path.Combine(dir, $"{id}-ekrani-{tag}.png"));
                        }
                    }
                    if (scene is MillScene)
                    {
                        if (scene.Options.Length > 1)
                            foreach (int min in new[] { 720, 990, 1050, 1200, 1440 })
                            {
                                // doba dana na korisnikovu rasporedu ekrana (klizač u minutama)
                                var col = SceneColors.Identity;
                                col.Opt = new[] { 0.75f, min / 100f };
                                var fd = SceneFrame.For(scene, 400 + min, 2000, 1280, 0, 1, new RectangleF(720, 280, 1280, 720));
                                Save(gpu.RenderToBytes(scene, fd, 2000, 1280, col), 2000, 1280, Path.Combine(dir, $"{id}-doba-{min}.png"));
                            }
                        // 2K i 4K, izrez mlina 1:1 u dva uzastopna trenutka (kolo, voda)
                        foreach (var (w, h, tag) in new[] { (2560, 1440, "1440"), (3840, 2160, "2160") })
                        {
                            var fr = SceneFrame.For(scene, 37, w, h);
                            Save(gpu.RenderToBytes(scene, fr, w, h, SceneColors.Identity), w, h, Path.Combine(dir, $"{id}-{tag}.png"));
                        }
                        foreach (double sec in new[] { 61.0, 61.4 })
                        {
                            var big = gpu.RenderToBytes(scene, SceneFrame.For(scene, sec, 2560, 1440), 2560, 1440, SceneColors.Identity);
                            var crop = new byte[1280 * 720 * 4];
                            for (int y = 0; y < 720; y++) Buffer.BlockCopy(big, ((y + 560) * 2560 + 100) * 4, crop, y * 1280 * 4, 1280 * 4);
                            Save(crop, 1280, 720, Path.Combine(dir, $"{id}-izrez-{sec:0.0}.png"));
                        }
                    }
                    if (id == "aurora")
                    {
                        // izrez 640×360 iz 2560×1440, povećan 2× (slike u logu se umanjuju 2×, pa se vidi 1:1)
                        var fz = SceneFrame.For(scene, scene.Period * 0.3, 2560, 1440);
                        var big = gpu.RenderToBytes(scene, fz, 2560, 1440, SceneColors.Identity);
                        var crop = new byte[1280 * 720 * 4];
                        for (int y = 0; y < 720; y++)
                            for (int x = 0; x < 1280; x++)
                                Buffer.BlockCopy(big, ((y / 2 + 100) * 2560 + x / 2 + 300) * 4, crop, (y * 1280 + x) * 4, 4);
                        Save(crop, 1280, 720, Path.Combine(dir, "aurora-izrez.png"));
                        Save(big, 2560, 1440, Path.Combine(dir, "aurora-1440.png"));
                    }
                    if (id is "lav" or "macka-u-cvijecu")
                    {
                        // korisnikov raspored: uspravni ekran lijevo (1440×2560) i vodoravni desno; pola veličine, pomak -64 %
                        var fp = SceneFrame.For(scene, scene.Period * 0.3, 2000, 1280, -0.64f * 1000);
                        Save(gpu.RenderToBytes(scene, fp, 2000, 1280, SceneColors.Identity), 2000, 1280, Path.Combine(dir, $"{id}-pomak.png"));
                    }
                    if (id == "crna-rupa")
                    {
                        // povećano 200 % (donji dio prstena, gdje su bile cik-cak crte)
                        var fz = SceneFrame.For(scene, scene.Period * 0.3, 1280, 720, 0, 2f);
                        Save(gpu.RenderToBytes(scene, fz, 1280, 720, SceneColors.Identity), 1280, 720, Path.Combine(dir, $"{id}-zum200.png"));
                        fz = SceneFrame.For(scene, scene.Period * 0.7, 2560, 1440, 0, 2f);
                        Save(gpu.RenderToBytes(scene, fz, 2560, 1440, SceneColors.Identity), 2560, 1440, Path.Combine(dir, $"{id}-zum200-1440.png"));
                    }
                    if (id is "pauk" or "glitch-pauk" or "zimska-koliba")
                    {
                        // klizač „Veličina scene“: 50 % (cijela scena umanjena, oko sredine)
                        var fz = SceneFrame.For(scene, scene.Period * 0.3, 1280, 720, 0, 0.5f);
                        Save(gpu.RenderToBytes(scene, fz, 1280, 720, SceneColors.Identity), 1280, 720, Path.Combine(dir, $"{id}-zum50.png"));
                    }
                    report.Add($"{id}: u redu ({sw.ElapsedMilliseconds} ms za 3 slike)");
                }
                catch (Exception ex)
                {
                    fails++;
                    report.Add($"{id}: GREŠKA {ex.Message}\n{ex}");
                }
            }
        }
        if (args.Contains("okno"))
        {
            try { WindowTest(dir, report); }
            catch (Exception ex) { fails++; report.Add("okno: GREŠKA " + ex); }
        }
        File.WriteAllLines(Path.Combine(dir, "izvjestaj.txt"), report);
        return fails == 0 ? 0 : 1;
    }

    /// <summary>Pravi prozori kao na radnoj površini: swap chain, kompatibilni (WPF) prikaz i animirani GIF; slika sa zaslona.</summary>
    private static void WindowTest(string dir, List<string> report)
    {
        const int W = 640, H = 360;
        using var form = new Form
        {
            Text = "SVITAC test", StartPosition = FormStartPosition.Manual, Location = new Point(40, 40),
            FormBorderStyle = FormBorderStyle.None, TopMost = true, BackColor = Color.Magenta
        };
        form.ClientSize = new Size(W, H);
        form.Show();
        var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        void Pump(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(10); }
        }
        void Shot(string name)
        {
            using var bmp = new Bitmap(W, H);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(form.PointToScreen(Point.Empty), Point.Empty, new Size(W, H));
            bmp.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
            report.Add($"okno {name}: srednja boja {Mean(bmp)}");
        }
        System.Windows.Interop.HwndSource Wpf(out System.Windows.Controls.Grid root)
        {
            var p = new System.Windows.Interop.HwndSourceParameters("SVITAC test wpf")
            {
                ParentWindow = form.Handle, WindowStyle = 0x40000000 | 0x10000000 | 0x02000000, Width = W, Height = H
            };
            var src = new System.Windows.Interop.HwndSource(p);
            root = new System.Windows.Controls.Grid { Background = System.Windows.Media.Brushes.Black };
            src.RootVisual = root;
            return src;
        }

        foreach (var mode in new[] { "swapchain", "wpf" })
        {
            var src = Wpf(out var root);
            var sp = new ScenePlayer("neonski-oblici", "test", W, H, 30, 100, ui);
            sp.Start(src.Handle, root, mode);
            Pump(4000);
            Shot("okno-" + mode);
            report.Add($"okno {mode}: način {sp.Mode}, greška: {(sp.Failed ? "da" : "ne")}");
            sp.Dispose();
            src.Dispose();
        }
        string gif = Path.Combine(AppContext.BaseDirectory, "test.gif");
        if (!File.Exists(gif)) gif = Path.GetFullPath(Path.Combine(".github", "test", "test.gif"));
        if (File.Exists(gif))
        {
            var src = Wpf(out var root);
            var gp = new GifPlayer(gif, _ => null);
            gp.Image.Stretch = System.Windows.Media.Stretch.Fill;
            root.Children.Add(gp.Image);
            gp.Play();
            report.Add($"okno gif: {gp.FrameCount} okvira, {gp.Duration:0.00} s");
            Pump(250); Shot("okno-gif-1");
            Pump(300); Shot("okno-gif-2");
            gp.Stop();
            src.Dispose();
        }
        else report.Add("okno gif: test.gif nije pronađen");
        form.Close();
    }

    private static string Mean(Bitmap b)
    {
        long r = 0, g = 0, bl = 0, n = 0;
        for (int y = 0; y < b.Height; y += 7)
            for (int x = 0; x < b.Width; x += 7) { var c = b.GetPixel(x, y); r += c.R; g += c.G; bl += c.B; n++; }
        return $"{r / n},{g / n},{bl / n}";
    }

    private static void Save(byte[] px, int w, int h, string path)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
        {
            Marshal.Copy(px, y * w * 4, d.Scan0 + y * d.Stride, w * 4);
        }
        bmp.UnlockBits(d);
        // alfa iz shadera je 1, ali za svaki slučaj neprozirno
        bmp.Save(path, ImageFormat.Png);
    }
}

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
        var only = args.Skip(2).ToHashSet();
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
                    report.Add($"{id}: u redu ({sw.ElapsedMilliseconds} ms za 3 slike)");
                }
                catch (Exception ex)
                {
                    fails++;
                    report.Add($"{id}: GREŠKA {ex.Message}\n{ex}");
                }
            }
        }
        File.WriteAllLines(Path.Combine(dir, "izvjestaj.txt"), report);
        return fails == 0 ? 0 : 1;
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

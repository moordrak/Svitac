using System.Numerics;

namespace Svitac;

/// <summary>
/// 3D scena platna rasporeda: kućište računala (širina, visina, dubina, okret i mjesto na stolu) s uređajima
/// po stranicama, stol s WLED trakom oko ruba te tipkovnica i miš na stolu. Mjere su u milimetrima;
/// x ide udesno, y gore (ploča stola je y = 0), z prema korisniku.
/// </summary>
public sealed class Scene3D
{
    public bool Initialized;              // zadani uređaji su jednom postavljeni (pri prvom uključivanju 3D prikaza)
    public float CaseW = 210, CaseH = 460, CaseD = 450, CaseRot;
    public float CaseX = -470, CaseZ = -80;
    public float DeskW = 1400, DeskD = 700;
    public float KbX = 40, KbZ = 150, MouseX = 400, MouseZ = 160;
    public List<Scene3DItem> Items = new();

    public const float CaseMinW = 120, CaseMaxW = 400, CaseMinH = 200, CaseMaxH = 800, CaseMinD = 200, CaseMaxD = 700;
    public const float DeskMinW = 500, DeskMaxW = 3200, DeskMinD = 350, DeskMaxD = 1400;

    public void Normalize()
    {
        Items ??= new();
        Items.RemoveAll(i => i == null || !SceneGeo.Types.Contains(i.Type) || !SceneGeo.Faces.Contains(i.Face));
        CaseW = Math.Clamp(CaseW, CaseMinW, CaseMaxW);
        CaseH = Math.Clamp(CaseH, CaseMinH, CaseMaxH);
        CaseD = Math.Clamp(CaseD, CaseMinD, CaseMaxD);
        DeskW = Math.Clamp(DeskW, DeskMinW, DeskMaxW);
        DeskD = Math.Clamp(DeskD, DeskMinD, DeskMaxD);
        CaseRot = ((CaseRot + 180) % 360 + 360) % 360 - 180;
        foreach (var i in Items)
        {
            i.U = Math.Clamp(i.U, -0.5f, 0.5f);
            i.V = Math.Clamp(i.V, -0.5f, 0.5f);
            i.Rot = i.Rot == 90 ? 90 : 0;
            if (i.Len <= 0) i.Len = SceneGeo.DefaultLen(i.Type);
            i.Len = Math.Clamp(i.Len, 20, 2000);
            i.Start = Math.Max(0, i.Start);
            i.Count = Math.Max(0, i.Count);
        }
        ClampAll();
    }

    /// <summary>Kućište, tipkovnica i miš ostaju na stolu.</summary>
    public void ClampAll()
    {
        float r = MathF.Sqrt(CaseW * CaseW + CaseD * CaseD) / 2;
        CaseX = Clamp(CaseX, DeskW / 2 - r);
        CaseZ = Clamp(CaseZ, DeskD / 2 - r);
        KbX = Clamp(KbX, DeskW / 2 - SceneGeo.KbHalfW);
        KbZ = Clamp(KbZ, DeskD / 2 - SceneGeo.KbHalfD);
        MouseX = Clamp(MouseX, DeskW / 2 - 40);
        MouseZ = Clamp(MouseZ, DeskD / 2 - 70);
    }

    private static float Clamp(float v, float lim) => lim <= 0 ? 0 : Math.Clamp(v, -lim, lim);
}

/// <summary>Uređaj na stranici kućišta: ventilator, LED traka, RAM, LED matične ploče ili GPU.</summary>
public sealed class Scene3DItem
{
    public string Type = "fan";           // "fan", "strip", "ram", "mbo", "gpu"
    public string Face = "front";         // "front", "back", "left", "right", "top", "bottom"
    public float U, V;                    // mjesto na stranici, −0,5…0,5 njene širine i visine (0 = sredina)
    public int Rot;                       // 0 ili 90 (traka okomito)
    public float Len;                     // duljina trake / promjer ventilatora u mm
    public string Device;                 // stvarni uređaj ("pc:…", "ram", "wled:…", "rgb:…"); null = samo ukras
    public int Start;                     // prva LED-ica uređaja koju ovaj predmet prikazuje (više ventilatora na jednom izlazu)
    public int Count;                     // broj LED-ica; 0 = sve od Start do kraja
    public bool Reverse;                  // LED-ice obrnutim redom
}

/// <summary>Što je točka na sceni (za crtanje).</summary>
public enum ScenePointKind { Keyboard, Mouse, Item, DeskStrip, Loose }

public readonly record struct ScenePoint(KeyDef Key, Vector3 P, ScenePointKind Kind, Scene3DItem Item);

/// <summary>Okvir stranice kućišta u svijetu: središte, osi u ravnini (širina, visina), normala prema van i veličina.</summary>
public readonly record struct FaceFrame(Vector3 O, Vector3 Ax, Vector3 Ay, Vector3 N, float SW, float SH);

/// <summary>Okvir predmeta: središte, os duljine, poprečna os i normala stranice.</summary>
public readonly record struct ItemFrame(Vector3 C, Vector3 A, Vector3 B, Vector3 N);

public static class SceneGeo
{
    /// <summary>Jedna jedinica tipke (razmak tipki G815) u milimetrima: veza 2D slike i 3D scene.</summary>
    public const float KeyMm = 19.05f;
    public const float KbTop = 26, DeskThick = 30;
    public const float KbHalfW = 240, KbHalfD = 80;
    /// <summary>Miš kao pola elipsoida (polumjeri u mm, kao tijelo miša na 2D slici).</summary>
    public const float MouseRx = 36, MouseRy = 38, MouseRz = 66;

    /// <summary>Visina površine miša iznad stola na udaljenosti (dx, dz) od njegova središta.</summary>
    public static float MouseSurface(float dx, float dz)
    {
        float q = 1 - (dx / MouseRx) * (dx / MouseRx) - (dz / MouseRz) * (dz / MouseRz);
        return MouseRy * MathF.Sqrt(Math.Max(0, q));
    }
    /// <summary>Uređaji su malo unutar kućišta (iza stakla ili mrežice stranice).</summary>
    public const float Inset = 8;

    public static readonly string[] Faces = { "front", "back", "left", "right", "top", "bottom" };
    public static readonly string[] Types = { "fan", "strip", "ram", "mbo", "gpu" };

    public static string FaceName(string f) => f switch
    {
        "front" => L.T("Prednja"),
        "back" => L.T("Stražnja"),
        "left" => L.T("Lijeva"),
        "right" => L.T("Desna"),
        "top" => L.T("Gornja"),
        "bottom" => L.T("Donja"),
        _ => f
    };

    public static string TypeName(string t) => t switch
    {
        "fan" => L.T("Ventilator"),
        "strip" => L.T("LED traka"),
        "ram" => "RAM",
        "mbo" => L.T("LED matične ploče"),
        "gpu" => L.T("Grafička kartica"),
        _ => t
    };

    public static float DefaultLen(string type) => type switch
    {
        "fan" => 120, "strip" => 300, "ram" => 133, "mbo" => 110, "gpu" => 280, _ => 100
    };

    public static int DefaultRot(string type) => type == "ram" ? 90 : 0;

    /// <summary>Debljina tijela predmeta (okomito na duljinu, u ravnini stranice) i dubina (prema van).</summary>
    public static (float Thick, float Depth) ItemBody(string type) => type switch
    {
        "fan" => (0, 25),
        "strip" => (10, 4),
        "ram" => (8, 34),
        "mbo" => (14, 6),
        "gpu" => (110, 40),
        _ => (10, 6)
    };

    public static Vector3 RotY(Vector3 v, float deg)
    {
        float a = deg * MathF.PI / 180, c = MathF.Cos(a), s = MathF.Sin(a);
        return new Vector3(c * v.X + s * v.Z, v.Y, -s * v.X + c * v.Z);
    }

    public static Vector3 CaseToWorld(Scene3D s, Vector3 local) => new Vector3(s.CaseX, 0, s.CaseZ) + RotY(local, s.CaseRot);

    public static FaceFrame Face(Scene3D s, string f)
    {
        float w = s.CaseW, h = s.CaseH, d = s.CaseD;
        var (o, ax, ay, n, sw, sh) = f switch
        {
            "back" => (new Vector3(0, h / 2, -d / 2), -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ, w, h),
            "left" => (new Vector3(-w / 2, h / 2, 0), Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX, d, h),
            "right" => (new Vector3(w / 2, h / 2, 0), -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, d, h),
            "top" => (new Vector3(0, h, 0), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, w, d),
            "bottom" => (new Vector3(0, 0, 0), Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY, w, d),
            _ => (new Vector3(0, h / 2, d / 2), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, w, h)
        };
        return new FaceFrame(CaseToWorld(s, o), RotY(ax, s.CaseRot), RotY(ay, s.CaseRot), RotY(n, s.CaseRot), sw, sh);
    }

    public static ItemFrame Frame(Scene3D s, Scene3DItem it)
    {
        var f = Face(s, it.Face);
        var c = f.O + f.Ax * (it.U * f.SW) + f.Ay * (it.V * f.SH) - f.N * Inset;
        bool vert = it.Type != "fan" && it.Rot == 90;
        var a = vert ? f.Ay : f.Ax;
        var b = vert ? -f.Ax : f.Ay;
        return new ItemFrame(c, a, b, f.N);
    }

    /// <summary>Broj LED-ica koje predmet crta kad nije vezan za uređaj (samo ukras).</summary>
    public static int DecorLeds(Scene3DItem it) => it.Type == "fan" ? 12 : Math.Clamp((int)(it.Len / 18), 2, 40);

    /// <summary>Mjesto i-te od n LED-ica predmeta u svijetu.</summary>
    public static Vector3 ItemLed(Scene3D s, Scene3DItem it, ItemFrame fr, int i, int n)
    {
        int j = it.Reverse ? n - 1 - i : i;
        if (it.Type == "fan")
        {
            // krug počinje gore i ide u smjeru kazaljke gledano izvana (kao krug na 2D slici)
            float r = it.Len * 0.4f;
            float t = n <= 0 ? 0 : j * 2 * MathF.PI / n;
            // svjetla ventilatora gledaju u unutrašnjost kućišta (unutarnja strana okvira)
            return fr.C + fr.A * (MathF.Sin(t) * r) + fr.B * (MathF.Cos(t) * r) - fr.N * (ItemBody("fan").Depth / 2 + 1);
        }
        float along = n <= 0 ? 0 : -it.Len / 2 + (j + 0.5f) * it.Len / n;
        var (thick, depth) = ItemBody(it.Type);
        var p = fr.C + fr.A * along;
        return it.Type switch
        {
            "ram" => p + fr.N * (depth / 2 + 1),            // rub modula, prema van
            "gpu" => p + fr.B * (thick / 2 - 6) + fr.N * (depth / 2 + 1),
            _ => p + fr.N * (depth / 2 + 1)
        };
    }

    /// <summary>Ključne točke tipkovnice na 2D slici (središte tipki), za smještaj tipkovnice i neraspoređenih uređaja.</summary>
    public static (float Cx, float Cy, float W, float H) KeyboardBox(IReadOnlyList<KeyDef> keys)
    {
        var kb = keys.Where(k => k.Device == null).ToList();
        if (kb.Count == 0) return (11.5f, 3.5f, 23, 7);
        float x0 = kb.Min(k => k.X), x1 = kb.Max(k => k.X + k.W), y0 = kb.Min(k => k.Y), y1 = kb.Max(k => k.Y + k.H);
        return ((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0);
    }

    /// <summary>
    /// Svaka LED-ica (tipka, miš, ventilator, traka…) dobije mjesto u svijetu: tipkovnica i miš na stolu,
    /// uređaji vezani za predmete na stranicama kućišta, WLED trake oko ruba stola, a ostali uređaji
    /// ostaju uz tipkovnicu kao na 2D slici.
    /// </summary>
    public static List<ScenePoint> Map(Scene3D s, IReadOnlyList<KeyDef> keys)
    {
        var res = new List<ScenePoint>(keys.Count);
        var (kcx, kcy, _, _) = KeyboardBox(keys);
        Vector3 Loose(KeyDef k, float y) =>
            new(s.KbX + (k.CenterX - kcx) * KeyMm, y, s.KbZ + (k.CenterY - kcy) * KeyMm);

        var done = new HashSet<KeyDef>();
        // predmeti vezani za uređaje (prvi predmet koji pokrije LED-icu ima prednost)
        var byDev = keys.Where(k => k.Device != null && k.Device != "mouse").GroupBy(k => k.Device)
                        .ToDictionary(g => g.Key, g => g.OrderBy(k => k.Zone).ToList());
        foreach (var it in s.Items)
        {
            if (it.Device == null || !byDev.TryGetValue(it.Device, out var dk)) continue;
            var leds = dk.Skip(it.Start).Take(it.Count > 0 ? it.Count : int.MaxValue).ToList();
            var fr = Frame(s, it);
            for (int i = 0; i < leds.Count; i++)
            {
                if (!done.Add(leds[i])) continue;
                res.Add(new ScenePoint(leds[i], ItemLed(s, it, fr, i, leds.Count), ScenePointKind.Item, it));
            }
        }

        foreach (var k in keys)
        {
            if (done.Contains(k)) continue;
            if (k.Device == null)
                res.Add(new ScenePoint(k, Loose(k, KbTop), ScenePointKind.Keyboard, null));
            else if (k.Device == "mouse")
            {
                float mcx = k.DevX + k.DevW / 2, mcy = k.DevY + k.DevH / 2;
                float dx = (k.CenterX - mcx) * KeyMm, dz = (k.CenterY - mcy) * KeyMm;
                res.Add(new ScenePoint(k, new Vector3(s.MouseX + dx, MouseSurface(dx, dz) + 2, s.MouseZ + dz), ScenePointKind.Mouse, null));
            }
            else if (k.Device.StartsWith("wled:", StringComparison.Ordinal))
                res.Add(new ScenePoint(k, DeskEdge(s, k, byDev[k.Device]), ScenePointKind.DeskStrip, null));
            else
                res.Add(new ScenePoint(k, Loose(k, 2), ScenePointKind.Loose, null));
        }
        return res;
    }

    /// <summary>WLED LED-ica na rubu stola: traka u pravokutniku zadržava svoje sekcije, ostale idu oko stola u smjeru kazaljke.</summary>
    private static Vector3 DeskEdge(Scene3D s, KeyDef k, List<KeyDef> dev)
    {
        float hw = s.DeskW / 2, hd = s.DeskD / 2;
        float u, v;
        if (k.DevShape == "rect")
        {
            float t = KeyLayouts.PcThick;
            u = Math.Clamp((k.CenterX - k.DevX - t / 2) / Math.Max(0.01f, k.DevW - t), 0, 1);
            v = Math.Clamp((k.CenterY - k.DevY - t / 2) / Math.Max(0.01f, k.DevH - t), 0, 1);
            // točka na najbližem rubu
            float dl = u, dr = 1 - u, dt = v, db = 1 - v, m = Math.Min(Math.Min(dl, dr), Math.Min(dt, db));
            if (m == dt) v = 0; else if (m == db) v = 1; else if (m == dl) u = 0; else u = 1;
        }
        else
        {
            int i = dev.IndexOf(k), n = Math.Max(1, dev.Count);
            float per = 2 * (s.DeskW + s.DeskD), d = (i + 0.5f) / n * per;
            if (d < s.DeskW) { u = d / s.DeskW; v = 0; }
            else if ((d -= s.DeskW) < s.DeskD) { u = 1; v = d / s.DeskD; }
            else if ((d -= s.DeskD) < s.DeskW) { u = 1 - d / s.DeskW; v = 1; }
            else { d -= s.DeskW; u = 0; v = 1 - d / s.DeskD; }
        }
        float x = -hw + u * s.DeskW, z = -hd + v * s.DeskD;
        const float out_ = 4;
        if (u <= 0) x -= out_; else if (u >= 1) x += out_;
        if (v <= 0) z -= out_; else if (v >= 1) z += out_;
        return new Vector3(x, -DeskThick / 2, z);
    }

    /// <summary>
    /// Efekti računaju boju po točki na ravnoj slici: 3D mjesto se gleda koso odozgo sprijeda (kao korisnik za stolom),
    /// x ostaje lijevo-desno, a visina i dubina zajedno idu gore-dolje. Tipkovnica tako zadrži svoje redove,
    /// a val prelazi preko kućišta, stola, tipkovnice i miša redom kojim stoje u prostoru.
    /// </summary>
    public static void ApplyToEffects(Scene3D s, List<KeyDef> keys)
    {
        foreach (var p in Map(s, keys))
        {
            p.Key.SampleX = p.P.X / KeyMm;
            p.Key.SampleY = (p.P.Z - p.P.Y) / KeyMm;
        }
    }

    /// <summary>Uređaji (osim tipkovnice, miša i WLED-a oko stola) čije LED-ice još nisu na nijednom predmetu dobiju predmet.</summary>
    public static int AddMissing(Scene3D s, IReadOnlyList<KeyDef> keys, Func<string, DevicePlacement> placement)
    {
        int added = 0;
        var devs = keys.Where(k => k.Device != null && k.Device != "mouse" && !k.Device.StartsWith("wled:", StringComparison.Ordinal))
                       .GroupBy(k => k.Device).ToList();
        int fans = s.Items.Count(i => i.Type == "fan" && i.Face == "front");
        int strips = s.Items.Count(i => i.Face == "right" && i.Type is "strip" or "mbo");
        int rams = s.Items.Count(i => i.Type == "ram");
        foreach (var g in devs)
        {
            int total = g.Count();
            if (s.Items.Any(i => i.Device == g.Key && i.Start == 0 && (i.Count == 0 || i.Count >= total))) continue;
            if (s.Items.Any(i => i.Device == g.Key)) continue;     // korisnik ga je već djelomično postavio
            if (g.Key == "ram")
            {
                int sticks = Math.Max(1, total / KeyLayouts.RamSegments);
                for (int st = 0; st < sticks; st++, rams++)
                    s.Items.Add(new Scene3DItem
                    {
                        Type = "ram", Face = "right", U = -0.14f + rams * 0.03f, V = 0.2f, Rot = 90, Len = DefaultLen("ram"),
                        Device = "ram", Start = st * KeyLayouts.RamSegments, Count = KeyLayouts.RamSegments
                    });
                added++;
                continue;
            }
            bool ring = placement?.Invoke(g.Key)?.Shape == "ring";
            if (ring)
            {
                int col = fans / 3, row = fans % 3;
                s.Items.Add(new Scene3DItem
                {
                    Type = "fan", Face = "front", U = Math.Clamp(col * 0.3f, -0.45f, 0.45f), V = 0.3f - row * 0.3f,
                    Len = DefaultLen("fan"), Device = g.Key
                });
                fans++;
            }
            else
            {
                s.Items.Add(new Scene3DItem
                {
                    Type = "strip", Face = "right", U = 0, V = Math.Clamp(-0.4f + strips * 0.08f, -0.45f, 0.45f),
                    Len = Math.Min(DefaultLen("strip"), s.CaseD * 0.8f), Device = g.Key
                });
                strips++;
            }
            added++;
        }
        return added;
    }

    /// <summary>Zadana scena bez stvarnih uređaja (ukrasi kao na prijedlogu), dok se ništa ne spoji.</summary>
    public static void AddDecor(Scene3D s)
    {
        s.Items.Add(new Scene3DItem { Type = "fan", Face = "front", V = 0.25f, Len = 120 });
        s.Items.Add(new Scene3DItem { Type = "fan", Face = "front", V = -0.05f, Len = 120 });
        s.Items.Add(new Scene3DItem { Type = "fan", Face = "top", Len = 120 });
        s.Items.Add(new Scene3DItem { Type = "gpu", Face = "right", V = -0.12f, Len = 280 });
        s.Items.Add(new Scene3DItem { Type = "mbo", Face = "right", U = -0.2f, V = 0.36f, Len = 110 });
    }
}

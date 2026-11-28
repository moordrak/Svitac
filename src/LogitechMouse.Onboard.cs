namespace Svitac;

/// <summary>Jedna fizička tipka miša i njezino mjesto u ugrađenom profilu.</summary>
public sealed class MouseButtonSlot
{
    /// <summary>Redni broj tipke u profilu (0–15).</summary>
    public int Index;
    /// <summary>Uloga ("L", "R", "M", "TL", "TR", "G4"…"G9") prepoznata po tvorničkoj radnji, inače "B&lt;n&gt;".</summary>
    public string Role;
    /// <summary>Tvornička radnja (4 bajta iz ROM profila).</summary>
    public byte[] Default;
}

/// <summary>Stanje miša pročitano preko HID++: ugrađeni profili, DPI, odziv, baterija.</summary>
public sealed class MouseState
{
    public int ProfileCount;
    public int RomProfiles;
    public int SectorSize;
    public int ProfileFormat;
    public int CurrentSlot;
    public bool OnboardMode;
    public int DpiMin = 100, DpiMax = 25600, DpiStep = 50;
    public List<int> Rates = new() { 125, 250, 500, 1000 };
    public List<MouseButtonSlot> Buttons = new();
    /// <summary>Profil u odabranom utoru (iz miša).</summary>
    public MouseConfig Profile;
    /// <summary>Profil u utoru još nije upisan – prikazane su tvorničke postavke.</summary>
    public bool FromRom;
}

/// <summary>
/// Napredne postavke miša preko HID++ 2.0: ugrađeni profili (0x8100) s DPI razinama, brzinom izvještavanja i
/// radnjama tipki, trenutni DPI (0x2201), podržane brzine (0x8060) i baterija (0x1004 / 0x1000).
/// Format profila je isti kao u libratbagu (format 0x01–0x05; G502 X PLUS koristi 0x05):
/// [0] 1000/Hz, [1] zadana DPI razina, [2] DPI shift razina, [3..12] 5 × DPI (LE), [32..95] 16 × 4 bajta tipki,
/// a zadnja dva bajta sektora su CRC-CCITT (BE). Sektor 0x0000 je popis profila, 0x0001.. korisnički, 0x0101.. tvornički (ROM).
/// </summary>
public sealed partial class LogitechMouse
{
    private const ushort FeatOnboard = 0x8100;
    private const ushort FeatDpi = 0x2201;
    private const ushort FeatRate = 0x8060;
    private const ushort FeatUnifiedBattery = 0x1004;
    private const ushort FeatBattery = 0x1000;
    private const int ButtonOffset = 32;
    public const int FirstFKeyUsage = 0x68;   // F13 (HID usage)
    public const int FirstFKeyVk = 0x7C;      // VK_F13

    private readonly object _obLock = new();
    private volatile bool _pauseLights;
    private List<MouseButtonSlot> _buttons;

    /// <summary>Zadnja pročitana razina baterije (−1 = nepoznato).</summary>
    public int Battery { get; private set; } = -1;
    public bool Charging { get; private set; }
    /// <summary>Zadnji pročitani DPI senzora (0 = nepoznato).</summary>
    public int CurrentDpi { get; private set; }
    /// <summary>Zadnja pročitana brzina izvještavanja u Hz (0 = nepoznato).</summary>
    public int ReportRate { get; private set; }
    /// <summary>Aktivni ugrađeni profil (utor 1–5) dok miš radi iz svoje memorije; 0 = nepoznato ili host način.</summary>
    public int ActiveSlot { get; private set; }

    private void ResetOnboardCache()
    {
        _buttons = null;
        Battery = -1;
        CurrentDpi = 0;
        ReportRate = 0;
        ActiveSlot = 0;
    }

    private HidppDevice Dev()
    {
        lock (_lock) return _dev ?? throw new InvalidOperationException(L.T("Miš nije spojen."));
    }

    private bool OneBasedProfile => Name.Contains("G502 X", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------ baterija i DPI

    /// <summary>Čita bateriju i trenutni DPI (brzo, bez diranja memorije).</summary>
    public void ReadLive()
    {
        lock (_obLock)
        {
            var dev = Dev();
            try
            {
                byte ub = TryFeature(dev, FeatUnifiedBattery);
                if (ub != 0)
                {
                    var r = dev.Request(ub, 1, Array.Empty<byte>(), 500);
                    Battery = r[0];
                    Charging = r[2] is 1 or 2;
                }
                else
                {
                    byte b = TryFeature(dev, FeatBattery);
                    if (b != 0)
                    {
                        var r = dev.Request(b, 0, Array.Empty<byte>(), 500);
                        Battery = r[0];
                        Charging = r[2] is 1 or 2 or 4;
                    }
                }
            }
            catch (Exception ex) { Log.Write("Miš: baterija: " + ex.Message); }
            try
            {
                byte f = TryFeature(dev, FeatDpi);
                if (f != 0)
                {
                    var r = dev.Request(f, 2, new byte[] { 0 }, 500);
                    CurrentDpi = (r[1] << 8) | r[2];
                }
            }
            catch (Exception ex) { Log.Write("Miš: DPI: " + ex.Message); }
            try
            {
                byte f = TryFeature(dev, FeatRate);
                if (f != 0)
                {
                    int ms = dev.Request(f, 1, Array.Empty<byte>(), 500)[0];
                    if (ms > 0) ReportRate = 1000 / ms;
                }
            }
            catch (Exception ex) { Log.Write("Miš: brzina izvještavanja: " + ex.Message); }
            try
            {
                byte ob = TryFeature(dev, FeatOnboard);
                if (ob != 0)
                {
                    bool onboard = dev.Request(ob, 2, Array.Empty<byte>(), 500)[0] == 1;
                    int p = dev.Request(ob, 4, Array.Empty<byte>(), 500)[1];
                    ActiveSlot = !onboard ? 0 : OneBasedProfile ? Math.Max(1, p) : p + 1;
                }
            }
            catch (Exception ex) { Log.Write("Miš: aktivni profil: " + ex.Message); }
        }
    }

    // ------------------------------------------------------------ ugrađeni profili

    private sealed record Info(byte Feat, int Model, int Format, int Profiles, int Rom, int Buttons, int SectorSize);

    private static Info ReadInfo(HidppDevice dev)
    {
        byte f = TryFeature(dev, FeatOnboard);
        if (f == 0) throw new NotSupportedException(L.T("Miš nema ugrađene profile (0x8100)."));
        var r = dev.Request(f, 0, Array.Empty<byte>(), 1000);
        var info = new Info(f, r[0], r[1], r[3], r[4], Math.Min((int)r[5], 16), (r[7] << 8) | r[8]);
        if (info.Model != 1 || info.Format < 1 || info.Format > 5 || info.SectorSize < 128 || info.SectorSize > 4096)
            throw new NotSupportedException(L.F("Nepoznat format memorije miša (model {0}, format {1}, sektor {2}).", info.Model, info.Format, info.SectorSize));
        return info;
    }

    private static byte[] ReadSector(HidppDevice dev, Info info, int sector)
    {
        int size = info.SectorSize;
        var data = new byte[(size + 15) / 16 * 16];
        for (int off = 0; off < size; off += 16)
        {
            // miš odbija čitanje iza (veličina − 16), pa se zadnji komad čita od tamo
            int o = size - off < 16 ? size - 16 : off;
            var r = dev.Request(info.Feat, 5, new[] { (byte)(sector >> 8), (byte)sector, (byte)(o >> 8), (byte)o }, 1000);
            Array.Copy(r, 0, data, o, Math.Min(16, r.Length));
        }
        return data;
    }

    private static void WriteSector(HidppDevice dev, Info info, int sector, byte[] data)
    {
        int size = info.SectorSize;
        ushort crc = Crc(data, size - 2);
        data[size - 2] = (byte)(crc >> 8);
        data[size - 1] = (byte)crc;
        dev.Request(info.Feat, 6, new[] { (byte)(sector >> 8), (byte)sector, (byte)0, (byte)0, (byte)(size >> 8), (byte)size }, 1000);
        for (int off = 0; off < size; off += 16)
        {
            var chunk = new byte[16];
            Array.Copy(data, off, chunk, 0, Math.Min(16, data.Length - off));
            dev.Request(info.Feat, 7, chunk, 1000);
        }
        dev.Request(info.Feat, 8, Array.Empty<byte>(), 1500);
    }

    /// <summary>CRC-CCITT (početna vrijednost 0xFFFF, polinom 0x1021) kao u Logitechovim profilima.</summary>
    internal static ushort Crc(byte[] data, int length)
    {
        ushort crc = 0xFFFF;
        for (int i = 0; i < length; i++)
        {
            crc ^= (ushort)(data[i] << 8);
            for (int b = 0; b < 8; b++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }

    private static bool CrcOk(byte[] data, int size) =>
        Crc(data, size - 2) == ((data[size - 2] << 8) | data[size - 1]);

    /// <summary>Popis profila (sektor 0): utor → uključen. null = popis još nije upisan (miš radi s tvorničkim profilom).</summary>
    private static Dictionary<int, bool> ReadDirectory(HidppDevice dev, Info info)
    {
        byte[] d;
        try { d = ReadSector(dev, info, 0); }
        catch (HidppException ex)
        {
            Log.Write("Miš: popis profila nije čitljiv (" + ex.Message + ").");
            return null;
        }
        if (!CrcOk(d, info.SectorSize)) return null;
        var dir = new Dictionary<int, bool>();
        for (int i = 0; i < info.Profiles && i * 4 + 3 < info.SectorSize; i++)
        {
            int addr = (d[i * 4] << 8) | d[i * 4 + 1];
            if (addr == 0xFFFF) break;
            dir[addr] = d[i * 4 + 2] != 0;
        }
        return dir;
    }

    private static int RomSector(Info info, int slot) =>
        0x0100 + (info.Rom <= 0 ? 1 : Math.Min(slot, info.Rom));

    /// <summary>Profil iz utora; ako utor nije upisan (ili mu CRC ne valja), tvornički profil. Vraća i je li iz ROM-a.</summary>
    private static (byte[] Data, bool Rom) ReadProfileData(HidppDevice dev, Info info, int slot, Dictionary<int, bool> dir)
    {
        if (dir != null && dir.ContainsKey(slot))
        {
            try
            {
                var d = ReadSector(dev, info, slot);
                if (CrcOk(d, info.SectorSize)) return (d, false);
                Log.Write($"Miš: profil {slot} ima neispravan CRC, koristim tvornički.");
            }
            catch (HidppException ex) { Log.Write($"Miš: profil {slot}: {ex.Message}"); }
        }
        return (ReadSector(dev, info, RomSector(info, slot)), true);
    }

    /// <summary>Prepoznaje fizičke tipke po tvorničkim radnjama (lijevi klik, DPI gore…).</summary>
    private static List<MouseButtonSlot> DetectButtons(byte[] rom, int count)
    {
        var list = new List<MouseButtonSlot>();
        var used = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            var b = rom.Skip(ButtonOffset + i * 4).Take(4).ToArray();
            if (b.All(x => x == 0xFF)) continue;   // tipka ne postoji
            string role = RoleOf(b);
            if (role == null || !used.Add(role)) role = "B" + (i + 1);
            list.Add(new MouseButtonSlot { Index = i, Role = role, Default = b });
        }
        return list;
    }

    private static string RoleOf(byte[] b)
    {
        if (b[0] == 0x80 && b[1] == 0x01)
            return ((b[2] << 8) | b[3]) switch { 1 => "L", 2 => "R", 4 => "M", 8 => "G5", 16 => "G4", _ => null };
        if (b[0] == 0x90)
            return b[1] switch { 1 => "TL", 2 => "TR", 3 => "G8", 4 => "G7", 7 => "G6", 5 or 8 or 9 or 0x0A => "G9", _ => null };
        return null;
    }

    public static MouseButtonAction Decode(byte[] b)
    {
        if (b[0] == 0x80)
        {
            switch (b[1])
            {
                case 0x01:
                    int mask = (b[2] << 8) | b[3];
                    if (mask == 0) return new MouseButtonAction { Kind = MouseActionKind.Disabled };
                    if ((mask & (mask - 1)) == 0)
                        return new MouseButtonAction { Kind = MouseActionKind.Mouse, Code = System.Numerics.BitOperations.TrailingZeroCount(mask) + 1 };
                    break;
                case 0x02:
                    return new MouseButtonAction { Kind = MouseActionKind.Key, Code = b[3], Mods = b[2], Vk = UsageToVk(b[3]) };
                case 0x03:
                    return new MouseButtonAction { Kind = MouseActionKind.Media, Code = (b[2] << 8) | b[3] };
                case 0x00:
                    return new MouseButtonAction { Kind = MouseActionKind.Disabled };
            }
        }
        else if (b[0] == 0x90 && b[1] != 0)
            return new MouseButtonAction { Kind = MouseActionKind.Special, Code = b[1] };
        else if (b[0] == 0xFF)
            return new MouseButtonAction { Kind = MouseActionKind.Disabled };
        return new MouseButtonAction { Kind = MouseActionKind.Raw, Raw = BitConverter.ToString(b) };
    }

    public static byte[] Encode(MouseButtonAction a, MouseButtonSlot slot)
    {
        switch (a?.Kind)
        {
            case MouseActionKind.Mouse when a.Code is >= 1 and <= 16:
                int mask = 1 << (a.Code - 1);
                return new byte[] { 0x80, 0x01, (byte)(mask >> 8), (byte)mask };
            case MouseActionKind.Key when a.Code > 0:
                return new byte[] { 0x80, 0x02, (byte)a.Mods, (byte)a.Code };
            case MouseActionKind.Media when a.Code > 0:
                return new byte[] { 0x80, 0x03, (byte)(a.Code >> 8), (byte)a.Code };
            case MouseActionKind.Special when a.Code > 0:
                return new byte[] { 0x90, (byte)a.Code, 0x00, 0x00 };
            case MouseActionKind.Svitac when slot.Index < 12:
                // miš "pritisne" F13–F24, a SVITAC tu tipku pretvori u svoju radnju
                return new byte[] { 0x80, 0x02, 0x00, (byte)(FirstFKeyUsage + slot.Index) };
            case MouseActionKind.Disabled:
                return new byte[] { 0xFF, 0xFF, 0xFF, 0xFF };
            case MouseActionKind.Raw when !string.IsNullOrEmpty(a.Raw):
                try
                {
                    var raw = a.Raw.Split('-', ' ').Where(s => s.Length > 0).Select(s => Convert.ToByte(s, 16)).ToArray();
                    if (raw.Length == 4) return raw;
                }
                catch { }
                break;
        }
        return (byte[])slot.Default.Clone();
    }

    /// <summary>HID usage tipke → Windows VK (za prikaz naziva).</summary>
    public static int UsageToVk(int usage)
    {
        if (usage >= 0x04 && usage <= 0x1D) return 'A' + usage - 0x04;
        if (usage >= 0x1E && usage <= 0x26) return '1' + usage - 0x1E;
        if (usage == 0x27) return '0';
        if (usage >= 0x3A && usage <= 0x45) return 0x70 + usage - 0x3A;          // F1–F12
        if (usage >= 0x68 && usage <= 0x73) return 0x7C + usage - 0x68;          // F13–F24
        if (usage >= 0x59 && usage <= 0x61) return 0x61 + usage - 0x59;          // Num1–Num9
        return usage switch
        {
            0x28 => 0x0D, 0x29 => 0x1B, 0x2A => 0x08, 0x2B => 0x09, 0x2C => 0x20,
            0x49 => 0x2D, 0x4A => 0x24, 0x4B => 0x21, 0x4C => 0x2E, 0x4D => 0x23, 0x4E => 0x22,
            0x4F => 0x27, 0x50 => 0x25, 0x51 => 0x28, 0x52 => 0x26, 0x62 => 0x60,
            0x46 => 0x2C, 0x47 => 0x91, 0x48 => 0x13, 0x39 => 0x14, 0x53 => 0x90,
            _ => 0
        };
    }

    /// <summary>Windows VK → HID usage (0 = nepoznato).</summary>
    public static int VkToUsage(int vk)
    {
        for (int u = 0x04; u <= 0x73; u++)
            if (UsageToVk(u) == vk) return u;
        // tipke koje ovise o rasporedu: preko scan koda
        int scan = NativeInput.ScanFromVk(vk);
        return scan == 0 ? 0 : ScanMap.ToUsage(scan, NativeInput.IsExtendedVk(vk), vk, true);
    }

    private static MouseConfig Parse(byte[] d, int slot, List<MouseButtonSlot> buttons)
    {
        var cfg = new MouseConfig { Slot = slot };
        int rateByte = Math.Max(1, (int)d[0]);
        cfg.ReportRate = 1000 / rateByte;
        cfg.Dpi = new List<int>();
        for (int i = 0; i < 5; i++)
        {
            int v = d[3 + i * 2] | (d[4 + i * 2] << 8);
            if (v == 0 || v == 0xFFFF) break;
            cfg.Dpi.Add(v);
        }
        if (cfg.Dpi.Count == 0) cfg.Dpi.Add(1600);
        cfg.DefaultDpi = Math.Clamp((int)d[1], 0, cfg.Dpi.Count - 1);
        cfg.ShiftDpi = d[2] < cfg.Dpi.Count ? d[2] : 0;
        foreach (var b in buttons)
            cfg.Buttons[b.Role] = Decode(d.Skip(ButtonOffset + b.Index * 4).Take(4).ToArray());
        return cfg;
    }

    /// <summary>Čita stanje miša i profil iz utora (0 = trenutno aktivni).</summary>
    public MouseState ReadState(int slot = 0)
    {
        lock (_obLock)
        {
            var dev = Dev();
            _pauseLights = true;
            try
            {
                Thread.Sleep(40);
                var info = ReadInfo(dev);
                var st = new MouseState
                {
                    ProfileCount = Math.Max(1, info.Profiles),
                    RomProfiles = info.Rom,
                    SectorSize = info.SectorSize,
                    ProfileFormat = info.Format
                };
                try { st.OnboardMode = dev.Request(info.Feat, 2, Array.Empty<byte>(), 500)[0] == 1; } catch { }
                try
                {
                    var r = dev.Request(info.Feat, 4, Array.Empty<byte>(), 500);
                    int p = r[1];
                    st.CurrentSlot = Math.Clamp(OneBasedProfile ? Math.Max(1, p) : p + 1, 1, st.ProfileCount);
                }
                catch { st.CurrentSlot = 1; }
                ReadSensor(dev, st);
                ReadRates(dev, st);

                _buttons ??= DetectButtons(ReadSector(dev, info, RomSector(info, 1)), info.Buttons);
                st.Buttons = _buttons;

                if (slot <= 0) slot = st.CurrentSlot;
                slot = Math.Clamp(slot, 1, st.ProfileCount);
                var dir = ReadDirectory(dev, info);
                var (data, fromRom) = ReadProfileData(dev, info, slot, dir);
                st.FromRom = fromRom;
                st.Profile = Parse(data, slot, st.Buttons);
                Log.Write($"Miš: profil {slot}{(fromRom ? " (tvornički)" : "")}: format 0x{info.Format:X2}, sektor {info.SectorSize} B, " +
                          $"{info.Profiles} profila ({info.Rom} ROM), {info.Buttons} tipki, način {(st.OnboardMode ? "ugrađeni" : "host")}, aktivni {st.CurrentSlot}; " +
                          $"DPI [{string.Join(", ", st.Profile.Dpi)}] zadana {st.Profile.DefaultDpi} shift {st.Profile.ShiftDpi}, {st.Profile.ReportRate} Hz; " +
                          "tipke " + string.Join(" ", st.Buttons.Select(b => $"{b.Role}#{b.Index}={BitConverter.ToString(data, ButtonOffset + b.Index * 4, 4)}")));
                return st;
            }
            finally { _pauseLights = false; }
        }
    }

    private static void ReadSensor(HidppDevice dev, MouseState st)
    {
        try
        {
            byte f = TryFeature(dev, FeatDpi);
            if (f == 0) return;
            var r = dev.Request(f, 1, new byte[] { 0 }, 500);
            var vals = new List<int>();
            for (int i = 1; i + 1 < r.Length; i += 2)
            {
                int v = (r[i] << 8) | r[i + 1];
                if (v == 0) break;
                vals.Add(v);
            }
            int stepAt = vals.FindIndex(v => v >= 0xE000);
            if (stepAt > 0 && stepAt + 1 < vals.Count)
            {
                st.DpiMin = vals[0];
                st.DpiStep = Math.Max(1, vals[stepAt] - 0xE000);
                st.DpiMax = vals[stepAt + 1];
            }
            else if (vals.Count > 0 && vals.All(v => v < 0xE000))
            {
                st.DpiMin = vals.Min();
                st.DpiMax = vals.Max();
            }
            Log.Write($"Miš: DPI raspon {st.DpiMin}–{st.DpiMax}, korak {st.DpiStep} ({Hex(r)})");
        }
        catch (Exception ex) { Log.Write("Miš: DPI popis: " + ex.Message); }
    }

    private static void ReadRates(HidppDevice dev, MouseState st)
    {
        try
        {
            byte f = TryFeature(dev, FeatRate);
            if (f == 0) return;
            int bits = dev.Request(f, 0, Array.Empty<byte>(), 500)[0];
            var list = new List<int>();
            foreach (int ms in new[] { 8, 4, 2, 1 })
                if ((bits & (1 << (ms - 1))) != 0) list.Add(1000 / ms);
            if (list.Count > 0) st.Rates = list;
        }
        catch (Exception ex) { Log.Write("Miš: brzine izvještavanja: " + ex.Message); }
    }

    /// <summary>
    /// Upisuje profil u utor cfg.Slot ugrađene memorije i aktivira ga. Polazi od onoga što je u utoru
    /// (ili tvorničkog profila), pa rasvjeta, ime i ostala polja ostaju kakva jesu.
    /// </summary>
    public void WriteProfile(MouseConfig cfg)
    {
        lock (_obLock)
        {
            var dev = Dev();
            _pauseLights = true;
            try
            {
                Thread.Sleep(60);
                var info = ReadInfo(dev);
                int slot = Math.Clamp(cfg.Slot, 1, Math.Max(1, info.Profiles));
                if (_buttons == null) _buttons = DetectButtons(ReadSector(dev, info, RomSector(info, 1)), info.Buttons);
                var dir = ReadDirectory(dev, info);
                var (data, _) = ReadProfileData(dev, info, slot, dir);

                var dpi = cfg.Dpi.Take(5).Select(v => Math.Clamp(v, 50, 0xDFFF)).ToList();
                if (dpi.Count == 0) dpi.Add(1600);
                int rate = cfg.ReportRate is 125 or 250 or 500 or 1000 ? cfg.ReportRate : 1000;
                data[0] = (byte)(1000 / rate);
                data[1] = (byte)Math.Clamp(cfg.DefaultDpi, 0, dpi.Count - 1);
                data[2] = (byte)Math.Clamp(cfg.ShiftDpi, 0, dpi.Count - 1);
                for (int i = 0; i < 5; i++)
                {
                    int v = i < dpi.Count ? dpi[i] : 0;
                    data[3 + i * 2] = (byte)v;
                    data[4 + i * 2] = (byte)(v >> 8);
                }
                foreach (var b in _buttons)
                {
                    cfg.Buttons.TryGetValue(b.Role, out var act);
                    var bytes = act == null ? data.Skip(ButtonOffset + b.Index * 4).Take(4).ToArray() : Encode(act, b);
                    Array.Copy(bytes, 0, data, ButtonOffset + b.Index * 4, 4);
                }
                WriteSector(dev, info, slot, data);
                Log.Write($"Miš: upisan profil {slot}: DPI [{string.Join(", ", dpi)}] zadana {data[1]} shift {data[2]}, {rate} Hz, " +
                          "tipke " + string.Join(" ", _buttons.Select(b => $"{b.Role}={BitConverter.ToString(data, ButtonOffset + b.Index * 4, 4)}")));

                // popis profila: upisani utor je uključen, ostali ostaju kakvi su bili (ako popis još ne postoji, samo ovaj)
                var d = Enumerable.Repeat((byte)0xFF, (info.SectorSize + 15) / 16 * 16).ToArray();
                int n = 0;
                for (int i = 1; i <= info.Profiles && n * 4 + 4 < info.SectorSize - 2; i++, n++)
                {
                    bool on = i == slot || (dir != null && dir.TryGetValue(i, out bool en) && en);
                    d[n * 4] = 0x00;
                    d[n * 4 + 1] = (byte)i;
                    d[n * 4 + 2] = (byte)(on ? 1 : 0);
                    d[n * 4 + 3] = 0x00;
                }
                d[n * 4] = 0xFF; d[n * 4 + 1] = 0xFF; d[n * 4 + 2] = 0x00; d[n * 4 + 3] = 0x00;
                bool same = false;
                try
                {
                    var old = ReadSector(dev, info, 0);
                    same = CrcOk(old, info.SectorSize) && old.Take(info.SectorSize - 2).SequenceEqual(d.Take(info.SectorSize - 2));
                }
                catch { }
                if (!same)
                {
                    WriteSector(dev, info, 0, d);
                    Log.Write("Miš: upisan popis profila.");
                }

                if (!HostMode)
                {
                    try { dev.Request(info.Feat, 1, new byte[] { 0x01 }, 500); } catch (Exception ex) { Log.Write("Miš: ugrađeni način: " + ex.Message); }
                }
                // ponovni odabir utora natjera miš da učita upravo upisani profil
                dev.Request(info.Feat, 3, new byte[] { 0x00, (byte)slot }, 1000);
                try { dev.Request(info.Feat, 0x0C, new[] { data[1] }, 500); } catch { }
            }
            finally
            {
                _pauseLights = false;
                _lastReclaim = DateTime.MinValue;   // nakon promjene profila ponovno preuzmi rasvjetu
            }
        }
    }

    /// <summary>Samo aktivira utor (bez upisa).</summary>
    public void SelectSlot(int slot)
    {
        lock (_obLock)
        {
            var dev = Dev();
            var info = ReadInfo(dev);
            dev.Request(info.Feat, 3, new byte[] { 0x00, (byte)Math.Clamp(slot, 1, Math.Max(1, info.Profiles)) }, 1000);
            _lastReclaim = DateTime.MinValue;
        }
    }
}

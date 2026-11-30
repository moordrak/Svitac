using System.Drawing;

namespace Svitac;

/// <summary>
/// ASUS Aura USB kontroler na ploči (HID, VID 0x0B05): LED-ice ploče i ARGB headeri. Izvještaji su 65 bajta s report
/// ID-om 0xEC. Izravni način: naredba 0x35 s načinom 0xFF, boje naredbom 0x40 (do 20 LED-ica po paketu).
/// Protokol je opisan prema javno dostupnom radu projekta OpenRGB. Nije isprobano na stvarnom uređaju.
/// </summary>
public sealed class AsusAuraUsb : RgbDevice
{
    public const ushort Vid = 0x0B05;
    // "Aura Mainboard" kontroleri (ploča + ARGB headeri) i stariji "Aura Addressable" (samo ARGB headeri)
    private static readonly ushort[] MainboardPids = { 0x18F3, 0x1939, 0x19AF, 0x1AA6, 0x1BED, 0x1B9B };
    private static readonly ushort[] AddressablePids = { 0x1867, 0x1872, 0x18A3, 0x18A5 };
    private const byte Rid = 0xEC, CmdEffect = 0x35, CmdCommit = 0x3F, CmdDirect = 0x40, CmdConfig = 0x30, CmdFirmware = 0x82;
    private const byte ModeOff = 0x00, ModeRainbow = 0x05, ModeDirect = 0xFF;
    private const int DefaultArgb = 30, MaxArgb = 120;

    private HidStream _hid;
    private readonly List<(byte Direct, byte Effect, int Leds)> _ch = new();

    public AsusAuraUsb(RgbDeviceConfig c) : base(c) { }
    public override bool AdjustableLeds => true;

    private static bool Suitable(HidDeviceInfo d) => d.OutputReportLength >= 65 && d.InputReportLength >= 64;

    public static List<RgbDeviceConfig> Detect()
    {
        var res = new List<RgbDeviceConfig>();
        var all = HidEnumerator.Enumerate(Vid).Where(d => (MainboardPids.Contains(d.ProductId) || AddressablePids.Contains(d.ProductId)) && Suitable(d))
            .OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var g in all.GroupBy(d => d.ProductId))
        {
            int i = 0;
            foreach (var _ in g)
            {
                bool mb = MainboardPids.Contains(g.Key);
                res.Add(new RgbDeviceConfig
                {
                    Id = $"asus-usb:{Vid:X4}:{g.Key:X4}:{i}", Brand = "asus", Kind = "asus-usb",
                    Name = (mb ? "ASUS Aura (ploča)" : "ASUS Aura ARGB") + (i > 0 ? $" {i + 1}" : ""),
                    Vid = Vid, Pid = g.Key, Index = i
                });
                i++;
            }
        }
        return res;
    }

    private byte[] Request(byte cmd, params byte[] rest)
    {
        var b = new byte[65];
        b[0] = Rid;
        b[1] = cmd;
        Array.Copy(rest, 0, b, 2, Math.Min(rest.Length, 63));
        _hid.Write(b);
        using var cts = new CancellationTokenSource(250);
        try
        {
            for (int n = 0; n < 4; n++)
            {
                var r = _hid.ReadAsync(cts.Token).GetAwaiter().GetResult();
                if (r.Length > 1 && r[1] == cmd) return r;
            }
        }
        catch (OperationCanceledException) { }
        return null;
    }

    private void Send(byte cmd, params byte[] rest)
    {
        var b = new byte[65];
        b[0] = Rid;
        b[1] = cmd;
        Array.Copy(rest, 0, b, 2, Math.Min(rest.Length, 63));
        _hid.Write(b);
    }

    protected override void OpenCore()
    {
        var info = FindHid(Suitable);
        _hid = HidStream.Open(info);
        var fw = Request(CmdFirmware);
        if (fw != null) Log("firmware " + new string(fw.Skip(2).TakeWhile(c => c != 0).Select(c => (char)c).ToArray()));
        var cfg = Request(CmdConfig);
        if (cfg == null || cfg.Length < 64) throw new IOException(L.T("kontroler ne vraća tablicu postavki"));
        var t = cfg.Skip(4).Take(60).ToArray();
        Log("tablica postavki: " + string.Join(" ", t.Take(32).Select(x => x.ToString("X2"))));
        int argb = Math.Clamp((int)t[0x02], 0, 8);
        int argbLeds = Config.LedsPerChannel > 0 ? Math.Clamp(Config.LedsPerChannel, 1, MaxArgb) : DefaultArgb;
        _ch.Clear();
        bool mb = MainboardPids.Contains((ushort)Config.Pid);
        if (mb)
        {
            int fixedLeds = Math.Clamp(t[0x1B] + t[0x1D], 0, 60);
            if (fixedLeds > 0)
            {
                _ch.Add((0x04, 0x00, fixedLeds));
                Zones.Add(new RgbZone { Name = L.T("Ploča"), Leds = fixedLeds });
            }
            for (int i = 0; i < argb; i++)
            {
                _ch.Add(((byte)i, (byte)(i + 1), argbLeds));
                Zones.Add(new RgbZone { Name = $"ARGB {i + 1}", Leds = argbLeds });
            }
        }
        else
        {
            for (int i = 0; i < Math.Max(argb, 1); i++)
            {
                _ch.Add(((byte)i, (byte)i, argbLeds));
                Zones.Add(new RgbZone { Name = $"ARGB {i + 1}", Leds = argbLeds });
            }
        }
        if (_ch.Count == 0) throw new IOException(L.T("kontroler ne javlja nijedan izlaz"));
        foreach (var c in _ch) Send(CmdEffect, c.Effect, 0x00, 0x00, ModeDirect);
        Send(CmdCommit, 0x55);
    }

    protected override void SendCore(Color[] leds)
    {
        int o = 0;
        foreach (var c in _ch)
        {
            for (int start = 0; start < c.Leds; start += 20)
            {
                int n = Math.Min(20, c.Leds - start);
                bool last = start + n >= c.Leds;
                var rest = new byte[3 + n * 3];
                rest[0] = (byte)(c.Direct | (last ? 0x80 : 0));
                rest[1] = (byte)start;
                rest[2] = (byte)n;
                for (int i = 0; i < n; i++)
                {
                    var col = leds[o + start + i];
                    rest[3 + i * 3] = col.R;
                    rest[4 + i * 3] = col.G;
                    rest[5 + i * 3] = col.B;
                }
                Send(CmdDirect, rest);
            }
            o += c.Leds;
        }
    }

    protected override void Abort()
    {
        _hid?.Dispose();
        _hid = null;
    }

    protected override void CloseCore(bool dark)
    {
        if (_hid == null) return;
        try
        {
            if (dark) SendCore(new Color[TotalLeds]);
            foreach (var c in _ch) Send(CmdEffect, c.Effect, 0x00, 0x00, dark ? ModeOff : ModeRainbow);
            Send(CmdCommit, 0x55);
        }
        finally
        {
            _hid.Dispose();
            _hid = null;
        }
    }
}

/// <summary>
/// ASUS Aura na SMBus-u (ENE čip na ploči ili na memoriji). Zaštita: traže se SAMO adrese 0x40, 0x4E, 0x4F (ploča) i
/// 0x70–0x77 (memorija), nikad 0x50–0x57 (SPD) ni 0x58–0x67 (Kingston Fury i druge RGB memorije). Uređaj se prvo
/// prepoznaje samo čitanjem (registri 0xA0–0xAF vraćaju 0–15), a tek onda mu se pišu registri. Memorija na 0x77 se ne
/// premapira (to bi značilo pisanje na zajedničku adresu). Protokol prema javno dostupnom radu projekta OpenRGB.
/// </summary>
public sealed class AsusAuraSmbus : RgbDevice
{
    private static readonly byte[] MainboardAddrs = { 0x40, 0x4E, 0x4F };
    private static readonly byte[] DramAddrs = { 0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77 };
    private const ushort RegName = 0x1000, RegConfig = 0x1C00, RegDirectV1 = 0x8000, RegDirectV2 = 0x8100,
                         RegDirectMode = 0x8020, RegMode = 0x8021, RegApply = 0x80A0;
    private const byte ApplyVal = 0x01, ModeOff = 0x00, ModeRainbow = 0x05;

    private PawnIoSmbus _bus;
    private byte _addr;
    private ushort _direct;
    private byte[] _last;

    public AsusAuraSmbus(RgbDeviceConfig c) : base(c) { }
    protected override int MinFrameMs => 40;     // SMBus je spor: najviše ~20 okvira u sekundi

    /// <summary>Adrese koje ovaj modul ikad smije dirati.</summary>
    public static bool Allowed(byte a) => (MainboardAddrs.Contains(a) || DramAddrs.Contains(a)) && !(a >= 0x50 && a <= 0x67);

    private static PawnIoSmbus OpenBus(out string err)
    {
        err = PawnIoHost.Ensure();
        if (err != null) return null;
        var bus = new PawnIoSmbus();
        try { err = bus.Open(); }
        catch (Exception ex) { err = L.T("PawnIO greška: ") + ex.Message; }
        if (err != null) { bus.Dispose(); return null; }
        return bus;
    }

    /// <summary>Samo čitanje: odgovara li adresa kao ENE čip.</summary>
    private static bool IsEne(PawnIoSmbus bus, byte a)
    {
        if (!Allowed(a)) return false;
        if (bus.ReadByte(a) < 0 && bus.ReadByteData(a, 0xA0) < 0) return false;
        for (int i = 0; i < 16; i++)
            if (bus.ReadByteData(a, (byte)(0xA0 + i)) != i) return false;
        return true;
    }

    private static int RegRead(PawnIoSmbus bus, byte a, ushort reg)
    {
        if (!Allowed(a)) throw new InvalidOperationException($"0x{a:X2}");
        if (!bus.WriteWordData(a, 0x00, (ushort)(((reg << 8) & 0xFF00) | ((reg >> 8) & 0xFF)))) return -1;
        return bus.ReadByteData(a, 0x81);
    }

    private static bool RegWrite(PawnIoSmbus bus, byte a, ushort reg, byte v)
    {
        if (!Allowed(a)) throw new InvalidOperationException($"0x{a:X2}");
        return bus.WriteWordData(a, 0x00, (ushort)(((reg << 8) & 0xFF00) | ((reg >> 8) & 0xFF))) && bus.WriteByteData(a, 0x01, v);
    }

    private static string ReadName(PawnIoSmbus bus, byte a)
    {
        var chars = new List<char>();
        for (int i = 0; i < 16; i++)
        {
            int v = RegRead(bus, a, (ushort)(RegName + i));
            if (v <= 0) break;
            chars.Add(v >= 0x20 && v < 0x7F ? (char)v : '?');
        }
        return new string(chars.ToArray());
    }

    public static List<RgbDeviceConfig> Detect(List<string> notes)
    {
        var res = new List<RgbDeviceConfig>();
        var bus = OpenBus(out string err);
        if (bus == null) { notes.Add("ASUS Aura (SMBus): " + err); Svitac.Log.Write("ASUS: " + err); return res; }
        using (bus)
        {
            foreach (byte a in MainboardAddrs.Concat(DramAddrs))
            {
                bool ene = IsEne(bus, a);
                Svitac.Log.Write($"ASUS: SMBus 0x{a:X2}: " + (ene ? "ENE čip prepoznat (samo čitanjem)" : "nema ENE čipa"));
                if (!ene) continue;
                string name = ReadName(bus, a);
                bool dram = DramAddrs.Contains(a);
                Svitac.Log.Write($"ASUS: 0x{a:X2} naziv „{name}“");
                res.Add(new RgbDeviceConfig
                {
                    Id = $"asus-smbus:{a:X2}", Brand = "asus", Kind = "asus-smbus", Address = a,
                    Name = (dram ? L.T("ASUS Aura memorija") : L.T("ASUS Aura ploča")) + $" (0x{a:X2})"
                });
            }
        }
        return res;
    }

    protected override void OpenCore()
    {
        _addr = (byte)Config.Address;
        if (!Allowed(_addr)) throw new InvalidOperationException(L.T("adresa nije dopuštena"));
        _bus = OpenBus(out string err) ?? throw new IOException(err);
        // spremljen uređaj: provjerava se samo njegova adresa (bez skeniranja ostalih)
        if (!IsEne(_bus, _addr)) throw new IOException(L.F("na adresi 0x{0} nema ENE čipa", _addr.ToString("X2")));
        string name = ReadName(_bus, _addr);
        bool v2 = name.StartsWith("AUMA0-E6K5-", StringComparison.Ordinal) || name.StartsWith("AUDA0-E6K5-", StringComparison.Ordinal);
        _direct = v2 ? RegDirectV2 : RegDirectV1;
        int leds = RegRead(_bus, _addr, (ushort)(RegConfig + 0x02));
        if (leds <= 0 || leds > 40) leds = 5;
        Log($"0x{_addr:X2} „{name}“, {(v2 ? "V2" : "V1")}, {leds} LED");
        Zones.Add(new RgbZone { Name = DramAddrs.Contains(_addr) ? L.T("Memorija") : L.T("Ploča"), Leds = leds });
        _last = null;
        RegWrite(_bus, _addr, RegDirectMode, 0x01);
        RegWrite(_bus, _addr, RegApply, ApplyVal);
    }

    protected override void SendCore(Color[] leds)
    {
        // ENE prima boje redom R, B, G; pišu se samo promijenjeni bajtovi
        var data = new byte[leds.Length * 3];
        for (int i = 0; i < leds.Length; i++)
        {
            data[i * 3] = leds[i].R;
            data[i * 3 + 1] = leds[i].B;
            data[i * 3 + 2] = leds[i].G;
        }
        for (int i = 0; i < data.Length; i++)
        {
            if (_last != null && _last.Length == data.Length && _last[i] == data[i]) continue;
            if (!RegWrite(_bus, _addr, (ushort)(_direct + i), data[i])) throw new IOException(L.T("čip ne potvrđuje upis"));
        }
        _last = data;
    }

    protected override void Abort()
    {
        _bus?.Dispose();
        _bus = null;
    }

    protected override void CloseCore(bool dark)
    {
        if (_bus == null) return;
        try
        {
            if (dark) SendCore(new Color[TotalLeds]);
            RegWrite(_bus, _addr, RegDirectMode, 0x00);
            RegWrite(_bus, _addr, RegMode, dark ? ModeOff : ModeRainbow);
            RegWrite(_bus, _addr, RegApply, ApplyVal);
        }
        finally
        {
            _bus.Dispose();
            _bus = null;
        }
    }
}

using System.Drawing;

namespace Svitac;

/// <summary>
/// MSI Mystic Light na ploči (HID, VID 0x1462, feature izvještaj 0x52 od 185 bajta). Cijela ploča dobiva jednu boju
/// (statični način u svim zonama koje su bile uključene). Pri izlazu se vraća izvještaj kakav je bio prije programa.
/// Ništa se ne sprema u trajnu memoriju ploče (bajt „save“ = 0). Raspored prema javno dostupnom radu projekta OpenRGB.
/// Nije isprobano na stvarnom uređaju.
/// </summary>
public sealed class MsiMysticLight : RgbDevice
{
    public const ushort Vid = 0x1462;
    private const byte Rid = 0x52, ModeDisable = 0x00, ModeStatic = 0x01;
    private const int Length = 185, SaveByte = 184;
    // početak svake zone u izvještaju: J_RGB_1, J_PIPE_1, J_PIPE_2, J_RAINBOW_1, J_RAINBOW_2, J_CORSAIR, OUTERLL120, 10× ploča, J_RGB_2
    private static readonly int[] ZoneOffsets = { 1, 11, 21, 31, 42, 53, 64, 74, 84, 94, 104, 114, 124, 134, 144, 154, 164, 174 };

    private HidFeatureDevice _dev;
    private byte[] _orig;
    private int[] _zones = Array.Empty<int>();

    public MsiMysticLight(RgbDeviceConfig c) : base(c) { }
    protected override int MinFrameMs => 80;       // feature izvještaj od 185 bajta: najviše ~12 okvira u sekundi
    protected override int KeepAliveMs => 0;

    private static bool Suitable(HidDeviceInfo d) => d.FeatureReportLength == Length;

    public static List<RgbDeviceConfig> Detect()
    {
        var res = new List<RgbDeviceConfig>();
        foreach (var g in HidEnumerator.Enumerate(Vid).Where(Suitable).OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).GroupBy(d => d.ProductId))
        {
            int i = 0;
            foreach (var _ in g)
            {
                res.Add(new RgbDeviceConfig
                {
                    Id = $"msi:{Vid:X4}:{g.Key:X4}:{i}", Brand = "msi", Kind = "msi",
                    Name = $"MSI Mystic Light (0x{g.Key:X4})", Vid = Vid, Pid = g.Key, Index = i
                });
                i++;
            }
        }
        return res;
    }

    protected override void OpenCore()
    {
        _dev = HidFeatureDevice.Open(FindHid(Suitable));
        _orig = _dev.GetFeature(Rid);
        if (_orig.Length < Length || _orig[0] != Rid) throw new IOException(L.T("ploča ne vraća izvještaj Mystic Light"));
        Log("izvorni izvještaj: " + string.Join(" ", _orig.Take(Length).Select(b => b.ToString("X2"))));
        _zones = ZoneOffsets.Where(o => _orig[o] != ModeDisable).ToArray();
        if (_zones.Length == 0) _zones = ZoneOffsets;
        Zones.Add(new RgbZone { Name = L.T("Ploča"), Leds = 1 });
    }

    private void Write(Color c, byte mode)
    {
        var r = (byte[])_orig.Clone();
        foreach (int o in _zones)
        {
            r[o] = mode;
            r[o + 1] = c.R;
            r[o + 2] = c.G;
            r[o + 3] = c.B;
            r[o + 4] = (byte)((r[o + 4] & 0x03) | (10 << 2));    // najveća svjetlina, brzina ostaje
        }
        r[SaveByte] = 0;
        _dev.SetFeature(r);
    }

    protected override void SendCore(Color[] leds) => Write(leds.Length > 0 ? leds[0] : Color.Black, ModeStatic);

    protected override void Abort()
    {
        _dev?.Dispose();
        _dev = null;
    }

    protected override void CloseCore(bool dark)
    {
        if (_dev == null) return;
        try
        {
            if (dark) Write(Color.Black, ModeDisable);
            else
            {
                var r = (byte[])_orig.Clone();
                r[SaveByte] = 0;
                _dev.SetFeature(r);
            }
        }
        finally { Abort(); }
    }
}

/// <summary>
/// Corsair Lighting Node Pro / Core i Commander Pro (HID, VID 0x1B1C): ARGB kanali s ventilatorima ili trakama.
/// Program kanale prebacuje u softverski način i šalje boje (naredba 0x32 po bojama R, G, B, zatim 0x33). Bez poruka
/// se uređaj nakon ~20 s sam vrati na svoj efekt, pa se okvir ponavlja svake 2 s. Broj LED-ica uređaj ne javlja,
/// pa se namješta u Postavkama. Protokol prema javno dostupnom radu projekta OpenRGB. Nije isprobano na uređaju.
/// </summary>
public sealed class CorsairLightingNode : RgbDevice
{
    public const ushort Vid = 0x1B1C;
    private static readonly Dictionary<ushort, (string Name, int Channels)> Models = new()
    {
        [0x0C0B] = ("Corsair Lighting Node Pro", 2),
        [0x0C1A] = ("Corsair Lighting Node Core", 1),
        [0x0C10] = ("Corsair Commander Pro", 2),
    };
    private const byte PktFirmware = 0x02, PktDirect = 0x32, PktCommit = 0x33, PktBegin = 0x34, PktReset = 0x37, PktPortState = 0x38;
    private const byte StateHardware = 0x01, StateSoftware = 0x02;
    private const int DefaultLeds = 32, MaxLeds = 204;

    private HidStream _hid;
    private int _channels, _leds;

    public CorsairLightingNode(RgbDeviceConfig c) : base(c) { }
    public override bool AdjustableLeds => true;
    protected override int MinFrameMs => 25;
    protected override int KeepAliveMs => 2000;

    private static bool Suitable(HidDeviceInfo d) => d.OutputReportLength >= 65;

    public static List<RgbDeviceConfig> Detect()
    {
        var res = new List<RgbDeviceConfig>();
        foreach (var g in HidEnumerator.Enumerate(Vid).Where(d => Models.ContainsKey(d.ProductId) && Suitable(d))
                     .OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).GroupBy(d => d.ProductId))
        {
            int i = 0;
            foreach (var _ in g)
            {
                res.Add(new RgbDeviceConfig
                {
                    Id = $"corsair:{Vid:X4}:{g.Key:X4}:{i}", Brand = "corsair", Kind = "corsair",
                    Name = Models[g.Key].Name + (i > 0 ? $" {i + 1}" : ""), Vid = Vid, Pid = g.Key, Index = i
                });
                i++;
            }
        }
        return res;
    }

    private byte[] Packet(params byte[] data)
    {
        var b = new byte[65];
        Array.Copy(data, 0, b, 1, Math.Min(data.Length, 64));
        _hid.Write(b);
        using var cts = new CancellationTokenSource(100);
        try { return _hid.ReadAsync(cts.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return null; }
    }

    protected override void OpenCore()
    {
        _hid = HidStream.Open(FindHid(Suitable));
        _channels = Models.TryGetValue((ushort)Config.Pid, out var m) ? m.Channels : 2;
        _leds = Config.LedsPerChannel > 0 ? Math.Clamp(Config.LedsPerChannel, 1, MaxLeds) : DefaultLeds;
        var fw = Packet(PktFirmware);
        if (fw == null) throw new IOException(L.T("uređaj ne odgovara"));
        Log($"firmware {fw.ElementAtOrDefault(2)}.{fw.ElementAtOrDefault(3)}.{fw.ElementAtOrDefault(4)}");
        for (byte ch = 0; ch < _channels; ch++)
        {
            Packet(PktReset, ch);
            Packet(PktBegin, ch);
            Packet(PktPortState, ch, StateSoftware);
            Zones.Add(new RgbZone { Name = L.F("Kanal {0}", ch + 1), Leds = _leds });
        }
        Packet(PktCommit, 0xFF);
    }

    protected override void SendCore(Color[] leds)
    {
        for (byte ch = 0; ch < _channels; ch++)
        {
            for (int start = 0; start < _leds; start += 50)
            {
                int n = Math.Min(50, _leds - start);
                for (byte color = 0; color < 3; color++)
                {
                    var d = new byte[5 + n];
                    d[0] = PktDirect; d[1] = ch; d[2] = (byte)start; d[3] = (byte)n; d[4] = color;
                    for (int i = 0; i < n; i++)
                    {
                        var c = leds[ch * _leds + start + i];
                        d[5 + i] = color == 0 ? c.R : color == 1 ? c.G : c.B;
                    }
                    Packet(d);
                }
            }
        }
        if (Packet(PktCommit, 0xFF) == null) throw new IOException(L.T("uređaj ne odgovara"));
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
            if (dark) SendCore(new Color[TotalLeds]);       // ostaje crno dok se uređaj sam ne vrati na svoj efekt
            else
            {
                for (byte ch = 0; ch < _channels; ch++) Packet(PktPortState, ch, StateHardware);
                Packet(PktCommit, 0xFF);
            }
        }
        finally { Abort(); }
    }
}

/// <summary>
/// Razer Chroma (HID, VID 0x1532): feature izvještaji od 90 bajta s kontrolnim zbrojem (XOR bajtova 2–87). Boje se šalju
/// redak po redak (prilagođeni okvir) i potvrđuju efektom „custom frame“. Transakcijski ID (0x1F, 0x3F ili 0xFF)
/// otkriva se upitom za firmware. Za nepoznate modele boji se samo prva LED-ica dok se ne doda njihov raspored.
/// Protokol prema javno dostupnom radu projekata OpenRazer i OpenRGB. Nije isprobano na stvarnom uređaju.
/// </summary>
public sealed class RazerChroma : RgbDevice
{
    public const ushort Vid = 0x1532;
    private sealed record Model(string Name, int Rows, int Cols, bool Extended);
    private static readonly Dictionary<ushort, Model> Models = new()
    {
        [0x0203] = new("Razer BlackWidow Chroma", 6, 22, false),
        [0x0221] = new("Razer BlackWidow Chroma V2", 6, 22, false),
        [0x0228] = new("Razer BlackWidow Elite", 6, 22, true),
        [0x0241] = new("Razer BlackWidow", 6, 22, true),
        [0x024E] = new("Razer BlackWidow V3", 6, 22, true),
        [0x0226] = new("Razer Huntsman Elite", 9, 22, true),
        [0x0227] = new("Razer Huntsman", 6, 22, true),
        [0x0243] = new("Razer Huntsman Tournament Edition", 6, 18, true),
        [0x0067] = new("Razer Naga Trinity", 1, 3, true),
        [0x0084] = new("Razer DeathAdder V2", 1, 2, true),
        [0x0C00] = new("Razer Firefly", 1, 15, false),
        [0x0C02] = new("Razer Goliathus Extended Chroma", 1, 1, true),
        [0x0F08] = new("Razer Base Station Chroma", 1, 15, false),
        [0x0F09] = new("Razer Chroma HDK", 4, 16, true),
        [0x0F1F] = new("Razer Chroma ARGB kontroler", 6, 80, true),
    };
    private const int Len = 91;           // report ID 0 + 90 bajta

    private HidFeatureDevice _dev;
    private byte _tx = 0x1F;
    private Model _model;

    public RazerChroma(RgbDeviceConfig c) : base(c) { }
    public override bool AdjustableLeds => !Models.ContainsKey((ushort)Config.Pid);
    protected override int MinFrameMs => 20;

    private static bool Suitable(HidDeviceInfo d) => d.FeatureReportLength == Len;

    public static List<RgbDeviceConfig> Detect()
    {
        var res = new List<RgbDeviceConfig>();
        foreach (var g in HidEnumerator.Enumerate(Vid).Where(Suitable).OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase).GroupBy(d => d.ProductId))
        {
            // jedan fizički uređaj može imati više sučelja s feature izvještajem; uzima se prvo
            res.Add(new RgbDeviceConfig
            {
                Id = $"razer:{Vid:X4}:{g.Key:X4}:0", Brand = "razer", Kind = "razer",
                Name = Models.TryGetValue(g.Key, out var m) ? m.Name : L.F("Razer uređaj 0x{0}", g.Key.ToString("X4")),
                Vid = Vid, Pid = g.Key, Index = 0
            });
        }
        return res;
    }

    private byte[] Report(byte cls, byte id, byte size, ReadOnlySpan<byte> args)
    {
        var r = new byte[Len];
        // r[0] = report ID; izvještaj počinje na r[1]
        r[2] = _tx;
        r[6] = size;
        r[7] = cls;
        r[8] = id;
        args.Slice(0, Math.Min(args.Length, 80)).CopyTo(r.AsSpan(9));
        byte crc = 0;
        for (int i = 3; i < 89; i++) crc ^= r[i];     // bajtovi 2–87 izvještaja
        r[89] = crc;
        return r;
    }

    private void Send(byte cls, byte id, byte size, ReadOnlySpan<byte> args) => _dev.SetFeature(Report(cls, id, size, args));

    /// <summary>Upit za firmware; vraća true ako uređaj potvrdi (status 0x02) s ovim transakcijskim ID-om.</summary>
    private bool Query(out string fw)
    {
        fw = null;
        Send(0x00, 0x81, 0x02, ReadOnlySpan<byte>.Empty);
        for (int t = 0; t < 5; t++)
        {
            Thread.Sleep(10);
            var r = _dev.GetFeature(0);
            if (r[1] == 0x01) continue;                   // zauzet
            if (r[1] == 0x02 && r[7] == 0x00 && r[8] == 0x81) { fw = $"{r[9]}.{r[10]}"; return true; }
            return false;
        }
        return false;
    }

    protected override void OpenCore()
    {
        _dev = HidFeatureDevice.Open(FindHid(Suitable));
        bool ok = false;
        foreach (byte tx in new byte[] { 0x1F, 0x3F, 0xFF })
        {
            _tx = tx;
            try { ok = Query(out string fw); if (ok) { Log($"firmware {fw}, transakcijski ID 0x{tx:X2}"); break; } }
            catch (Exception ex) { Log($"upit s ID-om 0x{tx:X2}: {ex.Message}"); }
        }
        if (!ok) { _tx = 0x1F; Log("uređaj ne potvrđuje upit za firmware, pokušavam s ID-om 0x1F"); }
        if (Models.TryGetValue((ushort)Config.Pid, out var m)) _model = m;
        else
        {
            int n = Config.LedsPerChannel > 0 ? Math.Clamp(Config.LedsPerChannel, 1, 25) : 1;
            _model = new Model(DisplayName, 1, n, true);
            Log($"model 0x{Config.Pid:X4} nije u popisu, koristim 1 × {n} LED-ica (javi PID i raspored)");
        }
        for (int row = 0; row < _model.Rows; row++)
            Zones.Add(new RgbZone { Name = _model.Rows == 1 ? L.T("LED-ice") : L.F("Redak {0}", row + 1), Leds = _model.Cols });
    }

    protected override void SendCore(Color[] leds)
    {
        int o = 0;
        for (int row = 0; row < _model.Rows; row++)
        {
            for (int start = 0; start < _model.Cols; start += 25)
            {
                int n = Math.Min(25, _model.Cols - start);
                int stop = start + n - 1;
                int head = _model.Extended ? 5 : 4;
                var a = new byte[head + n * 3];
                if (_model.Extended) { a[2] = (byte)row; a[3] = (byte)start; a[4] = (byte)stop; }
                else { a[0] = 0xFF; a[1] = (byte)row; a[2] = (byte)start; a[3] = (byte)stop; }
                for (int i = 0; i < n; i++)
                {
                    var c = leds[o + start + i];
                    a[head + i * 3] = c.R;
                    a[head + i * 3 + 1] = c.G;
                    a[head + i * 3 + 2] = c.B;
                }
                if (_model.Extended) Send(0x0F, 0x03, (byte)a.Length, a);
                else Send(0x03, 0x0B, (byte)a.Length, a);
                Thread.Sleep(1);
            }
            o += _model.Cols;
        }
        // potvrdi okvir: efekt „custom frame“ (bez spremanja)
        if (_model.Extended) Send(0x0F, 0x02, 0x0C, new byte[] { 0x00, 0x00, 0x08 });
        else Send(0x03, 0x0A, 0x02, new byte[] { 0x05, 0x00 });
    }

    protected override void Abort()
    {
        _dev?.Dispose();
        _dev = null;
    }

    protected override void CloseCore(bool dark)
    {
        if (_dev == null) return;
        try
        {
            if (dark) SendCore(new Color[TotalLeds]);
            else if (_model.Extended) Send(0x0F, 0x02, 0x06, new byte[] { 0x00, 0x00, 0x03 });   // spektar
            else Send(0x03, 0x0A, 0x01, new byte[] { 0x04 });
        }
        finally { Abort(); }
    }
}

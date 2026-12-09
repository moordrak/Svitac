using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Svitac;

[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
    [PreserveSig] int GetBufferSize(out uint frames);
    [PreserveSig] int GetStreamLatency(out long latency);
    [PreserveSig] int GetCurrentPadding(out uint padding);
    [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
    [PreserveSig] int GetMixFormat(out IntPtr format);
    [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr handle);
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
    [PreserveSig] int ReleaseBuffer(uint frames);
    [PreserveSig] int GetNextPacketSize(out uint frames);
}

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct WAVEFORMATEX
{
    public ushort wFormatTag;
    public ushort nChannels;
    public int nSamplesPerSec;
    public int nAvgBytesPerSec;
    public ushort nBlockAlign;
    public ushort wBitsPerSample;
    public ushort cbSize;
}

/// <summary>
/// Hvata zvuk koji ide na zvučnike (WASAPI loopback) i računa razinu, frekvencijske pojaseve (FFT) i bas.
/// Kašnjenje je ~10–20 ms, pa svjetlo prati ritam glazbe.
/// </summary>
internal sealed class AudioAnalyzer : IDisposable
{
    public const int FftSize = 1024;
    private const int Ring = 4096;

    private readonly float[] _ring = new float[Ring];
    private int _write;
    private readonly object _lock = new();
    private Thread _thread;
    private volatile bool _stop;
    private long _lastDataTicks;

    private readonly float[] _re = new float[FftSize];
    private readonly float[] _im = new float[FftSize];
    private readonly float[] _window = new float[FftSize];

    public int SampleRate { get; private set; } = 48000;
    public bool Active { get; private set; }

    // ---- detekcija udaraca basa (radi na svakom uzorku, u niti za snimanje) ----
    // Signal ide kroz niskopropusni filtar (~150 Hz, 24 dB/okt.), energija se mjeri u koracima od 5 ms.
    // Udarac = kratkoročna energija basa naglo poraste iznad prosjeka zadnjih ~1,2 s (omjer energija,
    // ne dB, pa ne ovisi o glasnoći). Osjetljivost određuje potreban omjer.
    private double _b0, _b1, _b2, _a1, _a2;                  // koeficijenti biquada
    private double _x1a, _x2a, _y1a, _y2a, _x1b, _x2b, _y1b, _y2b;
    private int _hopLen = 240, _hopN;
    private double _hopAcc;
    private double _eShort, _eLong, _ePeak, _eFull, _fullAcc;
    private double _aLong, _aPeak, _eSum;
    private readonly double[] _eHist = new double[4];
    private int _eHistI;
    private bool _armed = true;
    private long _hopIndex, _lastBeatHop = -1000;
    private int _beatCount;
    private float _bassLevel, _sensitivity = 0.5f;
    // statistika za log.txt
    private int _statBeats, _statHops;
    private double _statMaxRatio, _statSum;
    private long _statFrames;
    private int _statPackets, _statSilent;
    private float _statPeak;

    /// <summary>Broj otkrivenih udaraca basa od pokretanja (raste za 1 na svaki udarac).</summary>
    public int BeatCount => Volatile.Read(ref _beatCount);
    /// <summary>Trenutna jačina basa 0..1 (u odnosu na najglasniji bas zadnjih sekundi).</summary>
    public float BassLevel => Volatile.Read(ref _bassLevel);
    /// <summary>Osjetljivost na udarce basa 0..1 (0,5 = zadano).</summary>
    public float Sensitivity { get => _sensitivity; set => _sensitivity = Math.Clamp(value, 0f, 1f); }

    /// <summary>Potreban omjer kratkoročne i prosječne energije basa za udarac (2,2 … 1,08).</summary>
    private double BeatThreshold => Math.Exp(Math.Log(2.2) + (Math.Log(1.08) - Math.Log(2.2)) * _sensitivity);

    private void InitBass(int rate)
    {
        // RBJ niskopropusni biquad, 150 Hz, Q = 0,707; dva u nizu
        double w = 2 * Math.PI * 150 / rate, cs = Math.Cos(w), al = Math.Sin(w) / (2 * 0.7071);
        double a0 = 1 + al;
        _b0 = (1 - cs) / 2 / a0; _b1 = (1 - cs) / a0; _b2 = _b0;
        _a1 = -2 * cs / a0; _a2 = (1 - al) / a0;
        _x1a = _x2a = _y1a = _y2a = _x1b = _x2b = _y1b = _y2b = 0;
        _hopLen = Math.Max(32, rate / 200);                      // 5 ms
        _hopN = 0; _hopAcc = 0;
        const double hop = 0.005;
        _aLong = 1 - Math.Exp(-hop / 1.2);
        _aPeak = Math.Exp(-hop / 4.0);
        _eShort = _eLong = _ePeak = _eFull = _fullAcc = _eSum = 0;
        Array.Clear(_eHist); _eHistI = 0;
        _armed = true;
    }

    private void ProcessBass(float v)
    {
        double xa = v;
        double ya = _b0 * xa + _b1 * _x1a + _b2 * _x2a - _a1 * _y1a - _a2 * _y2a;
        _x2a = _x1a; _x1a = xa; _y2a = _y1a; _y1a = ya;
        double yb = _b0 * ya + _b1 * _x1b + _b2 * _x2b - _a1 * _y1b - _a2 * _y2b;
        _x2b = _x1b; _x1b = ya; _y2b = _y1b; _y1b = yb;
        _hopAcc += yb * yb;
        _fullAcc += xa * xa;
        if (++_hopN < _hopLen) return;

        double e = _hopAcc / _hopN;
        _eFull += (_fullAcc / _hopN - _eFull) * _aLong;
        _hopAcc = 0; _fullAcc = 0; _hopN = 0;
        _hopIndex++;
        // kratkoročna energija = prosjek zadnja 4 koraka (20 ms, barem jedna perioda basa od 50 Hz)
        _eSum += e - _eHist[_eHistI];
        _eHist[_eHistI] = e;
        _eHistI = (_eHistI + 1) % _eHist.Length;
        _eShort = Math.Max(0, _eSum / _eHist.Length);
        _eLong += (_eShort - _eLong) * _aLong;
        _ePeak = Math.Max(_eShort, _ePeak * _aPeak);

        double thr = BeatThreshold;
        double ratio = _eLong > 1e-12 ? _eShort / _eLong : 0;
        // ne reagira na šum, tihe dijelove ni na glazbu bez basa (bas mora nositi barem ~2 % ukupne energije)
        bool loudEnough = _eShort > 1e-8 && _eShort > _ePeak * 0.03 && _eLong > _eFull * 0.02;
        if (_armed && loudEnough && ratio > thr && _hopIndex - _lastBeatHop >= 36)   // najmanje 180 ms između udaraca
        {
            _armed = false;
            _lastBeatHop = _hopIndex;
            Interlocked.Increment(ref _beatCount);
            _statBeats++;
        }
        else if (!_armed && ratio < 1 + (thr - 1) * 0.5) _armed = true;   // histereza: čeka pad prije novog udarca

        Volatile.Write(ref _bassLevel, _ePeak > 1e-9 ? (float)Math.Sqrt(Math.Min(1, _eShort / _ePeak)) : 0f);

        if (loudEnough) { _statHops++; _statSum += _eShort; _statMaxRatio = Math.Max(_statMaxRatio, ratio); }
    }

    private void LogBassStats()
    {
        // jedan redak svakih 30 s: stižu li uzorci, koliko je glasno i koliko je udaraca basa
        if (_statFrames > 0 && _statPeak < 1e-6f)
            Log.Write("Zvuk: stižu samo nule (digitalna tišina) iako je hvatanje spojeno. Ako glazba svira, uređaj ne daje zvuk za snimanje (npr. Voicemeeter VAIO) – u Postavkama odaberi drugi izlaz ili ulaz (npr. Voicemeeter Out B1 ili stvarne zvučnike).");
        string bass = _statHops > 0 ? $"{10 * Math.Log10(Math.Max(1e-12, _statSum / _statHops)):0} dBFS" : "tiho";
        double peakDb = 20 * Math.Log10(Math.Max(1e-6, _statPeak));
        Log.Write($"Zvuk: {_statPackets} paketa ({_statSilent} tihih), {_statFrames} uzoraka u 30 s, vrh {peakDb:0} dBFS, bas {bass}, udaraca basa {_statBeats}, najveći omjer {_statMaxRatio:0.00} (prag {BeatThreshold:0.00}, osjetljivost {_sensitivity * 100:0})");
        _statBeats = _statHops = 0; _statSum = _statMaxRatio = 0; _statFrames = 0; _statPeak = 0; _statPackets = _statSilent = 0;
    }

    public AudioAnalyzer()
    {
        for (int i = 0; i < FftSize; i++)
            _window[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (FftSize - 1)));
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(Loop) { IsBackground = true, Name = "Zvuk (loopback)", Priority = ThreadPriority.AboveNormal };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    private void Loop()
    {
        while (!_stop)
        {
            try { Capture(); }
            catch (Exception ex) { Log.Write("Zvuk (loopback): " + ex.Message); }
            Active = false;
            for (int i = 0; i < 20 && !_stop; i++) Thread.Sleep(100);
        }
    }

    private static void Check(int hr)
    {
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
    }

    private static readonly Guid FloatSubtype = new("00000003-0000-0010-8000-00aa00389b71");

    private void Capture()
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        IMMDevice dev = null;
        IAudioClient client = null;
        IAudioCaptureClient cap = null;
        try
        {
            dev = AudioDevices.Open(en, out string deviceName);
            dev.GetId(out string deviceId);
            bool isInput = AudioDevices.IsCapture(dev);   // ulaz (npr. Voicemeeter Out B1): snima se izravno, bez loopbacka
            string wanted = AudioDevices.SelectedId;
            Guid iidClient = typeof(IAudioClient).GUID;
            Check(dev.Activate(ref iidClient, 23, IntPtr.Zero, out object o));
            client = (IAudioClient)o;

            Check(client.GetMixFormat(out IntPtr pwfx));
            WAVEFORMATEX fmt;
            bool isFloat;
            try
            {
                fmt = Marshal.PtrToStructure<WAVEFORMATEX>(pwfx);
                isFloat = fmt.wFormatTag == 3;
                if (fmt.wFormatTag == 0xFFFE && fmt.cbSize >= 22)
                {
                    var sub = new byte[16];
                    Marshal.Copy(pwfx + 24, sub, 0, 16);
                    isFloat = new Guid(sub) == FloatSubtype;
                }
                // 20 ms međuspremnik; izlaz se hvata kao loopback, ulaz izravno
                Check(client.Initialize(0 /* shared */, isInput ? 0 : 0x00020000 /* LOOPBACK */, 200_000, 0, pwfx, IntPtr.Zero));
            }
            finally
            {
                Marshal.FreeCoTaskMem(pwfx);
            }

            Guid iidCap = typeof(IAudioCaptureClient).GUID;
            Check(client.GetService(ref iidCap, out object co));
            cap = (IAudioCaptureClient)co;
            Check(client.Start());

            SampleRate = fmt.nSamplesPerSec;
            int channels = Math.Max(1, (int)fmt.nChannels);
            int bits = fmt.wBitsPerSample;
            lock (_lock) InitBass(SampleRate);
            Active = true;
            Log.Write($"Zvuk ({(isInput ? "ulaz" : "loopback")}): \"{deviceName}\" {SampleRate} Hz, {channels} kan., {bits} bit{(isFloat ? " float" : "")}");

            var fbuf = new float[0];
            var sbuf = new short[0];
            var ibuf = new int[0];
            var check = Stopwatch.StartNew();
            var stats = Stopwatch.StartNew();

            while (!_stop)
            {
                Thread.Sleep(4);
                Check(cap.GetNextPacketSize(out uint packet));
                while (packet > 0)
                {
                    Check(cap.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _));
                    int n = (int)frames * channels;
                    bool silent = (flags & 0x2) != 0;
                    lock (_lock)
                    {
                        _statPackets++;
                        if (silent || n == 0)
                        {
                            _statSilent++;
                            for (int f = 0; f < frames; f++) Push(0);
                        }
                        else if (isFloat && bits == 32)
                        {
                            if (fbuf.Length < n) fbuf = new float[n];
                            Marshal.Copy(data, fbuf, 0, n);
                            for (int f = 0; f < frames; f++)
                            {
                                float m = 0;
                                for (int c = 0; c < channels; c++) m += fbuf[f * channels + c];
                                Push(m / channels);
                            }
                        }
                        else if (bits == 16)
                        {
                            if (sbuf.Length < n) sbuf = new short[n];
                            Marshal.Copy(data, sbuf, 0, n);
                            for (int f = 0; f < frames; f++)
                            {
                                float m = 0;
                                for (int c = 0; c < channels; c++) m += sbuf[f * channels + c] / 32768f;
                                Push(m / channels);
                            }
                        }
                        else if (bits == 32)
                        {
                            if (ibuf.Length < n) ibuf = new int[n];
                            Marshal.Copy(data, ibuf, 0, n);
                            for (int f = 0; f < frames; f++)
                            {
                                float m = 0;
                                for (int c = 0; c < channels; c++) m += ibuf[f * channels + c] / 2147483648f;
                                Push(m / channels);
                            }
                        }
                        _lastDataTicks = Stopwatch.GetTimestamp();
                    }
                    Check(cap.ReleaseBuffer(frames));
                    Check(cap.GetNextPacketSize(out packet));
                }

                if (stats.ElapsedMilliseconds > 30000)
                {
                    stats.Restart();
                    lock (_lock) LogBassStats();
                }

                // promjena izlaza (zadani u Windowsima ili odabrani u Postavkama) → ponovno spajanje
                if (check.ElapsedMilliseconds > 3000)
                {
                    check.Restart();
                    if (AudioDevices.SelectedId != wanted) { Log.Write("Zvuk: odabran drugi izlaz, ponovno spajanje."); return; }
                    if (string.IsNullOrEmpty(wanted) && en.GetDefaultAudioEndpoint(0, 1, out IMMDevice now) >= 0 && now != null)
                    {
                        now.GetId(out string nowId);
                        Marshal.ReleaseComObject(now);
                        if (nowId != deviceId) { Log.Write("Zvuk: promijenjen zadani izlaz, ponovno spajanje."); return; }
                    }
                }
            }
        }
        finally
        {
            try { client?.Stop(); } catch { }
            if (cap != null) Marshal.ReleaseComObject(cap);
            if (client != null) Marshal.ReleaseComObject(client);
            if (dev != null) Marshal.ReleaseComObject(dev);
            Marshal.ReleaseComObject(en);
        }
    }

    private void Push(float v)
    {
        _ring[_write] = v;
        _write = (_write + 1) % Ring;
        _statFrames++;
        float av = Math.Abs(v);
        if (av > _statPeak) _statPeak = av;
        ProcessBass(v);
    }

    /// <summary>
    /// Analiza zadnjih ~21 ms zvuka. bands: logaritamski pojasevi 40 Hz – 16 kHz, 0..1.
    /// level: glasnoća 0..1, bass: energija 40–160 Hz 0..1. Vraća false ako nema zvuka.
    /// </summary>
    public bool Analyze(float[] bands, out float level, out float bass)
    {
        level = bass = 0;
        Array.Clear(bands);
        if (!Active) return false;
        double age = (Stopwatch.GetTimestamp() - Interlocked.Read(ref _lastDataTicks)) / (double)Stopwatch.Frequency;

        float peak = 0;
        lock (_lock)
        {
            int start = (_write - FftSize + Ring) % Ring;
            for (int i = 0; i < FftSize; i++)
            {
                float v = _ring[(start + i) % Ring];
                if (i >= FftSize - 512) peak = Math.Max(peak, Math.Abs(v));
                _re[i] = v * _window[i];
                _im[i] = 0;
            }
        }
        if (age > 0.5) return false;

        level = Math.Min(1f, peak);
        Fft(_re, _im);

        float binHz = SampleRate / (float)FftSize;
        int half = FftSize / 2;
        double lo = 40, hi = Math.Min(16000, SampleRate / 2.0 - binHz);
        int nb = bands.Length;
        for (int b = 0; b < nb; b++)
        {
            double f0 = lo * Math.Pow(hi / lo, b / (double)nb);
            double f1 = lo * Math.Pow(hi / lo, (b + 1) / (double)nb);
            int i0 = Math.Clamp((int)(f0 / binHz), 1, half - 1);
            int i1 = Math.Clamp((int)Math.Ceiling(f1 / binHz), i0 + 1, half);
            float m = 0;
            for (int i = i0; i < i1; i++) m = Math.Max(m, Mag(i));
            bands[b] = DbScale(m);
        }

        int b0 = Math.Max(1, (int)(40 / binHz)), b1 = Math.Max(b0 + 1, (int)(160 / binHz));
        float bm = 0;
        for (int i = b0; i <= b1 && i < half; i++) bm = Math.Max(bm, Mag(i));
        bass = DbScale(bm);
        return true;
    }

    private float Mag(int i) => (float)Math.Sqrt(_re[i] * _re[i] + _im[i] * _im[i]) / (FftSize / 4f);

    // -54 dB .. 0 dB → 0..1
    private static float DbScale(float m)
    {
        if (m <= 1e-6f) return 0;
        float db = 20f * (float)Math.Log10(m);
        return Math.Clamp((db + 54f) / 54f, 0f, 1f);
    }

    private static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            float wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = a + len / 2;
                    float xr = re[b] * cr - im[b] * ci;
                    float xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi;
                    re[a] += xr; im[a] += xi;
                    float t = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr;
                    cr = t;
                }
            }
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread?.Join(500);
    }
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int Item(int index, out IMMDevice device);
}

[ComImport, Guid("1BE09788-6894-4089-8586-9A2A6C265AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMEndpoint
{
    [PreserveSig] int GetDataFlow(out int flow);
}

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
    [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
}

[StructLayout(LayoutKind.Sequential)]
internal struct PROPERTYKEY
{
    public Guid fmtid;
    public int pid;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PROPVARIANT
{
    public ushort vt;
    public ushort r1, r2, r3;
    public IntPtr p;
    public IntPtr p2;
}

/// <summary>
/// Izlazni uređaji zvuka (zvučnici, slušalice …) i izbor s kojeg zvučni efekti hvataju zvuk.
/// SelectedId = null ili prazno → zadani izlaz u Windowsima.
/// </summary>
internal static class AudioDevices
{
    private static volatile string _selected;
    public static string SelectedId { get => _selected; set => _selected = string.IsNullOrWhiteSpace(value) ? null : value; }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pvar);

    private static PROPERTYKEY FriendlyName => new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };

    /// <summary>Svi aktivni izlazni uređaji, pa ulazi (snimanje): (Id, ime, je li ulaz).</summary>
    public static List<(string Id, string Name, bool Input)> List()
    {
        var list = new List<(string, string, bool)>();
        IMMDeviceEnumerator en = null;
        try
        {
            en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            foreach (int flow in new[] { 0 /* eRender */, 1 /* eCapture */ })
            {
                if (en.EnumAudioEndpoints(flow, 1 /* ACTIVE */, out IntPtr pc) < 0 || pc == IntPtr.Zero) continue;
                var col = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(pc);
                Marshal.Release(pc);
                col.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    if (col.Item(i, out IMMDevice d) < 0 || d == null) continue;
                    try
                    {
                        d.GetId(out string id);
                        list.Add((id, NameOf(d) ?? id, flow == 1));
                    }
                    finally { Marshal.ReleaseComObject(d); }
                }
                Marshal.ReleaseComObject(col);
            }
        }
        catch (Exception ex) { Log.Write("Zvuk: popis uređaja nije uspio: " + ex.Message); }
        finally { if (en != null) Marshal.ReleaseComObject(en); }
        return list;
    }

    /// <summary>Je li uređaj ulaz (snimanje), a ne izlaz.</summary>
    public static bool IsCapture(IMMDevice d)
    {
        try { return d is IMMEndpoint ep && ep.GetDataFlow(out int flow) >= 0 && flow == 1; }
        catch { return false; }
    }

    public static string NameOf(IMMDevice d)
    {
        try
        {
            if (d.OpenPropertyStore(0 /* STGM_READ */, out IntPtr ps) < 0 || ps == IntPtr.Zero) return null;
            var store = (IPropertyStore)Marshal.GetObjectForIUnknown(ps);
            Marshal.Release(ps);
            try
            {
                var key = FriendlyName;
                if (store.GetValue(ref key, out PROPVARIANT v) < 0) return null;
                try { return v.vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(v.p) : null; }
                finally { PropVariantClear(ref v); }
            }
            finally { Marshal.ReleaseComObject(store); }
        }
        catch { return null; }
    }

    /// <summary>Otvara odabrani izlaz; ako ga nema (isključen, odspojen) ili nije odabran, zadani izlaz u Windowsima.</summary>
    public static IMMDevice Open(IMMDeviceEnumerator en, out string name)
    {
        string id = SelectedId;
        if (id != null && en.GetDevice(id, out IMMDevice d) >= 0 && d != null)
        {
            if (d.GetState(out int st) >= 0 && st == 1 /* ACTIVE */)
            {
                name = NameOf(d) ?? id;
                return d;
            }
            Marshal.ReleaseComObject(d);
            if (_warned != id) { _warned = id; Log.Write("Zvuk: odabrani izlaz nije aktivan, koristim zadani izlaz u Windowsima."); }
        }
        Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out IMMDevice def));
        name = (NameOf(def) ?? "?") + " (zadani)";
        return def;
    }

    private static string _warned;
}

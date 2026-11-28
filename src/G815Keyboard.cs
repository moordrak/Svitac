namespace Svitac;

/// <summary>
/// Visoka razina upravljanja tipkovnicom G815 preko HID++ 2.0.
/// Indeksi značajki se otkrivaju dinamički, pa se ništa ne pretpostavlja "na slijepo".
/// </summary>
public sealed class G815Keyboard : IDisposable
{
    public const ushort LogitechVid = 0x046D;

    // G815 = 0xC33F. G915 / G915 TKL žičano koriste isti protokol, pa ih dopuštamo kao bonus.
    public static readonly ushort[] SupportedPids = { 0xC33F, 0xC33E, 0xC343 };

    // HID++ 2.0 značajke
    private const ushort FeatDeviceName = 0x0005;
    private const ushort FeatGKeys = 0x8010;
    private const ushort FeatMKeys = 0x8020;
    private const ushort FeatMR = 0x8030;
    private const ushort FeatPerKeyLighting = 0x8081;
    private const ushort FeatOnboardProfiles = 0x8100;

    private readonly object _lock = new();
    private HidppDevice _dev;
    private byte _perKey, _onboard, _gkeys, _mkeys, _mr;
    private int _gMask;

    public bool IsConnected => _dev != null;
    public string DeviceName { get; private set; } = "";
    public string FeatureSummary { get; private set; } = "";
    public bool HasGKeys => _gkeys != 0;

    public event Action<int> GKeyDown;   // 1..5
    public event Action<int> GKeyUp;     // 1..5
    public event Action<int> MKeyPressed; // 1..3
    public event Action MrPressed;
    public event Action Disconnected;

    public bool TryConnect(out string error)
    {
        error = null;
        lock (_lock)
        {
            if (_dev != null) return true;
            List<HidDeviceInfo> all;
            try { all = HidEnumerator.Enumerate(LogitechVid); }
            catch (Exception ex) { error = L.T("Enumeracija HID uređaja nije uspjela: ") + ex.Message; return false; }

            var candidates = all
                .Where(d => SupportedPids.Contains(d.ProductId) && d.OutputReportLength == 20)
                .OrderByDescending(d => d.UsagePage == 0xFF43)
                .ThenByDescending(d => d.Usage == 0x0602)
                .ToList();

            if (candidates.Count == 0)
            {
                error = all.Any(d => SupportedPids.Contains(d.ProductId))
                    ? L.T("Tipkovnica je pronađena, ali bez HID++ sučelja.")
                    : L.T("Tipkovnica G815 nije pronađena (je li spojena USB kabelom?).");
                return false;
            }

            foreach (var c in candidates)
            {
                Log.Write("Pokušavam: " + c);
                HidppDevice dev = null;
                try
                {
                    var stream = HidStream.Open(c);
                    dev = new HidppDevice(stream);
                    dev.Notification += OnNotification;
                    dev.ErrorReceived += OnDeviceError;
                    dev.Start();

                    byte perKey = dev.GetFeatureIndex(FeatPerKeyLighting);
                    if (perKey == 0) throw new InvalidOperationException(L.T("Uređaj ne podržava per-key osvjetljenje (0x8081)."));

                    _perKey = perKey;
                    _onboard = SafeIndex(dev, FeatOnboardProfiles);
                    _gkeys = SafeIndex(dev, FeatGKeys);
                    _mkeys = SafeIndex(dev, FeatMKeys);
                    _mr = SafeIndex(dev, FeatMR);
                    FeatureSummary = $"perKey=0x{_perKey:X2} onboard=0x{_onboard:X2} gkeys=0x{_gkeys:X2} mkeys=0x{_mkeys:X2} mr=0x{_mr:X2}";
                    Log.Write("Značajke: " + FeatureSummary);

                    DeviceName = ReadName(dev) ?? $"Logitech 0x{c.ProductId:X4}";

                    // Host (softverski) način: isključuje ugrađene profile i efekte.
                    if (_onboard != 0) TryRun(() => dev.Request(_onboard, 1, 0x02), "host način");
                    // Preusmjeri G/M/MR tipke prema ovom programu.
                    if (_gkeys != 0) TryRun(() => dev.Request(_gkeys, 2, 0x01), "G tipke");

                    _gMask = 0;
                    ResetSendState();
                    dev.Disconnected += OnDeviceDisconnected;
                    _dev = dev;
                    Log.Write("Spojeno: " + DeviceName);
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Write("Neuspjelo: " + ex.Message);
                    error = ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception
                        ? L.T("Uređaj je zauzet. Zatvori Logitech G HUB (i u trayu) pa pokušaj ponovno. (") + ex.Message + ")"
                        : ex.Message;
                    if (dev != null)
                    {
                        dev.Notification -= OnNotification;
                        dev.Dispose();
                    }
                }
            }
            return false;
        }
    }

    private static byte SafeIndex(HidppDevice dev, ushort feature)
    {
        try { return dev.GetFeatureIndex(feature); }
        catch (Exception ex) { Log.Write($"Značajka 0x{feature:X4}: {ex.Message}"); return 0; }
    }

    private static void TryRun(Action a, string what)
    {
        try { a(); }
        catch (Exception ex) { Log.Write($"{what}: {ex.Message}"); }
    }

    internal static string ReadName(HidppDevice dev)
    {
        try
        {
            byte idx = dev.GetFeatureIndex(FeatDeviceName);
            if (idx == 0) return null;
            int len = dev.Request(idx, 0)[0];
            var chars = new List<byte>();
            while (chars.Count < len)
            {
                var part = dev.Request(idx, 1, (byte)chars.Count);
                int take = Math.Min(part.Length, len - chars.Count);
                if (take <= 0) break;
                chars.AddRange(part.Take(take));
            }
            return System.Text.Encoding.ASCII.GetString(chars.ToArray()).TrimEnd('\0', ' ');
        }
        catch
        {
            return null;
        }
    }

    private void OnDeviceDisconnected()
    {
        lock (_lock)
        {
            if (_dev != null)
            {
                _dev.Notification -= OnNotification;
                _dev.Dispose();
                _dev = null;
            }
        }
        Log.Write("Tipkovnica odspojena.");
        Disconnected?.Invoke();
    }

    private void OnNotification(byte feature, byte function, byte[] p)
    {
        if (p.Length == 0) return;
        if (_gkeys != 0 && feature == _gkeys)
        {
            int mask = p[0] | (p.Length > 1 ? p[1] << 8 : 0);
            int changed = mask ^ _gMask;
            _gMask = mask;
            for (int i = 0; i < 16; i++)
            {
                int bit = 1 << i;
                if ((changed & bit) == 0) continue;
                if ((mask & bit) != 0) GKeyDown?.Invoke(i + 1);
                else GKeyUp?.Invoke(i + 1);
            }
        }
        else if (_mkeys != 0 && feature == _mkeys)
        {
            for (int i = 0; i < 3; i++)
                if ((p[0] & (1 << i)) != 0) MKeyPressed?.Invoke(i + 1);
        }
        else if (_mr != 0 && feature == _mr)
        {
            if (p[0] != 0) MrPressed?.Invoke();
        }
    }

    /// <summary>Lampice M1/M2/M3 (bitmaska: 1=M1, 2=M2, 4=M3).</summary>
    public void SetMLeds(int mask)
    {
        var d = _dev;
        if (d == null || _mkeys == 0) return;
        try { d.Request(_mkeys, 1, (byte)mask); } catch (Exception ex) { Log.Write("M LED: " + ex.Message); }
    }

    public void SetMrLed(bool on)
    {
        var d = _dev;
        if (d == null || _mr == 0) return;
        try { d.Request(_mr, 0, (byte)(on ? 1 : 0)); } catch (Exception ex) { Log.Write("MR LED: " + ex.Message); }
    }

    /// <summary>Broj paketa poslanih u zadnjem okviru (za dijagnostiku u statusnoj traci).</summary>
    public int LastPacketCount { get; private set; }
    /// <summary>Ukupan broj odgovora "zauzeto" (0x08) od spajanja.</summary>
    public int BusyRetries => Volatile.Read(ref _busyTotal);
    private int _busyTotal;

    // ---- Način slanja boja (sam se prilagođava stvarnoj tipkovnici) ----
    // Kao u OpenRGB-u: svaki paket boja tipkovnica potvrđuje odgovorom s istim softverskim ID-om.
    // OpenRGB nakon svakog paketa čeka taj odgovor; ovdje smije biti nekoliko paketa "u letu" (prozor),
    // a prozor se smanji na 1 čim tipkovnica javi "zauzeto". Tako se njezin red nikad ne prepuni.
    private volatile bool _ackMode = true;
    // Nepuni paketi završavaju bajtom 0xFF ("kraj podataka", kao u OpenRGB-u), pa ne treba punilo
    // drugim tipkama ni slanje samo punih velikih paketa. Ako ih tipkovnica ipak odbija, vraća se stari način.
    private volatile bool _terminator = true;
    private int _termAccepted, _termRejected, _timeoutsInRow;
    private int _window = 2, _okInRow;
    private const int MaxWindow = 4;
    private const int AckTimeoutMs = 40;
    private readonly object _sendLock = new();

    private readonly record struct Packet(byte Fn, byte[] Args, bool Partial);

    private void ResetSendState()
    {
        _ackMode = true;
        _terminator = true;
        _termAccepted = _termRejected = _timeoutsInRow = _okInRow = 0;
        _window = 2;
        _msPerPacket = 4;
        Interlocked.Exchange(ref _busyTotal, 0);
    }

    /// <summary>
    /// Šalje promijenjene boje. Tipke iste boje grupiraju se u veliki paket (funkcija 6: boja + do 13 tipki),
    /// ostale idu malim paketima (funkcija 1: 4× tipka + boja). Na kraju ide "commit" (funkcija 7).
    /// Vraća se tek kad je tipkovnica potvrdila sve pakete, pa se sljedeći okvir nikad ne gomila iza ovoga.
    /// </summary>
    public void SendColors(IReadOnlyList<(byte Zone, Color Color)> changes) => SendColors(changes, null);

    /// <param name="current">trenutne boje svih tipki – samo za stari način (punilo malih paketa)</param>
    public void SendColors(IReadOnlyList<(byte Zone, Color Color)> changes, IReadOnlyList<(byte Zone, Color Color)> current)
    {
        var dev = _dev;
        if (dev == null || _perKey == 0 || changes.Count == 0) return;
        if (changes.Any(c => _zoneBad[c.Zone])) changes = changes.Where(c => !_zoneBad[c.Zone]).ToList();
        if (changes.Count == 0) return;

        lock (_sendLock)
        {
            List<Packet> packets = null;
            if (_terminator && _ackMode)
            {
                // tipkovnica obradi samo ograničen broj paketa u sekundi (izmjereno), pa okvir dobiva
                // najviše onoliko paketa koliko stane u vrijeme jednog okvira
                int budget = Math.Clamp((int)(FrameBudgetMs / Math.Max(0.5, _msPerPacket)), MinPackets, 200);
                packets = BuildBudgetPackets(changes, budget);
            }
            packets ??= BuildPackets(changes, current);

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_ackMode) SendAcked(dev, packets);
            else SendUnacked(dev, packets);
            Commit(dev);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (_ackMode && packets.Count > 0)
                _msPerPacket = _msPerPacket * 0.8 + ms / (packets.Count + 1) * 0.2;
            LastPacketCount = packets.Count + 1;
        }
    }

    /// <summary>Vrijeme za jedan okvir (ms); postavlja ga osvjetljenje prema FPS-u.</summary>
    public volatile int FrameBudgetMs = 50;
    /// <summary>Izmjereno prosječno vrijeme obrade jednog paketa na tipkovnici (ms).</summary>
    public double MsPerPacket => _msPerPacket;
    private double _msPerPacket = 4;
    private const int MinPackets = 4;
    private int _rotate;

    /// <summary>
    /// Paketi za okvir s ograničenim brojem paketa. Ako točne boje traže više paketa nego što stane u okvir,
    /// tipke se poredaju po nijansi i susjedne slične boje spoje u veliki paket (do 13 tipki, prosječna boja).
    /// Dopuštena razlika boja raste samo koliko treba. Ako ni tada ne stane, ovaj okvir dobiva dio tipki
    /// (svaki put drugi dio), a ostale idu u idućem okviru. Tako animacija ostaje glatka, a tipkovnica ne zaostaje.
    /// </summary>
    private List<Packet> BuildBudgetPackets(IReadOnlyList<(byte Zone, Color Color)> changes, int budget)
    {
        var items = changes
            .Select(c => (c.Zone, c.Color, Key: SortKey(c.Color)))
            .OrderBy(x => x.Key)
            .Select(x => (x.Zone, x.Color))
            .ToList();

        // ako ni najgrublje spajanje (13 tipki po paketu) ne stane, šalje se dio tipki, svaki okvir drugi
        int maxKeys = budget * 13;
        if (items.Count > maxKeys)
        {
            var byZone = changes.ToList();
            int start = _rotate % byZone.Count;
            var take = new HashSet<byte>();
            for (int i = 0; i < maxKeys; i++) take.Add(byZone[(start + i) % byZone.Count].Zone);
            _rotate = (start + maxKeys) % byZone.Count;
            foreach (var c in byZone) if (!take.Contains(c.Zone)) _rejected.Enqueue(c.Zone);   // idu u idućem okviru
            items = items.Where(x => take.Contains(x.Zone)).ToList();
        }

        // najmanja dopuštena razlika boja (zbroj |dR|+|dG|+|dB|) s kojom paketi stanu u okvir
        int lo = 0, hi = 765;
        if (Chunk(items, 0, null) > budget)
        {
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Chunk(items, mid, null) <= budget) hi = mid; else lo = mid + 1;
            }
        }
        var packets = new List<Packet>();
        Chunk(items, lo, packets);
        return packets;
    }

    /// <summary>Slaže pakete uz dopuštenu razliku boja; vraća broj paketa (i puni listu ako je zadana).</summary>
    private static int Chunk(List<(byte Zone, Color Color)> items, int tolerance, List<Packet> output)
    {
        int bigs = 0;
        var singles = new List<(byte Zone, Color Color)>();
        int i = 0;
        while (i < items.Count)
        {
            var c0 = items[i].Color;
            int j = i + 1;
            while (j < items.Count && j - i < 13 && Dist(c0, items[j].Color) <= tolerance) j++;
            int n = j - i;
            if (n >= 3)
            {
                bigs++;
                if (output != null)
                {
                    int r = 0, g = 0, b = 0;
                    for (int k = i; k < j; k++) { r += items[k].Color.R; g += items[k].Color.G; b += items[k].Color.B; }
                    var a = new byte[16];
                    a[0] = (byte)(r / n); a[1] = (byte)(g / n); a[2] = (byte)(b / n);
                    for (int k = 0; k < n; k++) a[3 + k] = items[i + k].Zone;
                    if (n < 13) a[3 + n] = 0xFF;
                    output.Add(new Packet(6, a, n < 13));
                }
            }
            else
            {
                for (int k = i; k < j; k++) singles.Add(items[k]);
            }
            i = j;
        }
        if (output != null)
        {
            for (int k = 0; k < singles.Count; k += 4)
            {
                var a = new byte[16];
                int n = Math.Min(4, singles.Count - k);
                for (int m = 0; m < n; m++)
                {
                    var (zone, col) = singles[k + m];
                    a[m * 4] = zone; a[m * 4 + 1] = col.R; a[m * 4 + 2] = col.G; a[m * 4 + 3] = col.B;
                }
                if (n < 4) a[n * 4] = 0xFF;
                output.Add(new Packet(1, a, n < 4));
            }
        }
        return bigs + (singles.Count + 3) / 4;
    }

    private static int Dist(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    /// <summary>Redoslijed za spajanje: sive/crne po svjetlini, ostale po nijansi pa svjetlini.</summary>
    private static double SortKey(Color c)
    {
        float sat = c.GetSaturation(), bri = c.GetBrightness();
        if (sat < 0.15f || bri < 0.06f) return -1000 + bri * 100;
        return c.GetHue() * 1000 + bri * 100;
    }

    private List<Packet> BuildPackets(IReadOnlyList<(byte Zone, Color Color)> changes, IReadOnlyList<(byte Zone, Color Color)> current)
    {
        bool term = _terminator;
        var packets = new List<Packet>();
        var singles = new List<(byte Zone, Color Color)>();
        // kod animacija (puno promjena) gotovo iste boje idu u isti veliki paket: manje paketa, a razlika se ne vidi
        int q = changes.Count > 40 ? 2 : 0;
        foreach (var group in changes.GroupBy(c => ((c.Color.R >> q) << 16) | ((c.Color.G >> q) << 8) | (c.Color.B >> q)))
        {
            var list = group.ToList();
            var col = list[0].Color;
            int i = 0;
            if (term)
            {
                // kao OpenRGB: boja s više od 4 tipke ide velikim paketom; nepun paket završava s 0xFF.
                // Ostatak od 1–2 tipke ide malim paketima (tamo dijele mjesto s drugim bojama).
                if (list.Count > 4)
                {
                    while (list.Count - i >= 3)
                    {
                        int n = Math.Min(13, list.Count - i);
                        var a = new byte[16];
                        a[0] = col.R; a[1] = col.G; a[2] = col.B;
                        for (int j = 0; j < n; j++) a[3 + j] = list[i + j].Zone;
                        if (n < 13) a[3 + n] = 0xFF;
                        packets.Add(new Packet(6, a, n < 13));
                        i += n;
                    }
                }
            }
            else
            {
                // stari način: veliki paket samo pun (13 tipki), jer G815 odbija nule na praznim mjestima
                int full = list.Count / 13 * 13;
                for (; i < full; i += 13)
                {
                    var a = new byte[16];
                    a[0] = col.R; a[1] = col.G; a[2] = col.B;
                    for (int j = 0; j < 13; j++) a[3 + j] = list[i + j].Zone;
                    packets.Add(new Packet(6, a, false));
                }
            }
            for (; i < list.Count; i++) singles.Add(list[i]);
        }

        if (!term && singles.Count % 4 != 0 && current != null)
        {
            // stari način: prazna mjesta malog paketa pune se drugim tipkama s njihovom trenutnom bojom
            var changed = new HashSet<byte>(changes.Select(c => c.Zone));
            foreach (var f in current)
            {
                if (singles.Count % 4 == 0) break;
                if (f.Zone == 0 || changed.Contains(f.Zone) || _zoneBad[f.Zone]) continue;
                singles.Add(f);
                changed.Add(f.Zone);
            }
        }
        for (int i = 0; i < singles.Count; i += 4)
        {
            var a = new byte[16];
            int n = Math.Min(4, singles.Count - i);
            for (int j = 0; j < n; j++)
            {
                var (zone, col) = singles[i + j];
                a[j * 4] = zone;
                a[j * 4 + 1] = col.R;
                a[j * 4 + 2] = col.G;
                a[j * 4 + 3] = col.B;
            }
            if (n < 4 && term) a[n * 4] = 0xFF;
            packets.Add(new Packet(1, a, n < 4));
        }
        return packets;
    }

    private byte NextSw()
    {
        // softverski ID 1–9 (0x0A i 0x0B koriste drugi zahtjevi), po njemu se zna koji je paket potvrđen ili odbijen
        _sw = (byte)(_sw % 9 + 1);
        return _sw;
    }

    /// <summary>Slanje s potvrdom: najviše <see cref="_window"/> nepotvrđenih paketa odjednom.</summary>
    private void SendAcked(HidppDevice dev, List<Packet> packets)
    {
        var queue = new Queue<(int Idx, int Tries)>();
        for (int i = 0; i < packets.Count; i++) queue.Enqueue((i, 0));
        var flight = new Queue<(int Idx, int Tries, int Key, Task<byte[]> Task)>();
        try
        {
            while (queue.Count > 0 || flight.Count > 0)
            {
                while (flight.Count < _window && queue.Count > 0)
                {
                    var (idx, tries) = queue.Dequeue();
                    var p = packets[idx];
                    byte sw = NextSw();
                    lock (_recent) _recent[sw] = (p.Fn, p.Args);
                    if (tries == 0) CountSent(p.Fn, p.Args);
                    var t = dev.SendTracked(_perKey, p.Fn, p.Args, sw, out int key);
                    flight.Enqueue((idx, tries, key, t));
                }

                var f = flight.Dequeue();
                var pk = packets[f.Idx];
                bool done;
                try
                {
                    done = f.Task.Wait(AckTimeoutMs);
                }
                catch (AggregateException ae) when (ae.InnerException is HidppException he)
                {
                    _timeoutsInRow = 0;
                    _okInRow = 0;
                    if (he.ErrorCode == 0x08)
                    {
                        // zauzeto: tipkovnica još obrađuje prethodne pakete. Uspori (prozor 1), kratko pričekaj
                        // i pošalji isti paket ponovno. Ostale tipke se ne diraju.
                        Interlocked.Increment(ref _busyTotal);
                        _window = 1;
                        if (f.Tries < 6)
                        {
                            Thread.Sleep(1 + f.Tries);
                            queue.Enqueue((f.Idx, f.Tries + 1));
                        }
                        else Reject(pk);
                    }
                    else if (he.ErrorCode == 0x02) OnInvalid(pk, (byte)(f.Key & 0xFF));
                    else
                    {
                        Reject(pk);
                        LogOnce(_perKey, (byte)(f.Key & 0xFF), he.ErrorCode);
                    }
                    continue;
                }
                catch (AggregateException ae) when (ae.InnerException != null)
                {
                    throw ae.InnerException;
                }

                if (!done)
                {
                    // potvrda nije stigla: smatraj paket poslanim. Ako se to ponavlja, ova tipkovnica
                    // ne potvrđuje pakete pa se prelazi na slanje bez čekanja (s razmakom).
                    dev.CancelTracked(f.Key);
                    if (++_timeoutsInRow >= 6)
                    {
                        _ackMode = false;
                        Log.Write("Tipkovnica ne potvrđuje pakete boja, prelazim na slanje bez čekanja potvrde.");
                        var rest = flight.Select(x => packets[x.Idx]).Concat(queue.Select(x => packets[x.Idx])).ToList();
                        foreach (var x in flight) dev.CancelTracked(x.Key);
                        flight.Clear();
                        queue.Clear();
                        SendUnacked(dev, rest);
                        return;
                    }
                    continue;
                }

                _timeoutsInRow = 0;
                if (pk.Partial && _terminator) Interlocked.Increment(ref _termAccepted);
                // dok tipkovnica stiže, prozor se polako širi
                if (++_okInRow >= 24 && _window < MaxWindow)
                {
                    _window++;
                    _okInRow = 0;
                }
            }
        }
        finally
        {
            foreach (var f in flight) dev.CancelTracked(f.Key);
        }
    }

    /// <summary>Stari način: slanje bez čekanja potvrde, s kratkim stankama. Greške stižu asinkrono.</summary>
    private void SendUnacked(HidppDevice dev, List<Packet> packets)
    {
        Interlocked.Exchange(ref _busyInFrame, 0);
        bool pace = DateTime.UtcNow < _paceUntil;
        int sent = 0;
        foreach (var p in packets)
        {
            if (sent > 0 && (pace ? sent % 2 == 0 : sent % 4 == 0)) Thread.Sleep(1);
            byte sw = NextSw();
            lock (_recent) _recent[sw] = (p.Fn, p.Args);
            CountSent(p.Fn, p.Args);
            dev.Send(_perKey, p.Fn, p.Args, sw);
            sent++;
        }
        if (Volatile.Read(ref _busyInFrame) > 0) _paceUntil = DateTime.UtcNow.AddSeconds(2);
    }

    private void Commit(HidppDevice dev)
    {
        // commit: pričekaj potvrdu (kao OpenRGB), ali izostanak potvrde nije greška
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                dev.Request(_perKey, 7, Array.Empty<byte>(), 50);
                break;
            }
            catch (TimeoutException)
            {
                break;
            }
            catch (HidppException ex) when (ex.ErrorCode == 0x08)
            {
                Interlocked.Increment(ref _busyTotal);
                Thread.Sleep(2 + attempt * 2);
            }
        }
    }

    /// <summary>Zone u paketu (do bajta 0xFF "kraj podataka").</summary>
    private static IEnumerable<byte> ZonesOf(byte fn, byte[] a)
    {
        if (fn == 6)
        {
            for (int j = 3; j < 16; j++)
            {
                if (a[j] == 0xFF) yield break;
                if (a[j] != 0) yield return a[j];
            }
        }
        else
        {
            for (int j = 0; j < 4; j++)
            {
                byte z = a[j * 4];
                if (z == 0xFF) yield break;
                if (z != 0) yield return z;
            }
        }
    }

    private void Reject(Packet p)
    {
        foreach (byte z in ZonesOf(p.Fn, p.Args))
            if (!_zoneBad[z]) _rejected.Enqueue(z);
    }

    /// <summary>Greška 0x02 (neispravan argument) na paket poslan s potvrdom.</summary>
    private void OnInvalid(Packet p, byte fnSw)
    {
        if (p.Partial && _terminator && Volatile.Read(ref _termAccepted) == 0)
        {
            // dosad nijedan nepuni paket s 0xFF nije prošao: možda ga ova tipkovnica ne razumije
            if (Interlocked.Increment(ref _termRejected) >= 3)
            {
                _terminator = false;
                Log.Write("Tipkovnica odbija nepune pakete s oznakom kraja, prelazim na pune pakete s punilom.");
            }
        }
        else
        {
            foreach (byte z in ZonesOf(p.Fn, p.Args)) CountInvalid(z);
        }
        Reject(p);
        LogOnce(_perKey, fnSw, 0x02);
    }

    private readonly System.Collections.Concurrent.ConcurrentQueue<byte> _rejected = new();
    private readonly int[] _zoneSent = new int[256];
    private readonly int[] _zoneInvalid = new int[256];
    private readonly bool[] _zoneBad = new bool[256];

    /// <summary>Zona koju tipkovnica odbija kao neispravnu (greška 0x02) – ne postoji na ovoj tipkovnici.</summary>
    public bool IsBadZone(byte z) => Volatile.Read(ref _zoneBad[z]);

    private void CountSent(byte fn, byte[] a)
    {
        foreach (byte z in ZonesOf(fn, a)) Interlocked.Increment(ref _zoneSent[z]);
    }

    /// <summary>Greška 0x02: zona koja je u odbijenim paketima puno češće nego u prihvaćenima je neispravna.</summary>
    private void CountInvalid(byte z)
    {
        int bad = Interlocked.Increment(ref _zoneInvalid[z]);
        if (!_zoneBad[z] && bad >= 3 && bad * 2 > Volatile.Read(ref _zoneSent[z]))
        {
            _zoneBad[z] = true;
            Log.Write($"Tipkovnica: zona 0x{z:X2} ne postoji (odbijena {bad}×), više se ne šalje.");
        }
    }

    /// <summary>Zone iz paketa koje je tipkovnica odbila (zauzeto ili greška), da ih osvjetljenje pošalje ponovno.</summary>
    public List<byte> TakeRejectedZones()
    {
        var list = new List<byte>();
        while (_rejected.TryDequeue(out var z)) list.Add(z);
        return list;
    }

    private void RememberRejected(byte fnSw, bool invalid = false)
    {
        lock (_recent)
        {
            if (!_recent.TryGetValue((byte)(fnSw & 0x0F), out var p) || p.Fn != fnSw >> 4) return;
            foreach (byte z in ZonesOf(p.Fn, p.Args))
            {
                if (invalid) CountInvalid(z);
                if (!_zoneBad[z]) _rejected.Enqueue(z);
            }
        }
    }

    private int _busyInFrame;
    private int _resendRequested;

    /// <summary>True (jednom) ako je tipkovnica odbila neki paket pa treba ponovno poslati sve boje.</summary>
    public bool TakeResendRequest() => Interlocked.Exchange(ref _resendRequested, 0) == 1;
    private DateTime _paceUntil;

    private readonly Dictionary<int, DateTime> _errLogged = new();
    private readonly Dictionary<byte, (byte Fn, byte[] Args)> _recent = new();
    private byte _sw;

    private string DescribePacket(byte fnSw)
    {
        lock (_recent)
        {
            if (!_recent.TryGetValue((byte)(fnSw & 0x0F), out var p) || p.Fn != fnSw >> 4) return "";
            var zones = ZonesOf(p.Fn, p.Args).Select(z => $"0x{z:X2}");
            return " – zone u paketu: " + string.Join(", ", zones);
        }
    }

    /// <summary>Greška na paket za koji se ne čeka potvrda (stari način ili zakašnjela greška).</summary>
    private void OnDeviceError(byte feature, byte fnSw, byte code)
    {
        if (feature == _perKey && code == 0x08)
        {
            Interlocked.Increment(ref _busyInFrame);
            Interlocked.Increment(ref _busyTotal);
            RememberRejected(fnSw);
            return;
        }
        if (feature == _perKey && code == 0x02)
        {
            RememberRejected(fnSw, invalid: true);
        }
        LogOnce(feature, fnSw, code);
    }

    /// <summary>Istu grešku zapiši najviše jednom u minuti (da log ne naraste).</summary>
    private void LogOnce(byte feature, byte fnSw, byte code)
    {
        int key = (feature << 16) | (fnSw << 8) | code;
        lock (_errLogged)
        {
            if (_errLogged.TryGetValue(key, out var last) && (DateTime.UtcNow - last).TotalSeconds < 60) return;
            _errLogged[key] = DateTime.UtcNow;
        }
        Log.Write($"HID++ greška 0x{code:X2} (značajka 0x{feature:X2}, funkcija 0x{fnSw:X2}){(feature == _perKey ? DescribePacket(fnSw) : "")}");
    }

    private static byte[] Filled16()
    {
        var a = new byte[16];
        Array.Fill(a, (byte)0xFF);
        return a;
    }

    /// <summary>Vraća tipkovnicu u normalan (ugrađeni) način rada.</summary>
    /// <param name="stayDark">true = tipkovnica ostaje u host načinu s ugašenim tipkama (ne vraća ugrađene efekte)</param>
    public void Release(bool stayDark = false)
    {
        HidppDevice dev;
        lock (_lock)
        {
            dev = _dev;
            _dev = null;
        }
        if (dev == null) return;
        dev.Disconnected -= OnDeviceDisconnected;
        TryRun(() => { if (_gkeys != 0) dev.Request(_gkeys, 2, new byte[] { 0x00 }, 300); }, "G tipke off");
        TryRun(() => { if (_mr != 0) dev.Request(_mr, 0, new byte[] { 0x00 }, 300); }, "MR off");
        if (!stayDark)
            TryRun(() => { if (_onboard != 0) dev.Request(_onboard, 1, new byte[] { 0x01 }, 300); }, "onboard način");
        dev.Notification -= OnNotification;
        dev.Dispose();
    }

    public void Dispose() => Release();
}

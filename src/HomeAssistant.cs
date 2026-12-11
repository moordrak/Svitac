using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Svitac;

/// <summary>Spremljene postavke jedne lampe iz Home Assistanta (u settings.json).</summary>
public sealed class HaLampConfig
{
    public string EntityId = "";    // npr. "light.dnevni_boravak"
    public string Name = "";        // friendly_name iz HA
    public bool Follow;             // lampa prati boje teme SVITCA
    public int Slot;                // 0 = sama (redom iz palete), 1..8 = uvijek Boja N
    public int Brightness = 100;    // % svjetline lampe (množi se sa svjetlinom profila)
    /// <summary>"static" = jedna boja teme, "cycle" = polako izmjenjuje boje teme, "effect" = ugrađeni efekt lampe iz HA.</summary>
    public string Mode = "static";
    public int CycleSeconds = 4;    // koliko dugo svaka boja traje kod izmjene boja (3..120 s)
    public string Effect = "";      // naziv efekta iz effect_list
}

/// <summary>Lampa kako je javlja Home Assistant (/api/states).</summary>
public sealed class HaLight
{
    public string EntityId = "";
    public string Name = "";
    public string State = "";       // "on", "off", "unavailable"
    public bool SupportsColor;      // podržava boju (hs, rgb, xy…)
    public bool Dimmable;
    public bool SupportsTemp;       // podržava temperaturu bijele (color_temp)
    public Color? Rgb;
    public int Bri = -1;            // 0..255, -1 = nepoznato
    public string Area = "";
    public string[] Effects = Array.Empty<string>();   // effect_list (ugrađeni efekti lampe, npr. trake)
}

/// <summary>
/// Što se šalje jednoj lampi: uključena (boja, svjetlina u %) ili ugašena.
/// PowerOnly = lampa bez boje: samo se pali i gasi (light.turn_on bez boje i svjetline).
/// </summary>
public readonly record struct HaTarget(bool On, Color Color, int BrightnessPct, bool PowerOnly = false, string Effect = null);

/// <summary>
/// Home Assistant preko REST API-ja (dugotrajni pristupni token): popis svih <c>light.*</c> entiteta i
/// statične boje teme za odabrane lampe (<c>light.turn_on</c> s <c>rgb_color</c> i <c>brightness_pct</c>).
/// Samo statične boje, bez animacija. Pozivi se šalju s posebne niti: promjene se skupljaju dok se boje ne smire,
/// a svaka lampa dobiva najviše jedan poziv svakih ~1,5 s (Tuya lampe preko HA-ovog oblaka odgovaraju za ~1 s).
/// Prije prvog poziva SVITAC zapamti stanje lampe, pa ga pri izlazu može vratiti.
/// </summary>
public sealed class HomeAssistantManager : IDisposable
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromSeconds(3),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>Boje se šalju tek kad se ovoliko ne mijenjaju (klizači, klikanje po paletama).</summary>
    private const int SettleMs = 350;
    /// <summary>Najmanji razmak između dva poziva istoj lampi.</summary>
    private const int MinIntervalMs = 1500;

    private sealed class Lamp
    {
        public string Id;
        public HaTarget? Want;          // null = SVITAC ne upravlja (vrati stanje ako ga je mijenjao)
        public long WantSince;
        public HaTarget? Sent;
        public long SentAt = -100_000;
        public bool Busy;
        public JsonObject Snapshot;     // stanje prije prvog poziva SVITCA (za vraćanje)
        public bool Touched;            // SVITAC je mijenjao lampu
        public int Failures;
    }

    private readonly object _lock = new();
    private readonly Dictionary<string, Lamp> _lamps = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private Thread _thread;
    private volatile bool _stop;
    private string _url = "", _token = "";
    private List<HaLight> _lights = new();
    private volatile bool _loading;
    private bool _released;
    /// <summary>Prvo čitanje stanja lampi pri pokretanju je gotovo: tek tada se šalju boje teme.</summary>
    private volatile bool _captured;

    /// <summary>Što se radi pri izlazu i kad lampa prestane pratiti temu: "restore", "off", "keep" ili "warm".</summary>
    public volatile string ExitMode = "restore";
    /// <summary>Za "warm": topla bijela (K) i svjetlina (%).</summary>
    public volatile int WarmKelvin = 2200, WarmBrightness = 100;

    /// <summary>Zapamćena početna stanja su se promijenila (treba ih spremiti u postavke). Poziva se s pozadinske niti.</summary>
    public event Action SnapshotsChanged;

    /// <summary>
    /// Početna stanja iz prošlog pokretanja (settings.json) se ne koriste: stanje se uvijek čita iznova pri pokretanju,
    /// jer bi staro stanje moglo biti boja teme od prošlog puta. Samo se zapiše u log.
    /// </summary>
    public void LoadSnapshots(IDictionary<string, string> saved)
    {
        if (saved == null) return;
        foreach (var (id, json) in saved)
            if (!string.IsNullOrWhiteSpace(id)) Log.Write($"HA: {id} imao je nevraćeno stanje iz prošlog pokretanja; zanemareno, stanje se čita iznova.");
    }

    /// <summary>Početna stanja koja još treba vratiti (entity_id → JSON stanja iz HA).</summary>
    public Dictionary<string, string> SnapshotsCopy()
    {
        lock (_lock)
            return _lamps.Values.Where(l => l.Touched && l.Snapshot is { Count: > 0 })
                .ToDictionary(l => l.Id, l => l.Snapshot.ToJsonString());
    }

    private void RaiseSnapshots() { try { SnapshotsChanged?.Invoke(); } catch { } }

    /// <summary>Popis lampi ili stanje veze se promijenilo. Poziva se s pozadinske niti.</summary>
    public event Action Changed;

    public bool Connected { get; private set; }
    public string Status { get; private set; } = "";
    public string Version { get; private set; } = "";
    public bool Loading => _loading;
    public IReadOnlyList<HaLight> Lights { get { lock (_lock) return _lights.ToList(); } }

    private void Raise() { try { Changed?.Invoke(); } catch { } }

    public void Configure(string url, string token)
    {
        url = NormalizeUrl(url);
        lock (_lock)
        {
            if (url == _url && token == _token) return;
            _url = url;
            _token = token ?? "";
            Connected = false;
        }
    }

    /// <summary>„192.168.8.170:8123“ → „http://192.168.8.170:8123“, bez kose crte na kraju.</summary>
    public static string NormalizeUrl(string url)
    {
        url = (url ?? "").Trim().TrimEnd('/');
        if (url.Length == 0) return "";
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "http://" + url;
        if (url.EndsWith("/api", StringComparison.OrdinalIgnoreCase)) url = url[..^4];
        return url;
    }

    public void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(SendLoop) { IsBackground = true, Name = "Home Assistant" };
        _thread.Start();
    }

    // ================================================================= REST

    private HttpRequestMessage Request(HttpMethod method, string path, string json = null)
    {
        string url, token;
        lock (_lock) { url = _url; token = _token; }
        var req = new HttpRequestMessage(method, url + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (json != null) req.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return req;
    }

    private async Task<JsonNode> SendAsync(HttpMethod method, string path, string json, int timeoutMs)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        using var req = Request(method, path, json);
        using var resp = await Http.SendAsync(req, cts.Token).ConfigureAwait(false);
        string text = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
        if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new HaException(L.T("Home Assistant je odbio token (401). Napravi novi dugotrajni token u HA: Profil → Sigurnost."));
        if (!resp.IsSuccessStatusCode)
            throw new HaException($"HTTP {(int)resp.StatusCode}: {Trim(text, 160)}");
        return text.Length == 0 ? null : JsonNode.Parse(text);
    }

    private static string Trim(string s, int n) => s == null ? "" : s.Length <= n ? s : s[..n] + "…";

    private sealed class HaException : Exception { public HaException(string m) : base(m) { } }

    /// <summary>Provjeri vezu i povuci popis lampi. Vraća poruku za sučelje.</summary>
    public async Task<string> LoadAsync()
    {
        string url;
        bool hasToken;
        lock (_lock) { url = _url; hasToken = _token.Length > 0; }
        if (url.Length == 0 || !hasToken)
        {
            Connected = false;
            _captured = true;
            Status = L.T("Upiši adresu Home Assistanta i dugotrajni pristupni token.");
            Raise();
            return Status;
        }
        if (_loading) return Status;
        _loading = true;
        Status = L.F("Spajam se na {0}…", url);
        Raise();
        try
        {
            var cfg = await SendAsync(HttpMethod.Get, "/api/config", null, 6000).ConfigureAwait(false);
            Version = cfg?["version"]?.GetValue<string>() ?? "";
            var states = await SendAsync(HttpMethod.Get, "/api/states", null, 10000).ConfigureAwait(false) as JsonArray;
            var list = new List<HaLight>();
            foreach (var n in states ?? new JsonArray())
            {
                string id = n?["entity_id"]?.GetValue<string>() ?? "";
                if (!id.StartsWith("light.", StringComparison.Ordinal)) continue;
                list.Add(ParseLight(n));
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            int captured = 0;
            lock (_lock)
            {
                _lights = list;
                // 1. korak pri pokretanju: zapamti stanje svih lampi koje prate temu, prije nego im SVITAC promijeni boju
                foreach (var n in states ?? new JsonArray())
                {
                    string id = n?["entity_id"]?.GetValue<string>() ?? "";
                    if (!_lamps.TryGetValue(id, out var l) || l.Want == null || l.Snapshot != null || l.Touched || l.Busy) continue;
                    if (n.DeepClone() is not JsonObject snap) continue;
                    l.Snapshot = snap;
                    captured++;
                    var a = snap["attributes"] as JsonObject;
                    Log.Write($"HA: {id} početno stanje pri pokretanju: {snap["state"]}, način {a?["color_mode"]}, svjetlina {a?["brightness"]}, {a?["color_temp_kelvin"]} K");
                }
            }
            if (captured > 0) RaiseSnapshots();
            Connected = true;
            Status = L.F("Spojeno na Home Assistant {0}: {1} lampi.", Version, list.Count);
            Log.Write($"HA: spojeno na {url} (HA {Version}), lampi: {list.Count}" +
                (list.Count > 0 ? " – " + string.Join(", ", list.Select(l => $"{l.EntityId} [{l.State}{(l.SupportsColor ? ", boja" : "")}{(l.Effects.Length > 0 ? ", efekti: " + string.Join("/", l.Effects) : "")}]")) : ""));
            return Status;
        }
        catch (Exception ex)
        {
            Connected = false;
            string why = ex is HaException ? ex.Message : ex is TaskCanceledException or OperationCanceledException ? L.T("nema odgovora") : ex.Message;
            Status = L.F("Veza s Home Assistantom nije uspjela: {0}", why);
            Log.Write($"HA: veza s {url} nije uspjela: {ex.GetType().Name}: {ex.Message}");
            return Status;
        }
        finally
        {
            _loading = false;
            _captured = true;   // i kad veza ne uspije: lampa koja kasnije krene pročita svoje stanje prije prve boje
            _wake.Set();
            Raise();
        }
    }

    private static HaLight ParseLight(JsonNode n)
    {
        var a = n["attributes"] as JsonObject;
        var modes = (a?["supported_color_modes"] as JsonArray)?.Select(m => m?.GetValue<string>() ?? "").ToArray() ?? Array.Empty<string>();
        var l = new HaLight
        {
            EntityId = n["entity_id"]?.GetValue<string>() ?? "",
            State = n["state"]?.GetValue<string>() ?? "",
            SupportsColor = modes.Any(m => m is "hs" or "rgb" or "rgbw" or "rgbww" or "xy"),
            Dimmable = modes.Any(m => m != "onoff"),
            SupportsTemp = modes.Contains("color_temp"),
        };
        l.Name = a?["friendly_name"]?.GetValue<string>() ?? l.EntityId;
        try { l.Effects = (a?["effect_list"] as JsonArray)?.Select(e => e?.ToString() ?? "").Where(e => e.Length > 0).ToArray() ?? Array.Empty<string>(); } catch { }
        try { l.Bri = a?["brightness"] is JsonValue b ? (int)b.GetValue<double>() : -1; } catch { }
        try
        {
            if (a?["rgb_color"] is JsonArray rgb && rgb.Count == 3)
                l.Rgb = System.Drawing.Color.FromArgb((int)rgb[0].GetValue<double>(), (int)rgb[1].GetValue<double>(), (int)rgb[2].GetValue<double>());
        }
        catch { }
        return l;
    }

    // ================================================================= boje

    /// <summary>
    /// Nove željene boje: ključ je entity_id, a lampe kojih nema u popisu SVITAC više ne dira
    /// (ako ih je mijenjao, vraća im zapamćeno stanje). Poziva se s UI niti, šalje pozadinska nit.
    /// </summary>
    public void SetTargets(IReadOnlyDictionary<string, HaTarget> targets)
    {
        long now = _clock.ElapsedMilliseconds;
        lock (_lock)
        {
            foreach (var (id, t) in targets)
            {
                if (!_lamps.TryGetValue(id, out var l)) _lamps[id] = l = new Lamp { Id = id };
                if (l.Want != t) { l.Want = t; l.WantSince = now; }
            }
            foreach (var l in _lamps.Values)
                if (!targets.ContainsKey(l.Id) && l.Want != null) { l.Want = null; l.WantSince = now; }
        }
        _wake.Set();
    }

    /// <summary>Pošalji ponovno svima (npr. nakon ponovnog spajanja).</summary>
    public void ForceResend()
    {
        lock (_lock) foreach (var l in _lamps.Values) l.Sent = null;
        _wake.Set();
    }

    private void SendLoop()
    {
        while (!_stop)
        {
            _wake.WaitOne(200);
            if (_stop) break;
            long now = _clock.ElapsedMilliseconds;
            List<(Lamp Lamp, HaTarget? Want)> jobs = new();
            lock (_lock)
            {
                if (_url.Length == 0 || _token.Length == 0) continue;
                foreach (var l in _lamps.Values)
                {
                    if (l.Busy || now - l.WantSince < SettleMs) continue;
                    if (l.Failures > 0 && now - l.SentAt < Math.Min(30_000, 3000 * l.Failures)) continue;   // HA ne odgovara: rjeđe
                    if (now - l.SentAt < MinIntervalMs) continue;
                    if (l.Want == null)
                    {
                        if (!l.Touched) continue;              // nikad je nismo mijenjali: ne diraj
                    }
                    else if (l.Sent == l.Want) continue;
                    else if (!_captured && l.Snapshot == null) continue;   // prvo se pročita i zapamti stanje, pa tek onda tema
                    l.Busy = true;
                    l.SentAt = now;
                    jobs.Add((l, l.Want));
                }
            }
            foreach (var (lamp, want) in jobs) _ = Task.Run(() => SendOneAsync(lamp, want));
        }
    }

    private async Task SendOneAsync(Lamp l, HaTarget? want)
    {
        try
        {
            if (want == null)
            {
                await RestoreAsync(l, false).ConfigureAwait(false);
                lock (_lock) { l.Touched = false; l.Sent = null; l.Snapshot = null; }
                RaiseSnapshots();
            }
            else
            {
                bool first = false;
                if (l.Snapshot == null) { await SnapshotAsync(l).ConfigureAwait(false); first = true; }
                // označi prije poziva: i poziv koji istekne možda je promijenio lampu, pa je pri izlazu treba vratiti
                lock (_lock) l.Touched = true;
                if (first) RaiseSnapshots();
                await ApplyAsync(l.Id, want.Value).ConfigureAwait(false);
                lock (_lock) l.Sent = want;
            }
            if (l.Failures > 0) Log.Write($"HA: {l.Id} ponovno odgovara.");
            l.Failures = 0;
        }
        catch (Exception ex)
        {
            if (l.Failures == 0 || l.Failures % 10 == 0) Log.Write($"HA: {l.Id} nije uspjelo: {ex.Message}");
            l.Failures++;
        }
        finally
        {
            lock (_lock) l.Busy = false;
            _wake.Set();
        }
    }

    private static string TurnOnJson(string id, HaTarget t) =>
        $"{{\"entity_id\":\"{id}\",\"rgb_color\":[{t.Color.R},{t.Color.G},{t.Color.B}],\"brightness_pct\":{Math.Clamp(t.BrightnessPct, 1, 100)}}}";

    private async Task ApplyAsync(string id, HaTarget t)
    {
        bool off = !t.On || (!t.PowerOnly && (t.BrightnessPct <= 0 || (t.Color.R == 0 && t.Color.G == 0 && t.Color.B == 0)));
        string json = off || t.PowerOnly ? $"{{\"entity_id\":\"{id}\"}}"
            : t.Effect != null ? new System.Text.Json.Nodes.JsonObject { ["entity_id"] = id, ["effect"] = t.Effect, ["brightness_pct"] = Math.Clamp(t.BrightnessPct, 1, 100) }.ToJsonString()
            : TurnOnJson(id, t);
        await SendAsync(HttpMethod.Post, off ? "/api/services/light/turn_off" : "/api/services/light/turn_on", json, 8000).ConfigureAwait(false);
        Log.Write(off ? $"HA: {id} ← ugasi" : t.PowerOnly ? $"HA: {id} ← upali (lampa bez boje)"
            : t.Effect != null ? $"HA: {id} ← efekt \"{t.Effect}\", {Math.Clamp(t.BrightnessPct, 1, 100)} %"
            : $"HA: {id} ← #{t.Color.R:X2}{t.Color.G:X2}{t.Color.B:X2}, {Math.Clamp(t.BrightnessPct, 1, 100)} %");
    }

    private async Task SnapshotAsync(Lamp l)
    {
        try
        {
            var n = await SendAsync(HttpMethod.Get, "/api/states/" + l.Id, null, 6000).ConfigureAwait(false) as JsonObject;
            if (n == null) return;
            lock (_lock) l.Snapshot = n;
            var a = n["attributes"] as JsonObject;
            Log.Write($"HA: {l.Id} zapamćeno stanje: {n["state"]}, način {a?["color_mode"]}, svjetlina {a?["brightness"]}");
        }
        catch (Exception ex)
        {
            Log.Write($"HA: {l.Id} stanje nije pročitano ({ex.Message}), pri izlazu se neće vraćati.");
            lock (_lock) l.Snapshot = new JsonObject();   // ne pokušavaj stalno; prazno = nema što vratiti
        }
    }

    /// <summary>Tijelo poziva koje vraća lampu u zapamćeno stanje (null = nema što vratiti).</summary>
    private static (string Service, string Json) RestoreCall(string id, JsonObject snap)
    {
        string state = snap?["state"]?.GetValue<string>();
        if (state == "off") return ("turn_off", $"{{\"entity_id\":\"{id}\"}}");
        if (state != "on") return (null, null);
        var a = snap["attributes"] as JsonObject;
        var body = new JsonObject { ["entity_id"] = id };
        if (a?["brightness"] is JsonValue b) body["brightness"] = (int)Math.Round(b.GetValue<double>());
        string mode = a?["color_mode"]?.GetValue<string>() ?? "";
        // lampa je prije SVITCA vrtjela svoj efekt: vrati efekt (boja tada nije važna)
        string fx = a?["effect"] is JsonValue fv && fv.TryGetValue<string>(out var fs) ? fs : null;
        if (!string.IsNullOrEmpty(fx) && fx is not ("none" or "None" or "off") && a?["effect_list"] is JsonArray)
        {
            body["effect"] = fx;
            return ("turn_on", body.ToJsonString());
        }
        if (mode == "color_temp" && a?["color_temp_kelvin"] is JsonValue k) body["color_temp_kelvin"] = (int)Math.Round(k.GetValue<double>());
        else if (a?["hs_color"] is JsonArray hs && hs.Count == 2) body["hs_color"] = new JsonArray(hs[0].GetValue<double>(), hs[1].GetValue<double>());
        else if (a?["rgb_color"] is JsonArray rgb && rgb.Count == 3) body["rgb_color"] = new JsonArray((int)rgb[0].GetValue<double>(), (int)rgb[1].GetValue<double>(), (int)rgb[2].GetValue<double>());
        return ("turn_on", body.ToJsonString());
    }

    /// <summary>Lampa podržava temperaturu bijele (ako popis lampi još nije učitan, pretpostavi da podržava).</summary>
    private bool SupportsWarm(string id)
    {
        lock (_lock) return _lights.FirstOrDefault(x => x.EntityId == id)?.SupportsTemp ?? true;
    }

    /// <summary>Topla bijela za "warm": temperatura i svjetlina, ili samo svjetlina / paljenje ako lampa to ne podržava.</summary>
    private (string Service, string Json) WarmCall(string id)
    {
        HaLight hl;
        lock (_lock) hl = _lights.FirstOrDefault(x => x.EntityId == id);
        var body = new JsonObject { ["entity_id"] = id };
        if (hl == null || hl.Dimmable) body["brightness_pct"] = Math.Clamp(WarmBrightness, 1, 100);
        if (hl == null || hl.SupportsTemp) body["color_temp_kelvin"] = Math.Clamp(WarmKelvin, 1500, 9000);
        return ("turn_on", body.ToJsonString());
    }

    /// <summary>Vrati lampu: pri izlazu prema ExitMode, a kad lampa prestane pratiti temu toplom bijelom ili zapamćenim stanjem.</summary>
    private async Task RestoreAsync(Lamp l, bool exit, int timeoutMs = 8000)
    {
        string mode = ExitMode;
        (string Service, string Json) call;
        string what;
        if (exit && mode == "off") { call = ("turn_off", $"{{\"entity_id\":\"{l.Id}\"}}"); what = "ugašena"; }
        else if (mode == "warm") { call = WarmCall(l.Id); what = $"topla bijela {WarmKelvin} K, {WarmBrightness} %"; }
        else
        {
            JsonObject snap;
            lock (_lock) snap = l.Snapshot;
            call = RestoreCall(l.Id, snap);
            what = "stanje od prije SVITCA";
        }
        if (call.Service == null) { Log.Write($"HA: {l.Id} nema zapamćenog stanja, ništa se ne vraća."); return; }
        if (call.Service == "turn_off" && what == "stanje od prije SVITCA" && SupportsWarm(l.Id))
        {
            // lampa je bila ugašena: HA ne zna njenu boju, a ugašenoj se boja ne može promijeniti. Lampa pamti zadnju
            // boju (boju teme), pa joj prvo daj toplu bijelu i tek onda je ugasi: sljedeći put se upali u toploj bijeloj.
            var warm = WarmCall(l.Id);
            await SendAsync(HttpMethod.Post, "/api/services/light/" + warm.Service, warm.Json, timeoutMs).ConfigureAwait(false);
            Log.Write($"HA: {(exit ? "izlaz, " : "")}{l.Id} bila je ugašena: prije gašenja topla bijela {WarmKelvin} K ({warm.Json})");
            await Task.Delay(400).ConfigureAwait(false);
        }
        await SendAsync(HttpMethod.Post, "/api/services/light/" + call.Service, call.Json, timeoutMs).ConfigureAwait(false);
        Log.Write($"HA: {(exit ? "izlaz, " : "")}{l.Id} vraćeno: {what} ({call.Service} {call.Json})");
    }

    // ================================================================= G tipke: bljesak i gašenje

    /// <summary>Lampe koje je korisnik ugasio G tipkom: pri izlazu se ne vraćaju (ostaju ugašene).</summary>
    private volatile HashSet<string> _userOff = new();

    public void SetUserOff(IEnumerable<string> ids) => _userOff = new HashSet<string>(ids ?? Array.Empty<string>());

    /// <summary>
    /// Lampa kratko bljesne da se vidi da je odabrana: ugrađeni "flash" ako ga podržava, inače upaljena padne na
    /// ~15 % (lampa bez svjetline se ugasi) pa se vrati, a ugašena se kratko upali pa ugasi. Stanje se čita prije bljeska.
    /// </summary>
    public void Flash(string id) => Task.Run(() => FlashAsync(id));

    private static int Num(JsonNode n)
    {
        if (n is not JsonValue v) return -1;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<double>(out var d)) return (int)Math.Round(d);
        return -1;
    }

    private async Task FlashAsync(string id)
    {
        Lamp l;
        lock (_lock) { if (!_lamps.TryGetValue(id, out l)) _lamps[id] = l = new Lamp { Id = id }; }
        // poziv koji je već krenuo neka završi; dok lampa bljeska, SVITAC joj ne šalje boje
        bool got = false;
        for (int i = 0; i < 80 && !got; i++)
        {
            lock (_lock) { if (!l.Busy) { l.Busy = true; got = true; } }
            if (!got) await Task.Delay(50).ConfigureAwait(false);
        }
        if (!got) { Log.Write($"HA: {id} bljesak preskočen, lampa je zauzeta."); return; }
        try
        {
            var n = await SendAsync(HttpMethod.Get, "/api/states/" + id, null, 6000).ConfigureAwait(false) as JsonObject;
            string state = n?["state"]?.GetValue<string>();
            var a = n?["attributes"] as JsonObject;
            int feats = Num(a?["supported_features"]);
            int bri = Num(a?["brightness"]);
            string one = $"{{\"entity_id\":\"{id}\"}}";
            if (state == "on" && feats > 0 && (feats & 8) != 0)
            {
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_on", $"{{\"entity_id\":\"{id}\",\"flash\":\"short\"}}", 8000).ConfigureAwait(false);
                Log.Write($"HA: {id} odabrana, bljesak (flash)");
            }
            else if (state == "on" && bri > 0)
            {
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_on", $"{{\"entity_id\":\"{id}\",\"brightness_pct\":15}}", 8000).ConfigureAwait(false);
                await Task.Delay(900).ConfigureAwait(false);
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_on", $"{{\"entity_id\":\"{id}\",\"brightness\":{bri}}}", 8000).ConfigureAwait(false);
                Log.Write($"HA: {id} odabrana, bljesak (svjetlina 15 % pa natrag na {bri})");
            }
            else if (state == "on")
            {
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_off", one, 8000).ConfigureAwait(false);
                await Task.Delay(900).ConfigureAwait(false);
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_on", one, 8000).ConfigureAwait(false);
                Log.Write($"HA: {id} odabrana, bljesak (ugasi pa upali)");
            }
            else if (state == "off")
            {
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_on", one, 8000).ConfigureAwait(false);
                await Task.Delay(900).ConfigureAwait(false);
                await SendAsync(HttpMethod.Post, "/api/services/light/turn_off", one, 8000).ConfigureAwait(false);
                Log.Write($"HA: {id} odabrana, bljesak (ugašena: upali pa ugasi)");
            }
            else Log.Write($"HA: {id} odabrana, ali je {state ?? "nepoznatog stanja"}: bez bljeska");
        }
        catch (Exception ex)
        {
            Log.Write($"HA: {id} bljesak nije uspio: {ex.Message}");
        }
        finally
        {
            lock (_lock) l.Busy = false;
            _wake.Set();
        }
    }

    // ================================================================= izlaz

    /// <summary>
    /// Pri izlazu (i gašenju Windowsa): prestani slati, pričekaj pozive koji su već krenuli (da ne stignu u HA poslije
    /// vraćanja), pa lampe vrati prema ExitMode. Čeka najviše ~9 s.
    /// </summary>
    public void Release()
    {
        lock (_lock) { if (_released) return; _released = true; }
        _stop = true;
        _wake.Set();
        _thread?.Join(500);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000)
        {
            lock (_lock) if (!_lamps.Values.Any(l => l.Busy)) break;
            Thread.Sleep(50);
        }
        string mode = ExitMode;
        List<Lamp> touched;
        var userOff = _userOff;
        lock (_lock) touched = _lamps.Values.Where(l => l.Touched && !userOff.Contains(l.Id)).ToList();
        if (userOff.Count > 0) Log.Write("HA: izlaz, ugašene G tipkom ostaju ugašene: " + string.Join(", ", userOff));
        Log.Write($"HA: izlaz ({mode}), lampi za vraćanje: {touched.Count}" + (touched.Count > 0 ? " – " + string.Join(", ", touched.Select(l => l.Id)) : ""));
        if (mode == "keep" || touched.Count == 0) return;
        var tasks = touched.Select(l => Task.Run(async () =>
        {
            try
            {
                await RestoreAsync(l, true, 6000).ConfigureAwait(false);
                lock (_lock) { l.Touched = false; l.Snapshot = null; }
            }
            catch (Exception ex) { Log.Write($"HA: izlaz, {l.Id} nije uspjelo: {(ex is TaskCanceledException or OperationCanceledException ? "nema odgovora u 6 s" : ex.Message)}"); }
        })).ToArray();
        try { Task.WaitAll(tasks, 8000); } catch { }
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
    }

    // ================================================================= token

    /// <summary>Token se u settings.json sprema šifriran za trenutnog korisnika Windowsa (DPAPI).</summary>
    public static string ProtectToken(string token)
    {
        if (string.IsNullOrEmpty(token)) return "";
        try { return "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser)); }
        catch { return token; }
    }

    public static string UnprotectToken(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        if (!stored.StartsWith("dpapi:", StringComparison.Ordinal)) return stored;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored[6..]), null, DataProtectionScope.CurrentUser)); }
        catch { return ""; }
    }
}

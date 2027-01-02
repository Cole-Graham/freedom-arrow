// FAQueue: Freedom Arrow matchmaking hub for the unchanged ArrowQueue 0.10.31 client.
// Protocol read from the decompiled client (see ../PROTOCOL.md). The server only relays:
// presence, the lobby directory, and the host's native lobby invite. It never touches game data.
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;

var b = WebApplication.CreateBuilder(args);
b.Services.AddSignalR(o => { o.EnableDetailedErrors = false; o.MaximumReceiveMessageSize = 256 * 1024; })
    .AddJsonProtocol(o => { o.PayloadSerializerOptions.PropertyNamingPolicy = null; });
b.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; });
var app = b.Build();
app.UseWebSockets();
// FAQUEUE_PREFIX: the test hub runs under /hubs/test (Lateralus 22 Nov: "implement the test server"); the live hub keeps /hubs.
var pre = Environment.GetEnvironmentVariable("FAQUEUE_PREFIX") ?? "/hubs";
app.MapGet("/health", () => Results.Json(Store.Health()));
app.MapHub<GameHub>(pre + "/game");
// ArrowQueue posts end-of-match statistics here (Freedom Arrow points its StatsServer at /hubs/stats). Kept on the deck only.
var statsFile = Path.Combine(AppContext.BaseDirectory, "..", "match-stats.jsonl");
app.MapPost(pre + "/stats/v1/match", async (HttpRequest r) =>
{
    using var sr = new StreamReader(r.Body); var body = await sr.ReadToEndAsync();
    if (body.Length > 512 * 1024) return Results.StatusCode(413);
    try { JsonDocument.Parse(body); } catch { return Results.BadRequest(); }
    lock (Store.Lock) { File.AppendAllText(statsFile, body.ReplaceLineEndings(" ") + "\n"); Ranked.OnStats(body); }
    Ranked.Flush();
    return Results.Json(new { ok = true });
});
// Ranked (Lateralus 22 Nov 2026, docs/ranked/RANKED-PROPOSAL.md): ratings and ledger in ../ranked (FAQUEUE_RANKED_DIR overrides).
Ranked.Init(app.Services.GetRequiredService<IHubContext<GameHub>>(), app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Ranked"),
    Environment.GetEnvironmentVariable("FAQUEUE_RANKED_DIR") ?? Path.Combine(AppContext.BaseDirectory, "..", "ranked"));
Ranked.AllRanked = Environment.GetEnvironmentVariable("FAQUEUE_RANKED_ALL") == "1";
app.MapGet(pre + "/ranked/leaderboard/{ladder}", (string ladder) => { lock (Store.Lock) return ladder is "1v1" or "team" ? Results.Json(Ranked.Board(ladder)) : Results.NotFound(); });
// Public ranked profile (the same numbers the leaderboard shows) for the in-game Ranked menu and the website.
app.MapGet(pre + "/ranked/player/{steamId}", (string steamId) => { lock (Store.Lock) return steamId.Length is > 0 and <= 20 && steamId.All(char.IsDigit) ? Results.Json(new { season = Ranked.Season, seasonName = Ranked.SeasonName, steamId, me = Ranked.Me(steamId), searching = Ranked.QueueInfo() }) : Results.NotFound(); });
// "vs AI ChatGPT" maps (Osama 23 Dec 2026: "I want anyone who plays the map to be able to use chatgpt"): the host's game sends the battle state here, the general on this
// machine (tools/ai-general/bridge.py --public, FAQUEUE_AI) checks it, asks OpenAI and returns the orders. The key stays there. Off when FAQUEUE_AI is not set.
if (Environment.GetEnvironmentVariable("FAQUEUE_AI") is { Length: > 0 } ai)
{
    var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    app.MapPost(pre + "/ai/general/{match}", async (string match, HttpRequest q) =>
    {
        if (match.Length > 60 || !match.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) return Results.BadRequest();
        if (q.ContentLength is null or > 24000) return Results.StatusCode(413);
        using var sr = new StreamReader(q.Body); var body = await sr.ReadToEndAsync();
        try { var a = await http.PostAsync($"{ai}/general/{match}", new StringContent(body)); return Results.Content(await a.Content.ReadAsStringAsync(), "application/json", null, (int)a.StatusCode); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Results.StatusCode(503); }
    });
    // starting points and income of the general's side, asked by the host's lobby before the map loads (Lateralus 28 Dec 2026; StartNumbers.cs)
    app.MapGet(pre + "/ai/numbers", async () =>
    {
        try { using var stop = new CancellationTokenSource(3000); var a = await http.GetAsync($"{ai}/numbers", stop.Token); return Results.Content(await a.Content.ReadAsStringAsync(stop.Token), "application/json", null, (int)a.StatusCode); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Results.StatusCode(503); }
    });
}
var url = Environment.GetEnvironmentVariable("FAQUEUE_URL") ?? "http://127.0.0.1:8651";
app.Run(url);

sealed class Player
{
    public string Conn = "", SteamId = "", Name = "", Build = "", Version = "", Pack = "";
    public string Status = "menu";      // menu | searching | lobby | battle
    public string? LobbyId, SearchMode, PartyId;
    public string Mode = "", ModeMatch = "";   // what he plays (Modes.cs)
    public bool Dir;                     // subscribed to directory updates
    public bool RankedDeckOk; public string RankedDeck = "";   // ranked default deck, reported by the FA client (Lateralus 22 Nov)
    public DateTime Since = DateTime.UtcNow;
    // Freedom Arrow sends "FA <version>" as its pack label; the menu shows "v<version> · <pack> · <build code>",
    // so FA players show "vFA-version · build code" instead of ArrowQueue's own version and "no ActualArrow".
    public object Identity() => Pack.StartsWith("FA ")
        ? new { steamId = SteamId, name = Name, buildHash = Build, version = Pack[3..], pack = "" }
        : new { steamId = SteamId, name = Name, buildHash = Build, version = Version, pack = Pack };
    public object Online() => new { player = Identity(), status = Status };
}

sealed class LobbyMember { public string SteamId = "", Name = ""; public int Team; public bool Host, Joined; }

sealed class Lobby
{
    public string Id = "", Mode = "5v5", Build = "", HostId = "", HostName = "", Scenario = "?", State = "gathering";
    public int Size = 10, PlayerCount, SlotsA = -1, SlotsB = -1;
    public JsonElement? Invite;
    public bool Open = true;
    public bool FromSearch;   // made by a matchmaking search (FindMatch), not by a host opening his own lobby
    public DateTime Created = DateTime.UtcNow;
    public readonly List<LobbyMember> Members = new();
    public HashSet<string> Banned = new();
    // Lateralus 1 Dec 2026: the list shows "players in the lobby / open slots" from the game lobby itself, not from the map or the mode.
    // ArrowQueue reports the free open slots per team (slotsA / slotsB, -1 = unknown); closed slots do not count.
    public int Players => Math.Max(Members.Count, PlayerCount);
    public int Slots => SlotsA >= 0 && SlotsB >= 0 ? Players + SlotsA + SlotsB : Size;
    public bool Full => Players >= Slots;
    public object Row(string? viewerBuild) => new
    {
        lobbyId = Id, hostName = HostName, mode = Mode, scenario = Scenario, buildHash = Build,
        count = Players, size = Slots, full = Full, state = State,
        sameBuild = viewerBuild == null || viewerBuild == Build, watchable = Invite != null,
        ageSec = (int)(DateTime.UtcNow - Created).TotalSeconds,
    };
    public object Roster() => Members.Select(m => new { steamId = m.SteamId, name = m.Name, team = m.Team, isHost = m.Host, joined = m.Joined, backfillPending = false }).ToArray();
    public object State_() => new { lobbyId = Id, status = State, scenario = Scenario, playerCount = Math.Max(Members.Count, PlayerCount), slotsA = SlotsA, slotsB = SlotsB, players = Roster(), invite = Invite };
}

sealed class Party
{
    public string Id = Guid.NewGuid().ToString("N")[..12], Leader = "";
    public readonly List<string> Members = new(), Invites = new();
}

sealed class DeployRoom
{
    public readonly HashSet<string> Ready = new(); public readonly Dictionary<string, string> Team = new(); public int Need; public long GoAt, Seen;
    // Ready sounds (Lateralus 28 Dec 2026): how many "ready" and "not ready" sounds each team has had. A client plays one when its team's number rises.
    // A player has 4 sounds; the count starts again every 10 s. A 5th change inside those 10 s mutes his sounds for 15 s (the ready state itself is not limited).
    public readonly Dictionary<string, (int up, int down, bool lastUp)> Sounds = new();
    readonly Dictionary<string, (long start, int n, long muted)> _limit = new();
    public void Sound(string id, string team, bool ready, long now)
    {
        var (start, n, muted) = _limit.GetValueOrDefault(id);
        if (now < muted) return;
        if (muted > 0 || now - start >= 10_000) (start, n, muted) = (now, 0, 0);
        if (n == 4) { _limit[id] = (start, n, now + 15_000); return; }
        _limit[id] = (start, n + 1, 0);
        var (up, down, _) = Sounds.GetValueOrDefault(team); Sounds[team] = ready ? (up + 1, down, true) : (up, down + 1, false);
    }
}
// What the general's side of a DeepSeek match was paid, reported by the host's game at each scoring tick, read by every game of the match (PaidIncome.cs, Lateralus 31 Dec 2026)
sealed class PaidMatch { public string Host = ""; public DateTime Seen; public readonly SortedDictionary<int, (double start, double income)> Reports = new(); }
static class Store
{
    public static readonly Dictionary<string, PaidMatch> Paid = new();
    public static readonly Dictionary<string, DeployRoom> Deploy = new();
    public static readonly object Lock = new();
    public static readonly Dictionary<string, Player> ByConn = new();
    public static readonly Dictionary<string, Player> BySteam = new();
    public static readonly Dictionary<string, Lobby> Lobbies = new();
    public static readonly Dictionary<string, Party> Parties = new();
    public static long Revision;
    public static object Health()
    {
        lock (Lock) return new { ok = true, players = BySteam.Count, lobbies = Lobbies.Count, deepseek = DeepSeek.Alive(DateTime.UtcNow), revision = Revision, maps = Ranked.Maps };
    }
    public static int Capacity(string? mode) => mode switch
    {
        "5v5" => 10, "4v4" => 8, "3v3" => 6, "2v2" => 4, "1v1" => 2, "test" => 1, _ => 10,
    };
}

sealed class GameHub : Hub
{
    readonly IHubContext<GameHub> _ctx;
    readonly ILogger<GameHub> _log;
    public GameHub(IHubContext<GameHub> ctx, ILogger<GameHub> log) { _ctx = ctx; _log = log; InviteLog ??= log; }

    // ---------- helpers (call under Store.Lock) ----------
    Player Me() => Store.ByConn.TryGetValue(Context.ConnectionId, out var p) ? p : throw new HubException("Call Hello before using this method.");
    static string Clip(string? s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length > n ? s[..n] : s);

    List<(string conn, string method, object arg)> _out = new();
    void To(Player p, string method, object arg) => _out.Add((p.Conn, method, arg));
    void ToLobby(Lobby l, string method, object arg)
    {
        foreach (var m in l.Members) if (Store.BySteam.TryGetValue(m.SteamId, out var p)) To(p, method, arg);
    }
    void Dir(string kind, string? steamId = null, object? player = null, string? lobbyId = null, Lobby? lobby = null)
    {
        // Lateralus 28 Nov 2026: "The ranked lobbies are being listed in the regular mod lobby list, they should not be something you can join from
        // outside the ranked queue!!" Ranked lobbies are made with Open = false, and the full lists (GetLobbyList, SubscribeDirectory) skip them,
        // but every live update went out here unfiltered, so the host's first lobby report put the ranked lobby into everyone's list.
        if (kind == "lobby.upsert" && lobby is { Open: false }) return;
        long rev = ++Store.Revision;
        foreach (var p in Store.BySteam.Values.Where(x => x.Dir))
            To(p, "DirectoryUpdated", new { revision = rev, updates = new[] { new { revision = rev, kind, steamId, player, lobbyId, lobby = lobby?.Row(p.Build) } } });
    }
    async Task Flush()
    {
        List<(string conn, string method, object arg)> o; o = _out; _out = new();
        foreach (var (c, m, a) in o)
            try { await _ctx.Clients.Client(c).SendAsync(m, a); } catch (Exception e) { _log.LogWarning("send {m}: {e}", m, e.Message); }
    }
    void SetStatus(Player p, string st)
    {
        if (p.Status == st) return;
        p.Status = st;
        To(p, "PlayerStatusChanged", st);
        Dir("player.upsert", p.SteamId, p.Online());
    }
    void Remove(Player p, Lobby l, string reason)
    {
        var m = l.Members.FirstOrDefault(x => x.SteamId == p.SteamId);
        if (m == null) return;
        l.Members.Remove(m);
        p.LobbyId = null;
        SetStatus(p, "menu");
        bool ranked = Ranked.Matches.ContainsKey(l.Id);
        if (ranked) Ranked.OnRankedLeave(l, p.SteamId);   // leave cooldown (Lateralus 22 Nov)
        if (m.Host || l.Members.Count == 0 || ranked)
        {
            l.State = "closed";
            Ranked.OnLobbyClosed(l);
            ToLobby(l, "MatchFailed", new { lobbyId = l.Id, reason = m.Host ? "host_left" : ranked ? "ranked_player_left" : reason });
            ToLobby(l, "LobbyClosed", new { lobbyId = l.Id });
            foreach (var x in l.Members) if (Store.BySteam.TryGetValue(x.SteamId, out var xp)) { xp.LobbyId = null; SetStatus(xp, "menu"); }
            l.Members.Clear();
            Store.Lobbies.Remove(l.Id);
            Dir("lobby.removed", lobbyId: l.Id);
            _log.LogInformation("lobby {id} closed ({r})", l.Id, reason);
            return;
        }
        ToLobby(l, "PlayerLeft", new { lobbyId = l.Id, steamId = p.SteamId });
        if (l.State == "full") l.State = "gathering";
        ToLobby(l, "LobbyStateChanged", l.State_());
        Dir("lobby.upsert", lobbyId: l.Id, lobby: l);
    }
    void Join(Player p, Lobby l, bool host, int team = -1)
    {
        if (p.LobbyId != null && p.LobbyId != l.Id && Store.Lobbies.TryGetValue(p.LobbyId, out var old)) Remove(p, old, "moved");
        if (l.Members.All(x => x.SteamId != p.SteamId))
        {
            if (team < 0) team = l.Members.Count(x => x.Team == 0) <= l.Members.Count(x => x.Team == 1) ? 0 : 1;
            var m = new LobbyMember { SteamId = p.SteamId, Name = p.Name, Team = team, Host = host };
            l.Members.Add(m);
            ToLobby(l, "PlayerJoined", new { lobbyId = l.Id, player = new { steamId = m.SteamId, name = m.Name, team = m.Team, isHost = m.Host, joined = m.Joined, backfillPending = false } });
        }
        p.LobbyId = l.Id; p.SearchMode = null;
        SetStatus(p, "lobby");
        if (l.Full && l.State == "gathering") l.State = "full";
        Dir("lobby.upsert", lobbyId: l.Id, lobby: l);
    }
    Lobby NewLobby(Player host, string mode)
    {
        var l = new Lobby { Id = Guid.NewGuid().ToString("N")[..16], Mode = mode, Size = Store.Capacity(mode), Build = host.Build, HostId = host.SteamId, HostName = host.Name };
        Store.Lobbies[l.Id] = l;
        return l;
    }
    object PartyState(Player p)
    {
        Party? pt = p.PartyId != null && Store.Parties.TryGetValue(p.PartyId, out var x) ? x : null;
        object Member(string id) { Store.BySteam.TryGetValue(id, out var q); return new { steamId = id, name = q?.Name ?? id, status = q?.Status ?? "offline", version = q?.Version ?? "" }; }
        var incoming = Store.Parties.Values.Where(z => z.Invites.Contains(p.SteamId)).Select(z =>
        {
            Store.BySteam.TryGetValue(z.Leader, out var lp);
            return new { partyId = z.Id, fromSteamId = z.Leader, fromName = lp?.Name ?? z.Leader, size = z.Members.Count };
        }).ToArray();
        return new
        {
            party = pt == null ? null : new { id = pt.Id, leader = pt.Leader, members = pt.Members.Select(Member).ToArray(), invites = pt.Invites.Select(Member).ToArray(), search = (object?)null },
            incoming,
        };
    }
    void PartyNews(Party pt)
    {
        foreach (var id in pt.Members.Concat(pt.Invites).Distinct())
            if (Store.BySteam.TryGetValue(id, out var q)) To(q, "PartyChanged", PartyState(q));
    }

    // ---------- connection ----------
    public override async Task OnDisconnectedAsync(Exception? e)
    {
        lock (Store.Lock)
        {
            // Lateralus 28 Nov 2026 ("End keeps crashing in lobbies"): ArrowQueue reconnects on purpose after every 6,000 bytes it receives
            // (Signal.RotateBytes). Treating each drop as leaving removed players from their lobbies (host_left) every few seconds, and every
            // player.removed / player.upsert pushed other clients over 6 KB too: after the 15:31 restart players reconnected 100+ times in 6 min.
            // A dropped player now stays for ReconnectGraceSec; a Hello from the same Steam ID inside it re-attaches him without any change.
            if (Store.ByConn.Remove(Context.ConnectionId, out var p) && Store.BySteam.TryGetValue(p.SteamId, out var cur) && cur == p)
            {
                string conn = Context.ConnectionId;
                _ = Task.Run(async () =>
                {
                    await Task.Delay(TimeSpan.FromSeconds(ReconnectGraceSec));
                    lock (Store.Lock)
                    {
                        if (!Store.BySteam.TryGetValue(p.SteamId, out var now) || now != p || p.Conn != conn) return;   // came back in time
                        Ranked.Dequeue(p.SteamId);
                        if (p.LobbyId != null && Store.Lobbies.TryGetValue(p.LobbyId, out var l) && l.State != "starting") Remove(p, l, "left");
                        Store.BySteam.Remove(p.SteamId);
                        Ranked.Dlc.Remove(p.SteamId);
                        Dir("player.removed", p.SteamId);
                        _log.LogInformation("bye {name} ({id})", p.Name, p.SteamId);
                    }
                    await Flush();
                });
            }
        }
        await Flush();
        await base.OnDisconnectedAsync(e);
    }
    const double ReconnectGraceSec = 15;

    Task<object> Hello(string steamId, string name, string compat, string version, string pack)
    {
        if (string.IsNullOrWhiteSpace(steamId) || steamId.Length > 32) throw new HubException("bad_identity");
        lock (Store.Lock)
        {
            if (!Store.BySteam.TryGetValue(steamId, out var prior) || prior.Conn != Context.ConnectionId || prior.Build != Clip(compat, 128) || prior.Pack != Clip(pack, 64)) Ranked.Dlc.Remove(steamId);
            if (Store.BySteam.TryGetValue(steamId, out var old)) { Store.ByConn.Remove(old.Conn); old.Conn = Context.ConnectionId; old.Name = Clip(name, 64); old.Build = Clip(compat, 128); old.Version = Clip(version, 32); old.Pack = Clip(pack, 64); Store.ByConn[old.Conn] = old; }
            else
            {
                var p = new Player { Conn = Context.ConnectionId, SteamId = steamId, Name = Clip(name, 64), Build = Clip(compat, 128), Version = Clip(version, 32), Pack = Clip(pack, 64) };
                if (Ranked.Decks.TryGetValue(steamId, out var dk)) { p.RankedDeckOk = dk.ok; p.RankedDeck = dk.name; }   // ArrowQueue reconnects: keep the reported ranked deck
                Store.ByConn[p.Conn] = p; Store.BySteam[steamId] = p;
                Dir("player.upsert", steamId, p.Online());
            }
            _log.LogInformation("hello {name} ({id}) build {b}", name, steamId, Clip(compat, 16));
        }
        return Task.FromResult<object>(new { ok = true });
    }
    public async Task<object> HelloKeyed(string steamId, string name, string compat, string version, string pack, string key) { var r = await Hello(steamId, name, compat, version, pack); await Flush(); return r; }
    public async Task<object> HelloUnverified(string steamId, string name, string compat, string version, string pack) { var r = await Hello(steamId, name, compat, version, pack); await Flush(); return r; }

    public async Task<object?> ReportPresence(string place, string pack)
    {
        lock (Store.Lock)
        {
            var p = Me(); p.Pack = Clip(pack, 64);
            var st = (place ?? "menu").ToLowerInvariant() switch { "battle" or "ingame" => "battle", "lobby" or "inlobby" => "lobby", _ => p.LobbyId != null ? "lobby" : p.SearchMode != null ? "searching" : "menu" };
            SetStatus(p, st);
        }
        await Flush(); return null;
    }

    public object GetSessionState()
    {
        lock (Store.Lock)
        {
            var p = Me();
            return new { status = p.Status, isSearching = p.SearchMode != null, lobbyId = p.LobbyId, party = PartyState(p) };
        }
    }

    // Deployment ready (Lateralus 2 Dec 2026, thread Lateralus UI): every FA client in a match calls this about twice a second during the
    // deployment pause with the match key (host id + seed, the same on every client), its own ready state and the number of human players it
    // counts. When all of them are ready the hub sets goAt = now + 10 s; anyone un-readying before goAt cancels it. After goAt nothing changes.
    // Clients unpause at goAt (hub time, sent as now with every answer). Rooms are forgotten 15 min after their last call.
    // dev.6+: state 1 ready, 0 not ready, -1 read only (polls). DeployReady (bool) stays for 0.9.10-dev.5 clients.
    public object DeployReady(string match, bool ready, int need) => DeployReady2(match, ready ? 1 : 0, need);
    // DeployReady3 (Lateralus 3 Dec 2026, deployment panel with one circle per player per team): as DeployReady2, plus this player's team
    // ("A" / "B", "" for an observer) and the ready count per team in the answer.
    public object DeployReady3(string match, int state, int need, string team)
    {
        lock (Store.Lock)
        {
            var key = Clip(match ?? "", 64); var t = team is "A" or "B" ? team : "";
            bool was = false; if (Store.Deploy.TryGetValue(key, out var r0)) { was = r0.Ready.Contains(Me().SteamId); if (t.Length > 0) r0.Team[Me().SteamId] = t; }
            var a = DeployReady2(match ?? "", state, need);
            var r = Store.Deploy[key];
            if (t.Length > 0) r.Team[Me().SteamId] = t;
            int ra = r.Ready.Count(id => r.Team.TryGetValue(id, out var x) && x == "A"), rb = r.Ready.Count(id => r.Team.TryGetValue(id, out var x) && x == "B");
            // Clients up to 1.0.0-dev.10 go to DeployReady2 after a reconnect and send no team: then -1, and the panel fills its circles from the total
            // (Lateralus 28 Dec 2026: "PLAYERS READY 3/3 but only one circle is filled").
            if (ra + rb < r.Ready.Count) ra = rb = -1;
            var j = System.Text.Json.JsonSerializer.SerializeToElement(a);
            // The ready of the last player starts the countdown and its beeps: no ready sound for it (Lateralus 28 Dec 2026), and it does not count for his limit.
            bool mine = j.GetProperty("mine").GetBoolean(); if (t.Length > 0 && mine != was && !(mine && r.GoAt > 0)) r.Sound(Me().SteamId, t, mine, j.GetProperty("now").GetInt64());
            var (up, down, lastUp) = r.Sounds.GetValueOrDefault(t);   // only the caller's own team: nobody hears the enemy
            return new { ready = j.GetProperty("ready").GetInt32(), need = j.GetProperty("need").GetInt32(), mine = j.GetProperty("mine").GetBoolean(),
                goAt = j.GetProperty("goAt").GetInt64(), now = j.GetProperty("now").GetInt64(), readyA = ra, readyB = rb, soundUp = up, soundDown = down, soundLastUp = lastUp };
        }
    }
    public object DeployReady2(string match, int state, int need)
    {
        lock (Store.Lock)
        {
            var p = Me(); var key = Clip(match ?? "", 64); var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach (var old in Store.Deploy.Where(kv => now - kv.Value.Seen > 15 * 60_000).Select(kv => kv.Key).ToList()) Store.Deploy.Remove(old);
            if (!Store.Deploy.TryGetValue(key, out var r)) Store.Deploy[key] = r = new DeployRoom();
            r.Seen = now; r.Need = Math.Max(r.Need, Math.Clamp(need, 1, 20));
            bool started = r.GoAt > 0 && now >= r.GoAt;
            if (!started)
            {
                if (state == 1) r.Ready.Add(p.SteamId); else if (state == 0) r.Ready.Remove(p.SteamId);
                if (r.Ready.Count >= r.Need && r.GoAt == 0) r.GoAt = now + 10_000;
                else if (r.Ready.Count < r.Need && r.GoAt > 0) r.GoAt = 0;   // cancelled
            }
            return new { ready = r.Ready.Count, need = r.Need, mine = r.Ready.Contains(p.SteamId), goAt = r.GoAt, now };
        }
    }

    // Ranked view for the FA ranked menu: own ratings/levels on both ladders, players searching per mode, the season.
    public object? SetRankedDeck(bool ok, string name) { lock (Store.Lock) { var p = Me(); p.RankedDeckOk = ok; p.RankedDeck = Clip(name ?? "", 64); Ranked.Decks[p.SteamId] = (ok, p.RankedDeck); } return null; }
    // the DLCs this player has (client MapDlc.cs, Lateralus 1 Jan 2027): only a player with a map's DLC can be its host
    public object? SetDlc(int[] owned) { lock (Store.Lock) Ranked.Dlc[Me().SteamId] = (owned ?? Array.Empty<int>()).Where(i => i is > 0 and < 100).Take(20).ToHashSet(); return null; }
    public object GetRanked() { lock (Store.Lock) { var p = Me(); return new { season = Ranked.Season, seasonName = Ranked.SeasonName, seasonTime = Ranked.SeasonTime(), me = Ranked.Me(p.SteamId), searching = Ranked.QueueInfo(), inQueue = Ranked.Queue.Any(e => e.Members.Contains(p.SteamId)), match = Ranked.MatchOf(p.SteamId),
        pools = Ranked.Formats.ToDictionary(f => f.Key, f => f.Value.pool), recentPlayers = Ranked.RecentPlayers(p.SteamId),
        groupDecks = Ranked.GroupDecks(p), extra = Ranked.Extra(p.SteamId), search = Ranked.SearchInfo(p.SteamId) }; } }
    public object GetRankedLeaderboard(string ladder) { lock (Store.Lock) return ladder is "1v1" or "team" ? Ranked.Board(ladder) : throw new HubException("bad_ladder"); }

    // tick 0 = read only. The first player who reports for a match is its host; a report of anybody else changes nothing. A report that is there stays as it is, so that all games count with the same one
    public object GeneralPaid(string match, int tick, double start, double income)
    {
        lock (Store.Lock)
        {
            var me = Me(); var key = Clip(match ?? "", 40); var now = DateTime.UtcNow;
            foreach (var old in Store.Paid.Where(kv => now - kv.Value.Seen > TimeSpan.FromMinutes(30)).Select(kv => kv.Key).ToList()) Store.Paid.Remove(old);
            Store.Paid.TryGetValue(key, out var m); bool good = tick is > 0 and <= 7200 && start is >= 0.5 and <= 3 && income is >= 0.5 and <= 3;
            if (m == null && good && key.Length > 0) Store.Paid[key] = m = new PaidMatch { Host = me.SteamId };
            if (m == null) return new { reports = Array.Empty<double[]>() };
            m.Seen = now; if (good && m.Host == me.SteamId) m.Reports.TryAdd(tick, (start, income));
            return new { reports = m.Reports.Reverse().Take(6).Select(r => new[] { r.Key, r.Value.start, r.Value.income }).ToArray() };
        }
    }

    // DeepSeek lobbies (DeepSeek.cs, Osama 24 Dec 2026)
    public object DeepSeekSync(JsonElement report) { lock (Store.Lock) { DeepSeek.Log ??= _log; return DeepSeek.Sync(Me(), report, DateTime.UtcNow); } }

    // invite to a lobby (LobbyInvites.cs, Lateralus 31 Dec 2026)
    public async Task<object> InviteToLobby(string to, JsonElement lobby)
    {
        string why;
        lock (Store.Lock)
        {
            var p = Me(); var q = Store.BySteam.GetValueOrDefault(to ?? ""); object? m;
            (why, m) = LobbyInvites.Make(p, q, lobby, DateTime.UtcNow);
            if (m != null) { To(q!, "LobbyInvite", m); _log.LogInformation("lobby invite {from} -> {to}", p.Name, q!.Name); }
        }
        await Flush(); return new { sent = why == "", why };
    }

    // the Freedom Arrow version of everybody in a lobby (LobbyVersion.cs, Lateralus 1 Jan 2027): only those who are online here; no version = not a Freedom Arrow client
    public object LobbyVersions(string[] ids)
    {
        lock (Store.Lock)
        {
            Me(); return (ids ?? Array.Empty<string>()).Take(16).Distinct().Where(i => i != null && Store.BySteam.ContainsKey(i)).Select(i => Store.BySteam[i])
                .ToDictionary(p => p.SteamId, p => new { version = p.Pack.StartsWith("FA ") ? p.Pack[3..] : "", build = p.Build });
        }
    }

    public object PrivateLobby(JsonElement report) { lock (Store.Lock) return PrivateLobbies.Sync(Me(), report, DateTime.UtcNow); }

    public object ReportMode(string mode, string match) { lock (Store.Lock) { Modes.Report(Me(), mode, match); return true; } }
    public object ModeStatus() { lock (Store.Lock) return Modes.Status(Me(), DateTime.UtcNow); }

    public object DeepSeekOpen() { lock (Store.Lock) return DeepSeek.Open(Me(), DateTime.UtcNow); }
    public object DeepSeekJoin(JsonElement what) { lock (Store.Lock) { DeepSeek.Log ??= _log; return DeepSeek.Join(Me(), what, DateTime.UtcNow); } }

    public object GetOnlinePlayers() { lock (Store.Lock) return Store.BySteam.Values.Select(p => p.Online()).ToArray(); }

    public object GetLobbyList(string compat)
    {
        lock (Store.Lock) return Store.Lobbies.Values.Where(l => l.Open && l.State != "closed").Select(l => l.Row(compat == "?" ? null : compat)).ToArray();
    }

    public object SubscribeDirectory(string compat)
    {
        lock (Store.Lock)
        {
            var p = Me(); p.Dir = true;
            return new { revision = Store.Revision, players = Store.BySteam.Values.Select(x => x.Online()).ToArray(), lobbies = Store.Lobbies.Values.Where(l => l.Open && l.State != "closed").Select(l => l.Row(p.Build)).ToArray() };
        }
    }

    public async Task<object?> FindMatch(string mode)
    {
        mode = Clip(mode, 8);
        lock (Store.Lock)
        {
            var p = Me();
            if (p.LobbyId != null) throw new HubException("leave_lobby_first");
            if (Ranked.QueueFor(mode) is string queue)
            {
                var err = Ranked.Enqueue(p, queue);
                if (err != null) throw new HubException(err);
                goto done;
            }
            // Lateralus 9 Dec 2026 ("the 'pick the map screen' when creating lobby is still showing up sometimes ... proper fix"): mod lobbies have
            // no search since 22 Nov (players join from the Mod Lobbies list), so a non-ranked FindMatch no longer makes the caller host of a new
            // lobby (that is what opened ArrowQueue's PICK THE MAP). Old clients and ArrowQueue's reconnect re-search get this text as the reason.
            _log.LogInformation("find {name} {mode}: refused, mod lobbies have no search", p.Name, mode);
            throw new HubException("mod lobbies have no search - join or create one on the Mod Lobbies page");
            p.SearchMode = mode;
            SetStatus(p, "searching");
            var l = Store.Lobbies.Values.Where(x => x.Open && x.State == "gathering" && !x.Full && x.Mode == mode && x.Build == p.Build && !x.Banned.Contains(p.SteamId)
                && !x.Scenario.Contains("PvE", StringComparison.OrdinalIgnoreCase))   // never search players into a PvE / vs AI lobby (Osama 28 Nov 15:2x)
                .OrderByDescending(x => x.Members.Count).FirstOrDefault();
            bool host = l == null;
            if (l == null) { l = NewLobby(p, mode); l.FromSearch = true; }
            Join(p, l, host);
            To(p, "MatchFound", new { lobbyId = l.Id, mode = l.Mode });
            // Group: the leader's search brings the members along (the client follows a MatchFound when it is not the leader).
            if (p.PartyId != null && Store.Parties.TryGetValue(p.PartyId, out var pt) && pt.Leader == p.SteamId)
                foreach (var id in pt.Members.Where(id => id != p.SteamId))
                    if (Store.BySteam.TryGetValue(id, out var q) && q.LobbyId == null && !l.Full) { Join(q, l, false); To(q, "MatchFound", new { lobbyId = l.Id, mode = l.Mode }); }
            _log.LogInformation("find {name} {mode}: {what} {id}", p.Name, mode, host ? "hosts" : "joins", l.Id);
        }
        done:
        await Flush(); Ranked.Flush(); return null;
    }

    public async Task<object?> CancelFind()
    {
        lock (Store.Lock) { var p = Me(); Ranked.Dequeue(p.SteamId); p.SearchMode = null; if (p.LobbyId == null) SetStatus(p, "menu"); }
        await Flush(); Ranked.Flush(); return null;
    }

    public async Task<object?> JoinOpenLobby(string lobbyId)
    {
        lock (Store.Lock)
        {
            var p = Me();
            if (!Store.Lobbies.TryGetValue(lobbyId ?? "", out var l) || l.State == "closed") throw new HubException("no_lobby");
            if (l.Banned.Contains(p.SteamId)) throw new HubException("not_available");
            // A closed lobby (a ranked match) takes only its own players; the queue puts them in (Lateralus 28 Nov 2026).
            if (!Ranked.MayEnter(l, p.SteamId)) throw new HubException("not_available");
            if (l.Full) throw new HubException("lobby_full");
            Join(p, l, false);
            To(p, "MatchFound", new { lobbyId = l.Id, mode = l.Mode });
        }
        await Flush(); return null;
    }

    // Host already made the native lobby: register it and return the lobby id (string).
    public async Task<string> OpenExistingLobby(string mode, int team, JsonElement report)
    {
        string id;
        lock (Store.Lock)
        {
            var p = Me();
            Lobby l;
            if (p.LobbyId != null && Store.Lobbies.TryGetValue(p.LobbyId, out var cur) && cur.HostId == p.SteamId) l = cur;
            else { if (p.LobbyId != null && Store.Lobbies.TryGetValue(p.LobbyId, out var o)) Remove(p, o, "moved"); l = NewLobby(p, Clip(mode, 8)); Join(p, l, true, Math.Clamp(team, 0, 1)); }
            ApplyReport(l, report);
            id = l.Id;
            ToLobby(l, "LobbyStateChanged", l.State_());
            Dir("lobby.upsert", lobbyId: l.Id, lobby: l);
            if (l.Open) _log.LogInformation("open lobby {id} by {name} {mode} {map}", l.Id, p.Name, l.Mode, l.Scenario);
        }
        await Flush(); return id;
    }

    // Osama 19 Nov 2026: the #looking-for-game post links the game's own join link (share.brokenarrowgame.tech/invite/...). ba-lfg-watch
    // reads the host's native invite from this journal line (not written for a ranked lobby); it is the same invite every joiner already receives through JoinGameServer.
    public static ILogger? InviteLog;
    static void ApplyReport(Lobby l, JsonElement r)
    {
        if (r.ValueKind != JsonValueKind.Object) return;
        if (r.TryGetProperty("invite", out var inv) && inv.ValueKind == JsonValueKind.Object)
        {
            var changed = l.Invite == null || l.Invite.Value.GetRawText() != inv.GetRawText();
            l.Invite = inv.Clone();
            if (changed && l.Open) InviteLog?.LogInformation("invite lobby {id} {invite}", l.Id, inv.GetRawText());
        }
        if (r.TryGetProperty("scenario", out var s) && s.ValueKind == JsonValueKind.String)
        {
            l.Scenario = Clip(s.GetString(), 128);
        }
        if (r.TryGetProperty("playerCount", out var c) && c.TryGetInt32(out var ci)) l.PlayerCount = ci;
        if (r.TryGetProperty("slotsA", out var a) && a.TryGetInt32(out var ai)) l.SlotsA = ai;
        if (r.TryGetProperty("slotsB", out var bb) && bb.TryGetInt32(out var bi)) l.SlotsB = bi;
    }

    public async Task<object> JoinLobby(string lobbyId)
    {
        object roster;
        lock (Store.Lock)
        {
            var p = Me();
            if (!Store.Lobbies.TryGetValue(lobbyId ?? "", out var l) || l.State == "closed") throw new HubException("no_lobby");
            if (!Ranked.MayEnter(l, p.SteamId)) throw new HubException("not_available");
            if (l.Members.All(x => x.SteamId != p.SteamId)) { if (l.Full) throw new HubException("lobby_full"); Join(p, l, false); }
            roster = l.Roster();
            if (l.Invite != null && l.HostId != p.SteamId) To(p, "JoinGameServer", new { lobbyId = l.Id, invite = l.Invite });
        }
        await Flush(); return roster;
    }

    public async Task<object?> ReportGameLobby(string lobbyId, JsonElement report)
    {
        lock (Store.Lock)
        {
            var p = Me();
            if (!Store.Lobbies.TryGetValue(lobbyId ?? "", out var l)) throw new HubException("no_lobby");
            if (l.HostId != p.SteamId) throw new HubException("not_host");
            bool first = l.Invite == null;
            ApplyReport(l, report);
            // Osama 28 Nov 2026 15:2x ("people are making lobbies and its getting autoqueued into a empty game"): a searching player who is made
            // host gets a lobby on his last-used map (ArrowQueue Game.DefaultMap). When that is an [FA] PvE / vs AI map (one human slot), the
            // lobby is full at once and launches as a solo game; 15:22 Blitzreplaycast's 5v5 search started '[FA] PvE 1P CN Dead Center' alone.
            // Such a lobby is taken out of matchmaking: nobody is sent to it and the host's search stops. (Written by thread 1573561286803980289
            // into the stale faqueue/Program.cs copy; ported here, the source the live hub is built from.)
            // Lateralus 2 Dec 2026 18:1x ("the PvE lobbies with open slots don't seem to show up in the mod lobbies list"): this removal also hit
            // host-made lobbies; picking a PvE map took the lobby off the list. Now only a lobby made by a search (FromSearch) is removed; a
            // host's own PvE lobby stays listed (FindMatch already never sends searchers to a PvE map).
            if (l.FromSearch && l.Scenario.Contains("PvE", StringComparison.OrdinalIgnoreCase) && !Ranked.Matches.ContainsKey(l.Id))
            {
                _log.LogInformation("lobby {id} on PvE map {map}: removed from matchmaking", l.Id, l.Scenario);
                To(p, "MatchFailed", new { lobbyId = l.Id, reason = "pve_map" });
                Remove(p, l, "pve_map");
            }
            else
            {
                if (l.Invite != null)
                    foreach (var m in l.Members.Where(m => !m.Host && (first || !m.Joined)))
                        if (Store.BySteam.TryGetValue(m.SteamId, out var q)) To(q, "JoinGameServer", new { lobbyId = l.Id, invite = l.Invite });
                ToLobby(l, "LobbyStateChanged", l.State_());
                Dir("lobby.upsert", lobbyId: l.Id, lobby: l);
            }
        }
        await Flush(); return null;
    }

    public async Task<object?> ConfirmJoined(string lobbyId)
    {
        lock (Store.Lock)
        {
            var p = Me();
            if (Store.Lobbies.TryGetValue(lobbyId ?? "", out var l) && l.Members.FirstOrDefault(x => x.SteamId == p.SteamId) is { } m)
            {
                m.Joined = true;
                ToLobby(l, "LobbyStateChanged", l.State_());
            }
        }
        await Flush(); return null;
    }

    public async Task<object?> ReportStarted(string lobbyId)
    {
        lock (Store.Lock)
        {
            if (Store.Lobbies.TryGetValue(lobbyId ?? "", out var l))
            {
                l.State = "starting";
                Ranked.OnStarted(l);
                Ranked.NotePlayed(l);
                ToLobby(l, "MatchStarted", new { lobbyId = l.Id });
                foreach (var m in l.Members) if (Store.BySteam.TryGetValue(m.SteamId, out var q)) { q.LobbyId = null; SetStatus(q, "battle"); }
                Store.Lobbies.Remove(l.Id);
                Dir("lobby.removed", lobbyId: l.Id);
                _log.LogInformation("lobby {id} started ({n} players, {map})", l.Id, l.Members.Count, l.Scenario);
            }
        }
        await Flush(); return null;
    }

    public async Task<object?> ReportFailed(string lobbyId, string reason)
    {
        lock (Store.Lock)
        {
            var p = Me();
            if (Store.Lobbies.TryGetValue(lobbyId ?? "", out var l)) Remove(p, l, Clip(reason, 64));
        }
        await Flush(); return null;
    }

    public async Task<object?> LeaveLobby(string lobbyId)
    {
        lock (Store.Lock)
        {
            var p = Me(); p.SearchMode = null;
            if (Store.Lobbies.TryGetValue(lobbyId ?? p.LobbyId ?? "", out var l)) Remove(p, l, "left");
            else if (p.LobbyId == null) SetStatus(p, "menu");
        }
        await Flush(); return null;
    }

    public async Task<object?> ReportReturnedToMenu()
    {
        lock (Store.Lock) { var p = Me(); if (p.LobbyId == null) { p.SearchMode = null; SetStatus(p, "menu"); } }
        await Flush(); return null;
    }

    public object? WatchLobby(string lobbyId, string compat)
    {
        lock (Store.Lock)
        {
            if (!Store.Lobbies.TryGetValue(lobbyId ?? "", out var l) || l.Invite == null || !l.Open) throw new HubException("not_watchable");   // nobody watches a ranked lobby
            return l.Invite;
        }
    }

    public async Task<object?> BanFromLobby(string lobbyId, string steamId)
    {
        lock (Store.Lock)
        {
            var p = Me();
            if (Store.Lobbies.TryGetValue(lobbyId ?? "", out var l) && l.HostId == p.SteamId && steamId != p.SteamId)
            {
                l.Banned.Add(steamId);
                if (Store.BySteam.TryGetValue(steamId, out var q)) { To(q, "LobbyBanned", new { lobbyId = l.Id }); Remove(q, l, "banned"); }
            }
        }
        await Flush(); return null;
    }

    public async Task<object> PartyAction(string action, string? to, string? partyId)
    {
        object result;
        lock (Store.Lock)
        {
            var p = Me();
            Party? pt = p.PartyId != null && Store.Parties.TryGetValue(p.PartyId, out var x) ? x : null;
            switch (action)
            {
                case "state": break;
                case "invite":
                    if (string.IsNullOrEmpty(to) || !Store.BySteam.ContainsKey(to)) throw new HubException("target_offline");
                    if (pt == null) { pt = new Party { Leader = p.SteamId }; pt.Members.Add(p.SteamId); Store.Parties[pt.Id] = pt; p.PartyId = pt.Id; }
                    if (pt.Leader != p.SteamId) throw new HubException("not_leader");
                    if (pt.Members.Count + pt.Invites.Count >= 5) throw new HubException("party_full");
                    if (!pt.Invites.Contains(to) && !pt.Members.Contains(to)) pt.Invites.Add(to);
                    PartyNews(pt); break;
                case "accept":
                    if (partyId == null || !Store.Parties.TryGetValue(partyId, out var ap) || !ap.Invites.Remove(p.SteamId)) throw new HubException("no_invite");
                    if (pt != null && pt != ap) Leave(p, pt);
                    ap.Members.Add(p.SteamId); p.PartyId = ap.Id; PartyNews(ap);
                    // Osama 21 Nov 2026: "when we invite people, let's not invite them to our group, we just invite them to our lobby". When the
                    // inviter is in a gathering lobby, accepting sends the guest that lobby as a MatchFound; ArrowQueue's client already follows its
                    // party leader into a MatchFound lobby (Signal.Matched -> FollowLater -> Flow.BeginFollow -> JoinLobby), so no client update is needed.
                    if (Store.BySteam.TryGetValue(ap.Leader, out var lead) && lead.LobbyId != null && Store.Lobbies.TryGetValue(lead.LobbyId, out var ll)
                        && ll.State == "gathering" && !ll.Full && !ll.Banned.Contains(p.SteamId) && ll.Members.All(m => m.SteamId != p.SteamId))
                    {
                        To(p, "MatchFound", new { lobbyId = ll.Id, mode = ll.Mode });
                        _log.LogInformation("lobby invite {name} -> lobby {id} of {host}", p.Name, ll.Id, lead.Name);
                    }
                    break;
                case "decline":
                    if (partyId != null && Store.Parties.TryGetValue(partyId, out var dp)) { dp.Invites.Remove(p.SteamId); PartyNews(dp); }
                    break;
                case "kick":
                    if (pt == null || pt.Leader != p.SteamId) throw new HubException("not_leader");
                    if (to != null && pt.Members.Remove(to) | pt.Invites.Remove(to))
                    {
                        if (Store.BySteam.TryGetValue(to, out var kq)) { kq.PartyId = null; To(kq, "PartyChanged", PartyState(kq)); }
                        PartyNews(pt);
                    }
                    break;
                case "leave":
                    if (pt != null) Leave(p, pt);
                    break;
                default: throw new HubException("bad_action");
            }
            result = PartyState(p);
        }
        await Flush(); return result;
    }

    void Leave(Player p, Party pt)
    {
        pt.Members.Remove(p.SteamId); p.PartyId = null;
        if (pt.Members.Count == 0) { Store.Parties.Remove(pt.Id); return; }
        if (pt.Leader == p.SteamId) pt.Leader = pt.Members[0];
        PartyNews(pt);
    }
}

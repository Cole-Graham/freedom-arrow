// DeepSeek lobbies (Osama 24 Dec 2026): "Player vs Deepseek should open to a lobby except there's only 3 people. you can queue as any size such as a party of 1 or 2 or 3. If you
// queue with anything smaller than 3, the matchmaker puts you into a queue to find another player to fill the party to 3 ... If players want to queue as 1 or 2, they need to lock
// the slots". The lobby is a normal game lobby that its host makes; this file only knows who is in it and which lobbies look for players.
// Every FA client in such a lobby calls DeepSeekSync about once a second. The host's call carries the players, the open slots, whether he searches and the game's own invite; the
// answer says what the lobby shows. Two searching lobbies of the same build and the same size (players + open slots) are put together when the players of the one fit into the open
// slots of the other: the smaller (then the newer) one gets the invite of the other as "move", and its players leave and join. A full lobby gets a start time.
using System.Text.Json;

sealed class DsLobby
{
    public string Id = "", Host = "", HostName = "", Build = "";
    public List<string> Players = new();
    public int Free; public bool Search, Play, Matched, Plays = true; public JsonElement? Invite;
    public DateTime Seen, Since; public DateTime? StartAt;
    public readonly Dictionary<string, DateTime> Coming = new();   // players sent here who are not in yet
    public int Count => Players.Count + Coming.Count;
    public int Open => Free - Coming.Count;
    public int Size => Players.Count + Free;
}

static class DeepSeek
{
    public const int Max = 3;
    public const double GoneSec = 15, ComeSec = 60, DeckSec = 45, PlaySec = 5;
    public static readonly Dictionary<string, DsLobby> Lobbies = new();
    static readonly Dictionary<string, (JsonElement invite, string host, string from, DateTime until)> Moves = new();
    public static ILogger? Log;

    static string S(JsonElement r, string k, int n) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString()!.Length > n ? v.GetString()![..n] : v.GetString()!) : "";
    static bool B(JsonElement r, string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;

    // under Store.Lock
    public static object Sync(Player p, JsonElement r, DateTime now)
    {
        foreach (var k in Lobbies.Values.Where(l => (now - l.Seen).TotalSeconds > GoneSec).Select(l => l.Id).ToList()) Lobbies.Remove(k);
        foreach (var k in Moves.Where(m => m.Value.until < now).Select(m => m.Key).ToList()) Moves.Remove(k);
        if (r.ValueKind != JsonValueKind.Object) return Nothing;
        string id = S(r, "lobby", 40);
        if (B(r, "host") && id.Length > 0) Report(p, id, r, now);
        // a move is offered until the player reports the new lobby, so one lost answer does not leave him behind
        if (Moves.TryGetValue(p.SteamId, out var mv)) { if (id == mv.from || id.Length == 0) return new { known = true, move = (object)mv.invite, moveHost = mv.host }; Moves.Remove(p.SteamId); }
        if (!Lobbies.TryGetValue(id, out var l)) return Nothing;
        return new
        {
            known = true, host = l.HostName, players = l.Count, coming = l.Coming.Count, open = Math.Max(0, l.Open), size = Math.Min(Max, l.Size), searching = l.Search, matched = l.Matched,
            waitSec = l.Search ? (int)(now - l.Since).TotalSeconds : 0, others = Lobbies.Values.Where(x => x != l && x.Search && x.Open > 0 && x.Build == l.Build).Sum(x => x.Count),
            startMs = l.StartAt is DateTime t ? Math.Max(0, (int)(t - now).TotalMilliseconds) : -1,
        };
    }
    static readonly object Nothing = new { known = false };

    static void Report(Player p, string id, JsonElement r, DateTime now)
    {
        if (Lobbies.TryGetValue(id, out var l) && l.Host != p.SteamId) { if ((now - l.Seen).TotalSeconds < 5) return; l.Host = p.SteamId; }   // the game made another player host once the old one is gone
        if (l == null) { foreach (var k in Lobbies.Values.Where(x => x.Host == p.SteamId).Select(x => x.Id).ToList()) Lobbies.Remove(k); Lobbies[id] = l = new DsLobby { Id = id, Host = p.SteamId, Since = now }; Log?.LogInformation("deepseek lobby {id} by {name}", id, p.Name); }
        l.Seen = now; l.HostName = p.Name; l.Build = p.Build;
        l.Players = r.TryGetProperty("players", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Distinct().Take(Max).ToList() : new();
        // The host must play: his PC runs the bots, and until the build after 0.9.16c it paid them nothing while he watched (fight 10347271, 28 Dec 2026). "players" are those with a slot; "client..." stands for one whose
        // Steam id the host's game does not know yet, which can be the host himself
        bool plays = l.Players.Contains(p.SteamId) || l.Players.Count == 0 || l.Players.Any(x => x.StartsWith("client"));
        if (plays && !l.Players.Contains(p.SteamId)) l.Players.Insert(0, p.SteamId);
        l.Free = Math.Clamp(r.TryGetProperty("free", out var f) && f.TryGetInt32(out var n) ? n : 0, 0, Math.Max(0, Max - l.Players.Count));
        if (r.TryGetProperty("invite", out var inv) && inv.ValueKind == JsonValueKind.Object) l.Invite = inv.Clone();
        foreach (var k in l.Coming.Where(c => l.Players.Contains(c.Key) || c.Value < now).Select(c => c.Key).ToList()) l.Coming.Remove(k);
        bool search = plays && B(r, "search") && !Moves.Any(m => m.Value.from == id), play = plays && B(r, "play");
        if (!plays && l.Plays) Log?.LogInformation("deepseek lobby {id}: the host {name} has no slot, no search and no start", id, p.Name); l.Plays = plays;
        if (search && !l.Search) { l.Since = now; Log?.LogInformation("deepseek search: {name}, {n} players, {f} open", p.Name, l.Players.Count, l.Free); }
        if (!search && !play) l.Matched = false;
        l.Search = search; l.Play = play;
        if (l.Search && l.Open > 0) Match(l, now);
        bool ready = (l.Search || l.Play) && l.Free == 0 && l.Coming.Count == 0;
        if (!ready) l.StartAt = null;
        else if (l.StartAt == null) { l.StartAt = now.AddSeconds(l.Matched ? DeckSec : PlaySec); Log?.LogInformation("deepseek lobby {id} complete: {n} players, starts in {s} s", id, l.Players.Count, l.Matched ? DeckSec : PlaySec); }
    }

    static void Match(DsLobby me, DateTime now)
    {
        bool Can(DsLobby x) => x.Search && x.Invite != null && x.Open > 0 && x.Coming.Count == 0 && x.StartAt == null;
        if (!Can(me)) return;
        var best = Lobbies.Values.Where(x => x != me && Can(x) && x.Build == me.Build && x.Size == me.Size && Math.Min(x.Count, me.Count) <= (x.Count >= me.Count ? x.Open : me.Open))
            .OrderByDescending(x => x.Count + me.Count).ThenBy(x => x.Since).FirstOrDefault();   // the fullest team first, then who waits longest
        if (best == null) return;
        var (stay, go) = best.Count > me.Count || (best.Count == me.Count && best.Since <= me.Since) ? (best, me) : (me, best);
        foreach (var id in go.Players) { stay.Coming[id] = now.AddSeconds(ComeSec); Moves[id] = (stay.Invite!.Value, stay.HostName, go.Id, now.AddSeconds(ComeSec)); }
        go.Search = false; go.StartAt = null; stay.Matched = true;
        Log?.LogInformation("deepseek match: {n} players of {a} go to {b} ({c}/{size})", go.Players.Count, go.HostName, stay.HostName, stay.Count, stay.Size);
    }
}

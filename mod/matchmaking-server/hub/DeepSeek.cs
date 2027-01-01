// DeepSeek lobbies (Osama 24 Dec 2026): "Player vs Deepseek should open to a lobby except there's only 3 people. you can queue as any size such as a party of 1 or 2 or 3. If you
// queue with anything smaller than 3, the matchmaker puts you into a queue to find another player to fill the party to 3 ... If players want to queue as 1 or 2, they need to lock
// the slots". The lobby is a normal game lobby that its host makes; this file only knows who is in it and which lobbies look for players.
// Every FA client in such a lobby calls DeepSeekSync about once a second. The host's call carries the players, the open slots, whether he searches and the game's own invite; the
// answer says what the lobby shows. Two searching lobbies of the same build and the same size (players + open slots) are put together when the players of the one fit into the open
// slots of the other: the smaller (then the newer) one gets the invite of the other as "move", and its players leave and join. A full lobby gets a start time.
// Team sizes and LAUNCH (Osama 31 Dec 2026, 17:29: "I want to allow people to play with deepseek with 2v2 and 4v4", "the game shouldn't start on its own, it should change the button to launch when the lobby is full"; Virgil V726,
// V736). A host from that build on sends "size" (1 to 4) and "manual": only lobbies of one size meet, and a full team gets no start time until he presses LAUNCH ("play"), then the 5 s with CANCEL. "search" stays on while the team is
// full, so when somebody leaves the search goes on by itself. Size 1 (1v1, Osama 31 Dec 2026, 18:16; Virgil V743) has no open slot, so nobody is sent there and no list shows it. A call without the two is an older game: 3v3 with the old clock, the answers as they were.
using System.Text.Json;

sealed class DsLobby
{
    public string Id = "", Host = "", HostName = "", Build = "";
    public List<string> Players = new();
    public int Free, Team = DeepSeek.Old; public bool Manual, Search, Play, Matched, Plays = true, Listed; public JsonElement? Invite;
    public DateTime Seen, Since; public DateTime? StartAt;
    public readonly Dictionary<string, DateTime> Coming = new();   // players sent here who are not in yet
    public int Count => Players.Count + Coming.Count;
    public int Open => Free - Coming.Count;
    public int Size => Players.Count + Free;
}

static class DeepSeek
{
    public const int Old = 3, Least = 1, Most = 4;   // players in a team: of a game that sends no size, and what a host may choose
    public const double GoneSec = 15, ComeSec = 60, DeckSec = 45, PlaySec = 5;
    public static readonly Dictionary<string, DsLobby> Lobbies = new();
    static readonly Dictionary<string, (JsonElement invite, string host, string from, DateTime until, string to)> Moves = new();
    public static ILogger? Log;

    static string S(JsonElement r, string k, int n) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString()!.Length > n ? v.GetString()![..n] : v.GetString()!) : "";
    static bool B(JsonElement r, string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;

    // under Store.Lock
    public static object Sync(Player p, JsonElement r, DateTime now)
    {
        Purge(now);
        if (r.ValueKind != JsonValueKind.Object) return Nothing;
        string id = S(r, "lobby", 40);
        if (B(r, "giveUp")) { Drop(p.SteamId); return Nothing; }   // his game could not get into the lobby: the slot is free again
        if (B(r, "host") && id.Length > 0) Report(p, id, r, now);
        if (id.Length == 0) Closed(p, now);
        if (Moves.TryGetValue(p.SteamId, out var away) && !Lobbies.ContainsKey(away.to)) { Moves.Remove(p.SteamId); return new { known = false, gone = true }; }   // the lobby he is on his way to is closed
        // a move is offered until the player reports the new lobby, so one lost answer does not leave him behind
        if (Moves.TryGetValue(p.SteamId, out var mv)) { if (id == mv.from || id.Length == 0) return new { known = true, move = (object)mv.invite, moveHost = mv.host }; Moves.Remove(p.SteamId); }
        if (!Lobbies.TryGetValue(id, out var l)) return Nothing;
        // "N players are waiting in other DeepSeek lobbies. FIND MATCH brings you together." (Virgil V755, V772): only in the answer to a game that sends its size, all others get what they got
        if (l.Manual) return new
        {
            known = true, host = l.HostName, players = l.Count, coming = l.Coming.Count, open = Math.Max(0, l.Open), size = l.Team, searching = l.Search, matched = l.Matched, waiting = l.Team == 1 ? 0 : Lobbies.Values.Where(x => x != l && Lives(x, now) && Takes(x, l)).Sum(x => x.Count),
            waitSec = l.Search ? (int)(now - l.Since).TotalSeconds : 0, others = Lobbies.Values.Where(x => x != l && Lives(x, now) && x.Search && x.Open > 0 && x.Build == l.Build && x.Team == l.Team).Sum(x => x.Count), startMs = l.StartAt is DateTime s ? Math.Max(0, (int)(s - now).TotalMilliseconds) : -1,
        };
        return new
        {
            known = true, host = l.HostName, players = l.Count, coming = l.Coming.Count, open = Math.Max(0, l.Open), size = Math.Min(Old, l.Size), searching = l.Search, matched = l.Matched,
            waitSec = l.Search ? (int)(now - l.Since).TotalSeconds : 0, others = Lobbies.Values.Where(x => x != l && Lives(x, now) && x.Search && x.Open > 0 && x.Build == l.Build).Sum(x => x.Count),
            startMs = l.StartAt is DateTime t ? Math.Max(0, (int)(t - now).TotalMilliseconds) : -1,
        };
    }
    static readonly object Nothing = new { known = false };
    // its host has reported within the 5 s in which others may be sent there: who left is not "waiting" any more (TARS #896, Virgil V798)
    static bool Lives(DsLobby l, DateTime now) => (now - l.Seen).TotalSeconds < 5;
    // for /health, which ba-live-hub asks before a switch: lobbies that are not over, also when nobody has asked since (Purge runs only with a call)
    public static int Alive(DateTime now) => Lobbies.Values.Count(l => (now - l.Seen).TotalSeconds <= GoneSec);
    // A host who says he is in no lobby has closed his (TARS #896, Virgil V783: a team was sent into a lobby that was closed right before the search or right after the reservation, and waited 45 s). Alone in it: it goes at once, and everybody on his
    // way there is told "gone". With others in it the game makes one of them host: nobody new is sent there from now on (Seen over 5 s), the next host takes it over with its reservations, and without one Purge ends it after 10 s. Only for
    // "in no lobby": a host who moves to another lobby and reports that one does not come here, his old lobby ends by the silence (Purge)
    static void Closed(Player p, DateTime now)
    {
        foreach (var l in Lobbies.Values.Where(x => x.Host == p.SteamId).ToList())
            if (!l.Players.Any(x => x != p.SteamId)) { Lobbies.Remove(l.Id); Log?.LogInformation("deepseek lobby {id} of {name} closed, {n} on the way", l.Id, p.Name, l.Coming.Count); }
            else if ((now - l.Seen).TotalSeconds < 5) { l.Seen = now.AddSeconds(-5); Log?.LogInformation("deepseek lobby {id}: the host {name} left, {n} players stay", l.Id, p.Name, l.Players.Count - 1); }
    }

    // ---------- "Join existing lobby" (Lateralus 31 Dec 2026, thread Lateralus2: "pop up with an option to create new lobby or join existing lobby", "Make sure it handles race conditions between multiple users trying
    // to join the same existing lobby") ----------
    // Every way into an existing DeepSeek lobby that we control asks here first: the pop-up, PLAY in the lobby list and a lobby invite. The answer reserves a slot (Coming, as for a team the matchmaker sends), all
    // under Store.Lock, so the last slot goes to one player; the next one gets another lobby or a no. The matchmaker counts the same reservations. A reservation ends when the player sits in the lobby, after 60 s,
    // when he gives up or when he goes offline.
    static void Purge(DateTime now)
    {
        foreach (var k in Lobbies.Values.Where(l => (now - l.Seen).TotalSeconds > GoneSec).Select(l => l.Id).ToList()) Lobbies.Remove(k);
        foreach (var k in Moves.Where(m => m.Value.until < now).Select(m => m.Key).ToList()) Moves.Remove(k);
        foreach (var l in Lobbies.Values) foreach (var k in l.Coming.Where(c => c.Value < now || !Store.BySteam.ContainsKey(c.Key)).Select(c => c.Key).ToList()) l.Coming.Remove(k);
    }
    static void Drop(string steamId) { Moves.Remove(steamId); foreach (var l in Lobbies.Values) l.Coming.Remove(steamId); }
    static bool Fits(DsLobby l, Player p, DateTime now) => l.Build == p.Build && l.Invite != null && l.Plays && l.StartAt == null && l.Open > 0 && (now - l.Seen).TotalSeconds < 5
        && l.Host != p.SteamId && !l.Players.Contains(p.SteamId) && !Moves.Any(m => m.Value.from == l.Id) && !Store.Lobbies.Values.Any(s => s.HostId == l.Host && s.Banned.Contains(p.SteamId));
    // the lobbies with "Show in lobby list" on and a slot free, of any team size (Lateralus 31 Dec 2026: "yeah fullest lobby of any size is good"): the fewest free slots first, then the most players, then the oldest
    static List<DsLobby> Public(Player p, DateTime now) => Lobbies.Values.Where(l => l.Listed && Fits(l, p, now)).OrderBy(l => l.Open).ThenByDescending(l => l.Count).ThenBy(l => l.Since).ToList();
    public static int OpenCount(Player p, DateTime now) { Purge(now); return Public(p, now).Count; }
    public static object Open(Player p, DateTime now) { Purge(now); var ls = Public(p, now); return new { lobbies = ls.Count, slots = ls.Sum(l => l.Open) }; }
    // at = the lobby he is in now; list = a row of the lobby list; with = who invited him; neither: the best public one
    public static object Join(Player p, JsonElement r, DateTime now)
    {
        object No(string why) => new { ok = false, why };
        if (r.ValueKind != JsonValueKind.Object) return No("none");
        Purge(now); Drop(p.SteamId);
        string at = S(r, "at", 40), list = S(r, "list", 40), with = S(r, "with", 40); DsLobby? l;
        if (list.Length > 0) { l = Store.Lobbies.TryGetValue(list, out var row) ? Lobbies.Values.FirstOrDefault(x => x.Host == row.HostId) : null; if (l is { Listed: false }) l = null; }
        else if (with.Length > 0) l = LobbyInvites.Has(with, p.SteamId, now) ? Lobbies.Values.FirstOrDefault(x => x.Host == with || x.Players.Contains(with)) : null;
        else { l = Public(p, now).FirstOrDefault(); if (l == null) return No("none"); }
        if (l == null) return No("gone");
        if (!Fits(l, p, now)) return No("full");
        l.Coming[p.SteamId] = now.AddSeconds(ComeSec); Moves[p.SteamId] = (l.Invite!.Value, l.HostName, at, now.AddSeconds(ComeSec), l.Id);
        if (l.Search) l.Matched = true;   // the host is searching: a full team gets the 45 s to pick decks, not the 5 s of a team that came together
        Log?.LogInformation("deepseek join: {name} -> {host} ({how}), {n} of {size}", p.Name, l.HostName, list.Length > 0 ? "list" : with.Length > 0 ? "invite" : "pop-up", l.Count, l.Size);
        return new { ok = true, why = "", move = (object)l.Invite!.Value, moveHost = l.HostName };
    }

    static void Report(Player p, string id, JsonElement r, DateTime now)
    {
        if (Lobbies.TryGetValue(id, out var l) && l.Host != p.SteamId) { if ((now - l.Seen).TotalSeconds < 5) return; l.Host = p.SteamId; }   // the game made another player host once the old one is gone
        if (l == null) { foreach (var k in Lobbies.Values.Where(x => x.Host == p.SteamId).Select(x => x.Id).ToList()) Lobbies.Remove(k); Lobbies[id] = l = new DsLobby { Id = id, Host = p.SteamId, Since = now }; Log?.LogInformation("deepseek lobby {id} by {name}", id, p.Name); }
        l.Seen = now; l.HostName = p.Name; l.Build = p.Build; l.Listed = B(r, "listed"); l.Manual = B(r, "manual");
        l.Team = l.Manual && r.TryGetProperty("size", out var z) && z.ValueKind == JsonValueKind.Number && z.TryGetInt32(out var team) && team is >= Least and <= Most ? team : Old;
        l.Players = r.TryGetProperty("players", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Distinct().Take(l.Team).ToList() : new();
        // The host must play: his PC runs the bots, and until the build after 0.9.16c it paid them nothing while he watched (fight 10347271, 28 Dec 2026). "players" are those with a slot; "client..." stands for one whose
        // Steam id the host's game does not know yet, which can be the host himself
        bool plays = l.Players.Contains(p.SteamId) || l.Players.Count == 0 || l.Players.Any(x => x.StartsWith("client"));
        if (plays && !l.Players.Contains(p.SteamId)) l.Players.Insert(0, p.SteamId);
        l.Free = Math.Clamp(r.TryGetProperty("free", out var f) && f.TryGetInt32(out var n) ? n : 0, 0, Math.Max(0, l.Team - l.Players.Count));
        if (r.TryGetProperty("invite", out var inv) && inv.ValueKind == JsonValueKind.Object) l.Invite = inv.Clone();
        foreach (var k in l.Coming.Where(c => l.Players.Contains(c.Key) || c.Value < now).Select(c => c.Key).ToList()) l.Coming.Remove(k);
        bool search = plays && B(r, "search") && !Moves.Any(m => m.Value.from == id), play = plays && B(r, "play");
        if (!plays && l.Plays) Log?.LogInformation("deepseek lobby {id}: the host {name} has no slot, no search and no start", id, p.Name); l.Plays = plays;
        if (search && !l.Search) { l.Since = now; Log?.LogInformation("deepseek search: {name}, {n} players, {f} open", p.Name, l.Players.Count, l.Free); }
        if (!search && !play) l.Matched = false;
        l.Search = search; l.Play = play;
        if (l.Search && l.Open > 0) Match(l, now);
        bool ready = (l.Manual ? l.Play : l.Search || l.Play) && l.Free == 0 && l.Coming.Count == 0; double wait = l.Matched && !l.Manual ? DeckSec : PlaySec;
        if (!ready) l.StartAt = null;
        else if (l.StartAt == null) { l.StartAt = now.AddSeconds(wait); Log?.LogInformation("deepseek lobby {id} complete: {n} players, starts in {s} s", id, l.Players.Count, wait); }
    }

    // a lobby of the same build and size that others may enter: it searches, or it stands in the lobby list
    static bool Takes(DsLobby x, DsLobby me) => x.Manual && (x.Search || x.Listed) && x.Plays && x.Invite != null && x.Open > 0 && x.StartAt == null && x.Build == me.Build && x.Team == me.Team;
    static void Match(DsLobby me, DateTime now)
    {
        bool Can(DsLobby x) => x.Search && (now - x.Seen).TotalSeconds < 5 && x.Invite != null && x.Open > 0 && x.Coming.Count == 0 && x.StartAt == null;
        if (!Can(me)) return;
        var best = Lobbies.Values.Where(x => x != me && Can(x) && x.Build == me.Build && x.Team == me.Team && x.Size == me.Size && Math.Min(x.Count, me.Count) <= (x.Count >= me.Count ? x.Open : me.Open))
            .OrderByDescending(x => x.Count + me.Count).ThenBy(x => x.Since).FirstOrDefault();   // the fullest team first, then who waits longest
        if (best == null && me.Manual && Can(me))
        {   // nobody else searches: into the fullest listed lobby that has room for all of us. Its players stay where they are, they did not ask to be moved
            var room = Lobbies.Values.Where(x => x != me && !x.Search && x.Coming.Count == 0 && Takes(x, me) && (now - x.Seen).TotalSeconds < 5 && me.Count <= x.Open && !Store.Lobbies.Values.Any(s => s.HostId == x.Host && me.Players.Any(s.Banned.Contains))).OrderBy(x => x.Open).ThenBy(x => x.Since).FirstOrDefault();
            if (room == null) return;
            foreach (var id in me.Players) { room.Coming[id] = now.AddSeconds(ComeSec); Moves[id] = (room.Invite!.Value, room.HostName, me.Id, now.AddSeconds(ComeSec), room.Id); }
            me.Search = false; me.StartAt = null; Log?.LogInformation("deepseek match: {n} players of {a} go to the open lobby of {b} ({c}/{size})", me.Players.Count, me.HostName, room.HostName, room.Count, room.Size); return;
        }
        if (best == null) return;
        var (stay, go) = best.Count > me.Count || (best.Count == me.Count && best.Since <= me.Since) ? (best, me) : (me, best);
        foreach (var id in go.Players) { stay.Coming[id] = now.AddSeconds(ComeSec); Moves[id] = (stay.Invite!.Value, stay.HostName, go.Id, now.AddSeconds(ComeSec), stay.Id); }
        go.Search = false; go.StartAt = null; stay.Matched = true;
        Log?.LogInformation("deepseek match: {n} players of {a} go to {b} ({c}/{size})", go.Players.Count, go.HostName, stay.HostName, stay.Count, stay.Size);
    }
}

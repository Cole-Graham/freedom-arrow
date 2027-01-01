// "Invite to lobby" on the Multiplayer page's WHO IS ONLINE (Lateralus 31 Dec 2026, thread Lateralus2: "add "invite to lobby" button to WHO IS ONLINE page, for the multiplayer menu"). The sender's game gives its
// own lobby invite (address and password, as for the lobby list and DeepSeek lobbies); the hub passes it to that one player as "LobbyInvite". Nothing is stored: a player who is away misses it. No group is made.
using System.Text.Json;

static class LobbyInvites
{
    public const int PerMinute = 15; public const double SameSec = 20, KeepSec = 90;
    static readonly Dictionary<string, List<(string to, DateTime at)>> Sent = new();

    public static bool Has(string from, string to, DateTime now) => Sent.TryGetValue(from, out var l) && l.Any(x => x.to == to && (now - x.at).TotalSeconds < KeepSec);   // DeepSeek.Join
    // under Store.Lock; the reason why not, or "" and the message to send
    public static (string why, object? message) Make(Player from, Player? to, JsonElement r, DateTime now)
    {
        if (to == null) return ("offline", null);
        if (to.SteamId == from.SteamId || r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("invite", out var inv) || inv.ValueKind != JsonValueKind.Object || inv.GetRawText().Length > 2000) return ("bad", null);
        if (to.Build != from.Build) return ("build", null);
        if (to.Status == "battle") return ("battle", null);
        foreach (var k in Sent.Where(s => s.Value.All(x => (now - x.at).TotalSeconds > KeepSec)).Select(s => s.Key).ToList()) Sent.Remove(k);
        if (!Sent.TryGetValue(from.SteamId, out var mine)) Sent[from.SteamId] = mine = new();
        mine.RemoveAll(x => (now - x.at).TotalSeconds > KeepSec);
        if (mine.Count(x => (now - x.at).TotalSeconds < 60) >= PerMinute || mine.Any(x => x.to == to.SteamId && (now - x.at).TotalSeconds < SameSec)) return ("wait", null);
        mine.Add((to.SteamId, now));
        string scenario = r.TryGetProperty("scenario", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : ""; if (scenario.Length > 100) scenario = scenario[..100];
        int kind = r.TryGetProperty("kind", out var k2) && k2.ValueKind == JsonValueKind.Number && k2.TryGetInt32(out int n) ? Math.Clamp(n, 0, 2) : 0;
        return ("", new { from = from.SteamId, name = from.Name, kind, scenario, invite = inv });
    }
}

// A private lobby ("Show in lobby list" off) and "Allow friends to join off Steam" (Lateralus 31 Dec 2026, thread Lateralus2). The game offers "Join Game" to the Steam friends of everybody in a lobby, so the guests' games
// must know what the host chose; and when the host leaves, the next one keeps the lobby as it was. The host reports every 10 s, the guests ask every 5 s. Only private lobbies are kept.
static class PrivateLobbies
{
    public const double GoneSec = 30, NewHostSec = 12;
    static readonly Dictionary<string, (string host, bool closed, DateTime seen)> Known = new();
    // under Store.Lock. Host: {lobby, hidden, closed}; guest: {lobby}
    public static object Sync(Player p, JsonElement r, DateTime now)
    {
        foreach (var k in Known.Where(c => (now - c.Value.seen).TotalSeconds > GoneSec).Select(c => c.Key).ToList()) Known.Remove(k);
        string id = r.ValueKind == JsonValueKind.Object && r.TryGetProperty("lobby", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString()! : "";
        bool B(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
        if (id.Length is > 0 and <= 40 && r.TryGetProperty("hidden", out _) && (!Known.TryGetValue(id, out var was) || was.host == p.SteamId || (now - was.seen).TotalSeconds > NewHostSec))
        {
            if (B("hidden")) Known[id] = (p.SteamId, B("closed"), now); else Known.Remove(id);
        }
        return Known.TryGetValue(id, out var has) ? new { hidden = true, has.closed } : new { hidden = false, closed = false };
    }
}

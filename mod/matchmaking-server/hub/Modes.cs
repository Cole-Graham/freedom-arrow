// The Mod server card of the home screen shows each kind of game by itself (Lateralus 31 Dec 2026, thread Lateralus2: "more detailed showing status for different types of game modes", "yeah go with C"). Every FA client says
// what it plays when that changes (ReportMode: the kind and its game lobby's id); an older client does not and counts only in the totals. ModeStatus gives one row per kind: open lobbies with a free slot on the caller's build,
// matches running and the players in them, and who searches ranked. Numbers only, no names.
static class Modes
{
    public static readonly string[] All = { "ranked", "pvp", "llm", "fa" };
    // the same rule as the client's (ModLobbiesPage.KindOf): the map's name
    public static string Of(string scenario) => scenario.Contains(" vs AI DeepSeek ") || scenario.Contains(" vs AI ChatGPT ") ? "llm" : scenario.Contains(" vs AI ") || scenario.Contains("PvE", StringComparison.OrdinalIgnoreCase) ? "fa" : "pvp";

    // under Store.Lock
    public static void Report(Player p, string? mode, string? match)
    {
        p.Mode = All.Contains(mode) ? mode! : ""; p.ModeMatch = p.Mode.Length == 0 || match == null || match.Length > 40 ? "" : match;
    }
    public static object Status(Player p, DateTime now)
    {
        var fighting = Store.BySteam.Values.Where(q => q.Status == "battle" && q.Mode.Length > 0).ToLookup(q => q.Mode);
        var open = Store.Lobbies.Values.Where(l => l.Open && l.State == "gathering" && !l.Full && l.Build == p.Build && l.HostId != p.SteamId).ToLookup(l => Of(l.Scenario));
        var r = All.ToDictionary(k => k, k => (object)new
        {
            // DeepSeek lobbies have their own count: a slot that a player is on his way to is not free
            lobbies = k == "ranked" ? 0 : k == "llm" ? DeepSeek.OpenCount(p, now) : open[k].Count(),
            matches = fighting[k].Select(q => q.ModeMatch.Length > 0 ? q.ModeMatch : q.SteamId).Distinct().Count(),
            players = fighting[k].Count(),
        });
        r["searching"] = Ranked.QueueInfo();
        return r;
    }
}

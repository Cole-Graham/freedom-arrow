namespace FreedomArrow;
// The nation a lobby bot plays (Lateralus 28 Dec 2026, thread Lateralus2: "Players need to be able to use these buttons to restrict bots in Freedom Arrow AI
// and LLM AI game modes, to countries they want the bots to play"): the flag rows under the lobby's map card, one list per team (LobbyCards.Forces).
// - One nation chosen: every bot of that team plays it. Two or more: they are dealt out over the bot slots in turn, the first one by the lobby id.
// - ANY, as before: the host's nation for his team; for the other team Russia against a US host, else the US.
// No game types here: every PC works out the same nation for the bots' names (VsAiLobby.Names), the host's commander takes it for the deck (Commander.Setup).
internal static class BotNations
{
    // CountryId 1 Russia, 2 USA, 4 China. Eurocorp (5) is a preview: its specs never go into a bot deck (AiDeck.InDevelopment)
    static readonly int[] Playable = { 1, 2, 4 };
    static int Opponent(int c) => c == 2 ? 1 : 2;
    internal static int Of(IEnumerable<int> allowed, int slot, long seed, bool ownTeam, int host)
    {
        var list = Playable.Where(c => allowed?.Contains(c) == true).ToList();
        return list.Count > 0 ? list[(int)((seed + slot) % list.Count)] : ownTeam ? host : Opponent(host);
    }
    internal static string Text(IReadOnlyCollection<int> allowed) => allowed == null || allowed.Count == 0 ? "ANY" : string.Join("+", allowed.Select(c => c switch { 1 => "RU", 2 => "US", 4 => "CN", 5 => "EU", _ => "#" + c }));
}

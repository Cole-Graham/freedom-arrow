// The decks the host chose for the bots of a Player vs. AI lobby, "Bravo|0" -> deck code and name, and the switch over all of it. Osama 1 Jan 2027, 15:56: "don't launch the ai deck picking feature for next rc just keep it dev". On only when the mod's version is a dev build;
// in every rc and release there is no dropdown on a bot card and no choice reaches a match, also none left over from before. It opens for an rc or a release only on his word. package.py reads the line On(...) and stops a pack that would be on without "-dev".
// No game types, so that ai-sim can check it. The dropdown: BotDecks.cs
using System.Collections.Generic;
namespace FreedomArrow;
static class BotDeckPicks
{
    internal static bool On(string version) => TestSpec.Dev(version);
    static readonly Dictionary<string, (string code, string name)> picks = new();
    internal static int Count => picks.Count;
    internal static void Clear() => picks.Clear();
    internal static bool Remove(string slot) => picks.Remove(slot);
    internal static void Put(string slot, string code, string name) => picks[slot] = (code, name);
    internal static bool Get(string slot, out (string code, string name) pick) => picks.TryGetValue(slot, out pick);
    // what Commander.BuildDeck gets for a bot; null: a drawn deck, as always
    internal static string Of(string slot, string version) => On(version) && picks.TryGetValue(slot, out var p) ? p.code : null;
}

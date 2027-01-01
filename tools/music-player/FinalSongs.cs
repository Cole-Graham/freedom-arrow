namespace FAMusic;

// The song for the last part of a match, per pack (Lateralus 31 Dec 2026, thread Lateralus4). File names in the pack's Battle folder.
// "Winning" = likely won, "Losing" = likely lost, "Close" = close game; the rule is in mod/source/conquest/FinalPhase.cs.
// GLA theme 09 is in Battle/Final: Osama took it out of the playlists (10 Nov 2026), so the shuffle does not play it.
static class FinalSongs
{
    static readonly Dictionary<string, string> Songs = new()
    {
        ["USA/Winning"] = "Main Menu Vanilla.mp3",
        ["USA/Losing"] = "USA - Fight For Peace.mp3",
        ["USA/Close"] = "USA - Comanche Down.mp3",
        ["Russia/Winning"] = "Hell March 3.mp3",
        ["Russia/Losing"] = "Battleground of the Bear.mp3",
        ["Russia/Close"] = "Bring It!.mp3",
        ["China/Winning"] = "China theme 08.mp3",
        ["China/Losing"] = "China theme 03.mp3",
        ["China/Close"] = "China theme 07.mp3",
        ["Black Hawk Down/Winning"] = "GLA theme 10.mp3",
        ["Black Hawk Down/Losing"] = "GLA theme 04.mp3",
        ["Black Hawk Down/Close"] = "Final/GLA theme 09.mp3",
    };

    // By name: an older install can still have GLA theme 09 in Battle (Lateralus's folder, 31 Dec 2026).
    public static bool Is(string pack, string folder, string file) => new[] { "Winning", "Losing", "Close" }.Any(s => Path.GetFileName(For(pack, folder, s)) == Path.GetFileName(file));

    // null: no final phase, not in battle, or the pack has no such song (then the normal battle songs go on)
    public static string For(string pack, string folder, string state)
    {
        if (folder == null || Path.GetFileName(folder) != "Battle" || !Songs.TryGetValue(pack + "/" + state, out var name)) return null;
        var file = Path.Combine(folder, name);
        return File.Exists(file) ? file : null;
    }
}

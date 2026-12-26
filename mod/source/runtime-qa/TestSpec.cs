using System.Text.Json.Nodes;
using MelonLoader;
namespace FreedomArrow;
// Hidden-units test specs (Osama 23 Nov 2026 18:5x PST, thread 1567745029781454889: "just leave it as a toggle"). Specs 26 China, 27 USA and
// 28 Russia ship with ShowInHangar false (tools/pla-specs/test_specs_1123.py). UserData/FreedomArrow/test-spec.json {"show": true} sets them true in the
// database copy this game loads, so the Armory and deck creation show it. Read once at load: restart to change. No file = off.
// The packaged files are not changed, so the payload check and other players are not affected.
// Dev builds (Osama 25 Dec 2026 18:15 PST: "for the dev builds, we don't want the stat cards of the dev units hidden", "or any units hidden"): without any file the
// preview stat cards show (PreviewCards) and the units of these specs stand in the Armory under "Test: Hidden Units". Only DisplayInArmory: ShowInHangar stays false, so
// deck creation and the bots do not get the specs. Releases and RCs have no "-dev." in their version and stay as they are.
static class TestSpec
{
    static readonly int[] Specs = { 26, 27, 28 };
    // No model of their own in any package (K9: banned, tools/pla-specs/banned-models.txt): the game draws the vanilla body of the row (M109A6, Abrams TUA)
    static readonly string[] StandIns = { "K9 Thunder", "K1", "K1A1" };
    static bool? show;
    internal static bool Dev(string version) => version.Contains("-dev.");
    // why the hidden cards show; null: they stay hidden
    internal static string Why(string root, string version) => Show(root) ? "test-spec.json" : Dev(version) ? "dev build " + version : null;
    // test-spec.json {"show": true}: also used by PreviewCards (Blue Dragon / Eurocorp stat cards).
    internal static bool Show(string root)
    {
        if (show is bool known) return known;
        string path = Path.Combine(root, "test-spec.json");
        bool on = false;
        try { on = File.Exists(path) && JsonNode.Parse(File.ReadAllText(path))?["show"]?.GetValue<bool>() == true; }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_TEST_SPEC: test-spec.json not read (" + e.Message + "); test mode stays off"); }
        show = on;
        return on;
    }
    // 24 Nov 2026 23:4x (Osama: "if I don't have developer option on I shouldn't see this"): the test-spec units ship with DisplayInArmory false,
    // otherwise the Armory shows a "Test: Hidden Units" heading with their cards. In test mode they are shown again. Units load before
    // SpecializationAvailabilities, so their test-spec rows are read from the packaged constants file.
    internal static void ApplyUnits(JsonArray units, string root, string version)
    {
        string why = Why(root, version); if (why == null) return;
        var ids = new HashSet<int>();
        try
        {
            var sa = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "constants", "specialization_availabilities.json")))?.AsObject();
            if (sa != null)
                foreach (var kv in sa)
                    if (kv.Value?["SpecializationId"] is JsonNode s && System.Array.IndexOf(Specs, s.GetValue<int>()) >= 0 && kv.Value["UnitId"] is JsonNode u) ids.Add(u.GetValue<int>());
        }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_TEST_SPEC: test-spec units not read (" + e.Message + ")"); return; }
        int shown = 0; var bodies = new List<string>();
        foreach (var row in units)
            if (row?["Id"] is JsonNode id && ids.Contains(id.GetValue<int>()))
            {
                row["DisplayInArmory"] = true; shown++;
                if (row["Name"]?.GetValue<string>() is string name && System.Array.IndexOf(StandIns, name) >= 0) bodies.Add(name);
            }
        MelonLogger.Msg($"FREEDOM_ARROW_TEST_SPEC: {shown} hidden units shown in the Armory ({why}); with a stand-in body: {(bodies.Count == 0 ? "none" : string.Join(", ", bodies))}");
    }
    internal static void Apply(JsonArray specs, string root)
    {
        if (!Show(root)) return;
        int shown = 0;
        foreach (var row in specs)
            if (row?["Id"] is JsonNode id && System.Array.IndexOf(Specs, id.GetValue<int>()) >= 0) { row["ShowInHangar"] = true; shown++; }
        if (shown == Specs.Length) MelonLogger.Msg("FREEDOM_ARROW_TEST_SPEC: hidden-units test specs 26, 27, 28 shown by test-spec.json");
        else MelonLogger.Warning($"FREEDOM_ARROW_TEST_SPEC: {shown} of {Specs.Length} test specs in this build");
    }
}

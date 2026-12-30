using System.Text.Json.Nodes;
using MelonLoader;
namespace FreedomArrow;
// Who sees the stat cards of the preview units (PreviewCards.cs): every dev build (Osama 25 Dec 2026: "for the dev builds, we don't want the stat cards of the dev units hidden"), and any build
// with UserData/FreedomArrow/test-spec.json {"show": true}. Read once at load.
// Until 30 Dec 2026 this file also showed the three "Test: Hidden Units" specs; they are the nation Testing in dev builds now (Osama; tools/pla-specs/testing_nation_1230.py).
static class TestSpec
{
    static bool? show;
    internal static bool Dev(string version) => version.Contains("-dev.");
    // why the preview stat cards show; null: they stay hidden
    internal static string Why(string root, string version) => Show(root) ? "test-spec.json" : Dev(version) ? "dev build " + version : null;
    static bool Show(string root)
    {
        if (show is bool known) return known;
        string path = Path.Combine(root, "test-spec.json");
        bool on = false;
        try { on = File.Exists(path) && JsonNode.Parse(File.ReadAllText(path))?["show"]?.GetValue<bool>() == true; }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_TEST_SPEC: test-spec.json not read (" + e.Message + "); test mode stays off"); }
        show = on;
        return on;
    }
}

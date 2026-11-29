using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Scenario selection categories (Osama 28 Nov 2026 16:0x PST, thread 1573561286803980289: "we need to add categories of official pvp and pve
// maps" / "dont say official just pvp and pve"; "the map selection screen is pretty terrible and the words get cut off").
// The lobby's Scenario selection popup (LobbyMapScenarioSelectionPopup) gets three tabs next to its search box: PvP, PvE and Other.
// A map's tab comes from the map list (MapSizes, UserData/FreedomArrow/maps.json): size 1v1..4v4 = PvP, size PvE = PvE, a map that is not
// in the list (vanilla, Workshop) = Other. FA cards also get short titles ("Dead Center vs China · Challenge" for
// "[FA] PvE AI Challenge CN Dead Center 0.1"), which shrink to fit instead of being cut off; search still matches the full scenario name.
// No Harmony patch on the popup (lobby UI patches hung lobbies before, see LobbyFlags.cs): a menu tick finds the open popup, hides the cards of
// the other tabs and puts back only the cards it hid itself. The tab buttons are ArrowQueue's UiKit.TextButton, as in LobbyMapTabs.cs.
static class MapCategories
{
    static readonly string[] Tabs = { "PvP", "PvE", "Other" };
    static readonly Dictionary<string, string> Faction = new() { ["CN"] = "China", ["US"] = "USA", ["RU"] = "Russia", ["Random"] = "Random" };
    static string tab = "PvP";
    static int popupId;
    static readonly HashSet<int> hidden = new();
    static GameObject hiddenMaps;
    static readonly List<GameObject> buttons = new();
    static MethodInfo textButton; static FieldInfo orange, dim; static bool looked, failed;

    public static string Category(string scenario) => MapSizes.SizeOf(scenario) switch { null => "Other", "PvE" => "PvE", _ => "PvP" };

    // "[FA] PvE AI Challenge CN Dead Center 0.1" -> "Dead Center vs China · Challenge"; "[FA] PvE 2P Random Dead Center Skirmish 0.1" ->
    // "Dead Center vs Random · 2P co-op · Skirmish"; "[FA] [1v1] Below the Mountain 0.1" -> "Below the Mountain · 1v1". Other maps unchanged.
    public static string ShortTitle(string name)
    {
        if (name == null || !name.StartsWith("[FA] ")) return name;
        var n = Regex.Replace(name.Substring(5), @" \d+(\.\d+)+$", "");
        string sk = n.EndsWith(" Skirmish") ? " · Skirmish" : ""; if (sk != "") n = n[..^9];
        var m = Regex.Match(n, @"^PvE AI (Easy|Medium|Hard|Challenge) (CN|US|RU) (.+)$");
        if (m.Success) return $"{m.Groups[3].Value} vs {Faction[m.Groups[2].Value]} · {m.Groups[1].Value}{sk}";
        m = Regex.Match(n, @"^PvE (\d)P (CN|US|RU|Random) (.+)$");
        if (m.Success) return $"{m.Groups[3].Value} vs {Faction[m.Groups[2].Value]} · {m.Groups[1].Value}P co-op{sk}";
        m = Regex.Match(n, @"^\[(\dv\d)\] (.+)$");
        if (m.Success) return $"{m.Groups[2].Value} · {(m.Groups[1].Value == "4v4" ? "4v4/5v5" : m.Groups[1].Value)}{sk}";
        return n + sk;
    }

    public static void Tick()
    {
        if (failed || Time.frameCount % 10 != 0) return;
        try
        {
            var popups = UnityEngine.Object.FindObjectsOfType<LobbyMapScenarioSelectionPopup>();
            if (popups == null || popups.Length == 0) { popupId = 0; return; }
            var p = popups[0];
            if (p.GetInstanceID() != popupId) Opened(p);
            Apply(p);
        }
        catch (Exception e) { failed = true; MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: off for this session (" + e.Message + ")"); }
    }

    static void Opened(LobbyMapScenarioSelectionPopup p)
    {
        popupId = p.GetInstanceID(); hidden.Clear(); hiddenMaps = null; buttons.Clear();
        var applied = p._appliedScenarioButton?.Source?.Name;
        if (applied != null) tab = Category(applied);
        var counts = new Dictionary<string, int> { ["PvP"] = 0, ["PvE"] = 0, ["Other"] = 0 };
        foreach (var b in p._scenarioContainer.GetComponentsInChildren<LobbyScenarioSelectionButton>(true)) counts[Category(b.Source?.Name)]++;
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: scenario selection open, PvP {counts["PvP"]}, PvE {counts["PvE"]}, Other {counts["Other"]}; tab {tab}");
        AddTabs(p);
    }

    static void Apply(LobbyMapScenarioSelectionPopup p)
    {
        foreach (var b in p._scenarioContainer.GetComponentsInChildren<LobbyScenarioSelectionButton>(true))
        {
            var name = b.Source?.Name; var go = b.gameObject;
            var title = ShortTitle(name);
            if (b._name != null && title != null && b._name.text != title)
            {
                float size = b._name.fontSize;
                b._name.text = title;
                if (!b._name.enableAutoSizing) { b._name.fontSizeMax = size; b._name.fontSizeMin = size * 0.7f; b._name.enableAutoSizing = true; }
            }
            if (Category(name) != tab && go.activeSelf) { go.SetActive(false); hidden.Add(go.GetInstanceID()); }
        }
        // Vanilla map cards (the popup's maps section) belong to Other.
        var maps = p._mapsGo;
        if (maps != null)
        {
            if (tab != "Other" && maps.activeSelf) { maps.SetActive(false); hiddenMaps = maps; }
            else if (tab == "Other" && hiddenMaps != null) { hiddenMaps.SetActive(true); hiddenMaps = null; }
        }
    }

    static void Switch(string to)
    {
        if (to == tab || failed) return;
        try
        {
            var popups = UnityEngine.Object.FindObjectsOfType<LobbyMapScenarioSelectionPopup>();
            if (popups == null || popups.Length == 0) return;
            var p = popups[0]; tab = to;
            foreach (var b in p._scenarioContainer.GetComponentsInChildren<LobbyScenarioSelectionButton>(true))
                if (hidden.Remove(b.gameObject.GetInstanceID()) && Category(b.Source?.Name) == tab) b.gameObject.SetActive(true);
            var search = p._searchInput?.Value;
            if (!string.IsNullOrEmpty(search)) p.OnSearchInputChanged(search);   // the game's search hides non-matching cards again
            Apply(p); Colour();
            MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: tab {tab}");
        }
        catch (Exception e) { failed = true; MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: tab switch failed, off for this session (" + e.Message + ")"); }
    }

    // Tabs right of the search box, vertically centred on it. If they do not fit before the close button, the search box gets narrower.
    static void AddTabs(LobbyMapScenarioSelectionPopup p)
    {
        if (!looked)
        {
            looked = true;
            var kit = AccessTools.TypeByName("ArrowQueue.UiKit"); var page = AccessTools.TypeByName("ArrowQueue.ModPage");
            textButton = kit == null ? null : AccessTools.Method(kit, "TextButton");
            orange = page == null ? null : AccessTools.Field(page, "Orange"); dim = page == null ? null : AccessTools.Field(page, "Dim");
            if (textButton == null || orange == null || dim == null || textButton.GetParameters().Length != 10)
            { textButton = null; MelonLogger.Error("FREEDOM_ARROW_MAP_CATEGORIES: ArrowQueue UiKit.TextButton not found; no tabs (short titles still on)"); }
        }
        if (textButton == null || p._searchInput == null || p._closeButton == null) return;
        var search = p._searchInput.GetComponent<RectTransform>(); var close = p._closeButton.GetComponent<RectTransform>();
        var parent = search.parent;
        float[] w = { 80f, 80f, 96f }; const float gap = 8f, h = 44f;
        float need = w.Sum() + gap * (w.Length + 1);
        float scale = Mathf.Max(parent.lossyScale.x, 1e-4f);
        var sc = new Vector3[4]; var cc = new Vector3[4]; search.GetWorldCorners(sc); close.GetWorldCorners(cc);
        float room = (cc[0].x - sc[2].x) / scale;
        if (room < need && Mathf.Approximately(search.anchorMin.x, search.anchorMax.x))
        {
            float cut = Mathf.Min(need - room, search.rect.width * 0.5f);
            search.sizeDelta = new Vector2(search.sizeDelta.x - cut, search.sizeDelta.y);
            search.anchoredPosition = new Vector2(search.anchoredPosition.x - cut * (1f - search.pivot.x), search.anchoredPosition.y);
            search.GetWorldCorners(sc);
            MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: search box {cut:0} narrower to fit the tabs");
        }
        float x = sc[2].x + gap * scale; float y = (sc[0].y + sc[1].y) / 2f;
        var align = Enum.ToObject(textButton.GetParameters()[9].ParameterType, 514);   // 514 = centre, ArrowQueue's default
        for (int i = 0; i < Tabs.Length; i++)
        {
            string t = Tabs[i];
            var r = textButton.Invoke(null, new object[] { parent, "FaMapTab" + t, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w[i], h),
                t, 20f, Color.white, (Action)(() => Switch(t)), align });   // returns (GameObject, label, Button, underline)
            var go = r?.GetType().GetField("Item1")?.GetValue(r) as GameObject;
            if (go == null) continue;
            var rt = go.GetComponent<RectTransform>(); rt.pivot = new Vector2(0f, 0.5f); rt.position = new Vector3(x, y, sc[0].z);
            x += (w[i] + gap) * scale; buttons.Add(go);
        }
        Colour();
    }

    static void Colour()
    {
        for (int i = 0; i < buttons.Count && i < Tabs.Length; i++)
        {
            if (buttons[i] == null) continue;
            var c = Tabs[i] == tab ? (Color)orange.GetValue(null)! : (Color)dim.GetValue(null)!;
            foreach (var g in buttons[i].GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if (g.TryCast<Il2CppTMPro.TMP_Text>() != null) g.color = c; else if (g.gameObject.name == "Underline") g.color = new Color(c.r, c.g, c.b, 0.6f);
        }
    }
}

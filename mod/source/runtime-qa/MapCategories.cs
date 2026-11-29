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
// the other tabs and puts back only the cards it hid itself.
static class MapCategories
{
    static readonly string[] Tabs = { "PvP", "PvE", "Other" };
    static string TabLabel(string t) => zhNow && t == "Other" ? "其他" : t;
    static readonly Dictionary<string, string> Faction = new() { ["CN"] = "China", ["US"] = "USA", ["RU"] = "Russia", ["Random"] = "Random" };
    static string tab = "PvP";
    static int popupId;
    static readonly HashSet<int> hidden = new();
    static GameObject hiddenMaps;
    static bool failed, replaced, nativeOnce;

    public static string Category(string scenario) => MapSizes.SizeOf(scenario) switch { null => "Other", "PvE" => "PvE", _ => "PvP" };

    // "[FA] PvE AI Challenge CN Dead Center 0.1" -> "Dead Center vs China · Challenge"; "[FA] PvE 2P Random Dead Center Skirmish 0.1" ->
    // "Dead Center vs Random · 2P co-op · Skirmish"; "[FA] [1v1] Below the Mountain 0.1" -> "Below the Mountain · 1v1". Other maps unchanged.
    // Chinese game (Osama 28 Nov 16:5x "and the map names are in chinese localization right?"): the map part is the game's own Chinese map
    // name for the scenario's scene (mapZh, from the popup's map cards), the rest Chinese words; "PvP"/"PvE" stay as they are.
    static readonly Dictionary<string, string> FactionZh = new() { ["CN"] = "中国", ["US"] = "美国", ["RU"] = "俄罗斯", ["Random"] = "随机" };
    static readonly Dictionary<string, string> DiffZh = new() { ["Easy"] = "简单", ["Medium"] = "中等", ["Hard"] = "困难", ["Challenge"] = "挑战" };
    public static string ShortTitle(string name, bool zh = false, string mapZh = null)
    {
        if (name == null || !name.StartsWith("[FA] ")) return name;
        var n = Regex.Replace(name.Substring(5), @" \d+(\.\d+)+$", "");
        bool skirmish = n.EndsWith(" Skirmish"); if (skirmish) n = n[..^9];
        string sk = skirmish ? (zh ? " · 遭遇战" : " · Skirmish") : "";
        string Map(string en) => zh && !string.IsNullOrEmpty(mapZh) ? mapZh : en;
        var m = Regex.Match(n, @"^PvE AI (Easy|Medium|Hard|Challenge) (CN|US|RU) (.+)$");
        if (m.Success) return zh ? $"{Map(m.Groups[3].Value)} · 对抗{FactionZh[m.Groups[2].Value]} · {DiffZh[m.Groups[1].Value]}{sk}"
                                 : $"{m.Groups[3].Value} vs {Faction[m.Groups[2].Value]} · {m.Groups[1].Value}{sk}";
        m = Regex.Match(n, @"^PvE (\d)P (CN|US|RU|Random) (.+)$");
        if (m.Success) return zh ? $"{Map(m.Groups[3].Value)} · 对抗{FactionZh[m.Groups[2].Value]} · {m.Groups[1].Value}人合作{sk}"
                                 : $"{m.Groups[3].Value} vs {Faction[m.Groups[2].Value]} · {m.Groups[1].Value}P co-op{sk}";
        m = Regex.Match(n, @"^\[(\dv\d)\] (.+)$");
        if (m.Success) return $"{Map(m.Groups[2].Value)} · {(m.Groups[1].Value == "4v4" ? "4v4/5v5" : m.Groups[1].Value)}{sk}";
        return n + sk;
    }
    // The game's language: a code starting "zh"/"chi" or containing "chin" is Chinese (as LangNames.cs; Shawn's Chinese game reports "chi").
    static bool Chinese()
    {
        try
        {
            Il2CppBrokenArrow.Shared.Ecs.Services.Session.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc, false);
            var c = (loc?.CurrentLanguage ?? "").Trim().ToLowerInvariant();
            return c.StartsWith("zh") || c.StartsWith("chi") || c.Contains("chin");
        }
        catch { return false; }
    }
    // Scene -> the game's own map card (localized name and picture), read from the popup's map section when it opens.
    static readonly Dictionary<string, (string name, Sprite picture)> scenes = new();
    static bool zhNow;

    public static void Tick()
    {
        if (failed || Time.frameCount % 10 != 0) return;
        try
        {
            var popups = UnityEngine.Object.FindObjectsOfType<LobbyMapScenarioSelectionPopup>();
            if (popups == null || popups.Length == 0) { popupId = 0; return; }
            var p = popups[0];
            if (p.GetInstanceID() != popupId) Opened(p);
            if (!replaced) Apply(p);
        }
        catch (Exception e) { failed = true; MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: off for this session (" + e.Message + ")"); }
    }

    // Osama 28 Nov 2026 23:0x (thread 1573561286803980289): "I want to use the map selection for 'create a lobby'". Changing the map inside a
    // lobby opens the same picker as Create a lobby (ArrowQueue Panels.ShowMaps with create = true: map pictures, the 1v1 / 2v2 / 3v3 /
    // 4v4/5v5 / PvE tabs of LobbyMapTabs.cs, FA maps only) instead of the game's Scenario selection. The game's popup closes the way its X
    // does; the pick goes to the lobby through the popup's own set-scenario callback. If ArrowQueue is missing, the game's popup stays, with
    // the PvP / PvE / Other tabs below.
    static MethodInfo aqShow, aqMaps, aqLobbyMode; static PropertyInfo aqMode; static bool aqLooked;
    static readonly List<object> keepAlive = new();
    static bool UseLobbyPicker(LobbyMapScenarioSelectionPopup p)
    {
        if (!aqLooked)
        {
            aqLooked = true;
            var panels = AccessTools.TypeByName("ArrowQueue.Panels"); var game = AccessTools.TypeByName("ArrowQueue.Game"); var mod = AccessTools.TypeByName("ArrowQueue.Mod");
            aqShow = panels == null ? null : AccessTools.Method(panels, "ShowMaps"); aqMaps = game == null ? null : AccessTools.Method(game, "SupportedScenarios");
            aqLobbyMode = game == null ? null : AccessTools.Method(game, "LobbyMode"); aqMode = mod == null ? null : AccessTools.Property(mod, "Mode");
            if (aqShow == null || aqMaps == null || aqShow.GetParameters().Length != 6)
            { aqShow = null; MelonLogger.Error("FREEDOM_ARROW_MAP_CATEGORIES: ArrowQueue map picker not found; the lobby keeps the game's Scenario selection"); }
        }
        if (aqShow == null) return false;
        var set = p._setScenario; if (set == null) return false;
        var maps = aqMaps.Invoke(null, null) as System.Collections.IList; if (maps == null || maps.Count == 0) return false;
        object def = p._appliedScenarioButton?.Source; if (def == null) def = maps[0];
        string mode = null; try { mode = aqLobbyMode?.Invoke(null, null) as string ?? aqMode?.GetValue(null) as string; } catch { }
        var done = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<bool, string>>(new Action<bool, string>((ok, err) =>
            MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: lobby map set {(ok ? "ok" : "failed: " + err)}")));
        keepAlive.Clear(); keepAlive.Add(set); keepAlive.Add(done);
        Action<Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource> pick = s =>
        {
            try { if (s != null) { MelonLogger.Msg("FREEDOM_ARROW_MAP_CATEGORIES: lobby map picked: " + s.Name); set.Invoke(s, done); } }
            catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: lobby map not set: " + e.Message); }
        };
        try { p.OnCloseClick(p._closeButton?.gameObject, UnityEngine.EventSystems.PointerEventData.InputButton.Left); } catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: game popup not closed: " + e.Message); return false; }
        LobbyMapTabs.PendingAll = OpenNative;
        aqShow.Invoke(null, new object[] { maps, def, pick, null, mode, true });
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: lobby map change uses the Create a lobby picker ({maps.Count} maps, mode {mode ?? "?"})");
        return true;
    }

    // The picker's "All" tab (Osama 29 Nov 2026 05:0x: "make it an all button or something that opens the old map browser"): opens the game's
    // own Scenario selection once more, through the lobby's map button, and keeps it this time (with the PvP / PvE / Other tabs below).
    static void OpenNative()
    {
        var ls = UnityEngine.Object.FindObjectOfType<LobbySettings>();
        if (ls == null) { MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: All: lobby settings not found"); return; }
        nativeOnce = true;
        ls.OnMapScenarioSelectionButtonClick(ls._mapScenarioSelectionButton?.gameObject, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        MelonLogger.Msg("FREEDOM_ARROW_MAP_CATEGORIES: All: the game's Scenario selection opened");
    }

    static void Opened(LobbyMapScenarioSelectionPopup p)
    {
        bool native = nativeOnce; nativeOnce = false;
        try { if (!native && UseLobbyPicker(p)) { popupId = p.GetInstanceID(); replaced = true; return; } }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: Create a lobby picker not opened (" + (e.InnerException ?? e).Message + "); the game's Scenario selection stays"); }
        replaced = false;
        popupId = p.GetInstanceID(); hidden.Clear(); hiddenMaps = null; parts.Clear();
        var applied = p._appliedScenarioButton?.Source?.Name;
        if (applied != null) tab = Category(applied);
        var counts = new Dictionary<string, int> { ["PvP"] = 0, ["PvE"] = 0, ["Other"] = 0 };
        foreach (var b in p._scenarioContainer.GetComponentsInChildren<LobbyScenarioSelectionButton>(true)) counts[Category(b.Source?.Name)]++;
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: scenario selection open, PvP {counts["PvP"]}, PvE {counts["PvE"]}, Other {counts["Other"]}; tab {tab}");
        zhNow = Chinese(); scenes.Clear();
        if (p._mapsContainer != null)
            foreach (var mb in p._mapsContainer.GetComponentsInChildren<LobbyMapSelectionButton>(true))
            {
                var d = mb.MapData; var scene = d?.SceneName;
                if (!string.IsNullOrEmpty(scene) && !scenes.ContainsKey(scene)) scenes[scene] = (mb.MapLocName, d.MapPreview ?? d.Image);
            }
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: {scenes.Count} map scenes with name and picture; Chinese {zhNow}");
        AddTabs(p);
    }

    static void Apply(LobbyMapScenarioSelectionPopup p)
    {
        foreach (var b in p._scenarioContainer.GetComponentsInChildren<LobbyScenarioSelectionButton>(true))
        {
            var name = b.Source?.Name; var go = b.gameObject;
            string scene = null; try { scene = b.Source?.MetaFile?.SceneName; } catch { }
            var card = scene != null && scenes.TryGetValue(scene, out var sc) ? sc : (null, null);
            var title = ShortTitle(name, zhNow, card.name);
            // FA scenarios ship no preview picture, so the game shows its blank arrow: use the map's own picture.
            if (name != null && name.StartsWith("[FA] ") && card.picture != null && b._preview != null && b._preview.sprite != card.picture) b._preview.sprite = card.picture;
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
    // 28 Nov 16:4x: built from plain UI parts with the popup's own search-box font. ArrowQueue's UiKit buttons drew only their underline in
    // this native popup (no font there), so Osama saw no tabs although the filter and titles worked.
    static readonly List<UnityEngine.Events.UnityAction> keep = new();
    static readonly List<(Il2CppTMPro.TextMeshProUGUI label, UnityEngine.UI.Image line)> parts = new();
    static readonly Color Selected = new(1f, 0.58f, 0.12f, 1f), Idle = new(0.75f, 0.77f, 0.78f, 1f);
    static void AddTabs(LobbyMapScenarioSelectionPopup p)
    {
        if (p._searchInput == null || p._closeButton == null) return;
        var search = p._searchInput.GetComponent<RectTransform>(); var close = p._closeButton.GetComponent<RectTransform>();
        var parent = search.parent;
        var fontFrom = p._searchPlaceholder ?? p._title;
        float[] w = { 80f, 80f, 96f }; const float gap = 8f;
        float h = Mathf.Max(search.rect.height, 40f);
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
        parts.Clear();
        for (int i = 0; i < Tabs.Length; i++)
        {
            string t = Tabs[i];
            var go = new GameObject("FaMapTab" + t); var rt = go.AddComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); rt.sizeDelta = new Vector2(w[i], h);
            rt.position = new Vector3(x, y, sc[0].z);
            var bg = go.AddComponent<UnityEngine.UI.Image>(); bg.color = new Color(1f, 1f, 1f, 0.06f); bg.raycastTarget = true;
            var lgo = new GameObject("Label"); var lrt = lgo.AddComponent<RectTransform>(); lrt.SetParent(rt, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var label = lgo.AddComponent<Il2CppTMPro.TextMeshProUGUI>();
            if (fontFrom != null) { label.font = fontFrom.font; label.fontSharedMaterial = fontFrom.fontSharedMaterial; label.fontSize = Mathf.Clamp(fontFrom.fontSize * 0.8f, 16f, 30f); }
            label.alignment = Il2CppTMPro.TextAlignmentOptions.Center; label.raycastTarget = false; label.enableWordWrapping = false;
            label.fontSizeMax = label.fontSize; label.fontSizeMin = 10f; label.enableAutoSizing = true; label.overflowMode = Il2CppTMPro.TextOverflowModes.Truncate;
            label.fontStyle = Il2CppTMPro.FontStyles.Bold; label.text = TabLabel(t);
            var ugo = new GameObject("Underline"); var urt = ugo.AddComponent<RectTransform>(); urt.SetParent(rt, false);
            urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(1f, 0f); urt.pivot = new Vector2(0.5f, 0f); urt.sizeDelta = new Vector2(0f, 3f);
            var line = ugo.AddComponent<UnityEngine.UI.Image>(); line.raycastTarget = false;
            var b = go.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = bg;
            var ua = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(() => Switch(t)));
            keep.Add(ua); b.onClick.AddListener(ua);
            parts.Add((label, line));
            x += (w[i] + gap) * scale;
        }
        Colour();
        MelonLogger.Msg($"FREEDOM_ARROW_MAP_CATEGORIES: tabs drawn ({parts.Count}), font {(fontFrom?.font != null ? fontFrom.font.name : "none")}");
    }

    static void Colour()
    {
        for (int i = 0; i < parts.Count && i < Tabs.Length; i++)
        {
            var (label, line) = parts[i];
            if (label == null || line == null) continue;
            bool on = Tabs[i] == tab;
            label.color = on ? Selected : Idle;
            line.color = on ? Selected : new Color(1f, 1f, 1f, 0f);
        }
    }

    // Mod Lobbies list (Osama 28 Nov 16:4x: "when a skirmish is made for PVE, and they turn it on search, it should have PVE in the name"):
    // ArrowQueue's ModPage.LobbyLine writes the game size ("1×1") in the row's square; a lobby on a PvE or vs AI map shows "PvE" there instead.
    // Display only: the row's mode, which joining uses, is not changed.
    public static void InstallLobbyRows(HarmonyLib.Harmony h)
    {
        var page = AccessTools.TypeByName("ArrowQueue.ModPage");
        var line = page == null ? null : AccessTools.Method(page, "LobbyLine"); rows = page == null ? null : AccessTools.Field(page, "_rows");
        if (line == null || rows == null) { MelonLogger.Error("FREEDOM_ARROW_MAP_CATEGORIES: ArrowQueue ModPage.LobbyLine not found; PvE lobbies show their size"); return; }
        h.Patch(line, postfix: new HarmonyMethod(typeof(MapCategories), nameof(AfterLobbyLine)));
        MelonLogger.Msg("FREEDOM_ARROW_MAP_CATEGORIES: Mod Lobbies rows show PvE for PvE maps");
    }
    static FieldInfo rows; static bool rowsFailed;
    static void AfterLobbyLine(object[] __args)
    {
        if (rowsFailed) return;
        try
        {
            var r = __args[0]; var scenario = r?.GetType().GetField("scenario")?.GetValue(r) as string ?? r?.GetType().GetProperty("scenario")?.GetValue(r) as string;
            if (scenario == null || Category(scenario) != "PvE" && scenario.IndexOf("PvE", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (rows.GetValue(null) is not Transform t || t == null || t.childCount == 0) return;
            var row = t.GetChild(t.childCount - 1);
            var fmt = row.Find("Square/Format")?.GetComponent<Il2CppTMPro.TextMeshProUGUI>();
            if (fmt != null) fmt.text = "PvE";
        }
        catch (Exception e) { rowsFailed = true; MelonLogger.Warning("FREEDOM_ARROW_MAP_CATEGORIES: PvE row label off for this session (" + e.Message + ")"); }
    }
}

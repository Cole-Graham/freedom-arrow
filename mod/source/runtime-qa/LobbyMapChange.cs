using System.Collections;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

// Osama 1 Dec 2026 12:5x (thread 1567745029781454889): "When I'm in a lobby and I click the map button to change maps, I want the same menu we get
// to select maps like the create a lobby. Exactly the same except we add an 'all' button on the left of the 1v1". Same idea as 99e16295 (28 Nov,
// reverted 29 Nov with the map menus), rebuilt for BA 27034064: when the game's LobbyMapScenarioSelectionPopup is set up (Init), it is closed the
// way its X does on the next frame, and ArrowQueue's Create a lobby window (Panels.ShowMaps with create = true: pictures, LobbyMapTabs size tabs,
// MapLabels tags) opens instead, with an extra "All" tab (LobbyMapTabs reads Active). The pick goes to the lobby through the popup's own
// _setScenario callback. Without ArrowQueue, or on any failure, the game's popup stays.
static class LobbyMapChange
{
    internal static bool Active;   // true only while ShowMaps runs for an in-lobby map change: LobbyMapTabs adds the All tab
    // Osama 12:5x: "the all section should include all custom scenarios". The game's popup gets every scenario the lobby can use (_scenarios,
    // custom and Workshop ones included); those that are not FA maps are added to the list and shown only under All.
    internal static readonly HashSet<string> AllOnly = new();
    static MethodInfo aqShow, aqMaps, aqLobbyMode; static PropertyInfo aqMode; static bool broken;
    static LobbyMapScenarioSelectionPopup pending; static int pendingFrames;
    static readonly List<object> keepAlive = new();
    public static void Install(HarmonyLib.Harmony h)
    {
        var panels = AccessTools.TypeByName("ArrowQueue.Panels"); var game = AccessTools.TypeByName("ArrowQueue.Game"); var mod = AccessTools.TypeByName("ArrowQueue.Mod");
        aqShow = panels == null ? null : AccessTools.Method(panels, "ShowMaps"); aqMaps = game == null ? null : AccessTools.Method(game, "SupportedScenarios");
        aqLobbyMode = game == null ? null : AccessTools.Method(game, "LobbyMode"); aqMode = mod == null ? null : AccessTools.Property(mod, "Mode");
        if (aqShow == null || aqMaps == null || aqShow.GetParameters().Length != 6)
        { MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: ArrowQueue map picker not found; the lobby keeps the game's map selection"); return; }
        var init = AccessTools.Method(typeof(LobbyMapScenarioSelectionPopup), nameof(LobbyMapScenarioSelectionPopup.Init));
        if (init == null) { MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: LobbyMapScenarioSelectionPopup.Init not found; the lobby keeps the game's map selection"); return; }
        h.Patch(init, postfix: new HarmonyMethod(typeof(LobbyMapChange), nameof(AfterInit)));
        MelonLogger.Msg("FREEDOM_ARROW_LOBBY_MAP_CHANGE installed: the lobby's map button opens the Create a lobby picker (with an All tab)");
    }
    static void AfterInit(LobbyMapScenarioSelectionPopup __instance) { if (!broken) { pending = __instance; pendingFrames = 0; MelonLogger.Msg("FREEDOM_ARROW_LOBBY_MAP_CHANGE: game map popup opened"); } }

    // Runtime.OnUpdate (menu only): one frame after Init, so the popup has finished setting itself up before it is closed.
    internal static void Tick()
    {
        if (pending == null) return;
        if (++pendingFrames < 2) return;
        var p = pending; pending = null;
        try { if (p == null || p.Pointer == System.IntPtr.Zero || !p.gameObject.activeInHierarchy) return; Replace(p); }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: Create a lobby picker not opened (" + (e.InnerException ?? e).Message + "); the game's map selection stays"); }
    }
    static void Replace(LobbyMapScenarioSelectionPopup p)
    {
        var set = p._setScenario; if (set == null) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: popup has no set-scenario callback; the game's map selection stays"); return; }
        var maps = aqMaps.Invoke(null, null) as IList; if (maps == null || maps.Count == 0) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: no FA maps; the game's map selection stays"); return; }
        AllOnly.Clear();
        try
        {
            var have = new HashSet<string>(); foreach (var m in maps) if ((m as ScenarioSource)?.Name is string n) have.Add(n);
            var all = p._scenarios;
            if (all != null) foreach (var sc in all) if (sc?.Name is string n && have.Add(n)) { maps.Add(sc); AllOnly.Add(n); }
        }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: custom scenarios not added to All: " + e.Message); }
        object def = p._appliedScenarioButton?.Source; if (def == null) def = maps[0];
        string mode = null; try { mode = aqLobbyMode?.Invoke(null, null) as string ?? aqMode?.GetValue(null) as string; } catch { }
        var done = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<bool, string>>(new Action<bool, string>((ok, err) =>
            MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map set {(ok ? "ok" : "failed: " + err)}")));
        keepAlive.Clear(); keepAlive.Add(set); keepAlive.Add(done);
        Action<ScenarioSource> pick = s =>
        {
            try { if (s != null) { MelonLogger.Msg("FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map picked: " + s.Name); set.Invoke(s, done); } }
            catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map not set: " + e.Message); }
        };
        p.OnCloseClick(p._closeButton?.gameObject, UnityEngine.EventSystems.PointerEventData.InputButton.Left);
        Active = true;
        try { aqShow.Invoke(null, new object[] { maps, def, pick, null, mode, true }); }
        catch (Exception e) { broken = true; MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: picker failed, off for this session: " + (e.InnerException ?? e).Message); }
        finally { Active = false; }
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map change uses the Create a lobby picker ({maps.Count} maps, {AllOnly.Count} custom only under All, current {(def as ScenarioSource)?.Name ?? "?"}, mode {mode ?? "?"})");
    }
}

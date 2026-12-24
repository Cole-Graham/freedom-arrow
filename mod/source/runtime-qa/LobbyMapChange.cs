using System.Collections;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

// Osama 1 Dec 2026 12:5x (thread 1567745029781454889): "When I'm in a lobby and I click the map button to change maps, I want the same menu we get
// to select maps like the create a lobby. Exactly the same except we add an 'all' button on the left of the 1v1" + "the all section should include
// all custom scenarios". 13:0x: "the old one pops up for a second, can we remove that entirely and have the new map selection menu be loaded
// natively? also don't call it Create A Lobby here, we want to say Map Selection".
// A prefix on LobbySettings.OnMapScenarioSelectionButtonClick (the lobby's map button) opens ArrowQueue's map window (Panels.ShowMaps with
// create = true: pictures, LobbyMapTabs size tabs plus All, MapLabels tags; LobbyMapTabs titles it "Map Selection") instead of the game's
// LobbyMapScenarioSelectionPopup, which is never created. The list is the FA maps (ArrowQueue's SupportedScenarios) plus the scenarios the
// lobby itself offers (LobbySettings._scenarios, after InitMapScenarioData) that are not FA maps; those show only under All. The pick goes to
// the lobby through LobbySettings.SetScenario, the call the game's popup makes. On any failure the game's own popup opens as before.
static class LobbyMapChange
{
    internal static bool Active;   // true only while ShowMaps runs for an in-lobby map change: LobbyMapTabs adds All and the title
    internal static readonly HashSet<string> AllOnly = new();
    static MethodInfo aqShow, aqMaps, aqLobbyMode; static PropertyInfo aqMode; static bool broken;
    static readonly List<object> keepAlive = new();
    public static void Install(HarmonyLib.Harmony h)
    {
        var panels = AccessTools.TypeByName("ArrowQueue.Panels"); var game = AccessTools.TypeByName("ArrowQueue.Game"); var mod = AccessTools.TypeByName("ArrowQueue.Mod");
        aqShow = panels == null ? null : AccessTools.Method(panels, "ShowMaps"); aqMaps = game == null ? null : AccessTools.Method(game, "SupportedScenarios");
        aqLobbyMode = game == null ? null : AccessTools.Method(game, "LobbyMode"); aqMode = mod == null ? null : AccessTools.Property(mod, "Mode");
        if (aqShow == null || aqMaps == null || aqShow.GetParameters().Length != 6)
        { MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: ArrowQueue map picker not found; the lobby keeps the game's map selection"); return; }
        var click = AccessTools.Method(typeof(LobbySettings), nameof(LobbySettings.OnMapScenarioSelectionButtonClick));
        if (click == null) { MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: LobbySettings.OnMapScenarioSelectionButtonClick not found; the lobby keeps the game's map selection"); return; }
        h.Patch(click, prefix: new HarmonyMethod(typeof(LobbyMapChange), nameof(BeforeClick)));
        MelonLogger.Msg("FREEDOM_ARROW_LOBBY_MAP_CHANGE installed: the lobby's map button opens Map Selection (the Create a lobby picker with an All tab)");
    }

    // false = the game's popup is not opened
    static bool BeforeClick(LobbySettings __instance)
    {
        if (__instance == null) return true;
        // Lateralus 9 Dec 2026: in a ranked lobby the hub picked the map; no one changes it (Ghost changed it twice in a1d67b55's deck phase)
        if (FreedomArrow.RankedMenu.RankedRefuses("map button") || FreedomArrow.DeepSeekLobby.Refuses("map button")) return false;   // a DeepSeek lobby has no map choice (Osama 24 Dec 2026)
        if (broken) return true;
        try { return !Open(__instance); }
        catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: Map Selection not opened (" + (e.InnerException ?? e).Message + "); the game's map selection opens"); return true; }
    }
    static bool Open(LobbySettings ls)
    {
        var maps = aqMaps.Invoke(null, null) as IList; if (maps == null || maps.Count == 0) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: no FA maps; the game's map selection opens"); return false; }
        var all = ls._scenarios;
        if (all == null || all.Length == 0) { ls.InitMapScenarioData(); all = ls._scenarios; }
        AllOnly.Clear();
        var have = new HashSet<string>(); foreach (var m in maps) if ((m as ScenarioSource)?.Name is string n) have.Add(n);
        if (all != null) foreach (var sc in all) if (sc?.Name is string n && have.Add(n)) { maps.Add(sc); AllOnly.Add(n); }
        object def = Current(ls, maps) ?? maps[0];
        string mode = null; try { mode = aqLobbyMode?.Invoke(null, null) as string ?? aqMode?.GetValue(null) as string; } catch { }
        var done = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<bool, string>>(new Action<bool, string>((ok, err) =>
            MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map set {(ok ? "ok" : "failed: " + err)}")));
        keepAlive.Clear(); keepAlive.Add(done); keepAlive.Add(ls);
        Action<ScenarioSource> pick = s =>
        {
            try { if (s != null && ls != null && ls.Pointer != IntPtr.Zero) { s = FreedomArrow.VsAiLobby.ForLobby(s); MelonLogger.Msg("FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map picked: " + s.Name); ls.SetScenario(s, done); } }
            catch (Exception e) { MelonLogger.Warning("FREEDOM_ARROW_LOBBY_MAP_CHANGE: lobby map not set: " + e.Message); }
        };
        Active = true;
        try { aqShow.Invoke(null, new object[] { maps, def, pick, null, mode, true }); }
        catch (Exception e) { broken = true; MelonLogger.Error("FREEDOM_ARROW_LOBBY_MAP_CHANGE: picker failed, off for this session: " + (e.InnerException ?? e).Message); return false; }
        finally { Active = false; }
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_MAP_CHANGE: Map Selection opened ({maps.Count} maps, {AllOnly.Count} custom only under All, current {(def as ScenarioSource)?.Name ?? "?"}, mode {mode ?? "?"})");
        return true;
    }
    // The lobby's current map: the live lobby state's scenario name, else the scenario the lobby screen started with.
    static object Current(LobbySettings ls, IList maps)
    {
        string name = null;
        try { name = GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var l) ? l.State?.ScenarioMeta?.Name : null; } catch { }
        if (string.IsNullOrEmpty(name)) try { name = ls._initScenario?.Name; } catch { }
        if (string.IsNullOrEmpty(name)) return null;
        foreach (var m in maps) if ((m as ScenarioSource)?.Name == name) return m;
        return null;
    }
}

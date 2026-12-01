using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppVContainer.Unity;

// BA build 27034064 (1 Dec 2026) removed Il2CppBrokenArrow.Shared.Ecs.Services.Session. Services now live in VContainer scopes
// (Project, Hangar, Scene, EntryPoint, Utility LifetimeScope). Same call shape as the old Session.TryGetService. Scopes are
// re-found at most every 5 s, or at once when a cached scope was destroyed (scene change).
internal static class GameServices
{
    static LifetimeScope[] scopes = System.Array.Empty<LifetimeScope>();
    static float scopesAt = -10f;

    // Osama 1 Dec 10:16 ("18 fps in the armory"): several callers ask every frame. Found services are reused for 2 s (and dropped at
    // once if the object died); a type that is not found is not looked up again for 2 s; the full object scan for scopes runs at most
    // every 5 s. Before this, every miss re-scanned all ~250,000 Unity objects.
    static readonly System.Collections.Generic.Dictionary<System.IntPtr, (Il2CppSystem.Object obj, float at)> cache = new();

    public static Il2CppSystem.Object Resolve(Il2CppSystem.Type type)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        var key = type.Pointer;
        if (cache.TryGetValue(key, out var c) && now - c.at < 2f && (c.obj == null || c.obj.Pointer != System.IntPtr.Zero)) return c.obj;
        Il2CppSystem.Object found = Live(type);
        if (found != null) { cache[key] = (found, now); return found; }
        foreach (var s in Scopes(false))
        {
            try { var con = s == null ? null : s.Container; Il2CppSystem.Object o = null; if (con != null && con.TryResolve(type, out o, null) && o != null) { found = o; break; } }
            catch { }
        }
        if (found == null) found = FromLobbyUi(type);
        cache[key] = (found, now);
        return found;
    }

    // Lateralus 1 Dec 11:1x ("our new lobby design was lost in the dev.7 port"): in Osama's dev.7 test lobby (port-27034064/test9.log,
    // 10:12:01-10:12:18) neither the lobby cards nor LobbyFlags ran a single pass, and ArrowQueue's Game.InLobby (patched to call
    // GetService here) stayed false: NetworkLobbyService was not found in any LifetimeScope with a scene. The lobby screen's own objects
    // still hold the service the game injected into them, so while a lobby screen is up it is taken from there.
    static bool fromUiSaid;static float uiAt=-10f;static Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel.LobbySlotView lastSlot;
    static Il2CppSystem.Object FromLobbyUi(Il2CppSystem.Type type)
    {
        try
        {
            if (type.Pointer != Il2CppType.Of<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>().Pointer) return null;
            Il2CppSystem.Object o = null;
            // the last lobby slot seen is reused while it lives; a new search runs at most every 5 s (no lobby screen = one search per 5 s)
            var slot = lastSlot != null && lastSlot.Pointer != System.IntPtr.Zero && lastSlot.isActiveAndEnabled ? lastSlot : null;
            if (slot == null)
            {
                float now = UnityEngine.Time.realtimeSinceStartup; if (now - uiAt < 5f) return null; uiAt = now;
                slot = lastSlot = UnityEngine.Object.FindObjectOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel.LobbySlotView>();
            }
            if (slot != null) o = slot._networkLobbyService;
            if (o == null) { var f = UnityEngine.Object.FindObjectOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbyForcesSettings>(); if (f != null) o = f._lobbyService; }
            if (o != null && !fromUiSaid) { fromUiSaid = true; MelonLoader.MelonLogger.Msg("FREEDOM_ARROW_COMPAT NetworkLobbyService taken from the lobby screen (" + (slot != null ? "LobbySlotView" : "LobbyForcesSettings") + "); no LifetimeScope had it"); }
            return o;
        }
        catch (System.Exception e) { if (!fromUiSaid) { fromUiSaid = true; MelonLoader.MelonLogger.Warning("FREEDOM_ARROW_COMPAT lobby service from the lobby screen: " + e.Message); } return null; }
    }

    // Osama 1 Dec 11:2x ("the whole lobby system isn't working"): dev.7 made the lobby but ArrowQueue said "The lobby was not created
    // within a minute": no scope holds NetworkLobbyService, and the lobby screen is not always up. The game's own instance is caught
    // when it connects (the same methods TeamVoice hooks) and used first, for the lobby and room services.
    static Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService liveLobby;
    static Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService liveRoom;
    static bool liveSaid;
    internal static void InstallLive(HarmonyLib.Harmony h)
    {
        var lt = typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService);
        var rt = typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService);
        int n = 0;
        foreach (var name in new[] { "Connect", "ConnectAsync", "RefreshConnection", "GetInviteMessage", "ChangeLobbyStatus", "ChangeClientReadyStatus" })
            foreach (var m in lt.GetMethods().Where(x => x.Name == name && x.DeclaringType == lt)) { h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(GameServices), nameof(SeenLobby))); n++; }
        foreach (var name in new[] { "Initialize", "Connect" })
            foreach (var m in rt.GetMethods().Where(x => x.Name == name && x.DeclaringType == rt)) { h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(GameServices), nameof(SeenRoom))); n++; }
        MelonLoader.MelonLogger.Msg($"FREEDOM_ARROW_COMPAT live lobby/room service hooks: {n}");
    }
    static void SeenLobby(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService __instance)
    {
        if (__instance == null || (liveLobby != null && liveLobby.Pointer == __instance.Pointer)) return;
        liveLobby = __instance; cache.Clear();
        if (!liveSaid) { liveSaid = true; MelonLoader.MelonLogger.Msg("FREEDOM_ARROW_COMPAT NetworkLobbyService caught from the game (live instance)"); }
    }
    static void SeenRoom(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService __instance)
    {
        if (__instance == null || (liveRoom != null && liveRoom.Pointer == __instance.Pointer)) return;
        liveRoom = __instance; cache.Clear();
    }
    static Il2CppSystem.Object Live(Il2CppSystem.Type type)
    {
        if (liveLobby != null && liveLobby.Pointer != System.IntPtr.Zero && type.Pointer == Il2CppType.Of<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>().Pointer) return liveLobby;
        if (liveRoom != null && liveRoom.Pointer != System.IntPtr.Zero && type.Pointer == Il2CppType.Of<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService>().Pointer) return liveRoom;
        return null;
    }

    public static bool TryGetService<T>(out T service, bool unused = false) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        service = Resolve(Il2CppType.Of<T>())?.TryCast<T>();
        return service != null;
    }

    static LifetimeScope[] Scopes(bool force)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        bool stale = force || now - scopesAt > 5f;
        if (!stale) foreach (var s in scopes) if (s == null) { stale = true; break; }
        if (!stale) return scopes;
        scopesAt = now;
        var found = new System.Collections.Generic.List<LifetimeScope>();
        foreach (var o in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppType.Of<LifetimeScope>()))
        {
            var s = o.TryCast<LifetimeScope>();
            if (s != null && s.gameObject.scene.IsValid()) found.Add(s);
        }
        // most specific scope first: scene, hangar, then project-wide
        found.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        return scopes = found.ToArray();
    }

    static int Rank(LifetimeScope s)
    {
        var n = s.GetIl2CppType().Name;
        return n == "SceneLifetimeScope" ? 0 : n == "HangarLifetimeScope" ? 1 : n == "ProjectLifetimeScope" ? 3 : 2;
    }
}

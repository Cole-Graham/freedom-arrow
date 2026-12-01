using Il2CppInterop.Runtime;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.User;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppNetworkCommon.RestApi.Models;

namespace FreedomArrow;

// BA build 27034064 (1 Dec 2026) removed members that the bundled third-party mods call. Osama 1 Dec 10:04: "we should patch our own copy and
// start making modules native to our system from now on". tools/third-party/patch_third_party.py rewrites those calls in our copies of
// ArrowQueue, TeamVoice and HudQuick to these methods (same stack shape: a static call stays static with the same arguments; an instance call becomes a static call taking the instance first).
public static class GameCompat
{
    // static NetworkUserService.GetCurrentUserInfo() (gone; the local user info moved to the service's ProfileUserData)
    public static RestUserInfo CurrentUserInfo()
    {
        try { return GameServices.TryGetService<NetworkUserService>(out var service) ? service._profileUserData?.UserInfo : null; } catch { return null; }
    }

    // Session.GetService(Type) (static, gone; services are in VContainer scopes)
    public static Il2CppSystem.Object GetService(Il2CppSystem.Type type) => GameServices.Resolve(type);

    // NetworkLobbyService.CreateLobby / JoinLobbyByInvite (static, moved to the NetworkLobbyLauncher instance)
    public static void CreateLobby(Il2CppNetworkCommon.Enums.LobbyType type, Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource scenario, bool isPrivate)
    {
        if (GameServices.TryGetService<NetworkLobbyLauncher>(out var l)) l.CreateLobby(type, scenario, isPrivate);
        else MelonLoader.MelonLogger.Warning("FREEDOM_ARROW_COMPAT CreateLobby: NetworkLobbyLauncher not found");
    }
    public static void JoinLobbyByInvite(LobbyInviteMessage message)
    {
        if (GameServices.TryGetService<NetworkLobbyLauncher>(out var l)) l.JoinLobbyByInvite(message);
        else MelonLoader.MelonLogger.Warning("FREEDOM_ARROW_COMPAT JoinLobbyByInvite: NetworkLobbyLauncher not found");
    }

    // ScenarioDataManager._mapCardsConfig (field gone): the config is a loaded asset
    static Il2CppBrokenArrow.Client.Ecs.UI.Menu.MapCardsConfig mapCards;static float mapCardsAt = -10f;
    public static Il2CppBrokenArrow.Client.Ecs.UI.Menu.MapCardsConfig MapCardsConfig()   // was a static getter on ScenarioDataManager
    {
        if (mapCards != null) return mapCards;
        if (UnityEngine.Time.realtimeSinceStartup - mapCardsAt < 5f) return null;   // a miss scans again at most every 5 s
        mapCardsAt = UnityEngine.Time.realtimeSinceStartup;
        foreach (var o in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppType.Of<Il2CppBrokenArrow.Client.Ecs.UI.Menu.MapCardsConfig>()))
        { var c = o.TryCast<Il2CppBrokenArrow.Client.Ecs.UI.Menu.MapCardsConfig>(); if (c != null) return mapCards = c; }
        return null;
    }
}

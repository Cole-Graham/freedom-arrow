using System;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using MelonLoader;
namespace FreedomArrow;
// 0.9.4 (Osama, 21 November 2026, thread 1573561286803980289): "let's change it so the mod lobbies opens when you press the Multiplayer button
// in the Play section. Not the play button itself" / "so they can play the other modes in play". Play keeps its own tab (Skirmish vs AI,
// Scenarios, Campaign). Multiplayer opens the game's online lobby list (LobbyList, child of NetworkScreen); when that list opens because of
// the player, it is closed with its own back button (_backToPlayTabButton) and ArrowQueue's Mod Lobbies page (ModTab.Open) opens one frame
// later. The list still opens when ArrowQueue opens it (stack has an ArrowQueue frame) or while the player is in a lobby (Game.InLobby).
// If ArrowQueue's methods are missing, the list opens as before; BALocalSkirmish still refuses every non-scenario online lobby.
// The first run logs the Play section's buttons (FREEDOM_ARROW_PLAY_MENU buttons: ...) so the in-game test can confirm which is Multiplayer.
// Lateralus 28 Nov 2026 16:2x: "from mod lobbies the 'Lobby list' [button] should make the Mod lobbies screen show up, right now it makes the
// vanilla lobby list screen show up (or there is a bug where its inconsistent)". The lobby screen's LOBBY LIST button (LobbyScreen
// ._backToLobbyListButton) leaves the lobby and shows the game's list, but while the game still counts the player as in the lobby, so the
// in-lobby exception above kept the list. Lateralus 29 Nov 2026 ("The lobby list still goes back to the vanilla lobby list menu ... make the
// button point directly to our play menu"): the 3 s watch of 28 Nov was too short (leaving a lobby is a server round trip). Now that button
// starts a 60 s watch: as soon as the game no longer counts the player as in a lobby, the game's list is closed if it is open and Mod
// Lobbies opens either way.
// Lateralus 30 Nov 2026 19:4x (0.9.9-dev.3): "the lobby list button still goes back to the vanilla lobby list". His log: five presses, still in
// the lobby 60 s later. That button does not leave the lobby: it shows the game's list while the player keeps the lobby (a host stays
// host). So the watch never fired. Now a press marks the next 5 s: the game's list that opens then is closed at once and Mod Lobbies opens,
// in the lobby or not (the lobby itself is untouched, as with the game's own list).
// Lateralus 2 Dec 2026 13:3x (0.9.10-dev.4): "if a player is in a mod lobby and opens the play menu, the multiplayer button in the play menu
// opens the vanilla lobby list". The in-lobby exception above (the game's list kept while Game.InLobby, then a 60 s watch for leaving) was
// for the LOBBY LIST button when we thought it left the lobby; it does not, and that button is handled by its own 5 s mark. The exception
// and the watch are gone: every game list the player opens goes to Mod Lobbies, in a lobby or not. ArrowQueue's own opens still pass.
// Lateralus 2 Dec 2026 16:3x (0.9.10-dev.6): "when I click the Skirmish button on the play menu, it puts me in a lobby but doesn't bring me to
// the lobby screen and the 'back to lobby' button doesn't show". Skirmish creates a private online lobby (BALocalSkirmish CreateLobbyPatch ->
// NetworkLobbyLauncher.CreateLobby); on the way to the lobby screen the game opens its own list, and since dev.5 (no in-lobby exception) that
// list was closed and Mod Lobbies opened over the new lobby. Now every CreateLobby call starts a 15 s window in which the game's list is left
// alone, so the game goes on to its lobby screen. Multiplayer and the LOBBY LIST button still go to Mod Lobbies.
static class MultiplayerToModLobbies
{
    static float creatingUntil=-1;
    static void Creating(){creatingUntil=UnityEngine.Time.unscaledTime+15;MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: lobby being created -> the game's own screens for 15 s");}
    static MethodInfo open, inLobby;
    static bool pending, logged;
    static float pressedUntil=-1;static readonly System.Collections.Generic.HashSet<IntPtr> hooked=new();
    public static void Install(HarmonyLib.Harmony h)
    {
        open=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.ModTab"),"Open");
        var game=AccessTools.TypeByName("ArrowQueue.Game");
        inLobby=game==null?null:AccessTools.PropertyGetter(game,"InLobby");
        h.Patch(AccessTools.Method(typeof(PlayTab),nameof(PlayTab.Initialize)),postfix:new HarmonyMethod(typeof(MultiplayerToModLobbies),nameof(LogButtons)));
        if(open==null||inLobby==null){MelonLogger.Error("FREEDOM_ARROW_PLAY_MENU: ArrowQueue ModTab.Open or Game.InLobby not found; Multiplayer keeps the game's lobby list");return;}
        h.Patch(AccessTools.Method(typeof(LobbyList),"OnEnable"),postfix:new HarmonyMethod(typeof(MultiplayerToModLobbies),nameof(Opened)));
        h.Patch(AccessTools.Method(typeof(LobbyScreen),nameof(LobbyScreen.Init)),postfix:new HarmonyMethod(typeof(MultiplayerToModLobbies),nameof(LobbyScreenInit)));
        var create=AccessTools.Method(AccessTools.TypeByName("Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyLauncher"),"CreateLobby");
        if(create!=null)h.Patch(create,prefix:new HarmonyMethod(typeof(MultiplayerToModLobbies),nameof(Creating)){priority=Priority.First});
        else MelonLogger.Error("FREEDOM_ARROW_PLAY_MENU: NetworkLobbyLauncher.CreateLobby not found; a new lobby's screen may be replaced by Mod Lobbies");
        MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: Multiplayer opens Mod Lobbies");
    }
    static void LogButtons(PlayTab __instance)
    {
        if(logged)return;
        try
        {
            var c=__instance._buttonsContainer;if(c==null)return;logged=true;
            var names=new System.Collections.Generic.List<string>();
            for(int i=0;i<c.transform.childCount;i++){var t=c.transform.GetChild(i);names.Add(t.name+(t.gameObject.activeSelf?"":" (hidden)"));}
            MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU buttons: "+string.Join(", ",names));
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: "+e.Message);}
    }
    static void Opened(LobbyList __instance)
    {
        try
        {
            if(FromArrowQueue())return;
            if(UnityEngine.Time.unscaledTime<=creatingUntil){MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: game list opened while a lobby is being created -> left to the game (lobby screen)");return;}
            if(UnityEngine.Time.unscaledTime<=pressedUntil){pressedUntil=-1;creatingUntil=-1;MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: lobby screen LOBBY LIST -> game list closed, Mod Lobbies (still in the lobby: "+(inLobby.Invoke(null,null) is true)+")");Redirect(__instance);return;}
            if(inLobby.Invoke(null,null) is true)MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: game list opened while in a lobby -> Mod Lobbies (the lobby is kept)");
            Redirect(__instance);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: "+e.Message);}
    }
    // The LOBBY LIST button in a lobby: the game's list that opens in the next 5 s goes to Mod Lobbies.
    static void LobbyScreenInit(LobbyScreen __instance)
    {
        try
        {
            var b=__instance?._backToLobbyListButton;if(b==null||!hooked.Add(b.Pointer))return;   // Init runs each time the lobby screen opens
            b.onClick.AddListener((UnityEngine.Events.UnityAction)(()=>{
                pressedUntil=UnityEngine.Time.unscaledTime+5;
                var open=UnityEngine.Object.FindObjectOfType<LobbyList>();   // the game may have opened its list already, before this listener
                if(open!=null&&open.isActiveAndEnabled){pressedUntil=-1;MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: lobby screen LOBBY LIST pressed, game list already open -> Mod Lobbies");Redirect(open);}
                else MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: lobby screen LOBBY LIST pressed -> Mod Lobbies when the game's list opens");}));
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: lobby list button not watched: "+e.Message);}
    }
    static void Redirect(LobbyList __instance)
    {
        try
        {
            var back=__instance._backToPlayTabButton;
            if(back==null){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: lobby list has no back button; list left open");return;}
            back.onClick.Invoke();
            pending=true;
            MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU: Multiplayer -> Mod Lobbies");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: "+e.Message);}
    }
    static bool FromArrowQueue()
    {
        foreach(var f in new StackTrace().GetFrames()??Array.Empty<StackFrame>())
            if(f.GetMethod()?.DeclaringType?.Namespace=="ArrowQueue")return true;
        return false;
    }
    public static void Tick()
    {
        if(!pending)return;
        pending=false;
        try{open.Invoke(null,null);}
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PLAY_MENU: open failed: "+e.Message);}
    }
}

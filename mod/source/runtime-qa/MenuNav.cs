using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI.MainMenu;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace FreedomArrow;
// Menu overhaul (Lateralus 2 Dec 2026 16:5x, thread Lateralus3: "come up with a proposal to overhaul how all our menus work" / "implement
// all 4 phases now and queue it up for dev.7"). Replaces MultiplayerToModLobbies.cs (21 Nov - 2 Dec), which let the game open its own lobby
// list and then closed it and opened Mod Lobbies, told the cases apart with time windows (5 s after LOBBY LIST, 15 s after creating a lobby)
// and a call-stack check for ArrowQueue, and so also caught the list the game opens on its way to a new lobby's screen (Skirmish, 2 Dec).
// Phase 1, act on the button, not the screen: the Play tab's Multiplayer card and the lobby screen's LOBBY LIST button get FA's action
// instead of the game's (their own listeners are removed and logged), and ArrowQueue's ModTab.Open opens the same FA page. The game's own
// lobby list is never closed by FA any more: anything else that opens it (creating, joining, Skirmish) runs as the game made it.
// Phase 2: one state log (FREEDOM_ARROW_MENU state ...), a health line per hook at start (FREEDOM_ARROW_MENU_HEALTH), and a menu walk test:
// Ctrl+Shift+M in the main menu clicks Home, Play, Multiplayer, BACK, ArrowQueue's open, a game tab and Play, and logs PASS/FAIL per step
// (FREEDOM_ARROW_MENU_WALK). It never creates or joins a lobby. A hook that cannot attach falls back to the game's own behaviour.
static class MenuNav
{
    const string MpCard="Menu Picture Button - Multiplayer";
    static readonly Dictionary<string,(bool ok,string detail)> health=new();
    static readonly HashSet<IntPtr> rewired=new();
    static float guardUntil=-1;static bool loggedButtons;

    public static void State(string s){MelonLogger.Msg("FREEDOM_ARROW_MENU state: "+s);try{DiagnosticLog.Write("menu_state",new{s,t=Time.unscaledTime});}catch{}}
    public static void Health(string name,bool ok,string detail)
    {
        health[name]=(ok,detail);
        if(ok)MelonLogger.Msg($"FREEDOM_ARROW_MENU_HEALTH {name} OK: {detail}");else MelonLogger.Error($"FREEDOM_ARROW_MENU_HEALTH {name} FAIL: {detail} (the game's own behaviour is kept)");
    }

    public static void Install(HarmonyLib.Harmony h)
    {
        FaPage.Install(h);
        ModLobbiesPage.Install(h);
        VsAiLobby.Install(h);
        var init=AccessTools.Method(typeof(PlayTab),nameof(PlayTab.Initialize));
        if(init!=null)h.Patch(init,postfix:new HarmonyMethod(typeof(MenuNav),nameof(PlayTabReady)));
        Health("multiplayer_card",init!=null,init!=null?"PlayTab.Initialize hooked; the card is rewired when the Play tab is built":"PlayTab.Initialize not found");
        var ls=AccessTools.Method(typeof(LobbyScreen),nameof(LobbyScreen.Init));
        if(ls!=null)h.Patch(ls,postfix:new HarmonyMethod(typeof(MenuNav),nameof(LobbyScreenReady)));
        Health("lobby_list_button",ls!=null,ls!=null?"LobbyScreen.Init hooked":"LobbyScreen.Init not found");
        var open=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.ModTab"),"Open");
        if(open!=null&&ModLobbiesPage.Ready)h.Patch(open,prefix:new HarmonyMethod(typeof(MenuNav),nameof(ArrowQueueOpen)));
        Health("arrowqueue_open",open!=null&&ModLobbiesPage.Ready,open==null?"ArrowQueue ModTab.Open not found":ModLobbiesPage.Ready?"ArrowQueue's MOD GAME window opens the FA page":"FA page not ready; ArrowQueue's window stays");
        // Lateralus 2 Dec 18:1x ("when leaving any lobby it takes me to the vanilla lobby list"): leaving is the game's own LobbyScreen.OnExitLobby
        // (leave button, kick, disconnect), which shows its list. A postfix marks the exit; the next Tick closes that list (if it opened) and opens
        // the FA Mod Lobbies page. Acts on the exit event itself, no time window.
        // dev.9 test (Lateralus 2 Dec 19:1x "Leaving a lobby still sends me back to the vanilla lobby list"): OnExitLobby (and OnLeaveButtonClick,
        // same address) is a 7-byte stub, `xor edx,edx; jmp OnLeave` (1.2.2.1 RVA 0x4E8B60 -> 0x4E8B70), too short for a reliable detour, so the
        // postfix never ran. The hook is now on LobbyScreen.OnLeave, the real function both reach.
        var exit=AccessTools.Method(typeof(LobbyScreen),"OnLeave");
        if(exit!=null&&ModLobbiesPage.Ready)h.Patch(exit,postfix:new HarmonyMethod(typeof(MenuNav),nameof(LobbyExited)));
        Health("lobby_exit",exit!=null,exit!=null?"LobbyScreen.OnLeave hooked: leaving a lobby opens FA Mod Lobbies":"LobbyScreen.OnLeave not found");
        var list=AccessTools.Method(typeof(LobbyList),"OnEnable");
        if(list!=null)h.Patch(list,postfix:new HarmonyMethod(typeof(MenuNav),nameof(GameListOpened)));
        int bad=health.Count(x=>!x.Value.ok);
        MelonLogger.Msg($"FREEDOM_ARROW_MENU installed: {health.Count-bad}/{health.Count} hooks OK; Ctrl+Shift+M runs the menu walk test");
    }

    // ---------- phase 1: rewired buttons ----------
    static bool Rewire(Button b,string what,Action a)
    {
        if(b==null)return false;
        if(!rewired.Add(b.Pointer)){b.onClick.RemoveAllListeners();b.onClick.AddListener(FaUi.Action(a,what));return true;}   // the game re-adds its listener on each Init
        var ev=b.onClick;int n=ev.GetPersistentEventCount();var gone=new List<string>();
        for(int i=0;i<n;i++){gone.Add($"{ev.GetPersistentTarget(i)?.name}.{ev.GetPersistentMethodName(i)}");ev.SetPersistentListenerState(i,UnityEngine.Events.UnityEventCallState.Off);}
        ev.RemoveAllListeners();ev.AddListener(FaUi.Action(a,what));
        var others=new List<string>();
        try{foreach(var c in b.GetComponents<Component>())if(c!=null&&c.TryCast<Button>()==null&&c.TryCast<Transform>()==null)others.Add(c.GetIl2CppType().Name);}catch{}   // diagnostic only
        MelonLogger.Msg($"FREEDOM_ARROW_MENU {what} rewired on '{b.name}': {n} persistent listener(s) off [{string.Join(", ",gone)}], runtime listeners removed{(others.Count>0?", other components: "+string.Join(", ",others):"")}");
        return true;
    }
    // dev.7 test (Lateralus 2 Dec 17:2x, "multiplayer doesn't go to the mod lobbies screen"): PlayTab.Initialize never ran after the hook
    // (no rewire line in his log), so the card is now found from Tick, once a second in the main menu, until it is rewired.
    static float nextCardScan;
    static void CardScan()
    {
        if(Time.unscaledTime<nextCardScan)return;nextCardScan=Time.unscaledTime+1f;
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene")return;
        var b=MpButton();if(b==null||rewired.Contains(b.Pointer))return;
        PlayTab pt=null;try{pt=b.GetComponentInParent<PlayTab>(true);}catch{}
        if(pt!=null)PlayTabReady(pt);else RewireCard(b);
    }
    static void RewireCard(Button b)
    {
        if(!ModLobbiesPage.Ready)return;
        if(Rewire(b,"Multiplayer card",()=>{guardUntil=Time.unscaledTime+1.5f;if(!ModLobbiesPage.Open("Play > Multiplayer"))OpenArrowQueueWindow("Play > Multiplayer");}))
            Health("multiplayer_card",true,"rewired on '"+b.name+"'");
    }
    static void PlayTabReady(PlayTab __instance)
    {
        try
        {
            var c=__instance._buttonsContainer;if(c==null)return;
            if(!loggedButtons){loggedButtons=true;var names=new List<string>();for(int i=0;i<c.transform.childCount;i++){var t=c.transform.GetChild(i);names.Add(t.name+(t.gameObject.activeSelf?"":" (hidden)"));}MelonLogger.Msg("FREEDOM_ARROW_PLAY_MENU buttons: "+string.Join(", ",names));}
            Transform card=null;foreach(var t in c.GetComponentsInChildren<Transform>(true))if(t.name==MpCard){card=t;break;}
            var b=card==null?null:card.GetComponentInChildren<Button>(true);
            if(b==null){Health("multiplayer_card",false,"no Button under '"+MpCard+"'");return;}
            if(rewired.Contains(b.Pointer))return;
            RewireCard(b);
        }
        catch(Exception e){Health("multiplayer_card",false,e.Message);}
    }
    static void LobbyScreenReady(LobbyScreen __instance)
    {
        LobbyParts.Seen(__instance);
        try
        {
            if(!ModLobbiesPage.Ready)return;
            Rewire(__instance?._backToLobbyListButton,"lobby LOBBY LIST",()=>{guardUntil=Time.unscaledTime+1.5f;if(!ModLobbiesPage.Open("lobby LOBBY LIST"))OpenArrowQueueWindow("lobby LOBBY LIST");});
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MENU lobby LOBBY LIST not rewired: "+e.Message);}
    }
    // dev.11 test (Lateralus 2 Dec 20:4x, "this pop up version of the mod lobbies screen is popping up on every loading screen when going into
    // a game from a lobby"): the game also runs LobbyScreen.OnLeave when the match starts, and the old code then opened the FA page during the
    // loading screen; the page could not attach there, so ArrowQueue's MOD GAME window opened as the fallback (and the page was marked failed).
    // Now an OnLeave only arms a 3 s watch: if the game's own lobby list opens in that time while still in the main menu (the real "left the
    // lobby" case), that list is closed and the FA page opens. A match start never shows the list, so nothing happens there. No ArrowQueue
    // fallback on this path.
    static float exitUntil=-1;
    static void LobbyExited(){exitUntil=Time.unscaledTime+3f;State("LobbyScreen.OnLeave: watching 3 s for the game's lobby list (leave) vs a match start");}
    static void ExitTick()
    {
        if(exitUntil<0)return;
        if(Time.unscaledTime>exitUntil||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"){exitUntil=-1;return;}
        var l=UnityEngine.Object.FindObjectOfType<LobbyList>();
        if(l==null||!l.isActiveAndEnabled)return;
        exitUntil=-1;
        try{l._backToPlayTabButton?.onClick.Invoke();}catch{}
        if(DeepSeekLobby.JustLeft){State("left a DeepSeek lobby: back on the Play tab");return;}   // it was opened there, not on the Mod Lobbies page (Osama 24 Dec 2026)
        State("left the lobby: game lobby list closed, FA Mod Lobbies opens");
        ModLobbiesPage.Open("left a lobby");
    }
    static bool inAqOpen;
    static bool ArrowQueueOpen()
    {
        if(inAqOpen)return true;   // our own fallback call
        // dev.11 test: outside the main menu (loading screen, battle) the MOD GAME window is never shown
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"||UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>()==null)
        {State("ArrowQueue ModTab.Open outside the main menu: blocked");return false;}
        return !ModLobbiesPage.Open("ArrowQueue ModTab.Open");
    }
    static void OpenArrowQueueWindow(string from)
    {
        State($"{from}: FA page unavailable, ArrowQueue's MOD GAME window instead");
        inAqOpen=true;try{AccessTools.Method(AccessTools.TypeByName("ArrowQueue.ModTab"),"Open")?.Invoke(null,null);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MENU ArrowQueue window: "+e.Message);}finally{inAqOpen=false;}
    }
    // Only a check on our own rewiring: if the game's list still opens right after one of OUR buttons (a listener we did not see), it is logged
    // and closed once. Every other opening of the game's list is left alone.
    static void GameListOpened(LobbyList __instance)
    {
        if(Time.unscaledTime>guardUntil)return;
        guardUntil=-1;
        MelonLogger.Error("FREEDOM_ARROW_MENU_HEALTH rewire FAIL: the game's lobby list still opened after an FA button; closing it once");
        try{__instance._backToPlayTabButton?.onClick.Invoke();}catch{}
    }

    // ---------- shared helpers ----------
    static MainMenuButton playTab;
    public static MainMenuButton PlayTab_()
    {
        if(FaUi.Alive(playTab))return playTab;
        foreach(var b in Resources.FindObjectsOfTypeAll<MainMenuButton>())
            if(b.gameObject.scene.IsValid()&&RankedMenu.HasChild(b._showTargetContent,MpCard)){playTab=b;break;}
        return playTab;
    }
    public static void SelectPlay(string why)
    {
        var p=PlayTab_();if(p==null){State($"{why}: Play tab not found");return;}
        FaPage.Reselecting=true;try{p.InvokeClick();State($"{why}: Play tab selected");}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MENU select Play: "+e.Message);}finally{FaPage.Reselecting=false;}
    }

    public static void Tick()
    {
        ModLobbiesPage.Tick(); VsAiLobby.Tick();
        try{ExitTick();}catch(Exception e){exitUntil=-1;MelonLogger.Warning("FREEDOM_ARROW_MENU after leaving: "+e.Message);}
        try{CardScan();}catch(Exception e){nextCardScan=Time.unscaledTime+10f;MelonLogger.Warning("FREEDOM_ARROW_MENU card scan: "+e.Message);}
        WalkTick();
    }

    // ---------- phase 2: menu walk test (Ctrl+Shift+M) ----------
    static int step=-1;static float stepFrom;static int pass,fail;static readonly List<string> results=new();
    static MainMenuButton[] Tabs(){var c=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>();return c?._buttons?.Where(b=>b!=null).ToArray()??Array.Empty<MainMenuButton>();}
    static Button MpButton(){var p=PlayTab_();var c=p==null?null:p._showTargetContent;if(c==null)return null;foreach(var t in c.GetComponentsInChildren<Transform>(true))if(t.name==MpCard)return t.GetComponentInChildren<Button>(true);return null;}
    static readonly (string name,Action act,Func<bool> done)[] Steps=
    {
        ("Home tab",()=>Tabs().FirstOrDefault()?.InvokeClick(),()=>Tabs().FirstOrDefault()?.Selected==true),
        ("Play tab",()=>SelectPlay("walk"),()=>PlayTab_()?.Selected==true),
        ("Multiplayer card -> FA Mod Lobbies",()=>MpButton()?.onClick.Invoke(),()=>ModLobbiesPage.Page.Shown),
        ("Mod Lobbies BACK -> Play",()=>{ModLobbiesPage.Page.Hide("walk BACK");SelectPlay("walk");},()=>!ModLobbiesPage.Page.Shown&&PlayTab_()?.Selected==true),
        ("ArrowQueue ModTab.Open -> FA Mod Lobbies",()=>AccessTools.Method(AccessTools.TypeByName("ArrowQueue.ModTab"),"Open")?.Invoke(null,null),()=>ModLobbiesPage.Page.Shown),
        ("game tab hides the FA page",()=>Tabs().FirstOrDefault()?.InvokeClick(),()=>!ModLobbiesPage.Page.Shown),
        ("Play tab again",()=>SelectPlay("walk"),()=>PlayTab_()?.Selected==true),
    };
    static void WalkTick()
    {
        try
        {
            var k=Keyboard.current;
            if(step<0&&k!=null&&k.mKey.wasPressedThisFrame&&k.ctrlKey.isPressed&&k.shiftKey.isPressed)
            {
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"){MelonLogger.Msg("FREEDOM_ARROW_MENU_WALK only runs in the main menu");return;}
                step=0;pass=fail=0;results.Clear();stepFrom=-1;MelonLogger.Msg("FREEDOM_ARROW_MENU_WALK start ("+Steps.Length+" steps)");
            }
            if(step<0)return;
            var now=Time.unscaledTime;var s=Steps[step];
            if(stepFrom<0){stepFrom=now;try{s.act();}catch(Exception e){Result(s.name,false,"action threw "+(e.InnerException??e).Message);return;}}
            bool ok=false;try{ok=s.done();}catch{}
            if(ok)Result(s.name,true,$"{now-stepFrom:0.0} s");
            else if(now-stepFrom>4f)Result(s.name,false,"not reached in 4 s");
        }
        catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_MENU_WALK aborted: "+e.Message);step=-1;}
    }
    static void Result(string name,bool ok,string detail)
    {
        if(ok)pass++;else fail++;
        MelonLogger.Msg($"FREEDOM_ARROW_MENU_WALK {(ok?"PASS":"FAIL")} {step+1}/{Steps.Length} {name}: {detail}");
        step++;stepFrom=-1;
        if(step>=Steps.Length){MelonLogger.Msg($"FREEDOM_ARROW_MENU_WALK done: {pass} PASS, {fail} FAIL");try{DiagnosticLog.Write("menu_walk",new{pass,fail});}catch{}step=-1;}
    }
}

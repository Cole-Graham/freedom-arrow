using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
namespace FreedomArrow;
// Ranked match flow (Lateralus 22 Nov 2026, "go" on the proposal):
// 1. (Removed 3 Dec 2026, Lateralus: "remove the default deck system, as well as the related logic we added for swapping their deck to
//    the default"; players reported decks being swapped. No default deck, no hub deck gate, no FA deck selection in the lobby: the game's
//    own lobby deck list and its checks decide the deck.)
// 2-3. Match found: ArrowQueue's normal flow builds the native lobby (host creates it with the hub's map, everyone joins, teams set).
// 4. Hub phase "deck" (60 s, server clock): players pick decks; enemy deck info is hidden in the lobby's player panels
//    (TeamPanelPlayerInfo.ToggleDeckInfo forced off for the other side). At the end, ready.
// 5. "reveal" (5 s): enemy decks shown. "launch": the host's game starts the match with the vanilla start call
//    (NetworkLobbyService.ChangeLobbyStatus(Launching)) once every client is ready.
static partial class RankedMenu
{

    // ---------- in the ranked lobby ----------
    static string lobbyMatch="",phase="";static float phaseEndAt,launchTry,readyTry;static bool launched,hidingDecks;
    static TeamSide myTeam=TeamSide.Alpha;
    static bool wasInLobby;static DateTime lobbyEnteredUtc=DateTime.MinValue;static readonly HashSet<string> launchedMatches=new();
    static PropertyInfo pGameMe;
    internal static int MyClientId(){try{pGameMe??=AccessTools.Property(tGame,"Me");var me=pGameMe?.GetValue(null);return me==null?-1:Traverse.Create(me).Property("Id").GetValue<int>();}catch{return -1;}}
    public static void InstallLobby(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(TeamPanelPlayerInfo),nameof(TeamPanelPlayerInfo.ToggleDeckInfo)),prefix:new HarmonyMethod(typeof(RankedMenu),nameof(DeckInfoShown)));
        h.Patch(AccessTools.Method(typeof(TeamPanelPlayerInfo),nameof(TeamPanelPlayerInfo.SetDeckInfo)),postfix:new HarmonyMethod(typeof(RankedMenu),nameof(DeckInfoSet)));
        // Lateralus 22 Nov test: launch and ready are automatic in a ranked lobby; a player who un-readied stopped the auto launch
        h.Patch(AccessTools.Method(typeof(NetworkStatusTopPanel),"OnButtonClick"),prefix:new HarmonyMethod(typeof(RankedMenu),nameof(RankedBlocks)));
        h.Patch(AccessTools.Method(typeof(TeamPanelPlayerInfo),"OnReadyButtonSelected"),prefix:new HarmonyMethod(typeof(RankedMenu),nameof(RankedBlocks)));
        // Lateralus 9 Dec 2026 ("the ranked system's 60 second timer is missing from the lobby, and people are able to change the map ... map,
        // unlock slots, or change game settings, or restrict nations"): the host's settings controls do nothing in a ranked lobby. Ghost's log
        // (a1d67b55, 9 Dec 23:39 UTC) shows the host changing the map twice in the deck phase. The map button is refused in
        // LobbyMapChange.BeforeClick (it already owns that click); nations were locked on 1 Dec (LobbyCards forces rows). All are UI click
        // handlers (delegate-bound, no direct native callers to inline them).
        var locked=new List<string>();
        foreach(var (t,n) in new[]{(typeof(LobbySettings),"OnPublicOptionsClick"),(typeof(LobbySettings),"OnFightFormatClick"),(typeof(LobbySettings),"OnMirrorMatchButtonClick"),
            (typeof(LobbySettings),"OnForceMpGameClick"),(typeof(LobbySettings),"OnPrivateLobbyButtonClick"),
            (typeof(LobbySlotView),"OnLockSlotButtonClick"),(typeof(LobbySlotView),"OnSetBotSlotButtonClick")})
        {
            var m=AccessTools.Method(t,n);
            if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_RANKED_LOBBY_LOCK {t.Name}.{n} not found: that control stays open in ranked");continue;}
            h.Patch(m,prefix:new HarmonyMethod(typeof(RankedMenu),nameof(SettingsLocked)));locked.Add(t.Name+"."+n);
        }
        MelonLogger.Msg("FREEDOM_ARROW_RANKED_LOBBY_LOCK installed (ranked lobbies only): "+string.Join(", ",locked)+"; map button via LobbyMapChange");
        // ArrowQueue's lobby card ("EVERYONE IS HERE · CLOSE THE SEARCH") becomes the ranked status card in a ranked lobby
        var pump=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.LobbyCard"),"Pump");
        if(pump!=null)h.Patch(pump,postfix:new HarmonyMethod(typeof(RankedMenu),nameof(CardPumped)));else MelonLogger.Warning("FREEDOM_ARROW_RANKED_LOBBY no ArrowQueue LobbyCard.Pump: the banner is used");
        InstallDoor(h);
    }
    internal static bool InRankedLobby=>lobbyMatch.Length>0&&phase.Length>0;
    static int lockLogs;
    // true = refuse the click (in a ranked lobby). Logs the first 10 refusals.
    internal static bool RankedRefuses(string what)
    {
        if(!InRankedLobby)return false;
        if(lockLogs++<10)MelonLogger.Msg($"FREEDOM_ARROW_RANKED_LOBBY_LOCK {what} refused: ranked lobby {lobbyMatch}, phase {phase}");
        return true;
    }
    static bool SettingsLocked(MethodBase __originalMethod){try{string n=__originalMethod.DeclaringType?.Name+"."+__originalMethod.Name;return !RankedRefuses(n)&&!DeepSeekLobby.Refuses(n);}catch{return true;}}
    static bool RankedBlocks(){if(!InRankedLobby)return true;MelonLogger.Msg("FREEDOM_ARROW_RANKED_LOBBY launch/ready button ignored: automatic in ranked");return false;}
    // Lateralus 9 Dec 2026: "we wanted to hide the arrowqueue card because its useless for most lobbies, we should just design our own UI
    // for the countdown" - RankedPanel.cs draws the ranked status; the card is hidden in ranked unless it shows a map download (MapDownload.Text).
    static FieldInfo fCard,fMapDownload;
    static void CardPumped()
    {
        if(!InRankedLobby)return;
        try
        {
            fCard??=AccessTools.Field(AccessTools.TypeByName("ArrowQueue.LobbyCard"),"_card");
            fMapDownload??=AccessTools.Field(AccessTools.TypeByName("ArrowQueue.MapDownload"),"Text");
            if(fMapDownload?.GetValue(null) is string dl&&dl.Length>0)return;   // a map download in progress keeps the card
            var card=fCard?.GetValue(null) as GameObject;if(card!=null&&!card.WasCollected&&card.activeSelf)card.SetActive(false);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_LOBBY card: "+e.Message);fCard=null;}
    }
    static string rankedFormat="1v1";
    // the vanilla top panel (LAUNCH / ready, "Players ready n/n") and the per-player ready toggles are hidden in a ranked lobby
    static readonly List<GameObject> hiddenUi=new();
    internal static void HideManual()
    {
        try
        {
            void Hide(GameObject g){if(g!=null&&g.activeSelf){g.SetActive(false);hiddenUi.Add(g);}}
            foreach(var tp in UnityEngine.Object.FindObjectsOfType<NetworkStatusTopPanel>())
            {   // the whole panel, faded rather than disabled so the game's own lobby logic on it keeps running (Lateralus 2 Dec 13:4x)
                Hide(tp._button?.gameObject);
                var cg=tp.GetComponent<CanvasGroup>()??tp.gameObject.AddComponent<CanvasGroup>();
                if(cg.alpha>0f){cg.alpha=0f;cg.blocksRaycasts=false;cg.interactable=false;fadedUi.Add(cg);}
            }
            foreach(var p in UnityEngine.Object.FindObjectsOfType<TeamPanelPlayerInfo>())Hide(p._readyButton?.gameObject);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_LOBBY hide buttons: "+e.Message);}
    }
    static readonly List<CanvasGroup> fadedUi=new();
    internal static void ShowManual()
    {
        foreach(var g in hiddenUi)try{if(g!=null&&!g.WasCollected)g.SetActive(true);}catch{}hiddenUi.Clear();
        foreach(var cg in fadedUi)try{if(cg!=null&&!cg.WasCollected){cg.alpha=1f;cg.blocksRaycasts=true;cg.interactable=true;}}catch{}fadedUi.Clear();
    }
    // enemy flag and spec icons (the deck's nation and specs) stay hidden with the deck until the reveal
    static readonly List<GameObject> hiddenFlags=new();
    static void HideEnemyMarks(TeamPanelPlayerInfo p)
    {
        foreach(var img in new[]{p._country,p._spec1,p._spec2})
        {var g=img?.gameObject;if(g!=null&&g.activeSelf){g.SetActive(false);hiddenFlags.Add(g);}}
    }
    static void ShowEnemyMarks(){foreach(var g in hiddenFlags)try{if(g!=null&&!g.WasCollected)g.SetActive(true);}catch{}hiddenFlags.Clear();}
    static bool Enemy(TeamPanelPlayerInfo p){try{var ci=p._clientInfo;return ci!=null&&!ci.IsBot&&(ci.TeamSide==TeamSide.Alpha||ci.TeamSide==TeamSide.Bravo)&&ci.TeamSide!=myTeam;}catch{return false;}}
    static void DeckInfoShown(TeamPanelPlayerInfo __instance,ref bool on){if(hidingDecks&&on&&Enemy(__instance))on=false;}
    static void DeckInfoSet(TeamPanelPlayerInfo __instance){if(hidingDecks&&Enemy(__instance)){__instance.ToggleDeckInfo(false);HideEnemyMarks(__instance);}}
    static void RefreshPanels(bool show)
    {
        foreach(var p in UnityEngine.Object.FindObjectsOfType<TeamPanelPlayerInfo>())
            try{if(p._clientInfo==null||p._clientInfo.IsBot)continue;if(show){p.ToggleDeckInfo(true);p.SetDeckInfo();}else if(Enemy(p)){p.ToggleDeckInfo(false);HideEnemyMarks(p);}}catch{}
        if(show)ShowEnemyMarks();
    }

    static float nextLobbyTick,nextLobbyAsk;
    static NetworkLobbyService LobbySvc(){GameServices.TryGetService<NetworkLobbyService>(out var l,false);return l;}
    static void LobbyTick(float now)
    {
        if(now<nextLobbyTick)return;nextLobbyTick=now+0.25f;
        bool inLobby=false;try{inLobby=pInLobby.GetValue(null) is true;}catch{}
        // Osama 30 Nov 2026 (End: "after the ranked match, it automatically puts him back into another game that's empty as soon as he makes
        // a lobby"): his log, 00:02:14, new lobby -> 'RANKED_LOBBY 9c415849... phase launch' -> deck swapped -> 'host launched the match', all in
        // one tick. The hub had his result since 23:01:34 UTC and no longer listed the match, but the tick read the answer cached before he
        // entered the lobby. Now (1) a lobby is checked only against a hub answer asked after entering it, and (2) a match this client has
        // already launched is never taken up again.
        if(inLobby&&!wasInLobby){lobbyEnteredUtc=DateTime.UtcNow;nextLobbyAsk=now;rankedDuel=false;}   // rankedDuel holds through the battle, until the next lobby
        wasInLobby=inLobby;
        if(inLobby&&now>=nextLobbyAsk){nextLobbyAsk=now+1f;Ask();}   // the hub's phase clock, every second while in a lobby
        JsonElement m=default;bool inMatch=false;
        try{if(meJson.Length>0&&askedAt>lobbyEnteredUtc){var r=JsonDocument.Parse(meJson).RootElement;if(r.TryGetProperty("match",out m)&&m.ValueKind==JsonValueKind.Object)inMatch=!launchedMatches.Contains(m.GetProperty("id").GetString()??"");}}catch{}
        if(!inMatch||!inLobby)
        {
            if(lobbyMatch.Length>0&&phase=="launch")launchedMatches.Add(lobbyMatch);   // left after the launch: the match ran, never take it up again
            if(lobbyMatch.Length>0){if(hidingDecks){hidingDecks=false;RefreshPanels(true);}ShowEnemyMarks();ShowManual();MelonLogger.Msg("FREEDOM_ARROW_RANKED_LOBBY left "+lobbyMatch);}
            lobbyMatch="";phase="";return;
        }
        var id=m.GetProperty("id").GetString()??"";
        if(id!=lobbyMatch){lobbyMatch=id;launched=false;launchTry=readyTry=0;try{rankedFormat=m.GetProperty("format").GetString()??"1v1";}catch{}MelonLogger.Msg($"FREEDOM_ARROW_RANKED_LOBBY {id} on {m.GetProperty("map").GetString()}");DoorMatch(m);}
        var ph=m.GetProperty("phase").GetString()??"";
        // Lateralus 22 Nov: the countdown went 17, 16, 17, 16 - each reply arrives with a different delay. Within a phase the end time
        // only moves earlier, so the shown seconds never go up.
        var est=now+m.GetProperty("phaseLeftMs").GetInt32()/1000f;
        if(ph!=phase){MelonLogger.Msg($"FREEDOM_ARROW_RANKED_LOBBY phase {ph}");phase=ph;phaseEndAt=est;if(ph=="launch"){resultMatch=id;resultShown="";}}   // the end screen waits for this match's result
        else phaseEndAt=Mathf.Min(phaseEndAt,est);
        HideManual();
        var lobby=LobbySvc();var st=lobby?.State;int meId=MyClientId();
        Il2CppNetworkCommon.Messages.Clients.ClientInfo ci=null;
        if(st!=null&&meId>=0)st.TryGetClientById(meId,out ci);
        if(ci!=null&&(ci.TeamSide==TeamSide.Alpha||ci.TeamSide==TeamSide.Bravo))myTeam=ci.TeamSide;
        DoorTick(lobby,ci,now);
        bool hide=phase is "join" or "deck";
        if(hide!=hidingDecks){hidingDecks=hide;RefreshPanels(!hide);}
        else if(hide)RefreshPanels(false);
        try
        {
            // ready, and again if anything un-readied (checked every 3 s so a slow status echo is never toggled twice)
            if(phase is "reveal" or "launch"&&ci!=null&&lobby!=null&&!lobby.IsHost&&ci.Status!=ClientLobbyStatus.Ready&&now>=readyTry)
            {readyTry=now+3f;lobby.ChangeClientReadyStatus(meId);MelonLogger.Msg("FREEDOM_ARROW_RANKED_LOBBY ready");}
            if(phase=="launch"&&!launched&&lobby!=null&&lobby.IsHost&&now>=launchTry)
            {
                launchTry=now+1f;
                if(lobby.AllClientsReady()){launched=true;launchedMatches.Add(lobbyMatch);lobby.ChangeLobbyStatus(LobbyStatus.Launching);MelonLogger.Msg("FREEDOM_ARROW_RANKED_LOBBY host launched the match");}
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_LOBBY: "+e.Message);}
    }
    // small banner over the lobby while the phases run
    // plain fallback, only if the ranked panel (RankedPanel.cs) failed this session
    static void LobbyBanner()
    {
        if(!panelBroken||lobbyMatch.Length==0||phase.Length==0)return;
        int left=Mathf.Max(0,Mathf.CeilToInt(phaseEndAt-Time.unscaledTime));
        string text=phase switch{"join"=>"RANKED · waiting for every player to join the lobby",
            "deck"=>$"RANKED · pick your deck: {left} s · enemy decks are hidden",
            "reveal"=>$"RANKED · decks revealed · launching in {left} s",_=>"RANKED · launching"};
        float w=Screen.height*0.62f,h=Screen.height*0.045f;var r=new Rect((Screen.width-w)/2,Screen.height*0.90f,w,h);   // fallback only (no ArrowQueue card): bottom, clear of the top panel
        var o=GUI.color;GUI.color=new Color(0.06f,0.07f,0.08f,0.92f);GUI.DrawTexture(r,Texture2D.whiteTexture);
        GUI.color=phase=="deck"?Red:Green;GUI.DrawTexture(new Rect(r.x,r.yMax-3,r.width,3),Texture2D.whiteTexture);GUI.color=o;
        var s=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(h*0.42f),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};s.normal.textColor=Color.white;
        GUI.Label(r,text,s);
    }
}

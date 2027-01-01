using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Mod Lobbies page without the group and search systems (Lateralus 22 Nov 2026, thread 1572962048705429598: "the whole group and search
// system for mod lobbies is really pointless, we just want to remove it (but don't remove it from the ranked system)"; "we still want the
// unranked mod lobbies, but everyone just manually joins lobbies"). ArrowQueue's ModPage.Build (decompiled ArrowQueue.dll 0ab2455b, 0.10.31)
// makes the left column: FORMAT squares (Mode_*), the FIND bar (Action), the search Status line, GROUP (GroupHead, Leave, Member0-4,
// MemberName0-4, GroupHint), CREATE YOUR OWN LOBBY (Create) and ONLINE WITH THE MOD (ModHead/ModCount/ModSub). The postfix moves the
// format, find, status and group parts into an inactive holder (ArrowQueue's own refresh can switch them on, they stay hidden) and moves
// Create and the online count up. Who is online keeps its list, without the Invite/Remove buttons (FillPeople postfix). ArrowQueue's
// party backend is unchanged: the Ranked page's group uses it.
static class ModLobbyNoGroup
{
    static FieldInfo fRows,fHint,fOffer,fNextOffer,fHad;static MethodInfo mText;static bool logged;
    static void T(out Type t,string n)=>t=AccessTools.TypeByName(n);
    static MethodInfo pActive,mStop,pWatching,mOpen,pInLobby,pIsHost,mInvite,mAllowed,mPaused;static FieldInfo fMode,fCard,fLobbyType,fMapText;
    static bool autoOff,listedByUs;static float nextAuto;
    static bool B(MethodInfo m)=>m.Invoke(null,null) is true;
    static bool Ranked()=>(fMode.GetValue(null) as string)?.StartsWith("r",StringComparison.Ordinal)==true;
    static bool hidden,showBox;static long boxLobby;static RectTransform privateButton;static GUIStyle boxStyle;
    internal static bool Listed=>!hidden;   // the box "Show in lobby list"
    static bool PrivateLobby()=>hidden||DeepSeekLobby.Hold;   // a DeepSeek lobby is out of the list while players are on their way or the match starts
    static FieldInfo fSearchText;static bool rankedLabelOff;static int rankedLabelLogs;
    static void RankedLabel()
    {
        if(rankedLabelOff)return;
        try
        {
            if(fSearchText.GetValue(null) is not Il2CppTMPro.TMP_Text t||t==null||t.WasCollected)return;
            string now=t.text??"";var m=System.Text.RegularExpressions.Regex.Match(now,@"\d[\d\s\u00a0\u202f.,]*\d|\d");if(!m.Success)return; // ArrowQueue writes thousands with a space ("1 234")
            string want=FaUi.T("Searching ranked: ","排位匹配中：")+m.Value;
            if(now==want)return;
            t.enableWordWrapping=false;t.text=want;
            if(rankedLabelLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_MOD_SERVER_CARD: '{now}' -> '{want}'");
        }
        catch(Exception e){rankedLabelOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_SERVER_CARD_FAILED: off for this session; the card keeps 'Searching'. "+e.Message);}
    }
    static int seatLogs;static bool seatOff;
    // dev.7 test (Lateralus 17 Dec: "now it always moves me out of the wait list"): Game.Seat moves a wait-list player out when leaveList is
    // TRUE; dev.7 forced it on. The host of a non-ranked lobby now gets leaveList=false, so a wait-list choice is kept.
    static void KeepHostList(ref bool leaveList)
    {
        if(seatOff||!leaveList)return;
        try
        {
            if(!B(pIsHost)||Ranked()||RankedMenu.InRankedLobby)return;
            leaveList=false;
            if(seatLogs++<3)MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_SEAT: host of a non-ranked lobby: ArrowQueue leaves you where you are (wait list kept)");
        }
        catch(Exception e){seatOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_SEAT_FAILED: off for this session; ArrowQueue seating unchanged. "+e.Message);}
    }
    // Lateralus 20 Dec 2026 (thread Lateralus UI, "go with A"): the lobby made from the Play tab's Player vs. AI card starts out of the Mod
    // Lobbies list (a solo game by default; the host ticks the box for co-op). ModLobbiesPage.Create sets or clears the mark at every create
    // click, so a lobby made with the page's own buttons starts listed. The mark holds for 10 minutes (time to pick a map). It replaces the
    // 3 Dec mark on the Skirmish click: Skirmish makes no online lobby any more (LocalSkirmish.cs).
    static float unlistedAt=-1000f;
    internal static void NextLobbyUnlisted(bool on){unlistedAt=on?Time.unscaledTime:-1000f;}
    static void ForcePrivate(ref bool isPrivateLobby){if(!isPrivateLobby){isPrivateLobby=true;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: lobby created private (mod lobbies stay out of the game's own list)");}}
    static void HidePrivate(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbySettings __instance)
    {
        try
        {
            var go=__instance?._privateLobbyButton?.gameObject;if(go==null)return;
            var g=go.GetComponent<CanvasGroup>()??go.AddComponent<CanvasGroup>();
            g.alpha=0;g.interactable=false;g.blocksRaycasts=false;
            privateButton=go.GetComponent<RectTransform>();
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST: Private button not hidden: "+e.Message);}
    }
    static long LobbyId()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var lobby,false);
        return lobby?.LobbyId??0;
    }
    // Our box: host of a scenario lobby only, in the hidden Private button's place on the lobby screen.
    // Menu overhaul phase 3 (Lateralus 2 Dec 2026 16:5x): uGUI made beside the game's Private button (same parent, same rect) instead of an
    // IMGUI box drawn on top, so it moves, fades and hides with the lobby screen by itself (Lateralus 29 Nov: "it should just disappear" off
    // the lobby screen). Same look: dark strip, white-framed box, green checkmark when on; the whole strip toggles it.
    internal static RectTransform ShownBox=>FaUi.Alive(boxRt)&&boxRt.gameObject.activeInHierarchy?boxRt:null;   // LobbyFrame puts the flag rows under it
    // where the flag rows' and the ready panel's column goes on under the boxes (canvas units from the top): DeepSeekLobby and LobbyOptionsBox stand there
    internal static float ColumnTop=>ShownBox!=null?602f+24f+BoxesH:602f;
    const float BoxH=34,BoxGap=4,BoxesH=2*BoxH+BoxGap,BoxW=320;   // as wide as the map card
    static RectTransform boxRt;static UnityEngine.UI.Image tick,friendTick,friendFrame;static Il2CppTMPro.TextMeshProUGUI boxLabel,friendLabel;static string boxLang;
    public static void Draw()
    {
        try
        {
            bool want=showBox&&!autoOff&&privateButton!=null&&!privateButton.WasCollected;
            if(!want){if(FaUi.Alive(boxRt)&&boxRt.gameObject.activeSelf)boxRt.gameObject.SetActive(false);return;}
            if(!FaUi.Alive(boxRt)||boxRt.parent!=privateButton.parent)Make();
            if(!boxRt.gameObject.activeSelf)boxRt.gameObject.SetActive(true);
            if(tick.enabled==hidden)tick.enabled=!hidden;
            // grey and ticked while the lobby is in the list: then everybody can come in
            bool friends=!hidden||!friendsOff;if(friendTick.enabled!=friends)friendTick.enabled=friends;
            var fc=hidden?Color.white:new Color(1,1,1,0.35f);if(friendLabel.color!=fc){friendLabel.color=friendFrame.color=fc;friendTick.color=hidden?TickGreen:new Color(0.6f,0.65f,0.62f,0.6f);}
            string lang=Zh()?"zh":"en";if(lang!=boxLang){boxLang=lang;boxLabel.text=Zh()?"在大厅列表中显示":"Show in lobby list";friendLabel.text=Zh()?"允许好友通过 Steam 加入":"Allow friends to join off Steam";}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST box: "+e.Message);}
    }
    static void Make()
    {
        if(FaUi.Alive(boxRt))UnityEngine.Object.Destroy(boxRt.gameObject);
        var go=new GameObject("FA_ShowInModLobbies");boxRt=go.AddComponent<RectTransform>();boxRt.SetParent(privateButton.parent,false);
        boxRt.anchorMin=privateButton.anchorMin;boxRt.anchorMax=privateButton.anchorMax;boxRt.pivot=new Vector2(0,1);
        var pr=privateButton.rect;boxRt.anchoredPosition=privateButton.anchoredPosition+new Vector2(-privateButton.pivot.x*pr.width,(1-privateButton.pivot.y)*pr.height);
        boxRt.sizeDelta=new Vector2(BoxW,BoxesH);
        // Lateralus 2 Dec 18:1x ("doesn't respond to mouse clicks at all"): ArrowQueue puts the country picker (Lobby Forces) in this same
        // panel after the Private button, so a later sibling covered the box. It is now the last sibling (drawn and hit-tested on top) and
        // ignored by the panel's layout.
        boxRt.SetAsLastSibling();go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout=true;
        FaUi.Cur=boxRt;
        (UnityEngine.UI.Image frame,UnityEngine.UI.Image tick,Il2CppTMPro.TextMeshProUGUI label) Row(float y,Action click,string log)
        {
            const float bs=22;var bg=FaUi.Img(0,y,BoxW,BoxH,new Color(0,0,0,0.6f),true);
            var f=FaUi.Img(8,y+(BoxH-bs)/2,bs,bs,Color.white);f.sprite=FaUi.Tick(false);var t=FaUi.Img(8,y+(BoxH-bs)/2,bs,bs,TickGreen);t.sprite=FaUi.Tick(true);
            var l=FaUi.Txt(38,y,BoxW-44,BoxH,"",17,Color.white);l.fontSizeMax=17;l.fontSizeMin=10;l.enableAutoSizing=true;
            FaUi.Click(0,y,BoxW,BoxH,click,bg,log);return (f,t,l);
        }
        (_,tick,boxLabel)=Row(0,()=>{hidden=!hidden;nextAuto=0;tick.enabled=!hidden;nextSteam=0;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: Show in lobby list "+(hidden?"off":"on"));},"lobby list box");
        (friendFrame,friendTick,friendLabel)=Row(BoxH+BoxGap,()=>{if(!hidden)return;friendsOff=!friendsOff;nextSteam=0;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: Allow friends to join off Steam "+(friendsOff?"off":"on"));},"steam friends box");
        boxLang=null;
        MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_LIST box made beside '{privateButton.name}' ({pr.width:0}x{pr.height:0})");
    }
    static readonly Color TickGreen=new(0.27f,0.9f,0.35f);

    // "Allow friends to join off Steam" (Lateralus 31 Dec 2026, thread Lateralus2: "greyed out unless the "show in lobby list" is turned OFF. It should be turned on by default as well, even in private lobbies").
    // The game offers "Join Game" in Steam to the friends of everybody in the lobby (GameMarketService.AllowConnectToLobby when a player enters: Steam rich presence "connect"). When the host turns it off, the host's game and,
    // through the hub (PrivateLobby), the guests' games take it away; on again, they put it back with the game's own call. Steam invites, INVITE TO LOBBY and the link are not touched: those are sent on purpose.
    // The guests also keep what both boxes are: when the host leaves, the next host's lobby stays private (before, his box started ticked and put it in the list).
    // No hook. The first error turns it off for the session: Steam's Join Game then stays as the game sets it.
    static bool friendsOff,steamOff,steamClosed,told,guestHidden,guestOff;static long steamLobby;static float nextLook,nextSteam,nextClear;static volatile string steamAnswer;static int steamSaid;static MethodInfo mPresence;
    internal static void SteamTick(float now)
    {
        if(steamOff||now<nextLook)return;nextLook=now+0.2f;
        try
        {
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var l,false);long id=l?.LobbyId??0;
            if(id!=steamLobby){steamLobby=id;steamClosed=told=guestHidden=guestOff=false;steamAnswer=null;nextSteam=now+1f;}
            if(id==0||RankedMenu.InRankedLobby)return;   // a ranked lobby has its own door (RankedDoor.cs)
            bool want=steamClosed;
            if(l.IsHost)
            {
                if(guestHidden){guestHidden=false;boxLobby=id;hidden=true;friendsOff=guestOff;nextSteam=now;MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: you are the host now, the lobby stays private");}
                bool mine=id==boxLobby&&hidden;want=mine&&friendsOff;steamAnswer=null;
                if(now>=nextSteam&&(mine||told)){nextSteam=now+10f;told=mine;RankedMenu.HubCall("PrivateLobby",_=>{},new Dictionary<string,object>{["lobby"]=id.ToString(),["hidden"]=mine,["closed"]=want});}
            }
            else
            {
                if(steamAnswer is string a){steamAnswer=null;using var d=System.Text.Json.JsonDocument.Parse(a);guestHidden=d.RootElement.GetProperty("hidden").GetBoolean();guestOff=want=d.RootElement.GetProperty("closed").GetBoolean();}
                if(now>=nextSteam){nextSteam=now+5f;RankedMenu.HubCall("PrivateLobby",j=>steamAnswer=j,new Dictionary<string,object>{["lobby"]=id.ToString()});}
            }
            if(want!=steamClosed)
            {
                steamClosed=want;nextClear=0;
                if(steamSaid++<20)MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_STEAM: Steam's Join Game {(want?"off":"on again")} ({(l.IsHost?"host":"guest")}, lobby {id})");
                if(!want&&GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.GameMarketService>(out var market,false)&&market!=null&&market.IsActive)market.AllowConnectToLobby(l.GetInviteMessage());
            }
            if(!steamClosed||now<nextClear)return;nextClear=now+5f;
            mPresence??=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Steam"),"SetPresence")??throw new InvalidOperationException("ArrowQueue Steam.SetPresence not found");
            mPresence.Invoke(null,new object[]{"connect",""});
        }
        catch(Exception e){steamOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_STEAM_FAILED: off for this session; Steam's Join Game stays as the game sets it. "+(e.InnerException??e));}
    }
    static bool Zh()
    {
        try{GameServices.TryGetService<Il2CppBrokenArrow.Shared.Ecs.Localization.LocalizationService>(out var loc,false);
            var c=(loc?.CurrentLanguage??"").ToLowerInvariant();return c.StartsWith("zh")||c.Contains("chin");}
        catch{return false;}
    }
    static void NoOffer(float now,object v)
    {
        try{fHad!.SetValue(null,v!=null);fOffer!.SetValue(null,false);fNextOffer!.SetValue(null,float.PositiveInfinity);}catch{}
        if(autoOff||now<nextAuto)return;
        nextAuto=now+1f;
        try
        {
            bool inLobby=B(pInLobby);
            if(!inLobby){listedByUs=false;showBox=false;return;}
            // Lateralus 3 Dec 2026 (thread Lateralus3): "for 1 player PvE lobbies created through skirmish button, the Show in Mod Lobbies
            // checkbox should be unticked by default". Since 20 Dec that lobby comes from the Play tab's Player vs. AI card (NextLobbyUnlisted);
            // every other new lobby starts listed. The host can tick it.
            long id=LobbyId();
            if(id!=boxLobby&&id!=0)
            {
                boxLobby=id;privateButton=null;hidden=Time.unscaledTime-unlistedAt<600f;unlistedAt=-1000f;friendsOff=false;
                if(hidden)MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: a private lobby (PRIVATE button, or the Play tab's PvE card): Show in lobby list starts unticked");
            }
            var probe=new object[]{null};
            // Lateralus 29 Nov 2026: "make sure this tick box doesn't appear in ranked lobbies": a ranked lobby (RankedLobby.cs follows the hub's
            // match) never shows it, whether or not a search is active
            showBox=B(pIsHost)&&!(B(pActive)&&Ranked())&&!RankedMenu.InRankedLobby&&mInvite.Invoke(null,probe) is true&&probe[0]!=null&&(fLobbyType??=AccessTools.Field(probe[0].GetType(),"lobbyType"))?.GetValue(probe[0]) is 2;
            if(showBox&&(privateButton==null||privateButton.WasCollected))
            {
                var ls=LobbyParts.Settings;
                privateButton=ls?._privateLobbyButton?.GetComponent<RectTransform>();
            }
            if(B(pActive))
            {
                // Lateralus 29 Nov 2026 ("when unticking this box, it doesn't remove the lobby from the mod lobbies list"): the listing is
                // asynchronous, so Api.Active was still false right after BeginOpenExisting and listedByUs stayed false; the untick then did
                // nothing. Now any listing of a non-ranked lobby is taken down when the box is off.
                if(PrivateLobby()&&!Ranked()){listedByUs=false;mStop.Invoke(null,new object[]{true,false});MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: "+(hidden?"box unticked":"DeepSeek lobby fills up or starts")+", lobby taken out of the Mod Lobbies list");}
                else listedByUs=true;
                return;
            }
            listedByUs=false;
            if(!B(pIsHost)||B(pWatching)||PrivateLobby())return;
            var a=new object[]{null};
            if(mInvite.Invoke(null,a) is not true||a[0]==null)return;
            fLobbyType??=AccessTools.Field(a[0].GetType(),"lobbyType");
            if(fLobbyType?.GetValue(a[0]) is not int lt||lt!=2)return;
            var w=new object[]{null};if(mAllowed.Invoke(null,w) is not true)return;
            if(mPaused.Invoke(null,null) is int p&&p>0)return;
            mOpen.Invoke(null,new object[]{now,false});
            listedByUs=B(pActive);
            if(listedByUs)MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_LIST: your lobby is in the Mod Lobbies list (untick Private to keep it listed; tick it to hide)");
        }
        catch(Exception e){autoOff=true;MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_LIST_FAILED: off for this session; use OPEN TO THE SEARCH is gone, so lobbies are not listed. "+(e.InnerException??e).Message);}
    }
    // A listed non-ranked lobby: no search card, bar or search message (Ui.Pump hides the bar and message when Pump returns true).
    static void PumpAfter(ref bool __result)
    {
        if(autoOff)return;
        try
        {
            // Lateralus 2 Dec 19:1x: "this 'NOT IN THE SEARCH' popup is leftover from when we still had ArrowQueue's lobby search function ...
            // just get rid of it". The card was hidden only while the lobby was listed (Api.Active), so unticking the box showed it again. Now it
            // is hidden in every lobby except a ranked one (ranked search or RankedLobby) and while a lobby map is downloading.
            if(RankedMenu.InRankedLobby||(B(pActive)&&Ranked())||fMapText?.GetValue(null) is string)return;
            if(fCard.GetValue(null) is GameObject c&&c!=null&&c.activeSelf)c.SetActive(false);
            __result=true;
        }
        catch{}
    }
    public static void Install(HarmonyLib.Harmony h)
    {
        var page=AccessTools.TypeByName("ArrowQueue.ModPage");
        var build=page==null?null:AccessTools.Method(page,"Build");var fill=page==null?null:AccessTools.Method(page,"FillPeople");
        fRows=page==null?null:AccessTools.Field(page,"_rows");fHint=page==null?null:AccessTools.Field(page,"_hint");
        mText=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Text"),"T");
        if(build==null||fill==null){MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue ModPage.Build/FillPeople not found; the group and search stay");return;}
        h.Patch(build,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterBuild)));
        h.Patch(fill,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(AfterPeople)));
        // Lateralus 28 Nov 2026 16:2x ("this whole search system for mod lobbies is completely pointless") and 16:3x ("I want mod lobbies to just
        // always [be] in the mod lobby list by default, unless the player ticks off the 'private' checkbox in the lobby"). ArrowQueue lists a game
        // lobby in the Mod Lobbies list only after its host presses OPEN TO THE SEARCH on its LobbyCard (Flow.BeginOpenExisting -> hub
        // OpenExistingLobby). Now the host's scenario lobby is opened to the list by itself, once a second. The game's own Private box can't decide
        // it: mod lobbies are created Private so they stay out of the game's list (Lateralus 16:3x "the mod lobbies tick off the private lobby by
        // default ... I think we need our own separate checkbox"). So the host gets our own box, "Show in Mod Lobbies", on by default for each new
        // lobby, drawn under the game's Private button; unticking it takes the lobby out of the list (Api.Stop), ticking puts it back.
        // The card's offer stays off (_offer), and for a listed non-ranked lobby the card, the search bar and the search messages stay hidden
        // (Pump result true); a ranked search (Signal._mode r1v1 / rteam) and the lobby map download keep them.
        var card=AccessTools.TypeByName("ArrowQueue.LobbyCard");var pump=card==null?null:AccessTools.Method(card,"Pump");
        fOffer=card==null?null:AccessTools.Field(card,"_offer");fNextOffer=card==null?null:AccessTools.Field(card,"_nextOffer");fHad=card==null?null:AccessTools.Field(card,"_hadSearch");
        if(pump==null||fOffer==null||fNextOffer==null||fHad==null)MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: ArrowQueue LobbyCard.Pump/_offer not found; the lobby still offers OPEN TO THE SEARCH");
        else
        {
            h.Patch(pump,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(NoOffer)),postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(PumpAfter)));
            T(out var api,"ArrowQueue.Api");T(out var flow,"ArrowQueue.Flow");T(out var game,"ArrowQueue.Game");T(out var sig,"ArrowQueue.Signal");T(out var md,"ArrowQueue.MapDownload");
            pActive=AccessTools.PropertyGetter(api,"Active");mStop=AccessTools.Method(api,"Stop");pWatching=AccessTools.PropertyGetter(flow,"Watching");
            mOpen=AccessTools.Method(flow,"BeginOpenExisting");pInLobby=AccessTools.PropertyGetter(game,"InLobby");pIsHost=AccessTools.PropertyGetter(game,"IsHost");
            mInvite=AccessTools.Method(game,"TryGetInvite");mAllowed=AccessTools.Method(game,"ScenarioAllowed");mPaused=AccessTools.Method(sig,"OpenPausedFor");
            fMode=AccessTools.Field(sig,"_mode");fMapText=AccessTools.Field(md,"Text");fCard=AccessTools.Field(card,"_card");
            autoOff=new object[]{pActive,mStop,pWatching,mOpen,pInLobby,pIsHost,mInvite,mAllowed,mPaused,fMode,fCard}.Any(x=>x==null);
            // Lateralus 28 Nov 2026 16:3x ("can we hide the vanilla private checkbox, since there is no legitimate reason to uncheck it in our mods?"):
            // a public modded lobby would show in the game's own lobby list to unmodded players. The game's Private button in the lobby settings is
            // made invisible and unclickable (it keeps its place, and our box is drawn there), and every lobby is created private.
            h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbySettings),"Init"),postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(HidePrivate)));
            h.Patch(AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyLauncher),"CreateLobby"),prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(ForcePrivate)));
            if(autoOff)MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBY_LIST: an ArrowQueue member was not found; lobbies are not listed by themselves");
            // Lateralus 3 Dec 2026 21:2x (screenshot: ArrowQueue's PICK THE MAP "No open lobby - you host a new 5x5 lobby" over his own lobby):
            // that is ArrowQueue's matchmaking search, which only Flow.Begin starts. FA hid its FIND button, but ArrowQueue still restarts a search
            // by itself 1.5 s after a lobby it was in closes while the player is not in a game lobby (Flow.Closed: "The host left - searching
            // again"), and the hub then makes this player the host of a new 5v5 lobby. Flow.Begin without a lobby id is now let through only for
            // ranked (r1v1 / rteam, the Ranked page's search); joining a listed lobby (Begin with its lobby id) and the ranked search are unchanged.
            var begin=AccessTools.Method(flow,"Begin");T(out var aqMod,"ArrowQueue.Mod");pAqMode=aqMod==null?null:AccessTools.PropertyGetter(aqMod,"Mode");
            if(begin!=null)h.Patch(begin,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(NoAutoSearch)));
            else MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST: ArrowQueue Flow.Begin not found; ArrowQueue may still restart a search by itself");
            // Lateralus 17 Dec 2026 (dev.6): "after making a new lobby when I move to the wait list it swaps me back to the game slot after a few
            // seconds... only the first time". Listing the lobby (BeginOpenExisting, above, a few seconds after it is made) starts ArrowQueue's
            // 90 s seating (Flow.StartSeating -> Game.Seat every 1.5 s). Game.Seat leaves a player in the wait list only if they chose it AFTER
            // the seating started (leaveList = ChoseListAt >= _seatSince), so a host who moved there first was put back in a slot. The host of
            // a non-ranked lobby is already in it: their wait-list choice is kept (leaveList forced on). Ranked seating is unchanged.
            var seat=AccessTools.Method(game,"Seat",new[]{typeof(int),typeof(bool),typeof(bool),typeof(string).MakeByRefType()});
            if(seat!=null){h.Patch(seat,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(KeepHostList)));MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_SEAT installed: prefix on ArrowQueue.Game.Seat (runs only while ArrowQueue seats this player, 90 s after a listing); a non-ranked host keeps their wait-list choice");}
            else MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_SEAT: ArrowQueue Game.Seat not found; a host who moves to the wait list right after making a lobby can be moved back");
            // Lateralus 20 Dec 2026 (thread Lateralus UI, on the home screen's Mod server card: "we don't use the lobby search anymore ... maybe
            // this should show how many people are searching ranked instead?"; then "A"). The card's "Searching: N" is the game's own label with
            // the number of players our lobby server holds as "searching", and the server sets that state only for the ranked queues (1v1 and
            // team; Ranked.Enqueue). So the number is already right and only the label changes: "Searching ranked: N".
            T(out var status,"ArrowQueue.ModStatus");var statusFill=status==null?null:AccessTools.Method(status,"Fill");fSearchText=status==null?null:AccessTools.Field(status,"_search");
            if(statusFill!=null&&fSearchText!=null){h.Patch(statusFill,postfix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(RankedLabel)));MelonLogger.Msg("FREEDOM_ARROW_MOD_SERVER_CARD installed: postfix on ArrowQueue.ModStatus.Fill (home screen card refresh); 'Searching' reads 'Searching ranked'");}
            else MelonLogger.Warning("FREEDOM_ARROW_MOD_SERVER_CARD: ArrowQueue ModStatus.Fill/_search not found; the card keeps the label 'Searching'");
            // Lateralus 9 Dec 2026 14:5x ("the 'pick the map screen' when creating lobby is still showing up sometimes, is that screen even necessary
            // anymore? Come up with a proper fix"): PICK THE MAP is ArrowQueue's Flow.Host -> PickMap -> Panels.ShowMaps, shown when the hub answers a
            // non-ranked FindMatch with "no open lobby, you host a new one". Flow.Begin is not the only way to a FindMatch: Signal.Resync searches
            // again by itself after a hub reconnect ("our search was gone after the reconnect - in the queue again"), and older FA builds still
            // re-search on Flow.Closed. Mod lobbies have no search and ranked gets its map from the hub (RankedMenu.PickMap), so the screen is not
            // needed outside ranked: a non-ranked "host" view now stops the search (the hub drops the lobby it made) and nothing is shown. The hub
            // itself refuses a non-ranked FindMatch from the same change on (mod/matchmaking-server/hub, FindMatch).
            var host=AccessTools.Method(flow,"Host");pViewMode=null;
            if(host!=null)h.Patch(host,prefix:new HarmonyMethod(typeof(ModLobbyNoGroup),nameof(NoMatchHost)));
            else MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST: ArrowQueue Flow.Host not found; a non-ranked search can still show PICK THE MAP");
        }
        MelonLogger.Msg("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP installed: Mod Lobbies page without group and search, no OPEN TO THE SEARCH card in lobbies (Ranked keeps them)");
    }
    static MethodInfo pAqMode;
    static PropertyInfo pViewMode,pViewLobby;static int hostRefused;
    static bool NoMatchHost(object v)
    {
        try
        {
            pViewMode??=v.GetType().GetProperty("mode");pViewLobby??=v.GetType().GetProperty("lobbyId");
            var m=pViewMode?.GetValue(v) as string??"";
            if(m.StartsWith("r",StringComparison.Ordinal))return true;   // ranked: RankedMenu.PickMap loads the hub's map
            mStop?.Invoke(null,new object[]{true,false});
            if(hostRefused++<20)MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_LIST: hub made this player host of a new {m} search lobby {pViewLobby?.GetValue(v)}; search stopped, PICK THE MAP not shown (mod lobbies have no search)");
            return false;
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_LIST: Flow.Host check failed, ArrowQueue goes on: "+e.Message);return true;}
    }
    static bool NoAutoSearch(string lobbyId,string mode)
    {
        try
        {
            if(!string.IsNullOrEmpty(lobbyId))return true;   // joining a listed lobby
            var m=mode??(pAqMode?.Invoke(null,null) as string)??"";
            if(m.StartsWith("r",StringComparison.Ordinal))return true;   // ranked search
            MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_LIST: ArrowQueue search ({m}) not started; mod lobbies have no search (an automatic re-search after a lobby closed)");
            return false;
        }
        catch{return true;}
    }
    static readonly string[] Hide={"FormatHead","Action","Status","GroupHead","Leave","GroupHint"};
    static void AfterBuild(Transform body)
    {
        try
        {
            var left=body==null?null:body.Find("Left");if(left==null){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP: no Left column");return;}
            var holder=new GameObject("FA hidden group and search");holder.SetActive(false);holder.transform.SetParent(left,false);
            var move=new List<Transform>();
            for(int i=0;i<left.childCount;i++){var c=left.GetChild(i);var n=c.name;if(Array.IndexOf(Hide,n)>=0||n.StartsWith("Mode_")||n.StartsWith("Member"))move.Add(c);}
            foreach(var c in move)c.SetParent(holder.transform,false);
            // Create goes where FORMAT was; ONLINE WITH THE MOD follows it (the same 60/20/24 spacing as before)
            Y(left,"Create",70f);Y(left,"ModHead",130f);Y(left,"ModCount",150f);Y(left,"ModSub",154f);
            if(!logged){logged=true;MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBY_NO_GROUP page built: {move.Count} group/search parts hidden");}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP build: "+e.Message);}
    }
    static void Y(Transform parent,string name,float y)
    {
        var t=parent.Find(name);var rt=t==null?null:t.GetComponent<RectTransform>();
        if(rt!=null)rt.anchoredPosition=new Vector2(rt.anchoredPosition.x,-y);
    }
    static void AfterPeople()
    {
        try
        {
            if(fRows?.GetValue(null) is Transform rows)
                foreach(var t in rows.GetComponentsInChildren<Transform>(true))if(t.name=="Invite"||t.name=="Kick")t.gameObject.SetActive(false);
            if(fHint?.GetValue(null) is Il2CppTMPro.TextMeshProUGUI hint)
                hint.text=mText?.Invoke(null,new object[]{"Игроки в сети с модом. Серые — другая сборка.","Players online with the mod. Grey: another build."}) as string??"Players online with the mod. Grey: another build.";
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBY_NO_GROUP people: "+e.Message);}
    }
}

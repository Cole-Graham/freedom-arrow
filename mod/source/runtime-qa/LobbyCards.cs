using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Messages.Clients;
using Il2CppTMPro;
using MelonLoader;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
namespace FreedomArrow;
// Mod lobby player cards, proposal A v3 (Lateralus 29 Nov 2026, thread 1568104480459722894: "I like proposal A, but do not change the height
// of the deck selection dropdowns", "just put their ELO for their top rank, next to the first pill", "just make it like vanilla (its just the
// checkmark and it switches between grey and green)", "queue all of this up").
// The game's own card is restyled, nothing is replaced: the 'Player Slot' prefab (312 x 64 design units on the 1920 x 1080 canvas; the deck
// dropdown hangs 4 units under the card, 32 tall) becomes 495 x 105. Its own parts are moved and resized: avatar + frame (_avatar/_frame)
// to 105, texture (_patch) and icon (_patchIcon) behind the whole text area, name (_playerName) bold 21 on the top line (ArrowQueue's build
// code tag follows it), flag (_country) and specs (_spec1/_spec2) top right, level (_playerLevel) grey under the flag, epaulet
// (_epaulet/_epauletLevel) + rank name (_playerRankName) bold on the middle line, the game's ready tick (_readyIndicator with _readyButton)
// at the bottom right. The vanilla Elo text (_playerRating) is hidden; the numbers are ours:
// - middle line: the player's highest rank of BA / FA 1v1 / FA Team, one pill saying which, and that Elo ("Colonel [FA Team] 1702");
//   an FA rank shows the FA epaulet in the player's own vanilla epaulet set (sprite swapped on _epaulet, level pip hidden);
// - bottom line: the other two ratings, each with its pill.
// - team header: the three team averages inside the banner, on a strip under the title (ArrowQueue's own "avg Elo" label is hidden).
// Ratings: FA 1v1 / Team leaderboards from the FA lobby server (GetRankedLeaderboard, every 60 s in a lobby; no rating = "–"); vanilla Elo
// and Steam ids from ArrowQueue (Game.RatingOfClient / SteamIdOfClient / LobbyClients). The deck dropdown keeps its native height and
// stretches with the card. The wait list uses the same prefab but keeps the vanilla look (its panel is 360 units wide).
// Everything runs from a menu tick (every 0.5 s in a lobby), never from a Harmony patch on a lobby Init (LobbyFlags.cs: such a postfix
// left every new lobby on the loading screen). The lobby layout itself (columns, empty slots, compact faction rows with multi-select,
// Lateralus 30 Nov 2026, thread 1577130538488176651) is in LobbyLayout(), run every pass; it logs what it changes once per lobby.
static partial class RankedMenu
{
    // design units = the game's 1920 x 1080 canvas (his 2557 px screenshot = 1.332 x)
    // SlotGap 40 -> 66 (Lateralus 17 Dec 2026, proposal E: the height freed by the version line, the shorter banner and LEAVE LOBBY at the
    // bottom goes between the slots): the deck dropdown (32, flush under the card) + 34 before the next slot, so cards sit 171 apart.
    const float CardW=495f,CardH=105f,CardAv=105f;
    // ranked lobbies: 56 (dev.4 fix, Lateralus 17 Dec: the ranked status panel stays top centre, so the columns start lower there)
    static float SlotGap=>InRankedLobby?56f:66f;
    // (Lateralus 30 Nov 19:5x: "there is empty space above the deck dropdown, it should be below the deck dropdown"; 8, not more, so a
    // fifth player's dropdown still ends above LEAVE LOBBY)
    static readonly Color Gold=new(0.839f,0.675f,0.227f),GoldText=new(0.149f,0.118f,0.031f),PillRed=new(0.839f,0.204f,0.188f),CardGrey=new(0.66f,0.67f,0.66f),PillGrey=new(0.176f,0.184f,0.188f),ColBg=new(0.15f,0.13f,0.07f,1f),ArtTint=new(0.62f,0.62f,0.62f,0.4f);
    // Card 3 (Lateralus 17 Dec 2026, thread Lateralus UI: "Card 3 design is the best by far", "remove the level pip textures", "highest rank text and
    // highest rank pill was always the gold color", "center the text in the pills vertically", ready tick "on the end of the elo pill row", "queue it").
    // Mock-up work/lobby-redesign-1217/card_3d.png. Card units, 495 x 105: avatar 0..105 | rank column 105..185 (epaulet, top rating, its source)
    // | main 197..: name, rank name + level, then the BA / FA 1v1 / FA Team pill row (fixed order, the highest gold) and the ready tick at the end.
    const float ColX=CardAv,ColW=80f,MainX=CardAv+ColW+12f;
    sealed class Pill{public RectTransform Rt;public Image Bg;public TextMeshProUGUI Label;public string Kind="";}
    sealed class CardUi{public RectTransform Root;public Pill Src,P2,P3;public TextMeshProUGUI SrcElo,E2,E3,ColElo,ColSrc;public Image Col;public Sprite OurEp;public bool Obs;public bool? InSlot;public Sprite VanillaEp;public string VanillaRank;public bool EpSwapped;public string State="";}
    sealed class HeadUi{public RectTransform Rt;public Image Bg;public TextMeshProUGUI Avg;public Pill[] Pills;public TextMeshProUGUI[] Nums;public string State="";}
    static readonly Dictionary<IntPtr,CardUi> cards=new();
    static readonly Dictionary<IntPtr,HeadUi> heads=new();
    static readonly Dictionary<string,double> fa1=new(),faT=new();static readonly Dictionary<string,int> lv1=new(),lvT=new();static string parsed1="",parsedT="";
    static float nextBoardsAsk=-100f,nextCardsPass,nextOwnLobbyCheck;static bool ownInLobby;
    static MethodInfo mLobbyClients,mSteamOfClient,mRatingOfClient;
    static bool cardsBroken;static readonly List<TeamPanelPlayerInfo> cardList=new();static bool cardFrame,frameHooked,frameHookTried;static TeamWaitPanel waitPanel;/* per-frame pass: no child scans (build tag) or deck checks */static Sprite pillSprite;static int styleLogs;

    public static void CardsInstall(HarmonyLib.Harmony h)
    {
        fPollScenario=AccessTools.Field(AccessTools.TypeByName("ArrowQueue.Api"),"PollScenario");
        if(fPollScenario==null)MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS: ArrowQueue Api.PollScenario not found; Mod Lobbies keeps the first map of a lobby");
        // kick / ban / mute stacked beside the card (see SideButton): ArrowQueue and TeamVoice place their buttons themselves, so ours runs
        // after their own placement step
        foreach(var (type,what) in new[]{("ArrowQueue.LobbyBans","ban"),("TeamVoice.LobbyMute","mute")})
        {
            var m=AccessTools.TypeByName(type)==null?null:AccessTools.Method(AccessTools.TypeByName(type),"Place");
            if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_LOBBY_CARDS: {type}.Place not found; the {what} button stays where its mod puts it");continue;}
            h.Patch(m,postfix:new HarmonyMethod(typeof(RankedMenu),what=="ban"?nameof(AfterBanPlace):nameof(AfterMutePlace)));
        }
        // deck list filter for several allowed countries (see ScenarioDecks)
        h.Patch(AccessTools.Method(typeof(TeamPanelPlayerInfo),nameof(TeamPanelPlayerInfo.FillDeckDropdown)),prefix:new HarmonyMethod(typeof(RankedMenu),nameof(FillStart)),postfix:new HarmonyMethod(typeof(RankedMenu),nameof(FillEnd)));
        int n=0;foreach(var m in typeof(Il2CppBrokenArrow.Client.Ecs.Decks.DeckService).GetMethods(BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic))
            if(m.Name=="GetAvailableDecksForScenario"&&m.ReturnType==typeof(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<IDeckDataModel>)){h.Patch(m,postfix:new HarmonyMethod(typeof(RankedMenu),nameof(ScenarioDecks)));n++;}
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES deck filter installed ({n} scenario deck list method(s))");
        mLobbyClients=AccessTools.Method(tGame,"LobbyClients");mSteamOfClient=AccessTools.Method(tGame,"SteamIdOfClient");mRatingOfClient=AccessTools.Method(tGame,"RatingOfClient");
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_CARDS installed: lobby clients {mLobbyClients!=null}, steam ids {mSteamOfClient!=null}, vanilla Elo {mRatingOfClient!=null}");
    }
    internal static string SteamOf(ClientInfo c){try{var id=(ulong)mSteamOfClient.Invoke(null,new object[]{c.Id});return id==0?"":id.ToString(CultureInfo.InvariantCulture);}catch{return "";}}
    static double BaOf(ClientInfo c){try{return (float)mRatingOfClient.Invoke(null,new object[]{c.Id});}catch{return 0;}}
    static double? FaOf(Dictionary<string,double> d,string steam)=>steam.Length>0&&d.TryGetValue(steam,out var r)?r:null;
    static string Num(double? v)=>v is double d&&d>0?d.ToString("0",CultureInfo.InvariantCulture):"–";
    static double? AvgOf(IEnumerable<double?> v){var l=v.Where(x=>x is double d&&d>0).Select(x=>x!.Value).ToList();return l.Count==0?null:l.Average();}

    static void ParseBoards()
    {
        // the hub's own level per row (place included, so the top 3 at 2170+ get ranks 19 / 20; Lateralus 11 Dec 2026 "queue it")
        void One(string json,ref string last,Dictionary<string,double> d,Dictionary<string,int> lv)
        {
            if(json.Length==0||json==last)return;last=json;d.Clear();lv.Clear();
            try{foreach(var r in JsonDocument.Parse(json).RootElement.GetProperty("rows").EnumerateArray())
                {var id=r.GetProperty("steamId").GetString()??"";d[id]=r.GetProperty("rating").GetDouble();if(r.TryGetProperty("level",out var l)&&l.TryGetInt32(out var n))lv[id]=n;}}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS leaderboard: "+e.Message);}
        }
        One(board1,ref parsed1,fa1,lv1);One(boardT,ref parsedT,faT,lvT);
    }

    // from RankedMenu.Tick, every frame
    static void CardsTick(float now)
    {
        if(cardsBroken||mLobbyClients==null)return;
        bool inLobby=false;try{inLobby=pInLobby.GetValue(null) is true;}catch{}
        // also our own lookup: on BA 27034064 ArrowQueue's InLobby depends on the same service lookup (GameServices); either one is enough
        if(!inLobby&&now>=nextOwnLobbyCheck){nextOwnLobbyCheck=now+1f;try{var l=LobbyService();ownInLobby=l!=null&&l.LobbyId!=0;}catch{ownInLobby=false;}}
        inLobby|=ownInLobby;
        if(!inLobby){RestoreFrame();cardList.Clear();waitPanel=null;if(cards.Count>0||heads.Count>0){cards.Clear();heads.Clear();}layoutSaid.Clear();filterSaid=false;pendingCheck=null;return;}
        HookFrame();
        if(now>=nextBoardsAsk){nextBoardsAsk=now+60f;AskBoards();}
        ParseBoards();
        // every frame: the cards found by the last pass are restyled again, so the game's own parts (level pip, Elo text, "lvl", its epaulet)
        // that it puts back when a player takes or changes a slot are gone the same frame (dev.4, Lateralus 17 Dec: "removed elements ...
        // appear for half a second before they are removed"). The game fills a card asynchronously (SetPlayerInfo is a UniTask), so a hook
        // on Init would run before the fill; a per-frame check on the few cards in the lobby is cheap.
        if(!frameHooked)FrameCards();   // fallback when the canvas event could not be joined (HookFrame)
        if(now<nextCardsPass)return;nextCardsPass=now+0.25f;
        try
        {
            var roster=new List<(TeamSide side,string steam,double ba)>();
            if(mLobbyClients.Invoke(null,null) is System.Collections.IEnumerable list)
                foreach(var o in list)
                    if(o is ClientInfo c&&!c.IsBot&&(c.TeamSide==TeamSide.Alpha||c.TeamSide==TeamSide.Bravo))roster.Add((c.TeamSide,SteamOf(c),BaOf(c)));
            // dev.5 fix (Lateralus 17 Dec: "switching slots still shows the vanilla card elements for a brief moment"): FindObjectsOfType skips
            // inactive objects, so the card of the slot a player moves into (inactive until then) waited for the next 0.25 s pass. The list now
            // takes every slot's card, active or not, and the wait list's cards; the per-frame pass picks a card up the frame it turns on.
            cardList.Clear();
            foreach(var sv in UnityEngine.Object.FindObjectsOfType<LobbySlotView>()){var pi=sv?._playerInfo;if(pi!=null&&!pi.WasCollected&&!cardList.Contains(pi))cardList.Add(pi);}
            foreach(var p in UnityEngine.Object.FindObjectsOfType<TeamPanelPlayerInfo>())if(!cardList.Contains(p))cardList.Add(p);
            waitPanel??=UnityEngine.Object.FindObjectOfType<TeamWaitPanel>();
            foreach(var p in cardList)Card(p);
            var tv=UnityEngine.Object.FindObjectOfType<TeamPanelView>();
            if(tv!=null){Header(tv._team1Identifier,roster);Header(tv._team2Identifier,roster);LobbyLayout(tv);}
            else RestoreFrame();   // dev.5 (Lateralus 17 Dec): in a lobby but on another menu, the shared READY panel goes back to the top middle
            ForcesCheck();
            SyncListedMap(now);
        }
        catch(Exception e){cardsBroken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_CARDS_FAILED: the lobby keeps the vanilla cards from now on. "+e.Message+"\n"+e.StackTrace);}
    }

    // Per-frame restyle, run from Canvas.preWillRenderCanvases: after every Update / LateUpdate and the UniTask continuations that fill a card,
    // before the canvases are laid out and drawn, so a part the game puts back is gone in the same frame (dev.5: "is there a more direct fix").
    static void HookFrame()
    {
        if(frameHookTried)return;frameHookTried=true;
        try
        {
            Canvas.add_preWillRenderCanvases(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Canvas.WillRenderCanvases>(new Action(FrameCards)));
            frameHooked=true;MelonLogger.Msg("FREEDOM_ARROW_LOBBY_CARDS per-frame restyle on Canvas.preWillRenderCanvases (no game method patched)");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS canvas event not joined, restyling in Update instead: "+e.Message);}
    }
    static void FrameCards()
    {
        if(cardsBroken||cardList.Count==0)return;
        try
        {
            if(waitPanel!=null&&!waitPanel.WasCollected)
                foreach(var kv in waitPanel._players){var wp=kv.Value;if(wp!=null&&!wp.WasCollected&&!cardList.Contains(wp))cardList.Add(wp);}
            for(int i=cardList.Count-1;i>=0;i--)
            {
                var cp=cardList[i];if(cp==null||cp.WasCollected){cardList.RemoveAt(i);continue;}
                if(cp.gameObject.activeInHierarchy){cardFrame=true;try{Card(cp);}finally{cardFrame=false;}}
            }
        }
        catch(Exception e){cardsBroken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_CARDS_FAILED (frame): the lobby keeps the vanilla cards from now on. "+e.Message);}
    }

    // ---------- one card ----------
    static void Card(TeamPanelPlayerInfo p)
    {
        if(p==null||p.WasCollected)return;
        var ci=p._clientInfo;if(ci==null)return;
        var rt=p.GetComponent<RectTransform>();if(rt==null||p._playerName==null)return;
        if(!cards.TryGetValue(p.Pointer,out var c)||c.Root==null||c.Root.WasCollected){c=BuildCard(p,rt);cards[p.Pointer]=c;}
        // wait list / observers: card O1 (ObsStyle). Decided by where the card is, not by the player's team: a slot card is filled while the
        // player's ClientInfo can still say Spectators, so it got the observer style and kept it (dev.6, Lateralus 17 Dec: "when switching
        // from wait list back to game slots, it doesn't add the more detailed information back")
        c.InSlot??=InSlot(p.transform);
        bool obs=!c.InSlot.Value;
        if(c.Obs&&!obs)UnObs(p,c);
        // the game wrote its own epaulet (a new occupant, or a refill after a slot change): that is the vanilla rank now
        try
        {
            var es=p._epaulet?.sprite;
            if(es!=null&&es!=c.OurEp&&es!=c.VanillaEp){c.VanillaEp=es;c.VanillaRank=p._playerRankName?.text;c.EpSwapped=false;c.State="";}
        }
        catch{}
        c.Obs=obs;
        if(obs)ObsStyle(p,rt,c);else Style(p,rt);
        // ratings, ranks and the pill row: every 0.25 s pass, and in the per-frame pass only when the game has just refilled the card (new
        // epaulet -> State cleared), so an FA rank is put back the same frame. The per-frame pass is otherwise layout checks only (Lateralus
        // 17 Dec: "Read the ratings and the level number every 0.25 s, as before, and keep only the layout check every frame")
        if(!cardFrame||c.State.Length==0)Fill(p,c,ci);
        if(!obs&&!cardFrame&&(ci.TeamSide==TeamSide.Alpha||ci.TeamSide==TeamSide.Bravo))DeckGuard(p,ci);
    }
    static bool InSlot(Transform t){for(;t!=null;t=t.parent)if(t.GetComponent<LobbySlotView>()!=null)return true;return false;}
    // a card leaving the observer style: show and resize what ObsStyle hid or shrank, and refill the pill row
    static void UnObs(TeamPanelPlayerInfo p,CardUi c)
    {
        foreach(var g in new Component[]{p._playerLevel,p._spec1,p._spec2})if(g!=null&&!g.gameObject.activeSelf)g.gameObject.SetActive(true);
        if(c.Col!=null){var cr=c.Col.rectTransform;cr.anchoredPosition=new Vector2(ColX,0);cr.sizeDelta=new Vector2(ColW,CardH);}
        if(c.ColElo!=null){c.ColElo.fontSize=22f;Place(c.ColElo.rectTransform,BL,BL,new(0.5f,0.5f),new(ColX+ColW/2f,39),new(ColW,26));}
        if(c.ColSrc!=null){c.ColSrc.fontSize=11f;Place(c.ColSrc.rectTransform,BL,BL,new(0.5f,0.5f),new(ColX+ColW/2f,17),new(ColW,16));}
        c.State="";Say("unobs-"+p.Pointer,"card left the observer style (slot card)");
    }
    static void Place(RectTransform rt,Vector2 amin,Vector2 amax,Vector2 pivot,Vector2 pos,Vector2 size)
    {
        if(rt==null)return;
        if(rt.anchorMin!=amin)rt.anchorMin=amin;if(rt.anchorMax!=amax)rt.anchorMax=amax;if(rt.pivot!=pivot)rt.pivot=pivot;
        if((rt.anchoredPosition-pos).sqrMagnitude>0.01f)rt.anchoredPosition=pos;if((rt.sizeDelta-size).sqrMagnitude>0.01f)rt.sizeDelta=size;
    }
    static readonly Vector2 TL=new(0,1),TR=new(1,1),BL=new(0,0),BR=new(1,0),ML=new(0,0.5f);
    static RectTransform Rt(Component c)=>c==null?null:c.GetComponent<RectTransform>();
    static void Style(TeamPanelPlayerInfo p,RectTransform rt)
    {
        var size=new Vector2(CardW,CardH);
        if((rt.sizeDelta-size).sqrMagnitude>0.01f)rt.sizeDelta=size;
        var slot=rt.parent==null?null:rt.parent.GetComponent<RectTransform>();
        if(slot!=null)
        {
            if((slot.sizeDelta-size).sqrMagnitude>0.01f)slot.sizeDelta=size;
            var le=slot.GetComponent<LayoutElement>();if(le!=null&&(le.preferredHeight!=CardH||le.preferredWidth!=CardW)){le.preferredHeight=CardH;le.preferredWidth=CardW;}
            var vlg=slot.parent==null?null:slot.parent.GetComponent<VerticalLayoutGroup>();
            if(vlg!=null){if(Math.Abs(vlg.spacing-SlotGap)>0.5f){if(styleLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_CARDS team list spacing {vlg.spacing} -> {SlotGap} (childControlHeight {vlg.childControlHeight})");vlg.spacing=SlotGap;}}
            else
            {   // no layout group: the game places slots itself; keep them 141 apart by index
                int i=slot.GetSiblingIndex();var want=new Vector2(slot.anchoredPosition.x,-i*(CardH+SlotGap));
                if((slot.anchoredPosition-want).sqrMagnitude>0.01f){if(styleLogs++<3)MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_CARDS slot {i} at {slot.anchoredPosition} -> {want} (no layout group on {slot.parent?.name})");slot.anchoredPosition=want;}
            }
        }
        // the game's own parts, moved and resized (prefab positions: Avatar 64 at (0,0); Patch (64,0) 184x64; Name (72,-6); Country (248,0)
        // 68x32 top-left; Spec 1/2 bottom-right; Epoulet (72,4) 18x32 + level pip (90,4) 12x32; Rank Name (106,4); Level (106,-28); Rating (152,-28))
        var av=p._avatar==null?null:Rt(p._avatar.transform.parent);Place(av,TL,TL,TL,Vector2.zero,new(CardAv,CardAv));
        // patch art only in the main area (185..495), aspect kept, darkened (dev.4 fix, Lateralus 17 Dec: "card texture starts behind epaulet area
        // ... and wasn't darkened like in the preview ... maintain the aspect ratio")
        var patch=p._patch==null?null:Rt(p._patch.transform.parent);Place(patch,ML,ML,ML,new(ColX+ColW,0),new(CardW-ColX-ColW,CardH));
        foreach(var img in new[]{p._patch,p._patchIcon})ArtAt(img,rt,ColX+ColW,CardW-ColX-ColW,CardH);
        if(!cardFrame)ColumnOrder(p,rt);
        if(p._patchIcon!=null&&p._patchIcon.color!=ArtTint)p._patchIcon.color=ArtTint;
        var name=p._playerName;Place(name.rectTransform,TL,TL,TL,new(MainX,-6),new(CardW-128f-6f-MainX,28));
        if(name.fontSize<20.5f){name.fontSize=21f;name.fontStyle|=FontStyles.Bold;name.enableAutoSizing=false;name.overflowMode=TextOverflowModes.Ellipsis;}
        if(p._country!=null)Place(Rt(p._country),TR,TR,TR,new(-6,-8),new(48,28));
        // spec emblems 32 units (were 22; Lateralus 17 Dec "queue up A"), the rank row 8 lower to make room; the name stops before them
        if(p._spec2!=null)Place(Rt(p._spec2),TR,TR,TR,new(-60,-6),new(32,32));
        if(p._spec1!=null)Place(Rt(p._spec1),TR,TR,TR,new(-96,-6),new(32,32));
        var lv=p._playerLevel;
        if(lv!=null)
        {   // "LV 41" in one grey (the game writes "lvl 41" with a coloured "lvl"); placed after the rank name (Fill)
            if(lv.alignment!=TextAlignmentOptions.MidlineLeft){lv.alignment=TextAlignmentOptions.MidlineLeft;lv.fontSize=12f;}
            if(lv.richText)lv.richText=false;if(lv.color!=CardGrey)lv.color=CardGrey;
            var lt=lv.text??"";
            if(!lt.StartsWith("LV ",StringComparison.Ordinal))   // rewritten only when the game has put its own text back (no regex every frame)
            {
                var digits=new string(System.Text.RegularExpressions.Regex.Replace(lt,"<[^>]*>","").Where(char.IsDigit).ToArray());   /* dev.5: the colour tag's hex digits gave "LV 44241" */
                if(digits.Length>0)lv.SetText("LV "+digits);
            }
        }
        if(p._epaulet!=null){Place(Rt(p._epaulet),TL,TL,new(0.5f,1f),new(ColX+ColW/2f,-7),new(40,46));p._epaulet.preserveAspect=true;}
        if(p._epauletLevel!=null&&p._epauletLevel.gameObject.activeSelf)p._epauletLevel.gameObject.SetActive(false);   // no level pips (Lateralus)
        var rk=p._playerRankName;if(rk!=null){Place(rk.rectTransform,TL,TL,TL,new(MainX,-45),new(200,22));if(Math.Abs(rk.fontSize-15f)>0.1f||rk.color!=Gold){rk.fontSize=15f;rk.fontStyle|=FontStyles.Bold;rk.color=Gold;rk.overflowMode=TextOverflowModes.Ellipsis;rk.enableWordWrapping=false;}}
        if(p._playerRating!=null&&p._playerRating.gameObject.activeSelf)p._playerRating.gameObject.SetActive(false);   // the numbers are ours
        if(p._readyIndicator!=null)
        {   // the game's tick: grey, green when ready. Not in ranked lobbies, which launch on their own (Lateralus 1 Dec 09:4x: "Ranked lobbies
            // don't need the ready buttons since the game launches automatically"; RankedLobby.cs already hides _readyButton there)
            var ri=p._readyIndicator.gameObject;
            if(InRankedLobby){if(ri.activeSelf)ri.SetActive(false);}
            else Place(p._readyIndicator.GetComponent<RectTransform>(),BR,BR,BR,new(-8,13),new(22,22));   // end of the pill row
        }
        if(p._decksDropdown!=null){var dd=Rt(p._decksDropdown);if(dd!=null&&Math.Abs(dd.anchoredPosition.y)>0.01f)dd.anchoredPosition=new Vector2(dd.anchoredPosition.x,0);}   // flush under the card
        if(!cardFrame)BuildTag(rt);
        if(p._kickButton!=null)SideButton(p,Rt(p._kickButton),0);
    }

    // ArrowQueue's build code (ArrowQueue_BuildTag, a TMP it puts after the name): Lateralus 30 Nov 19:4x "move build hash below deck nation
    // flag, and build hash didn't get its pill drawn behind it". Ours is a copy in a dark pill, top right under the flag; the original is
    // scaled to 0 (ArrowQueue keeps updating its text and position, so it is read, not moved).
    static void BuildTag(RectTransform card,float y=-40f,float obsX=-1f)
    {
        TextMeshProUGUI src=null;
        foreach(var t in card.GetComponentsInChildren<TextMeshProUGUI>(true))if(t.name=="ArrowQueue_BuildTag"){src=t;break;}
        var pill=card.Find("FA_BuildPill");
        if(src==null||string.IsNullOrEmpty(src.text)){if(pill!=null&&pill.gameObject.activeSelf)pill.gameObject.SetActive(false);return;}
        if(src.transform.localScale.x!=0f)src.transform.localScale=Vector3.zero;
        TextMeshProUGUI lab;
        if(pill==null)
        {
            var img=new GameObject("FA_BuildPill").AddComponent<Image>();img.rectTransform.SetParent(card,false);img.sprite=PillSprite();img.type=Image.Type.Sliced;
            img.color=new Color(0.10f,0.24f,0.14f,0.95f);img.raycastTarget=false;img.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            img.rectTransform.anchorMin=img.rectTransform.anchorMax=TR;img.rectTransform.pivot=TR;img.rectTransform.anchoredPosition=new Vector2(-6,-40);
            lab=CardText(img.rectTransform,"Label",src.font,13f,new Color(0.49f,0.95f,0.60f),true);
            lab.rectTransform.anchorMin=Vector2.zero;lab.rectTransform.anchorMax=Vector2.one;lab.rectTransform.sizeDelta=Vector2.zero;lab.alignment=TextAlignmentOptions.Center;
            pill=img.transform;
        }
        else lab=pill.Find("Label")?.GetComponent<TextMeshProUGUI>();
        if(!pill.gameObject.activeSelf)pill.gameObject.SetActive(true);
        if(lab==null)return;
        // ArrowQueue writes rich text ("<color=#7CF29A>05M8</color>"; dev.4 showed the tags): keep the colour, drop the tags
        var raw=src.text;var code=System.Text.RegularExpressions.Regex.Replace(raw,"<[^>]*>","").Trim();
        var cm=System.Text.RegularExpressions.Regex.Match(raw,"<color=(#[0-9A-Fa-f]{6})>");
        if(cm.Success&&ColorUtility.TryParseHtmlString(cm.Groups[1].Value,out var tc)&&lab.color!=tc)lab.color=tc;
        if(lab.text!=code)lab.SetText(code);
        var pr=pill.GetComponent<RectTransform>();float w=Mathf.Ceil(lab.GetPreferredValues(code).x)+16f;
        bool obs=obsX>=0f;float ph=obs?14f:20f,fs=obs?9f:13f;
        if(Math.Abs(lab.fontSize-fs)>0.1f)lab.fontSize=fs;
        if(obs)w=Mathf.Ceil(lab.GetPreferredValues(code).x)+10f;
        if(Math.Abs(pr.sizeDelta.x-w)>0.5f||Math.Abs(pr.sizeDelta.y-ph)>0.5f)pr.sizeDelta=new Vector2(w,ph);
        if(obs)Place(pr,TL,TL,TL,new(obsX,y),pr.sizeDelta);else Place(pr,TR,TR,TR,new(-6,y),pr.sizeDelta);
    }
    // Observer card O1 (Lateralus 17 Dec 2026, thread Lateralus UI: "users in the observer/wait list area still use the vanilla card design.
    // This area is smaller so propose a custom design for it with less information", "queue O1"; mock-up work/lobby-redesign-1217/dev4/
    // observer_cards.png). Same size as the game's wait-list card, laid out from its own height H: avatar H x H | rank column 0.66 H (epaulet,
    // highest rating, its source) | name and gold rank name; build tag top right; patch art behind the main area, darkened. No level, pip,
    // Elo text, specs or rating pills. The game's A / N / B view buttons, crown and kick are not touched.
    // dev.5 fix (Lateralus 17 Dec: "the card texture is even further to the left now"): the silhouette (_patchIcon) is not a child of the
    // patch group, so "left edge of its parent" put it at the card's left. Each art image is now placed in card coordinates: x from the card's
    // left, centred on the card's height, whatever its parent is.
    static void ArtAt(Image img,RectTransform card,float x,float w,float h)
    {
        if(img==null)return;var r=Rt(img);var par=r.parent as RectTransform;if(par==null)return;
        var pl=LocalMin(par,card);float px=x-pl.x,py=card.rect.height/2f-(pl.y+par.rect.height/2f);
        Place(r,ML,ML,ML,new(px,py),new(w,h));if(!img.preserveAspect)img.preserveAspect=true;
    }
    // the rank column must draw above both art images and below the epaulet: siblings under the card, by their top-level ancestor
    static Transform TopUnder(Transform t,Transform card){while(t!=null&&t.parent!=card)t=t.parent;return t;}
    static void ColumnOrder(TeamPanelPlayerInfo p,RectTransform rt)
    {
        if(!cards.TryGetValue(p.Pointer,out var c)||c.Col==null||c.Col.WasCollected)return;
        int art=-1;foreach(var img in new[]{p._patch,p._patchIcon}){var a=TopUnder(img?.transform,rt);if(a!=null&&a!=c.Col.transform)art=Math.Max(art,a.GetSiblingIndex());}
        var col=c.Col.transform;int ci=col.GetSiblingIndex();
        if(art>=0&&ci<=art){col.SetSiblingIndex(art);ci=col.GetSiblingIndex();Say("colord-"+p.Pointer,$"rank column moved above the art (sibling {ci})");}
        var ep=TopUnder(p._epaulet?.transform,rt);
        if(ep!=null&&ep!=col&&ep.GetSiblingIndex()<ci){ep.SetSiblingIndex(ci);Say("epord","epaulet group moved above the rank column");}
    }
    static void ObsStyle(TeamPanelPlayerInfo p,RectTransform rt,CardUi c)
    {
        float H=rt.rect.height,W=rt.rect.width;if(H<8f||W<H*2f)return;
        float cw=Mathf.Round(H*0.66f),mx=H+cw+8f,mw=W-mx-6f;
        var av=p._avatar==null?null:Rt(p._avatar.transform.parent);Place(av,TL,TL,TL,Vector2.zero,new(H,H));
        var patch=p._patch==null?null:Rt(p._patch.transform.parent);Place(patch,ML,ML,ML,new(H+cw,0),new(W-H-cw,H));
        foreach(var img in new[]{p._patch,p._patchIcon})ArtAt(img,rt,H+cw,W-H-cw,H);
        if(!cardFrame)ColumnOrder(p,rt);
        if(p._patchIcon!=null&&p._patchIcon.color!=ArtTint)p._patchIcon.color=ArtTint;
        if(c.Col!=null){var cr=c.Col.rectTransform;if((cr.anchoredPosition-new Vector2(H,0)).sqrMagnitude>0.01f||Math.Abs(cr.sizeDelta.x-cw)>0.5f||Math.Abs(cr.sizeDelta.y-H)>0.5f){cr.anchoredPosition=new Vector2(H,0);cr.sizeDelta=new Vector2(cw,H);}}
        if(p._epaulet!=null){Place(Rt(p._epaulet),TL,TL,new(0.5f,1f),new(H+cw/2f,-3),new(cw-8f,Mathf.Round(H*0.47f)));p._epaulet.preserveAspect=true;}
        if(c.ColElo!=null){var t=c.ColElo;if(Math.Abs(t.fontSize-12f)>0.1f)t.fontSize=12f;Place(t.rectTransform,BL,BL,new(0.5f,0.5f),new(H+cw/2f,H*0.30f),new(cw,16));}
        if(c.ColSrc!=null){var t=c.ColSrc;if(Math.Abs(t.fontSize-7f)>0.1f)t.fontSize=7f;Place(t.rectTransform,BL,BL,new(0.5f,0.5f),new(H+cw/2f,H*0.12f),new(cw,10));}
        var name=p._playerName;Place(name.rectTransform,TL,TL,TL,new(mx,-5),new(mw-46f,22));
        if(name.fontSize>14.5f||name.fontSize<13.5f){name.fontSize=14f;name.fontStyle|=FontStyles.Bold;name.enableAutoSizing=false;name.overflowMode=TextOverflowModes.Ellipsis;}
        var rk=p._playerRankName;if(rk!=null){Place(rk.rectTransform,TL,TL,TL,new(mx,-H*0.48f),new(mw,18));if(rk.color!=Gold||Math.Abs(rk.fontSize-10f)>0.1f){rk.fontSize=10f;rk.fontStyle|=FontStyles.Bold;rk.color=Gold;rk.overflowMode=TextOverflowModes.Ellipsis;rk.enableWordWrapping=false;}}
        foreach(var g in new Component[]{p._playerLevel,p._epauletLevel,p._playerRating,p._spec1,p._spec2})if(g!=null&&g.gameObject.activeSelf)g.gameObject.SetActive(false);
        foreach(var pl in new[]{c.Src,c.P2,c.P3})if(pl?.Rt!=null&&pl.Rt.gameObject.activeSelf)pl.Rt.gameObject.SetActive(false);
        foreach(var n in new[]{c.SrcElo,c.E2,c.E3})if(n!=null&&n.gameObject.activeSelf)n.gameObject.SetActive(false);
        if(!cardFrame)BuildTag(rt,-H*0.48f-19f,mx);   // dev.5: under the rank label, small (it covered the A / N / B buttons top right)
    }

    // Decks with several allowed countries (Lateralus 30 Nov 20:5x, dev.4: "I was able to pick a US deck when restricting to only RU and
    // China"). The game checks a player's deck against the team's country only when there is exactly one; with a list it lets every deck
    // through. On the local player's own card: when the team allows specific countries and the slot's deck country is not one of them,
    // the first deck of an allowed country in the player's own deck list is selected with the game's ChangeDeck (at most every 2 s);
    // with no such deck the player is told in the log. ANY stays with the game.
    static float nextDeckGuard;static bool deckGuardSaid;
    static void DeckGuard(TeamPanelPlayerInfo p,ClientInfo ci)
    {
        if(!p._deckChoosingAllowed||Time.unscaledTime<nextDeckGuard)return;
        var lobby=LobbyService();if(lobby==null)return;
        var allowed=Allowed(lobby,ci.TeamSide);if(allowed.Count==0)return;   // every restriction (China alone too, 2 Dec)
        var slot=p.transform.parent==null?null:p.transform.parent.GetComponent<LobbySlotView>();if(slot==null)return;
        var list=p._deckList;int sel=p.SelectedDeckListID;
        int fromList=list!=null&&sel>=0&&sel<list.Count&&list[sel]!=null?list[sel].CountryID:0;
        int cur=(int)slot.Country;if(cur==0)cur=fromList;   // the slot's country; else the selected entry of the deck list
        if(!deckGuardSaid){deckGuardSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES deck check on: slot country {(int)slot.Country}, selected list entry {sel} country {fromList}, {list?.Count??0} decks");}
        if(cur==0||allowed.Contains(cur))return;
        nextDeckGuard=Time.unscaledTime+2f;
        IDeckDataModel pick=null;
        if(list!=null)foreach(var d in list)if(d!=null&&allowed.Contains(d.CountryID)){pick=d;break;}
        var dm=pick?.TryCast<DeckDataModel>();
        var want=string.Join("+",allowed.Select(i=>CountryCode.TryGetValue(i,out var c)?c:"#"+i));
        if(dm==null){MelonLogger.Warning($"FREEDOM_ARROW_LOBBY_FORCES deck: your deck's country {cur} is not allowed ({want}) and you have no deck of those countries");return;}
        p.ChangeDeck(dm,false,false);
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES deck: country {cur} is not allowed ({want}); switched to '{dm.Name}' (country {dm.CountryID})");
    }

    // Lateralus 30 Nov 21:3x: "in vanilla, the dropdown doesn't even show you options from nations that aren't allowed on that side ... but I
    // could see options from US". FA maps are scenario lobbies: there the game fills the deck list from DeckService
    // .GetAvailableDecksForScenario without any country filter (the Contains filter in FillDeckDropdown is on the non-scenario path only).
    // ArrowQueue's LobbySides postfix on that method filters to the team's country, but only when exactly one is set. This postfix does the
    // same for a list of two or more: while a player's deck list is being filled, decks of other countries are left out.
    static TeamSide? filling;static int fillingFrame=-1;
    static void FillStart(TeamPanelPlayerInfo __instance){try{filling=__instance?._clientInfo?.TeamSide;fillingFrame=Time.frameCount;}catch{filling=null;}}
    static void FillEnd(){filling=null;}
    static void ScenarioDecks(ref Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<IDeckDataModel> __result)
    {
        try
        {
            if(filling is not TeamSide side||fillingFrame!=Time.frameCount||__result==null)return;
            var lobby=LobbyService();if(lobby==null)return;
            // Lateralus 2 Dec 12:1x (0.9.10-dev.3): "when restricting to China I can still select any deck". ArrowQueue's own filter
            // (LobbySides.One) takes a single country only when it is RU (1) or US (2), so China alone was never filtered. FA now filters
            // every restriction, one country or several; ANY stays unfiltered.
            var allowed=Allowed(lobby,side);if(allowed.Count==0)return;
            var keep=new List<IDeckDataModel>();
            for(int i=0;i<__result.Length;i++){var d=__result[i];if(d!=null&&allowed.Contains(d.CountryID))keep.Add(d);}
            if(keep.Count==__result.Length)return;
            var arr=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<IDeckDataModel>(keep.Count);for(int i=0;i<keep.Count;i++)arr[i]=keep[i];
            if(!filterSaid){filterSaid=true;MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES deck list for {side}: {keep.Count} of {__result.Length} decks shown ({string.Join("+",allowed)})");}
            __result=arr;
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_FORCES deck list: "+e.Message);}
    }
    static bool filterSaid;

    // Lateralus 1 Dec 16:3x (0.9.9): "the kick, ban, and mute buttons overlap on the other side's card, and on the chat and observer area. Can
    // you list them vertically on the outsides of each player card". The game's kick button hung right of the card; ArrowQueue's ban and
    // TeamVoice's mute go beside it where they cover least, which for a 495-wide card is the next column or the chat. Now all three sit in a
    // column outside the card's outer edge (left of a left-column card, right of a right-column card): kick at the top, ban in the middle,
    // mute at the bottom, 34 apart. Only their position changes: size, icon, colours and behaviour stay as the game and the mods made them.
    // Layout E (Lateralus 17 Dec 2026, "queue up the inner edge fix"): team B cards end ~20 units from the chat, so a column on their right
    // covered the chat by ~16 units. Now the column is on the LEFT of every card: the outer edge for team A, the inner edge (the 79-unit
    // gap between the teams) for team B. The game's host crown already sits on the card's left, at the ban button's height; the host has
    // no ban / kick on their own card, so the two never meet.
    static void SideButton(TeamPanelPlayerInfo card,RectTransform b,int slot)
    {
        if(card==null||b==null||b.WasCollected)return;
        var a=new Vector2(0,0.5f);
        Place(b,a,a,new Vector2(1,0.5f),new Vector2(-6f,34f-34f*slot),b.sizeDelta);   // moved only: each keeps its own size, icon and look (Lateralus 1 Dec 16:4x)
    }
    static void AfterBanPlace(object[] __args)=>AfterModPlace(__args,1);
    static void AfterMutePlace(object[] __args)=>AfterModPlace(__args,2);
    static bool sideSaid;
    static void AfterModPlace(object[] a,int slot)
    {
        try
        {
            foreach(var o in a)
            {
                if(o==null||o.GetType().Name!="Btn")continue;
                var rt=o.GetType().GetField("Rt")?.GetValue(o) as RectTransform;if(rt==null||rt.parent==null)return;
                var card=rt.parent.GetComponentInParent<TeamPanelPlayerInfo>();if(card==null)return;
                SideButton(card,rt,slot);
                if(!sideSaid){sideSaid=true;MelonLogger.Msg("FREEDOM_ARROW_LOBBY_CARDS kick / ban / mute stacked outside the card");}
                return;
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS side button: "+e.Message);}
    }

    // Lateralus 1 Dec 16:5x: "mod lobbies list doesn't update map choice and how many open slots. It should say Oil Rush and 7/8". ArrowQueue
    // reports the host's lobby to the hub (ReportGameLobby: scenario, players, free slots) whenever that report changes, but its scenario
    // (Api.PollScenario) only changes when the map is picked in ArrowQueue's own picker. Map Selection inside a lobby sets the map natively
    // (LobbyMapChange), so the list kept the map the lobby was opened with. The host's game now copies the lobby's current map into
    // Api.PollScenario (every 2 s, only while ArrowQueue is reporting), and ArrowQueue's next report carries it. The hub takes the size
    // ("[4v4]" -> 8) from the reported map name (Program.cs ApplyReport).
    static FieldInfo fPollScenario;static float nextMapSync;static string mapSaid="";
    static void SyncListedMap(float now)
    {
        if(fPollScenario==null||now<nextMapSync)return;nextMapSync=now+2f;
        try
        {
            var lobby=LobbyService();if(lobby==null||!lobby.IsHost)return;
            var name=lobby.State?.ScenarioMeta?.Name;if(string.IsNullOrWhiteSpace(name))return;
            var cur=fPollScenario.GetValue(null) as string;if(string.IsNullOrEmpty(cur)||cur==name)return;   // empty: ArrowQueue is not reporting this lobby
            fPollScenario.SetValue(null,name);
            if(mapSaid!=name){mapSaid=name;MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_CARDS Mod Lobbies map: '{cur}' -> '{name}'");}
        }
        catch(Exception e){fPollScenario=null;MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS Mod Lobbies map sync off: "+e.Message);}
    }

    // ---------- our parts: pills and numbers ----------
    static Sprite PillSprite()
    {
        if(pillSprite!=null&&!pillSprite.WasCollected)return pillSprite;
        const int n=24,r=8;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name="FA_pill",hideFlags=HideFlags.DontUnloadUnusedAsset};
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float cx=x<r?r-0.5f-x:x>=n-r?x-(n-r-0.5f):0,cy=y<r?r-0.5f-y:y>=n-r?y-(n-r-0.5f):0;float d=Mathf.Sqrt(cx*cx+cy*cy);
            t.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(r-d+0.5f)));
        }
        t.Apply();
        pillSprite=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f),100f,0,SpriteMeshType.FullRect,new Vector4(r+2,r+2,r+2,r+2));
        pillSprite.hideFlags=HideFlags.DontUnloadUnusedAsset;return pillSprite;
    }
    static TextMeshProUGUI CardText(Transform parent,string name,TMP_FontAsset font,float size,Color color,bool bold)
    {
        var go=new GameObject(name);var rt=go.AddComponent<RectTransform>();rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=BL;rt.pivot=BL;rt.sizeDelta=new Vector2(60,22);
        go.AddComponent<LayoutElement>().ignoreLayout=true;
        var t=go.AddComponent<TextMeshProUGUI>();if(font!=null)t.font=font;t.fontSize=size;t.color=color;t.raycastTarget=false;t.richText=false;
        t.alignment=TextAlignmentOptions.MidlineLeft;t.enableWordWrapping=false;t.overflowMode=TextOverflowModes.Overflow;if(bold)t.fontStyle=FontStyles.Bold;
        return t;
    }
    static Pill MakePill(Transform parent,TMP_FontAsset font)
    {
        var go=new GameObject("FA_Pill");var rt=go.AddComponent<RectTransform>();rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=BL;rt.pivot=BL;rt.sizeDelta=new Vector2(40,22);
        go.AddComponent<LayoutElement>().ignoreLayout=true;
        var bg=go.AddComponent<Image>();bg.sprite=PillSprite();bg.type=Image.Type.Sliced;bg.raycastTarget=false;
        var l=CardText(rt,"Label",font,12f,Color.white,true);l.rectTransform.anchorMin=Vector2.zero;l.rectTransform.anchorMax=Vector2.one;l.rectTransform.sizeDelta=Vector2.zero;l.alignment=TextAlignmentOptions.Center;
        return new Pill{Rt=rt,Bg=bg,Label=l};
    }
    static float SetPill(Pill p,string kind,Vector2 pos,bool show)
    {
        if(p.Rt==null||p.Rt.WasCollected)return 0;
        if(p.Rt.gameObject.activeSelf!=show)p.Rt.gameObject.SetActive(show);
        if(!show)return 0;
        if(p.Kind!=kind){p.Kind=kind;p.Label.text=kind;bool ba=kind=="BA";p.Bg.color=ba?Gold:PillRed;p.Label.color=ba?GoldText:Color.white;}
        float w=Mathf.Ceil(p.Label.GetPreferredValues(kind).x)+14f;
        if(Math.Abs(p.Rt.sizeDelta.x-w)>0.5f)p.Rt.sizeDelta=new Vector2(w,22);
        if((p.Rt.anchoredPosition-pos).sqrMagnitude>0.01f)p.Rt.anchoredPosition=pos;
        return w;
    }
    static float SetNum(TextMeshProUGUI t,string s,Vector2 pos,bool show)
    {
        if(t==null||t.WasCollected)return 0;
        if(t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);
        if(!show)return 0;
        if(t.text!=s)t.SetText(s);
        float w=Mathf.Ceil(t.GetPreferredValues(s).x)+2f;
        if(Math.Abs(t.rectTransform.sizeDelta.x-w)>0.5f)t.rectTransform.sizeDelta=new Vector2(w,22);
        if((t.rectTransform.anchoredPosition-pos).sqrMagnitude>0.01f)t.rectTransform.anchoredPosition=pos;
        return w;
    }
    static CardUi BuildCard(TeamPanelPlayerInfo p,RectTransform rt)
    {
        for(int i=rt.childCount-1;i>=0;i--){var ch=rt.GetChild(i);if(ch.name=="FA_Pill"||ch.name=="FA_Num")UnityEngine.Object.Destroy(ch.gameObject);}
        var font=p._playerName.font;
        var c=new CardUi{Root=rt,Src=MakePill(rt,font),P2=MakePill(rt,font),P3=MakePill(rt,font),
            SrcElo=CardText(rt,"FA_Num",font,16f,Color.white,true),E2=CardText(rt,"FA_Num",font,16f,Color.white,true),E3=CardText(rt,"FA_Num",font,16f,Color.white,true)};
        try{c.VanillaEp=p._epaulet?.sprite;c.VanillaRank=p._playerRankName?.text;}catch{}
        // rank column: a dark-gold panel right after the patch group (so above the art, below the game's epaulet drawn later)
        for(int i=rt.childCount-1;i>=0;i--)if(rt.GetChild(i).name=="FA_RankCol")UnityEngine.Object.Destroy(rt.GetChild(i).gameObject);
        var pg=p._patch==null?null:p._patch.transform.parent;
        {
            var col=new GameObject("FA_RankCol").AddComponent<Image>();col.rectTransform.SetParent(rt,false);col.raycastTarget=false;col.color=ColBg;
            col.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;var cr=col.rectTransform;cr.anchorMin=cr.anchorMax=ML;cr.pivot=ML;cr.anchoredPosition=new Vector2(ColX,0);cr.sizeDelta=new Vector2(ColW,CardH);
            if(pg!=null&&pg.parent==rt)col.transform.SetSiblingIndex(pg.GetSiblingIndex()+1);else col.transform.SetAsFirstSibling();
            c.Col=col;
        }
        c.ColElo=CardText(rt,"FA_Num",font,22f,Color.white,true);c.ColElo.alignment=TextAlignmentOptions.Center;
        c.ColElo.rectTransform.pivot=new Vector2(0.5f,0.5f);c.ColElo.rectTransform.anchoredPosition=new Vector2(ColX+ColW/2f,39);c.ColElo.rectTransform.sizeDelta=new Vector2(ColW,26);
        c.ColSrc=CardText(rt,"FA_Num",font,11f,Gold,true);c.ColSrc.alignment=TextAlignmentOptions.Center;
        c.ColSrc.rectTransform.pivot=new Vector2(0.5f,0.5f);c.ColSrc.rectTransform.anchoredPosition=new Vector2(ColX+ColW/2f,17);c.ColSrc.rectTransform.sizeDelta=new Vector2(ColW,16);
        foreach(var t in new[]{c.SrcElo,c.E2,c.E3})t.fontSize=11.5f;
        foreach(var pl in new[]{c.Src,c.P2,c.P3})pl.Label.fontSize=9f;
        return c;
    }
    static readonly string[] EpSets={"Epaulet_USA_base_","Epaulet_USA_","Epaulet_RUS_base_","Epaulet_RUS_"};
    static int EpIndex(string sprite,out int set)
    {
        set=0;if(string.IsNullOrEmpty(sprite))return 0;
        int best=-1;
        for(int s=0;s<EpSets.Length;s++)if(sprite.StartsWith(EpSets[s],StringComparison.Ordinal)&&(best<0||EpSets[s].Length>EpSets[best].Length))best=s;
        if(best<0)return 0;set=best;
        var rest=sprite.Substring(EpSets[best].Length);int n=0;while(n<rest.Length&&char.IsDigit(rest[n]))n++;
        return n>0&&int.TryParse(rest.Substring(0,n),out var v)?v:0;
    }
    static void Fill(TeamPanelPlayerInfo p,CardUi c,ClientInfo ci)
    {
        string steam=ci.IsBot?"":SteamOf(ci);double ba=ci.IsBot?0:BaOf(ci);double? f1=FaOf(fa1,steam),ft=FaOf(faT,steam);
        // vanilla rank = the epaulet the game put on the card; FA ranks = the hub leaderboard level (bands + top-3 places). The highest wins; ties go BA, then 1v1, then Team.
        string epName="";try{epName=c.VanillaEp?.name??p._epaulet?.sprite?.name??"";}catch{}
        int vIdx=EpIndex(epName,out int set);
        // compared by rank level, never by Elo (BA's Elo scale goes past 3000); FA level = the hub's, else from the bands
        int l1=f1 is double d1&&d1>0?(lv1.TryGetValue(steam,out var h1)?h1:Level(d1,0)):0,lt=ft is double dt&&dt>0?(lvT.TryGetValue(steam,out var ht)?ht:Level(dt,0)):0;
        string src="BA";int top=vIdx;double? topElo=ba>0?ba:null;
        if(l1>top){top=l1;src="FA 1v1";topElo=f1;}
        if(lt>top){top=lt;src="FA Team";topElo=ft;}
        string state=$"{src}|{top}|{set}|{Num(ba)}|{Num(f1)}|{Num(ft)}|{p._playerRankName?.text}";
        if(state==c.State)return;c.State=state;
        // the epaulet and rank name: FA rank -> the FA sprite in the player's own set and the FA rank name; BA -> the game's own
        try
        {
            if(src!="BA"&&p._epaulet!=null)
            {
                var tex=Ep(set,top);var s=tex==null?null:Spr(tex);
                if(s!=null){p._epaulet.sprite=s;p._epaulet.preserveAspect=true;c.EpSwapped=true;c.OurEp=s;}
                if(p._epauletLevel!=null&&p._epauletLevel.gameObject.activeSelf)p._epauletLevel.gameObject.SetActive(false);
                if(p._playerRankName!=null){var rn=RankName(top,set);if(p._playerRankName.text!=rn)p._playerRankName.SetText(rn);}
            }
            else if(c.EpSwapped)
            {
                c.EpSwapped=false;
                if(p._epaulet!=null&&c.VanillaEp!=null)p._epaulet.sprite=c.VanillaEp;
                if(p._playerRankName!=null&&c.VanillaRank!=null)p._playerRankName.SetText(c.VanillaRank);
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS epaulet: "+e.Message);}
        // rank name (gold) and the game's level text right after it
        float rw=0;try{if(p._playerRankName!=null)rw=Mathf.Min(200f,Mathf.Ceil(p._playerRankName.GetPreferredValues(p._playerRankName.text??"").x));}catch{}
        if(!c.Obs&&p._playerLevel!=null)Place(p._playerLevel.rectTransform,TL,TL,TL,new(MainX+rw+10f,-47),new(70,18));
        // rank column: the highest rank's rating and its source, gold label
        if(c.ColElo!=null){var t=Num(topElo);if(c.ColElo.text!=t)c.ColElo.SetText(t);}
        if(c.ColSrc!=null){var t=src.ToUpperInvariant();if(c.ColSrc.text!=t)c.ColSrc.SetText(t);}
        if(c.Obs)return;   // observer card O1: no pill row
        // pill row: BA, FA 1v1, FA Team in that order; the highest always gold with a white number, the others grey (y 13..33 from the bottom)
        var row=new (string kind,double? v)[]{("BA",ba>0?ba:null),("FA 1v1",f1),("FA Team",ft)};
        var pills=new[]{c.Src,c.P2,c.P3};var nums=new[]{c.SrcElo,c.E2,c.E3};
        float x=MainX,gapIn=3f,gapOut=8f;
        for(int i=0;i<3;i++)
        {
            bool on=row[i].kind==src;
            x+=CardPill(pills[i],row[i].kind,on,new Vector2(x,15))+gapIn;
            var n=nums[i];n.color=on?Color.white:CardGrey;n.fontStyle=on?FontStyles.Bold:FontStyles.Normal;
            x+=SetNum(n,Num(row[i].v),new Vector2(x,12),true)+gapOut;
        }
        if(x-gapOut>CardW-8f-22f-6f&&layoutSaid.Add("card-wide"))MelonLogger.Warning($"FREEDOM_ARROW_LOBBY_CARDS pill row ends at {x-gapOut:0}, past the ready tick ({CardW-30f:0})");
    }
    // a card pill: 16 tall, 4 units padding a side, text centred both ways; the highest rank gold, the others grey
    static float CardPill(Pill p,string kind,bool on,Vector2 pos)
    {
        if(p.Rt==null||p.Rt.WasCollected)return 0;
        if(!p.Rt.gameObject.activeSelf)p.Rt.gameObject.SetActive(true);
        var key=kind+(on?"*":"");
        if(p.Kind!=key){p.Kind=key;p.Label.text=kind;p.Bg.color=on?Gold:PillGrey;p.Label.color=on?GoldText:new Color(0.9f,0.9f,0.9f);p.Label.alignment=TextAlignmentOptions.Center;}
        float w=Mathf.Ceil(p.Label.GetPreferredValues(kind).x)+8f;
        if(Math.Abs(p.Rt.sizeDelta.x-w)>0.5f||Math.Abs(p.Rt.sizeDelta.y-16f)>0.5f)p.Rt.sizeDelta=new Vector2(w,16);
        if((p.Rt.anchoredPosition-pos).sqrMagnitude>0.01f)p.Rt.anchoredPosition=pos;
        return w;
    }

    // ---------- team header: the three averages inside the blue / red banner (Lateralus 30 Nov 18:0x sketch) ----------
    // The game's bar is Block (inside the Team Identifier, which starts 40 units further left): Background (stretched over Block) + Square
    // (the A / B letter) + Texts. The banner grows by ExtH downwards: the Background image itself is stretched ExtH below Block, so it stays
    // one picture (dev.3 drew a separate strip under the Team Identifier, 40 units off - Lateralus 30 Nov 19:4x "banner is disjointed"),
    // and the A / B letter stays in the game's own square (Lateralus 1 Dec 00:2x: the extra square under it covered part of the letter
    // and lagged a frame behind a side swap, "can we just remove them?" - removed; the letter is put back if dev.5-7 moved it). The strip carries
    // "avg [BA] n [FA 1v1] n [FA Team] n"; ArrowQueue's own "avg Elo" is hidden wherever it sits in the bar (it was the BA average twice).
    // The strip sits in the gap the averages line used before, so the cards do not move.
    const float ExtH=28f;
    static Sprite gradBlue,gradRed;
    // the game's fade, measured from "Lobby Forces Blue / Red Background" (alpha over the width: 153 at 0, 112 at 16 %, 77 at 31 %, 46 at 47 %,
    // 29 at 63 %, 16 at 78 %, 5 at 94 %, 0 at the end); colour (89,204,253) blue, (255,73,73) red
    static Sprite SmoothBanner(Sprite game)
    {
        if(game==null)return null;var n=game.name??"";
        if(game==gradBlue||game==gradRed)return game;
        bool blue=n.Contains("Blue"),red=n.Contains("Red");if(!blue&&!red)return null;
        ref Sprite slot=ref blue?ref gradBlue:ref gradRed;
        if(slot!=null&&!slot.WasCollected)return slot;
        float[] xs={0f,0.156f,0.313f,0.469f,0.625f,0.781f,0.938f,1f},al={153,112,77,46,29,16.5f,5,0};
        var col=blue?new Color(89/255f,204/255f,253/255f):new Color(1f,73/255f,73/255f);
        const int W=256,H=4;var t=new Texture2D(W,H,TextureFormat.RGBA32,false){name=blue?"FA_banner_blue":"FA_banner_red",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontUnloadUnusedAsset};
        for(int x=0;x<W;x++)
        {
            float u=x/(W-1f);int k=0;while(k<xs.Length-2&&u>xs[k+1])k++;
            float a=Mathf.Lerp(al[k],al[k+1],(u-xs[k])/(xs[k+1]-xs[k]))/255f;
            for(int y=0;y<H;y++)t.SetPixel(x,y,new Color(col.r,col.g,col.b,a));
        }
        t.Apply();
        slot=Sprite.Create(t,new Rect(0,0,W,H),new Vector2(0.5f,0.5f),100f,0,SpriteMeshType.FullRect);slot.name=t.name;slot.hideFlags=HideFlags.DontUnloadUnusedAsset;
        Say("grad-"+t.name,$"banner gradient {t.name}: smooth 256x4 in place of '{n}'");
        return slot;
    }
    static Vector2 LocalMin(RectTransform of,RectTransform space){of.GetWorldCorners(corners);var p=space.InverseTransformPoint(corners[0]);return new Vector2(p.x-space.rect.xMin,p.y-space.rect.yMin);}
    static void Header(TeamIdentifier ti,List<(TeamSide side,string steam,double ba)> roster)
    {
        if(ti==null||ti.WasCollected||!ti.gameObject.activeInHierarchy)return;
        var rt=ti.GetComponent<RectTransform>();if(rt==null)return;
        if(rt.sizeDelta.x>0&&Math.Abs(rt.sizeDelta.x-CardW)>0.5f&&rt.anchorMin.x==rt.anchorMax.x)rt.sizeDelta=new Vector2(CardW,rt.sizeDelta.y);   // header as wide as the cards
        var bg=ti._background;var block=bg==null?null:Rt(bg.transform.parent);if(block==null)return;
        if(Math.Abs(block.rect.width-CardW)>0.5f)
        {
            var le=block.GetComponent<LayoutElement>()??block.gameObject.AddComponent<LayoutElement>();
            if(le.preferredWidth!=CardW){le.preferredWidth=CardW;le.minWidth=CardW;}
            if(block.anchorMin.x==block.anchorMax.x&&Math.Abs(block.sizeDelta.x-CardW)>0.5f)block.sizeDelta=new Vector2(CardW,block.sizeDelta.y);
        }
        foreach(var t in rt.GetComponentsInChildren<Transform>(true))   // ArrowQueue's avg Elo, wherever it is in the bar
            if(t.name=="ArrowQueue_TeamElo"&&t.localScale.x!=0f)t.localScale=Vector3.zero;
        var bgr=bg.rectTransform;bool stretched=bgr.anchorMin==Vector2.zero&&bgr.anchorMax==Vector2.one;
        // Lateralus 17 Dec 2026 (thread Lateralus UI, proposal E): no FRIENDLY / ENEMY FORCES title, no strip below the bar; the averages go
        // inside the 40-unit bar, centred in its gradient (right of the A / B square). The banner is 40 tall instead of 68.
        if(stretched&&Math.Abs(bgr.offsetMin.y)>0.5f)bgr.offsetMin=new Vector2(bgr.offsetMin.x,0f);
        foreach(var tx in new[]{ti._title,ti._country})if(tx!=null&&tx.gameObject.activeSelf)tx.gameObject.SetActive(false);
        // the bar's sprite is Tiled: at 495 wide (and 68 tall) its gradient repeated half way across (dev.4: "gradient stops and restarts
        // halfway"). Drawn Simple it is one gradient over the whole banner.
        if(bg.type==Image.Type.Tiled)bg.type=Image.Type.Simple;
        // dev.4 fix (Lateralus 17 Dec: "header gradients seem low resolution/grainy, especially at the end"): the game's 640 x 20 sprite fades
        // to alpha 4..13 with block-compression noise. Same colour and fade, drawn from a smooth 256 x 4 texture (SmoothBanner).
        try{var sm=SmoothBanner(bg.sprite);if(sm!=null&&bg.sprite!=sm)bg.sprite=sm;}catch(Exception e){Say("grad-err","banner gradient: "+e.Message);}
        if(!heads.TryGetValue(ti.Pointer,out var h)||h.Rt==null||h.Rt.WasCollected)
        {
            foreach(var t in new[]{rt,block})for(int i=t.childCount-1;i>=0;i--){var ch=t.GetChild(i);if(ch.name=="FA_TeamAvg")UnityEngine.Object.Destroy(ch.gameObject);}
            var go=new GameObject("FA_TeamAvg");var r=go.AddComponent<RectTransform>();r.SetParent(block,false);
            r.anchorMin=r.anchorMax=new Vector2(0,0.5f);r.pivot=new Vector2(0,0.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(CardW,ExtH);
            go.AddComponent<LayoutElement>().ignoreLayout=true;
            var ext=new GameObject("FA_BannerBg").AddComponent<Image>();ext.rectTransform.SetParent(r,false);ext.raycastTarget=false;
            ext.sprite=bg.sprite;ext.type=Image.Type.Simple;ext.color=bg.color;ext.gameObject.SetActive(false);   // E layout: nothing below the bar any more
            foreach(var im in new[]{ext}){var e=im.rectTransform;e.anchorMin=e.anchorMax=TL;e.pivot=TL;e.anchoredPosition=Vector2.zero;}
            var font=ti._title!=null?ti._title.font:null;
            var lab=CardText(r,"FA_Num",font,13f,new Color(0.85f,0.87f,0.85f),false);lab.SetText("avg");lab.rectTransform.sizeDelta=new Vector2(30,22);
            h=new HeadUi{Rt=r,Bg=ext,Avg=lab,Pills=new[]{MakePill(r,font),MakePill(r,font),MakePill(r,font)},Nums=new[]{CardText(r,"FA_Num",font,15f,Color.white,true),CardText(r,"FA_Num",font,15f,Color.white,true),CardText(r,"FA_Num",font,15f,Color.white,true)}};
            heads[ti.Pointer]=h;
            try{MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_LAYOUT banner {ti.TeamSide}: header {rt.rect.width:0}x{rt.rect.height:0}, block {block.rect.width:0}x{block.rect.height:0} at {LocalMin(block,rt).x:0} in the header, square {(ti._square==null?"-":$"{ti._square.rectTransform.rect.width:0}")}, background {(stretched?"stretched":"own strip")} sprite {bg.sprite?.name} type {bg.type}");}catch{}
        }
        // the game recolours its square and bar when the player changes side (your side is always FRIENDLY / blue): follow it every pass
        // (dev.4 kept the first colour: "a blue and red square when the banners swap")
        if(h.Bg.color!=bg.color||h.Bg.sprite!=bg.sprite){h.Bg.color=bg.color;h.Bg.sprite=bg.sprite;}
        float bw=block.rect.width,sx=0,sw=40f;
        if(ti._square!=null){var sr=ti._square.rectTransform;if(sr.rect.width>1f){sw=sr.rect.width;sx=LocalMin(sr,block).x;}}
        if(Math.Abs(h.Bg.rectTransform.sizeDelta.x-bw)>0.5f)h.Bg.rectTransform.sizeDelta=new Vector2(bw,ExtH);
        if(ti._square!=null)
        {   // the A / B letter in its own square (undo the dev.5-7 stretch over the strip)
            var letter=ti._square.GetComponentInChildren<TextMeshProUGUI>();
            if(letter!=null&&letter.rectTransform.anchorMin==Vector2.zero&&letter.rectTransform.anchorMax==Vector2.one&&Math.Abs(letter.rectTransform.offsetMin.y+ExtH)<0.5f)
                letter.rectTransform.offsetMin=new Vector2(letter.rectTransform.offsetMin.x,0);
        }
        var team=roster.Where(x=>x.side==ti.TeamSide).ToList();
        var vals=new[]{Num(AvgOf(team.Select(x=>(double?)x.ba))),Num(AvgOf(team.Select(x=>FaOf(fa1,x.steam)))),Num(AvgOf(team.Select(x=>FaOf(faT,x.steam))))};
        var state=string.Join("|",vals)+"|"+(sx+sw);if(state==h.State)return;h.State=state;
        float x=0f,y=-ExtH+3f;   // children are anchored top-left of the strip: y counts up from the strip's top edge
        h.Avg.rectTransform.anchorMin=h.Avg.rectTransform.anchorMax=TL;h.Avg.rectTransform.pivot=BL;h.Avg.rectTransform.anchoredPosition=new Vector2(x,y);x+=34f;
        var kinds=new[]{"BA","FA 1v1","FA Team"};
        for(int i=0;i<3;i++)
        {
            h.Pills[i].Rt.anchorMin=h.Pills[i].Rt.anchorMax=TL;h.Nums[i].rectTransform.anchorMin=h.Nums[i].rectTransform.anchorMax=TL;
            x+=SetPill(h.Pills[i],kinds[i],new Vector2(x,y),true)+8f;x+=SetNum(h.Nums[i],vals[i],new Vector2(x,y),true)+16f;
        }
        // centre the row in the gradient: from the square's right edge to the bar's right edge
        float total=x-16f,g0=sx+sw,gw=bw-g0;
        h.Rt.sizeDelta=new Vector2(total,ExtH);h.Rt.anchoredPosition=new Vector2(g0+Mathf.Max(0f,(gw-total)/2f),0f);
    }

    // ---------- the lobby itself: columns, empty slots, faction rows ----------
    // Columns (Lateralus 30 Nov 17:3x "the layout for player cards is shift too far to the right"). The 0.9.9-dev.2 log shows each column is a
    // 'Container' (Team Identifier + Player Cards) inside 'Team Left' / 'Team Right', and those have a VerticalLayoutGroup: it set the
    // Container's x back on every rebuild, so the one-time shift of dev.2 was lost. Now the shift goes into that group's own left padding,
    // which the game keeps, and it is corrected every pass against the measured left edge of the team banner (canvas units from the canvas
    // centre; 1920-wide canvas). Targets from his 2560 x 1440 screenshot and the 17:4x mock-up: A starts at 580 px, B at 1270 px
    // (435 / 952.5 units, i.e. -525 / -7.5 from the centre); both 495 wide, so A ends 22 units before B and B ends before the chat.
    // Proposal E (Lateralus 17 Dec 2026): side panels moved to the screen edges, columns 79 units apart (were 22): A -552, B +22.
    // ranked: the status panel (RankedPanel, 660 x 137 from 10 under the top) stays top centre, so the banners start under it
    const float ColA=-552f,ColB=22f,ColTop=118f,ColTopRanked=159f;
    static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> corners=new(4);
    static readonly HashSet<string> layoutSaid=new();
    static void Say(string key,string msg){if(layoutSaid.Add(key))MelonLogger.Msg("FREEDOM_ARROW_LOBBY_LAYOUT "+msg);}
    static void LobbyLayout(TeamPanelView tv)
    {
        try{Column(tv._team1Identifier,ColA);Column(tv._team2Identifier,ColB);}catch(Exception e){Say("col-err","columns: "+e.Message);}
        try{foreach(var s in UnityEngine.Object.FindObjectsOfType<LobbySlotView>())SlotSize(s);}catch(Exception e){Say("slot-err","slots: "+e.Message);}
        try{Forces();}catch(Exception e){Say("forces-err","forces: "+e.Message);}
        try{HeaderGap(tv._team1Identifier);HeaderGap(tv._team2Identifier);}catch(Exception e){Say("gap-err","header gap: "+e.Message);}
        try{LobbyFrame();}catch(Exception e){Say("frame-err","frame: "+e.Message);}
    }
    static void Column(TeamIdentifier id,float target)
    {
        if(id==null||id.WasCollected||!id.gameObject.activeInHierarchy)return;
        var idRt=Rt(id);var box=idRt.parent==null?null:idRt.parent.GetComponent<RectTransform>();if(box==null)return;
        var bar=id._background==null?idRt:(Rt(id._background.transform.parent)??idRt);   // Block: where the bar and the cards start (dev.3: 40 right of the Team Identifier)
        var canvas=id.GetComponentInParent<Canvas>();if(canvas==null)return;var cRt=canvas.rootCanvas.GetComponent<RectTransform>();
        bar.GetWorldCorners(corners);float x=cRt.InverseTransformPoint(corners[0]).x-cRt.rect.center.x;
        var col=box.parent==null?null:box.parent.GetComponent<RectTransform>();
        var vlg=col==null?null:col.GetComponent<VerticalLayoutGroup>();
        // proposal E: the banners' top level with the chat, 118 units under the top edge (the READY panel no longer sits above them)
        float top=cRt.InverseTransformPoint(corners[1]).y-cRt.rect.center.y,want=cRt.rect.height/2f-(InRankedLobby?ColTopRanked:ColTop),errY=want-top;
        if(vlg!=null&&Math.Abs(errY)>=1f)
        {
            var q=vlg.padding;int nt=Mathf.Clamp(q.top-Mathf.RoundToInt(errY),-600,600);
            if(nt!=q.top){Say("coly-"+id.TeamSide,$"column {id.TeamSide}: banner top {top:0}, target {want:0}; {col.name} padding top {q.top} -> {nt}");vlg.padding=new RectOffset(q.left,q.right,nt,q.bottom);LayoutRebuilder.MarkLayoutForRebuild(col);}
        }
        float err=target-x;if(Math.Abs(err)<1f){Say("col-ok-"+id.TeamSide,$"column {id.TeamSide} at {x:0} (target {target:0})");return;}
        if(vlg!=null)
        {   // x = left + (width - left - right - child) * a, a = 0 / 0.5 / 1 for left / centre / right alignment (dev.3: Team Right is UpperRight,
            // so its left padding did nothing and team B stayed over the chat)
            var al=vlg.childAlignment;float fa=al is TextAnchor.UpperRight or TextAnchor.MiddleRight or TextAnchor.LowerRight?1f:al is TextAnchor.UpperCenter or TextAnchor.MiddleCenter or TextAnchor.LowerCenter?0.5f:0f;
            var p=vlg.padding;int nl=p.left,nr=p.right;
            if(fa<0.75f)nl=Mathf.Clamp(p.left+Mathf.RoundToInt(err/(1f-fa)),-900,900);else nr=Mathf.Clamp(p.right-Mathf.RoundToInt(err/fa),-900,900);
            if(nl==p.left&&nr==p.right)return;
            Say("col-"+id.TeamSide,$"column {id.TeamSide}: bar at {x:0}, target {target:0}; {col.name} padding left {p.left} -> {nl}, right {p.right} -> {nr} (alignment {al})");
            vlg.padding=new RectOffset(nl,nr,p.top,p.bottom);LayoutRebuilder.MarkLayoutForRebuild(col);
        }
        else
        {
            Say("col-"+id.TeamSide,$"column {id.TeamSide}: bar at {x:0}, target {target:0}; no layout group on {col?.name}, moving {box.name}");
            box.anchoredPosition+=new Vector2(err,0);
        }
    }
    // Empty slots at card size (Lateralus 30 Nov 17:3x: "the empty slots should already be sized up, right now when I switch into the slot the
    // player card is temporarily smaller and then pops to full size"). Every team slot (LobbySlotView, the 'Player Slot' prefab) is 495 x 105
    // whatever it holds. The empty slot (TeamPanelEmptySlot: Free / Switch team / Closed) is laid out like a card: the '+' / switch square
    // 105 x 105 on the left, its bar 105 tall to the right, text 20 units after the square, lock / unlock / bot buttons inside the right end
    // (they hung outside the old 316-unit slot, which is now the next column). The wait list keeps the vanilla slot.
    static void SlotSize(LobbySlotView s)
    {
        if(s==null||s.WasCollected||(s.TeamSide!=TeamSide.Alpha&&s.TeamSide!=TeamSide.Bravo))return;
        var rt=Rt(s);if(rt==null)return;var size=new Vector2(CardW,CardH);
        if((rt.sizeDelta-size).sqrMagnitude>0.01f)rt.sizeDelta=size;
        var le=rt.GetComponent<LayoutElement>();if(le!=null&&(le.preferredHeight!=CardH||le.preferredWidth!=CardW)){le.preferredHeight=CardH;le.preferredWidth=CardW;}
        var vlg=rt.parent==null?null:rt.parent.GetComponent<VerticalLayoutGroup>();if(vlg!=null&&Math.Abs(vlg.spacing-SlotGap)>0.5f)vlg.spacing=SlotGap;
        // the slot's own player card is there (hidden) before anyone takes the slot: size it now, so a player arriving does not show the
        // 312 x 64 prefab card for a moment (Lateralus 30 Nov 19:4x: "their player card size is still the small size and then it pops")
        var pi=s._playerInfo;if(pi!=null&&!pi.WasCollected&&pi._playerName!=null){var pr=Rt(pi);if(pr!=null)Style(pi,pr);}
        var es=s._emptySlot;if(es==null||es.WasCollected)return;
        var ert=Rt(es);Place(ert,TL,TL,TL,Vector2.zero,size);
        var mb=es._mainButton==null?null:es._mainButton.transform;
        if(mb!=null)
            for(int i=0;i<mb.childCount;i++)
            {
                var ch=mb.GetChild(i);var c=ch.GetComponent<RectTransform>();if(c==null)continue;
                switch(ch.name)
                {
                    case "Background":case "Background Locked":Place(c,new(0,0.5f),new(1,0.5f),new(0.5f,0.5f),new(CardH/2f,0),new(-CardH,CardH));break;
                    case "Avatar":Place(c,TL,TL,TL,Vector2.zero,new(CardH,CardH));break;
                    case "Text":
                        Place(c,ML,ML,ML,new(CardH+20f,0),new(300,30));
                        var t=ch.GetComponent<TextMeshProUGUI>();if(t!=null&&t.fontSize<21.5f){t.enableAutoSizing=false;t.fontSize=22f;}
                        break;
                }
            }
        void Btn(Component b,float fromRight){if(b!=null)Place(Rt(b),new(1,0.5f),new(1,0.5f),new(1,0.5f),new(-fromRight,0),new(36,36));}
        Btn(es._lockButton,12f);Btn(es._unlockButton,12f);Btn(es._botButton,56f);
        if(!layoutSaid.Contains("slot"))Say("slot",$"team slots sized {CardW}x{CardH}; empty slot icon {(es._icon==null?"-":$"{es._icon.rectTransform.rect.width:0}")}");
    }

    // ---------- Friendly / Enemy forces: compact rows, several factions per team ----------
    // Lateralus 30 Nov 17:3x: "the friendly/enemy forces was not changed as in the proposal. Also we want the host to be able to select multiple
    // faction buttons in the friendly/enemy forces e.g. China + Russia". Each LobbyForcesSettings row loses its big FRIENDLY / ENEMY FORCES bar
    // (its TeamIdentifier, which also carried ArrowQueue's 'avg Elo'); the flag row gets an A / B square in front and a label after it
    // ("ANY", "RU + CN"), so the two rows sit under the map as in proposal A. No Harmony patch on LobbyForcesSettings (LobbyFlags.cs).
    // Multi-select: the lobby already keeps a list per team (LobbyOptions.AllowedCountries: Dictionary<TeamSide, Country[]>; message
    // NetworkLobbyService.ChangeLobbyTeamCountriesFilter(TeamSide, Country[]); decks are checked with IsAllowedCountry). The vanilla buttons
    // send one country. For the host, a transparent button over each flag takes the click: the split flag (ANY) and a single country go
    // through the game's own OnCountrySelected; two or more countries are sent as one list. Allowed flags get a green frame, the others are
    // dimmed; this is drawn from the lobby's own list every pass, so every client shows what the server holds. Whether the lobby server
    // accepts a list of two is not tested yet: the log line FREEDOM_ARROW_LOBBY_FORCES says what was sent and what came back.
    static readonly Dictionary<int,string> CountryCode=new(){{1,"RU"},{2,"US"},{4,"CN"},{5,"EU"}};
    static readonly Color SelGreen=new(0.27f,0.9f,0.35f);
    const float ForceScale=0.62f;static float nextRankedAny;
    static Sprite frameSprite;
    static readonly List<UnityEngine.Events.UnityAction> forceClicks=new();
    static Sprite FrameSprite()
    {
        if(frameSprite!=null&&!frameSprite.WasCollected)return frameSprite;
        const int n=16,b=3;var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name="FA_frame",hideFlags=HideFlags.DontUnloadUnusedAsset};
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)t.SetPixel(x,y,new Color(1,1,1,x<b||y<b||x>=n-b||y>=n-b?1:0));
        t.Apply();
        frameSprite=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(0.5f,0.5f),100f,0,SpriteMeshType.FullRect,new Vector4(b+1,b+1,b+1,b+1));
        frameSprite.hideFlags=HideFlags.DontUnloadUnusedAsset;return frameSprite;
    }
    // In a game lobby now (any lobby: mod, native or ranked). Lateralus 1 Dec 2026: "a player should not be able to queue up ranked while still
    // in another lobby"; the hub sees only the lobbies ArrowQueue reports to it, so the ranked page asks the game itself (RankedPage, Find).
    internal static bool InGameLobby(){try{var l=LobbyService();return l!=null&&l.LobbyId!=0;}catch{return false;}}
    static Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService LobbyService()
    {
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var l,false);return l;
    }
    internal static List<int> Allowed(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService lobby,TeamSide side)
    {
        var r=new List<int>();var d=lobby?.State?.Options?.AllowedCountries;
        if(d!=null&&d.ContainsKey(side)){var a=d[side];if(a!=null)foreach(var c in a)if((int)c!=0&&!r.Contains((int)c))r.Add((int)c);}
        return r;   // empty = ANY
    }
    static int IdOf(string flag,LobbyForcesSettings f)
    {
        var cs=f._countries;if(cs!=null&&flag!=null)foreach(var c in cs)if(c!=null&&c.FlagFileName==flag)return c.Id;
        return 0;   // the split flag is no country row: ANY
    }
    static void Forces()
    {
        var ls=UnityEngine.Object.FindObjectOfType<LobbySettings>();var box=ls==null?null:ls._forcesContainer;if(box==null)return;
        // the flags are 82 x 41 units at full size, so a row of square + 4 flags + label is ~490 wide: the box is scaled to 0.62 from its
        // left edge to fit the 320-unit left panel (dev.3 set it back to 1 and the rows ran into team A's column)
        if(Math.Abs(box.localScale.x-ForceScale)>0.005f)
        {
            var br=box.GetComponent<RectTransform>();
            if(br!=null&&br.pivot.x!=0f){bool laid=br.parent!=null&&br.parent.GetComponent<LayoutGroup>()!=null;if(!laid)br.anchoredPosition-=new Vector2(br.pivot.x*br.rect.width,0);br.pivot=new Vector2(0,br.pivot.y);}
            box.localScale=new Vector3(ForceScale,ForceScale,1f);
        }
        var lobby=LobbyService();if(lobby==null||lobby.LobbyId==0)return;bool host=lobby.IsHost,ranked=InRankedLobby;
        foreach(var f in box.GetComponentsInChildren<LobbyForcesSettings>(true))
        {
            if(f==null||f.WasCollected)continue;
            var side=f._teamSide;var cont=f._countryButtonsContainer;var buttons=f._countryButtons;if(cont==null||buttons==null)continue;
            var ti=f._teamIdentifier;
            Color teamCol=side==TeamSide.Alpha?new Color(0.25f,0.59f,0.8f):new Color(0.84f,0.2f,0.19f);
            TMP_FontAsset font=null;
            if(ti!=null){try{teamCol=side==TeamSide.Alpha?ti._friendlyColor:ti._enemyColor;teamCol.a=1;font=ti._title?.font;}catch{}if(ti.gameObject.activeSelf)ti.gameObject.SetActive(false);}
            float fh=28f;foreach(var kv in buttons){var r=Rt(kv.Key);if(r!=null&&kv.Key.gameObject.activeSelf&&r.rect.height>1f){fh=r.rect.height;break;}}
            // A / B square first, label last
            var sq=cont.Find("FA_ForceSq");
            if(sq==null)
            {
                var img=new GameObject("FA_ForceSq").AddComponent<Image>();img.rectTransform.SetParent(cont,false);img.raycastTarget=false;img.color=teamCol;
                var le=img.gameObject.AddComponent<LayoutElement>();le.preferredWidth=le.minWidth=fh;le.preferredHeight=le.minHeight=fh;
                var l=CardText(img.rectTransform,"Letter",font,28f,Color.white,true);l.rectTransform.anchorMin=Vector2.zero;l.rectTransform.anchorMax=Vector2.one;l.rectTransform.sizeDelta=Vector2.zero;
                l.alignment=TextAlignmentOptions.Center;l.SetText(side==TeamSide.Alpha?"A":"B");sq=img.transform;
                var hlg=cont.GetComponent<HorizontalLayoutGroup>();
                Say("forces-"+side,$"forces row {side}: flag buttons {buttons.Count}, height {fh:0}, container {cont.name} {(hlg!=null?$"horizontal layout, spacing {hlg.spacing}":"NO horizontal layout")}");
            }
            if(sq.GetSiblingIndex()!=0)sq.SetAsFirstSibling();
            {var sle=sq.GetComponent<LayoutElement>();if(sle!=null&&Math.Abs(sle.preferredWidth-fh)>0.5f){sle.preferredWidth=sle.minWidth=fh;sle.preferredHeight=sle.minHeight=fh;}}
            {var hlg=cont.GetComponent<HorizontalLayoutGroup>();if(hlg!=null&&hlg.spacing>10.5f)hlg.spacing=10f;}
            var labT=cont.Find("FA_ForceLabel");TextMeshProUGUI lab;
            // Lateralus 1 Dec 16:3x: the label goes above row A and below row B (it was at the right end of the row), left-aligned with the flags
            if(labT==null){lab=CardText(cont,"FA_ForceLabel",font,24f,Color.white,true);labT=lab.transform;}
            else lab=labT.GetComponent<TextMeshProUGUI>();
            {
                var lr=labT.GetComponent<RectTransform>();bool top=side==TeamSide.Alpha;var hl=cont.GetComponent<HorizontalLayoutGroup>();
                float x=(hl!=null?hl.padding.left:0)+fh+(hl!=null?hl.spacing:10f);   // after the A / B square
                Place(lr,top?new Vector2(0,1):Vector2.zero,top?new Vector2(0,1):Vector2.zero,top?Vector2.zero:new Vector2(0,1),new Vector2(x,top?4f:-4f),new Vector2(200,fh));
                lab.alignment=top?TextAlignmentOptions.BottomLeft:TextAlignmentOptions.TopLeft;
            }
            var allowed=Allowed(lobby,side);
            // Ranked lobbies: every nation on both sides (Lateralus 1 Dec 09:4x: "in ranked lobbies the host shouldn't be able to restrict
            // nations"). A restriction left from before is put back to ANY by the host, through the game's split flag, at most every 3 s.
            if(ranked&&host&&allowed.Count>0&&Time.unscaledTime>=nextRankedAny)
            {
                nextRankedAny=Time.unscaledTime+3f;
                foreach(var kv in buttons)if(IdOf(kv.Value,f)==0&&kv.Key!=null){f.OnCountrySelected(kv.Key.gameObject);MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES ranked: {side} [{string.Join("+",allowed)}] -> ANY");break;}
            }
            var text=allowed.Count==0?"ANY":string.Join(" + ",allowed.Select(i=>CountryCode.TryGetValue(i,out var c)?c:"#"+i));
            if(lab!=null&&lab.text!=text)lab.SetText(text);
            foreach(var kv in buttons)
            {
                var b=kv.Key;if(b==null||b.WasCollected||!b.gameObject.activeSelf)continue;
                int id=IdOf(kv.Value,f);bool on=id==0?allowed.Count==0:allowed.Contains(id);
                var bt=b.transform;
                var sel=bt.Find("FA_Sel");
                if(sel==null)
                {
                    var im=new GameObject("FA_Sel").AddComponent<Image>();im.rectTransform.SetParent(bt,false);im.sprite=FrameSprite();im.type=Image.Type.Sliced;im.color=SelGreen;im.raycastTarget=false;
                    im.rectTransform.anchorMin=Vector2.zero;im.rectTransform.anchorMax=Vector2.one;im.rectTransform.sizeDelta=new Vector2(4,4);
                    im.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;sel=im.transform;
                }
                if(sel.gameObject.activeSelf!=on)sel.gameObject.SetActive(on);
                var cg=b.GetComponent<CanvasGroup>()??b.gameObject.AddComponent<CanvasGroup>();float a=on?1f:0.45f;if(Math.Abs(cg.alpha-a)>0.01f)cg.alpha=a;
                var hit=bt.Find("FA_Hit");
                if(hit==null)
                {
                    var im=new GameObject("FA_Hit").AddComponent<Image>();im.rectTransform.SetParent(bt,false);im.color=new Color(0,0,0,0);im.raycastTarget=true;
                    im.rectTransform.anchorMin=Vector2.zero;im.rectTransform.anchorMax=Vector2.one;im.rectTransform.sizeDelta=Vector2.zero;
                    im.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                    var btn=im.gameObject.AddComponent<Button>();btn.targetGraphic=im;btn.transition=Selectable.Transition.None;
                    var fs=f;var gob=b.gameObject;var cid=id;var tside=side;
                    var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>ForceClick(fs,gob,tside,cid)));
                    forceClicks.Add(ua);btn.onClick.AddListener(ua);hit=im.transform;
                }
                if(hit.GetSiblingIndex()!=bt.childCount-1)hit.SetAsLastSibling();
                bool block=host||ranked;   // in ranked the overlay stays on for everyone and does nothing, so no one can restrict nations
                if(hit.gameObject.activeSelf!=block)hit.gameObject.SetActive(block);   // only the host changes the forces; others keep the game's (blocked) buttons
            }
        }
    }
    static void ForceClick(LobbyForcesSettings f,GameObject button,TeamSide side,int id)
    {
        try
        {
            var lobby=LobbyService();if(lobby==null||!lobby.IsHost||f==null||f.WasCollected||InRankedLobby)return;
            var cur=Allowed(lobby,side);var next=new List<int>(cur);
            if(id==0)next.Clear();else if(next.Contains(id))next.Remove(id);else next.Add(id);
            if(next.Count==0&&cur.Count==0)return;   // already ANY
            if(next.Count==0)
            {   // back to ANY: the game's own path, through the split flag
                GameObject any=null;foreach(var kv in f._countryButtons)if(IdOf(kv.Value,f)==0){any=kv.Key.gameObject;break;}
                if(any!=null)f.OnCountrySelected(any);
            }
            else if(next.Count==1){GameObject one=button;if(id!=next[0])foreach(var kv in f._countryButtons)if(IdOf(kv.Value,f)==next[0]){one=kv.Key.gameObject;break;}f.OnCountrySelected(one);}
            else
            {
                var arr=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Country>(next.Count);for(int i=0;i<next.Count;i++)arr[i]=(Country)(byte)next[i];
                lobby.ChangeLobbyTeamCountriesFilter(side,arr);
            }
            var nowList=next.Count==0?"ANY":string.Join("+",next);
            MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES {side}: [{(cur.Count==0?"ANY":string.Join("+",cur))}] -> sent [{nowList}]{(next.Count>1?" as one list":" via the game's button")}");
            pendingCheck=(side,nowList,Time.unscaledTime+3f);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_FORCES click: "+e.Message);}
    }
    static (TeamSide side,string sent,float at)? pendingCheck;
    static void ForcesCheck()
    {   // 3 s after a click: what the lobby holds now (shows whether the server took a list of two)
        if(pendingCheck is not { } p||Time.unscaledTime<p.at)return;pendingCheck=null;
        var lobby=LobbyService();if(lobby==null)return;var a=Allowed(lobby,p.side);var held=a.Count==0?"ANY":string.Join("+",a);
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_FORCES {p.side}: lobby now holds [{held}] (sent [{p.sent}]){(held==p.sent?"":" - NOT what was sent")}");
    }
}

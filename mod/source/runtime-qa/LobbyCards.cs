using HarmonyLib;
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
// - team header: a line under it with the three team averages (ArrowQueue's own "avg Elo" label is hidden; it would be the same number twice).
// Ratings: FA 1v1 / Team leaderboards from the FA lobby server (GetRankedLeaderboard, every 60 s in a lobby; no rating = "–"); vanilla Elo
// and Steam ids from ArrowQueue (Game.RatingOfClient / SteamIdOfClient / LobbyClients). The deck dropdown keeps its native height and
// stretches with the card. The wait list uses the same prefab but keeps the vanilla look (its panel is 360 units wide).
// Everything runs from a menu tick (every 0.5 s in a lobby), never from a Harmony patch on a lobby Init (LobbyFlags.cs: such a postfix
// left every new lobby on the loading screen). The lobby layout itself (team columns moved left and widened, faction rows scaled) is in
// LobbyLayout(); it logs every rect it touches so the first in-game test can correct the numbers.
static partial class RankedMenu
{
    // design units = the game's 1920 x 1080 canvas (his 2557 px screenshot = 1.332 x)
    const float CardW=495f,CardH=105f,CardAv=105f,SlotGap=36f;   // 36 = the deck dropdown (4 + 32) under each card, so cards sit 141 apart
    static readonly Color Gold=new(0.839f,0.675f,0.227f),GoldText=new(0.149f,0.118f,0.031f),PillRed=new(0.839f,0.204f,0.188f),CardGrey=new(0.66f,0.67f,0.66f);
    sealed class Pill{public RectTransform Rt;public Image Bg;public TextMeshProUGUI Label;public string Kind="";}
    sealed class CardUi{public RectTransform Root;public Pill Src,P2,P3;public TextMeshProUGUI SrcElo,E2,E3;public Sprite VanillaEp;public string VanillaRank;public bool EpSwapped;public string State="";}
    sealed class HeadUi{public RectTransform Rt;public Pill[] Pills;public TextMeshProUGUI[] Nums;public string State="";}
    static readonly Dictionary<IntPtr,CardUi> cards=new();
    static readonly Dictionary<IntPtr,HeadUi> heads=new();
    static readonly Dictionary<string,double> fa1=new(),faT=new();static string parsed1="",parsedT="";
    static float nextBoardsAsk=-100f,nextCardsPass;
    static MethodInfo mLobbyClients,mSteamOfClient,mRatingOfClient;
    static bool cardsBroken,layoutDone,layoutLogged;static Sprite pillSprite;static int styleLogs;

    public static void CardsInstall()
    {
        mLobbyClients=AccessTools.Method(tGame,"LobbyClients");mSteamOfClient=AccessTools.Method(tGame,"SteamIdOfClient");mRatingOfClient=AccessTools.Method(tGame,"RatingOfClient");
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_CARDS installed: lobby clients {mLobbyClients!=null}, steam ids {mSteamOfClient!=null}, vanilla Elo {mRatingOfClient!=null}");
    }
    static string SteamOf(ClientInfo c){try{var id=(ulong)mSteamOfClient.Invoke(null,new object[]{c.Id});return id==0?"":id.ToString(CultureInfo.InvariantCulture);}catch{return "";}}
    static double BaOf(ClientInfo c){try{return (float)mRatingOfClient.Invoke(null,new object[]{c.Id});}catch{return 0;}}
    static double? FaOf(Dictionary<string,double> d,string steam)=>steam.Length>0&&d.TryGetValue(steam,out var r)?r:null;
    static string Num(double? v)=>v is double d&&d>0?d.ToString("0",CultureInfo.InvariantCulture):"–";
    static double? AvgOf(IEnumerable<double?> v){var l=v.Where(x=>x is double d&&d>0).Select(x=>x!.Value).ToList();return l.Count==0?null:l.Average();}

    static void ParseBoards()
    {
        void One(string json,ref string last,Dictionary<string,double> d)
        {
            if(json.Length==0||json==last)return;last=json;d.Clear();
            try{foreach(var r in JsonDocument.Parse(json).RootElement.GetProperty("rows").EnumerateArray())d[r.GetProperty("steamId").GetString()??""]=r.GetProperty("rating").GetDouble();}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS leaderboard: "+e.Message);}
        }
        One(board1,ref parsed1,fa1);One(boardT,ref parsedT,faT);
    }

    // from RankedMenu.Tick, every frame
    static void CardsTick(float now)
    {
        if(cardsBroken||mLobbyClients==null)return;
        bool inLobby=false;try{inLobby=pInLobby.GetValue(null) is true;}catch{}
        if(!inLobby){if(cards.Count>0||heads.Count>0){cards.Clear();heads.Clear();}layoutDone=false;return;}
        if(now>=nextBoardsAsk){nextBoardsAsk=now+60f;AskBoards();}
        ParseBoards();
        if(now<nextCardsPass)return;nextCardsPass=now+0.5f;
        try
        {
            var roster=new List<(TeamSide side,string steam,double ba)>();
            if(mLobbyClients.Invoke(null,null) is System.Collections.IEnumerable list)
                foreach(var o in list)
                    if(o is ClientInfo c&&!c.IsBot&&(c.TeamSide==TeamSide.Alpha||c.TeamSide==TeamSide.Bravo))roster.Add((c.TeamSide,SteamOf(c),BaOf(c)));
            foreach(var p in UnityEngine.Object.FindObjectsOfType<TeamPanelPlayerInfo>())Card(p);
            var tv=UnityEngine.Object.FindObjectOfType<TeamPanelView>();
            if(tv!=null){Header(tv._team1Identifier,roster);Header(tv._team2Identifier,roster);if(!layoutDone)LobbyLayout(tv);}
        }
        catch(Exception e){cardsBroken=true;MelonLogger.Error("FREEDOM_ARROW_LOBBY_CARDS_FAILED: the lobby keeps the vanilla cards from now on. "+e.Message+"\n"+e.StackTrace);}
    }

    // ---------- one card ----------
    static void Card(TeamPanelPlayerInfo p)
    {
        if(p==null||p.WasCollected)return;
        var ci=p._clientInfo;if(ci==null)return;
        if(ci.TeamSide!=TeamSide.Alpha&&ci.TeamSide!=TeamSide.Bravo)return;   // wait list / observers keep the vanilla card
        var rt=p.GetComponent<RectTransform>();if(rt==null||p._playerName==null)return;
        if(!cards.TryGetValue(p.Pointer,out var c)||c.Root==null||c.Root.WasCollected){c=BuildCard(p,rt);cards[p.Pointer]=c;}
        Style(p,rt);
        Fill(p,c,ci);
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
        var patch=p._patch==null?null:Rt(p._patch.transform.parent);Place(patch,ML,ML,ML,new(CardAv,0),new(CardW-CardAv,CardH));
        if(p._patch!=null)Place(Rt(p._patch),p._patch.rectTransform.anchorMin,p._patch.rectTransform.anchorMax,p._patch.rectTransform.pivot,p._patch.rectTransform.anchoredPosition,new(CardW-CardAv,CardH));
        if(p._patchIcon!=null){Place(Rt(p._patchIcon),ML,ML,ML,new(CardAv,0),new(CardW-CardAv,CardH));var col=p._patchIcon.color;if(col.a>0.46f){col.a=0.45f;p._patchIcon.color=col;}}
        var name=p._playerName;Place(name.rectTransform,TL,TL,TL,new(CardAv+10,-6),new(300,28));
        if(name.fontSize<20.5f){name.fontSize=21f;name.fontStyle|=FontStyles.Bold;name.enableAutoSizing=false;name.overflowMode=TextOverflowModes.Ellipsis;}
        if(p._country!=null)Place(Rt(p._country),TR,TR,TR,new(-6,-6),new(64,30));
        if(p._spec2!=null)Place(Rt(p._spec2),TR,TR,TR,new(-78,-8),new(28,28));
        if(p._spec1!=null)Place(Rt(p._spec1),TR,TR,TR,new(-110,-8),new(28,28));
        var lv=p._playerLevel;if(lv!=null){Place(lv.rectTransform,TR,TR,TR,new(-146,-12),new(90,18));if(lv.alignment!=TextAlignmentOptions.MidlineRight){lv.alignment=TextAlignmentOptions.MidlineRight;lv.color=CardGrey;lv.fontSize=12f;}}
        if(p._epaulet!=null)Place(Rt(p._epaulet),BL,BL,BL,new(CardAv+10,30),new(20,36));
        if(p._epauletLevel!=null)Place(Rt(p._epauletLevel),BL,BL,BL,new(CardAv+31,30),new(12,36));
        var rk=p._playerRankName;if(rk!=null){Place(rk.rectTransform,BL,BL,BL,new(CardAv+49,36),new(200,24));if(rk.fontSize<15.5f){rk.fontSize=16f;rk.fontStyle|=FontStyles.Bold;rk.color=Color.white;rk.overflowMode=TextOverflowModes.Ellipsis;rk.enableWordWrapping=false;}}
        if(p._playerRating!=null&&p._playerRating.gameObject.activeSelf)p._playerRating.gameObject.SetActive(false);   // the numbers are ours
        if(p._readyIndicator!=null)Place(p._readyIndicator.GetComponent<RectTransform>(),BR,BR,BR,new(-8,8),new(32,32));   // the game's tick: grey, green when ready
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
        // vanilla rank = the epaulet the game put on the card; FA ranks from the bands. The highest wins; ties go BA, then 1v1, then Team.
        string epName="";try{epName=c.VanillaEp?.name??p._epaulet?.sprite?.name??"";}catch{}
        int vIdx=EpIndex(epName,out int set);
        int l1=f1 is double d1&&d1>0?Level(d1,0):0,lt=ft is double dt&&dt>0?Level(dt,0):0;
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
                if(s!=null){p._epaulet.sprite=s;p._epaulet.preserveAspect=true;c.EpSwapped=true;}
                if(p._epauletLevel!=null&&p._epauletLevel.gameObject.activeSelf)p._epauletLevel.gameObject.SetActive(false);
                if(p._playerRankName!=null){var rn=RankName(top,set);if(p._playerRankName.text!=rn)p._playerRankName.SetText(rn);}
            }
            else if(c.EpSwapped)
            {
                c.EpSwapped=false;
                if(p._epaulet!=null&&c.VanillaEp!=null)p._epaulet.sprite=c.VanillaEp;
                if(p._epauletLevel!=null)p._epauletLevel.gameObject.SetActive(true);
                if(p._playerRankName!=null&&c.VanillaRank!=null)p._playerRankName.SetText(c.VanillaRank);
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_CARDS epaulet: "+e.Message);}
        // middle line: rank name, then the source pill and that Elo (y 36..60 from the bottom)
        float rx=CardAv+49f,rw=0;
        try{if(p._playerRankName!=null)rw=Mathf.Min(200f,Mathf.Ceil(p._playerRankName.GetPreferredValues(p._playerRankName.text??"").x));}catch{}
        float x=rx+rw+8f;
        x+=SetPill(c.Src,src,new Vector2(x,37),true)+6f;
        SetNum(c.SrcElo,Num(topElo),new Vector2(x,37),true);
        // bottom line: the other two ratings (y 6..28)
        var rest=new List<(string kind,double? v)>();
        if(src!="BA")rest.Add(("BA",ba>0?ba:null));if(src!="FA 1v1")rest.Add(("FA 1v1",f1));if(src!="FA Team")rest.Add(("FA Team",ft));
        x=CardAv+10f;
        x+=SetPill(c.P2,rest[0].kind,new Vector2(x,7),true)+6f;x+=SetNum(c.E2,Num(rest[0].v),new Vector2(x,7),true)+14f;
        x+=SetPill(c.P3,rest[1].kind,new Vector2(x,7),true)+6f;SetNum(c.E3,Num(rest[1].v),new Vector2(x,7),true);
    }

    // ---------- team header: the three averages under FRIENDLY / ENEMY FORCES ----------
    static void Header(TeamIdentifier ti,List<(TeamSide side,string steam,double ba)> roster)
    {
        if(ti==null||ti.WasCollected||!ti.gameObject.activeInHierarchy)return;
        var rt=ti.GetComponent<RectTransform>();if(rt==null)return;
        if(rt.sizeDelta.x>0&&Math.Abs(rt.sizeDelta.x-CardW)>0.5f&&rt.anchorMin.x==rt.anchorMax.x)rt.sizeDelta=new Vector2(CardW,rt.sizeDelta.y);   // header as wide as the cards
        for(int i=0;i<rt.childCount;i++){var ch=rt.GetChild(i);if(ch.name=="ArrowQueue_TeamElo"&&ch.gameObject.activeSelf)ch.gameObject.SetActive(false);}   // ours shows BA too
        if(!heads.TryGetValue(ti.Pointer,out var h)||h.Rt==null||h.Rt.WasCollected)
        {
            for(int i=rt.childCount-1;i>=0;i--){var ch=rt.GetChild(i);if(ch.name=="FA_TeamAvg")UnityEngine.Object.Destroy(ch.gameObject);}
            var go=new GameObject("FA_TeamAvg");var r=go.AddComponent<RectTransform>();r.SetParent(rt,false);
            r.anchorMin=r.anchorMax=BL;r.pivot=TL;r.anchoredPosition=new Vector2(2,-4);r.sizeDelta=new Vector2(CardW,22);
            go.AddComponent<LayoutElement>().ignoreLayout=true;
            var font=ti._title!=null?ti._title.font:null;
            var lab=CardText(r,"FA_Num",font,13f,CardGrey,false);lab.SetText("avg");lab.rectTransform.sizeDelta=new Vector2(30,22);
            h=new HeadUi{Rt=r,Pills=new[]{MakePill(r,font),MakePill(r,font),MakePill(r,font)},Nums=new[]{CardText(r,"FA_Num",font,15f,Color.white,true),CardText(r,"FA_Num",font,15f,Color.white,true),CardText(r,"FA_Num",font,15f,Color.white,true)}};
            heads[ti.Pointer]=h;
        }
        var team=roster.Where(x=>x.side==ti.TeamSide).ToList();
        var vals=new[]{Num(AvgOf(team.Select(x=>(double?)x.ba))),Num(AvgOf(team.Select(x=>FaOf(fa1,x.steam)))),Num(AvgOf(team.Select(x=>FaOf(faT,x.steam))))};
        var state=string.Join("|",vals);if(state==h.State)return;h.State=state;
        float x=34f;var kinds=new[]{"BA","FA 1v1","FA Team"};
        for(int i=0;i<3;i++){x+=SetPill(h.Pills[i],kinds[i],new Vector2(x,0),true)+6f;x+=SetNum(h.Nums[i],vals[i],new Vector2(x,0),true)+14f;}
    }

    // ---------- the lobby itself: columns left and wider, faction rows smaller ----------
    // Measured on his 2557 x 1388 screenshot (x 1.332): vanilla columns start at 568 / 1049 units and are 317 wide; proposal A puts them at
    // 435 / 953, 495 wide (chat starts at 1478, the left panel ends at 390). The faction rows (FRIENDLY / ENEMY FORCES + flags) are scaled
    // to 0.68. Each rect is logged once so the first in-game test can correct these numbers.
    static void LobbyLayout(TeamPanelView tv)
    {
        layoutDone=true;
        try
        {
            void Col(TeamIdentifier id,Transform container,float dx)
            {
                if(id==null||container==null)return;
                var idRt=id.GetComponent<RectTransform>();var cRt=container.GetComponent<RectTransform>();
                var colT=idRt!=null&&cRt!=null&&idRt.parent==cRt.parent?idRt.parent:null;var col=colT==null?null:colT.GetComponent<RectTransform>();
                if(!layoutLogged){foreach(var r in new[]{idRt,cRt,col})if(r!=null)MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_LAYOUT {r.name}: anchors {r.anchorMin}-{r.anchorMax} pivot {r.pivot} pos {r.anchoredPosition} size {r.sizeDelta} rect {r.rect.width:0}x{r.rect.height:0} parent {r.parent?.name} layout {(r.parent?.GetComponent<HorizontalLayoutGroup>()!=null?"H":"")}{(r.parent?.GetComponent<VerticalLayoutGroup>()!=null?"V":"")}");}
                var target=col??cRt;
                var hlg=target.parent==null?null:target.parent.GetComponent<HorizontalLayoutGroup>();
                if(hlg!=null)
                {   // the columns are laid out by the game: give each the new width and let the row keep its own padding
                    var le=target.GetComponent<LayoutElement>()??target.gameObject.AddComponent<LayoutElement>();le.preferredWidth=CardW;le.minWidth=CardW;
                    if(hlg.spacing>23f)hlg.spacing=23f;
                }
                else
                {
                    target.anchoredPosition+=new Vector2(dx,0);
                    if(target.anchorMin.x==target.anchorMax.x)target.sizeDelta=new Vector2(CardW,target.sizeDelta.y);
                }
                if(col!=null&&cRt.anchorMin.x==cRt.anchorMax.x&&Math.Abs(cRt.sizeDelta.x-CardW)>0.5f)cRt.sizeDelta=new Vector2(CardW,cRt.sizeDelta.y);
            }
            Col(tv._team1Identifier,tv._team1Container,-133f);Col(tv._team2Identifier,tv._team2Container,-96f);
            var ls=UnityEngine.Object.FindObjectOfType<LobbySettings>();
            var forces=ls==null?null:ls._forcesContainer;
            if(forces!=null)
            {
                var fr=forces.GetComponent<RectTransform>();
                if(!layoutLogged&&fr!=null)MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_LAYOUT forces: anchors {fr.anchorMin}-{fr.anchorMax} pivot {fr.pivot} pos {fr.anchoredPosition} size {fr.sizeDelta} rect {fr.rect.width:0}x{fr.rect.height:0} parent {fr.parent?.name}");
                if(forces.localScale.x>0.69f)forces.localScale=new Vector3(0.68f,0.68f,1f);
            }
            layoutLogged=true;
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_LOBBY_LAYOUT: "+e.Message);}
    }
}

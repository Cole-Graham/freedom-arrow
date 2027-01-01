using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Client.Ecs.UI.MainMenu;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Arsenal.ArmyBuilder;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace FreedomArrow;
// Ranked menu in the game's own UI (Lateralus 22 Nov 2026: "it should be worked into the vanilla menu designs, similar to how the mod's
// multiplayer/mod game menu works"). Same approach as ArrowQueue's Mod game page (ModTab/ModPage): a page object placed next to the
// main menu tabs' content (sibling of MainMenuButton._showTargetContent, same anchors), built from uGUI images, buttons and
// TextMeshPro text in the game's own font. Opening it deselects the game's tabs (their content hides, the top bar and the top-right
// block stay); a game tab click hides it; BACK reopens the Play tab. The layout is the ranked menu's 1600-unit design, scaled to the
// space under the tab row. Data changes rebuild the page (at most a few times a second). If the page cannot be attached, the old
// overlay menu opens instead and the reason is logged (FREEDOM_ARROW_RANKED_PAGE).
static partial class RankedMenu
{
    static GameObject page;static RectTransform root;static MainMenuButtonControling ctl;static TMP_FontAsset font;
    static bool pageShown,pageFailed,reselecting;
    static string sig="";static float nextSig;
    static readonly List<UnityEngine.Events.UnityAction> keep=new();
    const float DW=1600,DH=850;

    public static void InstallPage(HarmonyLib.Harmony h)
    {
        var m=AccessTools.Method(typeof(MainMenuButtonControling),"OnMainMenuButtonClick");
        if(m!=null)h.Patch(m,prefix:new HarmonyMethod(typeof(RankedMenu),nameof(GameTabClicked)));
    }
    static void GameTabClicked(){if(pageShown&&!reselecting)HidePage("game tab clicked",false);}

    static bool Alive(UnityEngine.Object o)=>o!=null&&!o.WasCollected;
    static bool Attach()
    {
        if(Alive(page)&&Alive(root))return true;
        ctl=UnityEngine.Object.FindObjectOfType<MainMenuButtonControling>();
        if(ctl==null)throw new InvalidOperationException("no MainMenuButtonControling");
        var buttons=ctl._buttons;GameObject content=null;MainMenuButton anyButton=null;
        for(int i=0;buttons!=null&&i<buttons.Length;i++){var b=buttons[i];if(b==null)continue;anyButton??=b;if(content==null&&b._showTargetContent!=null)content=b._showTargetContent;}
        if(content==null||anyButton==null)throw new InvalidOperationException("no tab content to sit next to");
        font=anyButton._buttonText!=null?anyButton._buttonText.font:null;
        page=new GameObject("FA_RankedPage");
        var prt=page.AddComponent<RectTransform>();prt.SetParent(content.transform.parent,false);
        var crt=content.GetComponent<RectTransform>();
        if(crt!=null){prt.anchorMin=crt.anchorMin;prt.anchorMax=crt.anchorMax;prt.pivot=crt.pivot;prt.offsetMin=crt.offsetMin;prt.offsetMax=crt.offsetMax;}
        else{prt.anchorMin=Vector2.zero;prt.anchorMax=Vector2.one;prt.offsetMin=prt.offsetMax=Vector2.zero;}
        page.SetActive(true);Canvas.ForceUpdateCanvases();
        // Under the tab row, like ArrowQueue's PlaceBody: top = tab row bottom - 30, left = tab row left, 60 right / 50 bottom margin.
        var corners=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        anyButton.transform.parent.GetComponent<RectTransform>().GetWorldCorners(corners);
        var tl=prt.InverseTransformPoint(corners[0]);var r=prt.rect;
        float left=Mathf.Max(r.xMin+40,tl.x),top=Mathf.Min(r.yMax-40,tl.y-64),right=r.xMax-60,bottom=r.yMin+40;
        // Dark backdrop from 40 units under the tab row (Lateralus 22 Nov: "pulled down to this green line"), so the top bar and the
        // top-right block stay as they are; the body starts 24 units lower again for padding.
        var bg=new GameObject("Backdrop");var brt=bg.AddComponent<RectTransform>();brt.SetParent(prt,false);
        brt.anchorMin=brt.anchorMax=new Vector2(0,1);brt.pivot=new Vector2(0,1);
        brt.anchoredPosition=new Vector2(0,top+24-r.yMax);brt.sizeDelta=new Vector2(r.width,top+24-r.yMin);
        var bgi=bg.AddComponent<Image>();bgi.color=new Color(0.02f,0.03f,0.04f,0.86f);bgi.raycastTarget=true;
        var go=new GameObject("Body");root=go.AddComponent<RectTransform>();root.SetParent(prt,false);
        root.anchorMin=root.anchorMax=new Vector2(0,1);root.pivot=new Vector2(0,1);
        float w=right-left,hgt=top-bottom,sc=Mathf.Min(w/DW,hgt/DH);
        root.anchoredPosition=new Vector2(left-r.xMin+(w-DW*sc)/2,top-r.yMax);root.sizeDelta=new Vector2(DW,DH);root.localScale=new Vector3(sc,sc,1);
        page.SetActive(false);
        MelonLogger.Msg($"FREEDOM_ARROW_RANKED_PAGE attached next to '{content.name}' in '{content.transform.parent.name}': page {r.width:0}x{r.height:0}, body {w:0}x{hgt:0} at {left:0},{top:0}, scale {sc:0.00}, font {(font!=null?font.name:"default")}");
        return true;
    }
    // true when the page took over; false -> the overlay menu opens instead
    static bool ShowPage()
    {
        if(pageFailed)return false;
        try
        {
            Attach();
            try{var mt=AccessTools.TypeByName("ArrowQueue.ModTab");if(mt!=null&&AccessTools.Property(mt,"Shown")?.GetValue(null) is true)AccessTools.Method(mt,"Hide")?.Invoke(null,null);}catch{}
            ModLobbiesPage.Page.Hide("Ranked page opened");   // menu overhaul: one full page at a time
            var buttons=ctl._buttons;
            for(int i=0;buttons!=null&&i<buttons.Length;i++)if(buttons[i]!=null)buttons[i].Selected=false;
            page.SetActive(true);page.transform.SetAsLastSibling();
            pageShown=true;sig="";tab=0;selRow=-1;picking=false;nextAsk=nextBoard=-100f;
            MelonLogger.Msg("FREEDOM_ARROW_RANKED_PAGE shown");
            return true;
        }
        catch(Exception e){pageFailed=true;MelonLogger.Error("FREEDOM_ARROW_RANKED_PAGE failed, the overlay menu is used instead: "+e);return false;}
    }
    static void HidePage(string why,bool backToPlay)
    {
        if(!pageShown)return;
        pageShown=false;picking=false;
        if(Alive(page))page.SetActive(false);
        MelonLogger.Msg("FREEDOM_ARROW_RANKED_PAGE hidden: "+why);
        if(backToPlay&&Alive(playButton)){reselecting=true;try{playButton.InvokeClick();}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_PAGE back to Play: "+e.Message);}reselecting=false;}
    }
    internal static void HideForFaPage(string why)=>HidePage(why,false);
    static void PageTick()
    {
        if(!pageShown)return;
        if(ModLobbiesPage.Page.Shown){HidePage("Mod Lobbies opened",false);return;}
        if(!Alive(page)){pageShown=false;return;}
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"){HidePage("menu scene left",false);return;}
        try{if(pInLobby.GetValue(null) is true){HidePage("joined a lobby",false);return;}}catch{}
        try{var mt=AccessTools.TypeByName("ArrowQueue.ModTab");if(mt!=null&&AccessTools.Property(mt,"Shown")?.GetValue(null) is true){HidePage("Mod game page opened",false);return;}}catch{}
        var now=Time.unscaledTime;
        if(now>=nextAsk){nextAsk=now+5f;Ask();}
        if(tab==1&&now>=nextBoard){nextBoard=now+30f;AskBoards();}
        if(tab==2&&now>=nextOnline){nextOnline=now+5f;FetchOnline();}
        if(now<nextSig)return;nextSig=now+0.25f;
        var s=Signature(now);
        if(s==sig)return;
        sig=s;
        try{Build(now);}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_RANKED_PAGE build: "+e);}
    }
    static string Signature(float now)
    {
        bool active=false;try{active=pActive.GetValue(null) is true;}catch{}
        var cur=fPartyCurrent?.GetValue(null);
        string party=cur==null?"":string.Join(",",((Traverse.Create(cur).Property("members").GetValue() as Array)?.Cast<object>()??Array.Empty<object>()).Select(m=>P(m,"steamId")+P(m,"state")))+"/"+P(cur,"leader");
        string inc=string.Join(",",Arr(fIncoming).Select(i=>P(i,"partyId")));
        // the Who is online tab redraws when anyone's state changes; the other tabs only need the count
        string online="";try{var ps=OnlinePlayers();online=tab==2?OnlineSig():ps.Length.ToString();}catch{}
        return $"{tab}|{queue}|{boardLadder}|{selRow}|{boardTop}|{set}|{vanillaSet}|{meHash}|{SeasonSig()}|{board1.GetHashCode()}|{boardT.GetHashCode()}|{party}|{inc}|{active}|{(active?(int)(now-searchFrom):0)}|{picking}|{pickTop}|{pickTab}|{online}|{(now<noteUntil?note:"")}|{error}";
    }

    // ---------- uGUI kit (design units, origin top-left of the body) ----------
    static Transform cur;
    static RectTransform Node(string name,float x,float y,float w,float h)
    {
        var go=new GameObject(name);var rt=go.AddComponent<RectTransform>();rt.SetParent(cur,false);
        rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(w,h);
        return rt;
    }
    static Image Img(float x,float y,float w,float h,Color c,bool ray=false){var i=Node("Img",x,y,w,h).gameObject.AddComponent<Image>();i.color=c;i.raycastTarget=ray;return i;}
    static void Frm(float x,float y,float w,float h,Color c,float t=1){Img(x,y,w,t,c);Img(x,y+h-t,w,t,c);Img(x,y,t,h,c);Img(x+w-t,y,t,h,c);}
    static TextMeshProUGUI Txt(float x,float y,float w,float h,string s,float size,Color c,bool bold=false,TextAlignmentOptions a=TextAlignmentOptions.MidlineLeft,bool wrap=false)
    {
        var t=Node("Txt",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        if(font!=null)t.font=font;
        t.fontSize=size;t.color=c;t.alignment=a;t.raycastTarget=false;t.enableWordWrapping=wrap;t.overflowMode=TextOverflowModes.Ellipsis;t.richText=false;
        if(bold)t.fontStyle=FontStyles.Bold;
        t.text=s??"";return t;
    }
    static Button Click(float x,float y,float w,float h,Action a,Image look=null)
    {
        var img=look??Img(x,y,w,h,new Color(0,0,0,0),true);img.raycastTarget=true;
        var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;
        var cb=b.colors;cb.highlightedColor=new Color(1.25f,1.25f,1.25f,1);cb.pressedColor=new Color(0.8f,0.8f,0.8f,1);cb.selectedColor=Color.white;b.colors=cb;
        var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>{try{a();sig="";}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_PAGE click: "+e.Message);}}));
        keep.Add(ua);b.onClick.AddListener(ua);return b;
    }
    static void Choice(float x,float y,float w,float h,string label,bool on,float size,Action a)
    {
        var bg=Img(x,y,w,h,on?new Color(0.36f,0.06f,0.08f,0.95f):new Color(0,0,0,0.6f),true);
        Frm(x,y,w,h,on?Red:new Color(1,1,1,0.2f));
        Txt(x,y,w,h,label,size,Color.white,on,TextAlignmentOptions.Center);
        Click(x,y,w,h,a,bg);
    }
    static readonly Dictionary<Texture2D,Sprite> sprites=new();
    static Sprite Spr(Texture2D t){if(t==null)return null;if(!sprites.TryGetValue(t,out var s)||s==null||s.WasCollected){s=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(0.5f,0.5f));s.hideFlags=HideFlags.DontUnloadUnusedAsset;sprites[t]=s;}return s;}
    static void Pic(float x,float y,float w,float h,Texture2D t,bool fit=true){if(t==null)return;var i=Img(x,y,w,h,Color.white);i.sprite=Spr(t);i.preserveAspect=fit;}
    static void EpImg(float x,float y,float w,float h,int s,int lv){if(s==4){Txt(x,y,w,h,"PLA",Math.Min(14,h*0.4f),new Color(1f,0.8f,0.2f),true,TextAlignmentOptions.Center);return;}Pic(x,y,w,h,Ep(s,lv));}
    static void Head(float x,float y,float w,string s)=>Txt(x,y,w,30,s,19,Color.white,true);
    static void HLine(float x,float y,float w)=>Img(x,y,w,1,new Color(1,1,1,0.1f));

    static void Build(float now)
    {
        for(int i=root.childCount-1;i>=0;i--){var c=root.GetChild(i).gameObject;if(Alive(rankedKeep)&&c.Pointer==rankedKeep.gameObject.Pointer)continue;UnityEngine.Object.Destroy(c);}
        keep.Clear();cur=root;
        JsonElement me=default;bool have=false;
        try{if(meJson.Length>0){me=JsonDocument.Parse(meJson).RootElement;have=true;}}catch{}
        // sub-tabs
        // Lateralus 23 Nov 2026: "can we add a 'Who is online' tab to the ranked menu, similar to the menu of the same name that exists in the
        // mod lobbies menu". Same data as the mod lobbies' list (ArrowQueue Api.Online, refreshed every 5 s while the tab is open).
        string[] tabs={"Ranked","Leaderboard","Who is online"};float[] widths={170,310,330};float tx=0;
        for(int i=0;i<tabs.Length;i++)
        {
            bool on=i==tab;float w=widths[i];int k=i;
            Txt(tx,0,w,52,tabs[i],34,on?Color.white:new Color(0.75f,0.75f,0.75f),on).overflowMode=TextOverflowModes.Overflow;
            Img(tx,56,w-26,on?3:2,on?Color.white:new Color(1,1,1,0.28f));
            Click(tx,0,w,60,()=>{tab=k;selRow=-1;nextBoard=-100f;nextOnline=-100f;onlineTop=0;});
            tx+=w+20;
        }
        if(tab!=2)SeasonTop(me,have);
        if(TestHub)Txt(0,806,520,24,"TEST SERVER · ratings here are test ratings",14,new Color(1f,0.75f,0.3f),true);   // bottom left since 29 Dec 2026: the season has the top right corner
        if(tab==0)RankedBody(me,have,now);else if(tab==1)BoardBody(me,have);else DrawOnline(root,RankedKeep(),0,76,DW,720,true);
        if(tab!=2)HideSearch(rankedKeep);
        if(error.Length>0)Txt(0,782,900,24,error,15,new Color(1f,0.55f,0.5f));
        Frm(700,812,30,20,new Color(0.75f,0.75f,0.75f));Txt(700,812,30,20,"esc",12,new Color(0.75f,0.75f,0.75f),false,TextAlignmentOptions.Center);
        Txt(738,806,90,32,"BACK",20,Color.white,true);
        Click(690,804,150,36,()=>HidePage("Back",true));
        if(picking)Picker(now,me,have);
    }

    static string[] PoolFor(JsonElement me,bool have,string f)
    {
        try{if(have&&me.TryGetProperty("pools",out var p)&&p.TryGetProperty(f,out var a))return a.EnumerateArray().Select(x=>x.GetString()??"").ToArray();}catch{}
        return MapSizes.RankedBases(f).ToArray();   // 0.9.6: the map list (MapSizes.cs) when the hub sends no pools
    }
    static int CooldownSec(JsonElement me,bool have){try{if(have&&me.TryGetProperty("extra",out var x))return Math.Max(0,x.GetProperty("cooldownSec").GetInt32()-(int)(DateTime.UtcNow-askedAt).TotalSeconds);}catch{}return 0;}
    // Search status under FIND MATCH (Lateralus 22 Nov: "show various messages each time the matchmaker is widening the gap"). The hub
    // sends the seconds waited and the rating gap it allows now per format (GetRanked.search; widens from +-100, +-150 for 4v4, every
    // second, any rating after 3 minutes). The wording changes at each 30 s step so a widening is visible.
    static readonly string[] Widening={"Expanding search","Widening the rating range","Looking further afield","Expanding search further","Widening the range again"};
    static string SearchStatus(JsonElement me,bool have)
    {
        try
        {
            if(!have||!me.TryGetProperty("search",out var s)||s.ValueKind!=JsonValueKind.Object)return null;
            int w=s.GetProperty("waitSec").GetInt32()+(int)(DateTime.UtcNow-askedAt).TotalSeconds,any=s.GetProperty("anyAfterSec").GetInt32();
            if(w>=any)return "Searching all ratings: the next players who search will be matched with you";
            var parts=new List<string>();
            foreach(var g in s.GetProperty("gaps").EnumerateObject())
                parts.Add((g.Value.ValueKind==JsonValueKind.Number?"+/-"+g.Value.GetInt32():"any rating")+(queue=="rteam"?" ("+g.Name+")":""));
            var range=string.Join(" · ",parts);
            if(w<20)return "Looking for players near your rating: "+range;
            var step=Math.Min(Widening.Length-1,(w-20)/30);
            return $"{Widening[step]}... now {range} · all ratings in {(any-w)/60}:{(any-w)%60:00}";
        }
        catch{return null;}
    }
    static void RankedBody(JsonElement me,bool have,float now)
    {
        var dim=new Color(0.75f,0.75f,0.75f);
        bool active=false;try{active=pActive.GetValue(null) is true;}catch{}
        Head(0,86,470,"FIND A RANKED MATCH");
        Choice(0,126,230,42,"1v1",queue=="r1v1",18,()=>{if(!(pActive.GetValue(null) is true))queue="r1v1";});
        Choice(240,126,230,42,"Team · 2v2 / 3v3 / 4v4",queue=="rteam",18,()=>{if(!(pActive.GetValue(null) is true))queue="rteam";});
        void Row(float y,float h,string l,string v){Txt(0,y,150,h,l,16,dim);Txt(142,y,328,h,v,15,Color.white,false,TextAlignmentOptions.MidlineRight,true);HLine(0,y+h,470);}
        Row(182,36,"Queue",queue=="r1v1"?"Solo only · 1v1 ladder":"Solo or group · 2v2, 3v3 or 4v4 · team ladder");
        Row(220,36,"Rules","FA "+Runtime.DiagnosticPackageVersion+" · conquest 300");
        // Lateralus 3 Dec 2026 ("remove the default deck system ... the vanilla game already has logic for swapping out invalid decks"): no
        // default deck; the deck is picked in the ranked lobby with the game's own deck list.
        Row(258,38,"Deck","Pick it in the ranked lobby · 60 s · enemy decks hidden");
        HLine(0,296,470);
        int party=1;string leader="";
        try{var pr=fPartyNews?.GetValue(null);var pv=pr==null?null:Traverse.Create(pr).Property("party").GetValue();if(pv!=null){party=Math.Max(1,(Traverse.Create(pv).Property("members").GetValue() as Array)?.Length??1);leader=Traverse.Create(pv).Property("leader").GetValue<string>()??"";}}catch{}
        // FIND MATCH with the FA patch
        if(active)
        {
            var b=Img(0,312,470,64,new Color(0.22f,0.22f,0.24f,0.95f),true);Frm(0,312,470,64,new Color(1,1,1,0.25f));
            var secs=(int)Math.Max(0,now-searchFrom);
            Txt(0,312,470,64,$"SEARCHING  {secs/60}:{secs%60:00}   ·   CANCEL",24,Color.white,true,TextAlignmentOptions.Center);
            Click(0,312,470,64,()=>{mStop.Invoke(null,new object[]{true,false});MelonLogger.Msg("FREEDOM_ARROW_RANKED search cancelled");},b);
        }
        else
        {
            // disabled (grey, with the reason) unless I lead (or am solo)
            string why=null;
            if(season is SeasonClock over&&over.Ended(DateTime.UtcNow))why=FaUi.T("The season has ended. Ranked opens again with the next season","本赛季已结束，下赛季重新开放排位");
            else if(InGameLobby())why="Leave your current lobby before searching ranked";
            else if(party>1&&leader!=MySteam())why="Only the group leader can start the search";
            else if(queue=="rteam"&&party>MaxGroup)why=$"Ranked groups are up to {MaxGroup} players (largest game 4v4)";
            else if(CooldownSec(me,have) is int cd&&cd>0)why=$"Ranked cooldown: {cd/3600}:{cd/60%60:00}:{cd%60:00} left (you left a ranked match)";
            var b=Img(0,312,470,64,why==null?Red:new Color(0.25f,0.25f,0.27f,0.95f),why==null);
            if(why==null)Img(0,312,470,28,new Color(1,1,1,0.07f));
            Frm(0,312,470,64,why==null?new Color(1f,0.55f,0.55f,0.6f):new Color(1,1,1,0.15f));
            Pic(118,323,42,42,patch);
            Txt(176,312,290,64,"FIND MATCH",30,why==null?Color.white:new Color(0.6f,0.6f,0.6f),true);
            if(why==null)Click(0,312,470,64,()=>{searchFrom=Time.unscaledTime;Find(party,leader,Time.unscaledTime);},b);
            else Txt(0,382+24,470,24,why,14,new Color(1f,0.6f,0.55f),true,TextAlignmentOptions.Center);
        }
        int searching=0;try{if(have)searching=me.GetProperty("searching").GetProperty(queue).GetInt32();}catch{}
        Txt(0,382,470,24,$"{searching} {(searching==1?"player":"players")} searching {(queue=="r1v1"?"1v1":"team games")}",14,dim,false,TextAlignmentOptions.Center);
        // a fresh note (invite sent, refusal) takes the line for its few seconds; otherwise the search status (two lines at most, above GROUP at 440)
        if(now<noteUntil)Txt(0,406,470,30,note,14,new Color(1f,0.75f,0.3f),false,TextAlignmentOptions.Center,true);
        else if(active){var st=SearchStatus(me,have);if(st!=null)Txt(0,404,470,34,st,13,new Color(1f,0.82f,0.45f),true,TextAlignmentOptions.Top,true);}
        if(queue=="rteam")GroupBody();

        // your rank
        var lad=Ladder(queue);var m=Mine(me,have,lad);int s=Set;
        Head(532,86,440,$"YOUR RANK · {(lad=="1v1"?"1V1":"TEAM")} · {SeasonLabel(me,have)}");
        Img(532,127,440,186,new Color(0,0,0,0.5f));Frm(532,127,440,186,new Color(1,1,1,0.08f));
        EpImg(550,140,86,160,s,m.level);
        Txt(658,156,300,48,RankName(m.level,s),34,Color.white,true);
        Txt(658,206,44,30,"Elo",22,Green);Txt(702,206,200,30,$"{m.rating:0}",22,new Color(0.92f,0.92f,0.92f));
        Txt(658,242,300,24,$"Rank {m.level} of 20 · "+(m.place>0?$"{Ord(m.place)} on the leaderboard":"not placed yet"),14,dim);
        var bd=Band(m.rating,m.level);float frac=m.level>=18?1f:(float)Math.Clamp((m.rating-bd.from)/Math.Max(1,bd.to-bd.from),0,1);
        Img(532,330,440,8,new Color(1,1,1,0.15f));if(frac>0)Img(532,330,440*frac,8,Color.white);
        Txt(532,342,220,22,$"{RankName(m.level,s)} {bd.from:0}",14,dim);
        Txt(752,342,220,22,m.level>=18?"top band":$"{bd.to-m.rating:0} to {RankName(bd.next,s)} ({bd.to:0})",14,dim,false,TextAlignmentOptions.MidlineRight);
        int games=m.wins+m.losses;
        void Stat(float x,string v,string l){Img(x,379,140,62,new Color(0,0,0,0.42f));Txt(x+10,383,130,30,v,22,Color.white,true);Txt(x+10,413,130,22,l,13,dim);}
        Stat(532,games.ToString(),"Ranked matches");Stat(682,games>0?$"{100.0*m.wins/games:0}%":"-","Win rate");Stat(832,$"{m.best:0}","Best Elo");
        for(int i=0;i<5;i++)
        {
            float x=532+i*89.5f;bool on=i==s;int k=i;
            var b=Img(x,460,82,90,new Color(0,0,0,on?0.62f:0.42f),i<4);
            Frm(x,460,82,90,on?Green:new Color(1,1,1,0.1f),on?2:1);
            EpImg(x+26,468,30,50,i,Math.Max(1,m.level));
            Txt(x,522,82,22,SetNames[i]+(i==4?" (soon)":""),12,i==4?dim:Color.white,false,TextAlignmentOptions.Center);
            if(i<4)Click(x,460,82,90,()=>{set=k;SaveSettings();MelonLogger.Msg("FREEDOM_ARROW_RANKED set "+SetNames[k]);},b);
        }
        Txt(532,556,440,36,set<0?$"Following your vanilla epaulet ({SetNames[s]}). The set only changes how your rank looks.":"The epaulet set only changes how your rank looks; the rank is the same.",13,dim,false,TextAlignmentOptions.TopLeft,true);

        // map pool (Lateralus 22 Nov: up to 12 maps per size, so up to 24 for Team): 3 columns x 4 rows per size, names from the hub
        Head(1032,86,460,"MAP POOL");
        float py=120;
        foreach(var f in queue=="r1v1"?new[]{"1v1"}:new[]{"2v2","3v3","4v4"})
        {
            var maps=PoolFor(me,have,f);
            if(queue!="r1v1"){Txt(1032,py,455,20,f,14,Green,true);py+=20;}
            for(int i=0;i<Math.Min(12,maps.Length);i++)Txt(1032+(i%3)*152,py+(i/3)*22,148,22,maps[i],15,Color.white);
            py+=Math.Max(1,(Math.Min(12,maps.Length)+2)/3)*22+8;
        }
        HLine(1032,py,455);
        // recent matches
        float ry=Math.Max(py+16,queue=="r1v1"?244f:352f);
        Head(1032,ry,460,"RECENT RANKED MATCHES");
        int row=0;
        if(m.recent.ValueKind==JsonValueKind.Array)
            foreach(var x in m.recent.EnumerateArray())
            {
                if(row>=(queue=="r1v1"?6:4))break;
                float y=ry+38+row*38;bool win=x.GetProperty("win").GetBoolean();var ch=x.GetProperty("change").GetDouble();
                double vr=x.TryGetProperty("vsRating",out var v)?v.GetDouble():1000;
                Txt(1038,y,24,38,win?"W":"L",16,win?Green:Red,true);
                Txt(1080,y,170,38,$"[{x.GetProperty("format").GetString()}] {x.GetProperty("map").GetString()}",15,Color.white);
                Txt(1246,y,28,38,"vs",14,dim);EpImg(1272,y+8,14,22,s,Level(vr,0));
                Txt(1292,y,62,38,x.GetProperty("vs").GetString()??"",15,Color.white);
                Txt(1354,y,40,38,Ago(x.GetProperty("t")),14,dim,false,TextAlignmentOptions.MidlineRight);
                Txt(1404,y,82,38,(ch>=0?"+":"-")+Math.Abs(ch).ToString("0.0"),15,ch>=0?Green:Red,true,TextAlignmentOptions.MidlineRight);
                HLine(1032,y+38,455);row++;
            }
        if(row==0){Txt(1038,ry+38,450,38,"No ranked matches yet this season.",15,dim);HLine(1032,ry+76,455);}
        Txt(1032,ry+48+Math.Max(row,1)*38,460,24,"A result counts only when both sides' game reports agree. A leaver loses.",13,dim);

        // rank ladder strip
        Head(0,616,1100,$"RANK LADDER ({SetNames[s].ToUpperInvariant()} SET) · ELO WHERE EACH RANK STARTS");
        for(int i=0;i<20;i++)
        {
            float x=i*74.6f;bool c=i+1==m.level;
            if(c){Img(x+8,652,48,70,new Color(0.42f,0.8f,0.38f,0.16f));Frm(x+8,652,48,70,new Color(0.42f,0.8f,0.38f,0.6f));}
            EpImg(x+16,656,32,62,s,i+1);
            Txt(x-4,722,72,20,i<18?BandStart[i].ToString():i==18?"#2-3":"#1",13,c?Green:dim,c,TextAlignmentOptions.Center);
        }
        SeasonBar(me,have);
    }
    // ---------- season end (SeasonClock.cs) ----------
    static volatile SeasonClock season;static int meHash;static string seasonSaid="";
    // The hub's clock is in every answer; it is left out of the hash, or the page would be rebuilt every 5 s.
    static void ReadSeason(string j)
    {
        meHash=System.Text.RegularExpressions.Regex.Replace(j,"\"now\":\"[^\"]*\"","").GetHashCode();
        SeasonClock c=null;try{using var d=JsonDocument.Parse(j);c=SeasonClock.Read(d.RootElement,DateTime.UtcNow);}catch{}
        season=c;
        string say=c==null?"no end date from the hub":$"ends {c.Ends:u}, starts {c.Starts:u}, prize {c.Prize}";
        if(say!=seasonSaid){seasonSaid=say;MelonLogger.Msg("FREEDOM_ARROW_RANKED season: "+say);}
    }
    // The season ends while this PC searches: the hub has dropped the search without a message the client knows, so the search is stopped here too. Only while still
    // "finding": a match found before the end is played.
    static float nextSeasonStop;
    static void SeasonStop(float now)
    {
        var c=season;if(c==null||now<nextSeasonStop)return;nextSeasonStop=now+1f;
        if(!c.Ended(DateTime.UtcNow)||pActive.GetValue(null) is not true||pInLobby.GetValue(null) is true)return;
        if(Traverse.Create(pCurrent.GetValue(null)).Property("state").GetValue() as string!="finding")return;
        mStop.Invoke(null,new object[]{true,false});note=FaUi.T("The season has ended.","本赛季已结束。");noteUntil=now+10f;
        MelonLogger.Msg("FREEDOM_ARROW_RANKED search stopped: the season has ended");
    }
    static string SeasonSig(){var c=season;var u=DateTime.UtcNow;return c==null?"":c.LeftText(u,false)+(int)(c.Done(u)*1000);}
    // Top right, on the Ranked and Leaderboard tabs.
    static void SeasonTop(JsonElement me,bool have)
    {
        var c=season;if(c==null)return;var u=DateTime.UtcNow;bool zh=FaUi.Chinese();var dim=new Color(0.75f,0.75f,0.75f);
        const float Right=1487;
        var left=Txt(Right-300,4,300,28,c.LeftText(u,zh),21,c.Ended(u)?dim:c.Soon(u)?new Color(1f,0.75f,0.3f):Green,true,TextAlignmentOptions.MidlineRight);
        Txt(Right-left.preferredWidth-400,4,400,28,SeasonName(me,have,zh)+"  ·  ",21,Color.white,true,TextAlignmentOptions.MidlineRight);
        Txt(Right-600,33,600,22,c.EndText(u,zh),15,dim,false,TextAlignmentOptions.MidlineRight);
    }
    // Under the rank ladder: how much of the season is over.
    static void SeasonBar(JsonElement me,bool have)
    {
        var c=season;if(c==null)return;var u=DateTime.UtcNow;float done=c.Done(u);if(done<0f)return;bool zh=FaUi.Chinese();
        const float Y=768,Right=1487;
        var name=Txt(0,Y-11,400,22,SeasonName(me,have,zh),15,Color.white,true);
        var left=Txt(Right-300,Y-11,300,22,c.LeftText(u,zh),15,new Color(0.75f,0.75f,0.75f),true,TextAlignmentOptions.MidlineRight);
        float x=name.preferredWidth+18,w=Right-left.preferredWidth-18-x;
        Img(x,Y-4,w,8,new Color(1,1,1,0.18f));if(done>0f)Img(x,Y-4,w*done,8,c.Soon(u)&&!c.Ended(u)?new Color(1f,0.75f,0.3f):Green);
    }
    static string SeasonName(JsonElement me,bool have,bool zh){var s=SeasonLabel(me,have);return zh?s.Replace("SEASON","赛季"):s;}

    // Lateralus 24 Nov 2026: "the ranked queue still allows 5 people to queue together even though we changed the largest game size to only 4v4".
    // The team queue makes 2v2/3v3/4v4 and the hub refuses a group of 5 (party_too_big), so the page offers 4 slots, no Invite once 4 are in, and
    // FIND MATCH is grey for a bigger group (one made outside this page).
    const int MaxGroup=4;
    static int GroupCount(){try{var c=fPartyCurrent?.GetValue(null);return c==null?1:Math.Max(1,(Traverse.Create(c).Property("members").GetValue() as Array)?.Length??1);}catch{return 1;}}
    // GROUP, like the game's own block: four square slots (MaxGroup), Steam picture + name, "+" on open slots.
    static void GroupBody()
    {
        var curP=fPartyCurrent?.GetValue(null);
        var members=curP==null?Array.Empty<object>():(Traverse.Create(curP).Property("members").GetValue() as Array)?.Cast<object>().ToArray()??Array.Empty<object>();
        string leader=curP==null?"":P(curP,"leader");bool lead=members.Length==0||leader==MySteam();
        var inc=Arr(fIncoming);
        if(inc.Length>0)
        {
            var i=inc[0];
            Img(0,440,470,30,new Color(0.1f,0.25f,0.4f,0.85f));
            Txt(8,440,250,30,$"{P(i,"fromName")} invited you to a group",14,Color.white,true);
            Choice(260,442,100,26,"Accept",false,13,()=>mAccept.Invoke(null,new[]{i}));
            Choice(366,442,100,26,"Decline",false,13,()=>mDecline.Invoke(null,new[]{i}));
        }
        else
        {
            Head(0,440,300,"GROUP"+(members.Length>=4?" · plays 4v4":""));
            if(members.Length>1){Txt(350,440,120,30,lead?"DISBAND":"LEAVE",13,new Color(0.75f,0.75f,0.75f),true,TextAlignmentOptions.MidlineRight);Click(350,440,120,30,()=>mLeave.Invoke(null,null));}
        }
        for(int k=0;k<MaxGroup;k++)
        {
            float x=k*99.5f,y=476;
            if(k<members.Length||(k==0&&members.Length==0))
            {
                string id=k<members.Length?P(members[k],"steamId"):MySteam();string name=k<members.Length?P(members[k],"name"):"You";
                bool isLead=k<members.Length&&id==leader,isMe=id==MySteam();
                Img(x,y,72,72,new Color(0.1f,0.11f,0.12f,0.95f));
                var av=SteamPic(id);
                if(av!=null)Pic(x+2,y+2,68,68,av,false);
                else{var ini=name.FirstOrDefault(char.IsLetterOrDigit);Txt(x,y,72,72,ini==default(char)?"?":char.ToUpperInvariant(ini).ToString(),28,new Color(0.75f,0.75f,0.75f),true,TextAlignmentOptions.Center);}
                Frm(x,y,72,72,isMe?new Color(0.42f,0.8f,0.38f,0.8f):new Color(1,1,1,0.45f));
                if(isLead&&members.Length>1)Frm(x,y,72,72,new Color(1f,0.8f,0.3f,0.9f),2);   // leader: gold frame
                Txt(x-14,y+74,100,18,name,13,new Color(0.85f,0.85f,0.85f),true,TextAlignmentOptions.Center);
                if(lead&&!isMe&&k<members.Length){Img(x+52,y+2,18,18,new Color(0,0,0,0.7f));Txt(x+52,y+2,18,18,"X",13,Color.white,true,TextAlignmentOptions.Center);Click(x+52,y+2,18,18,()=>mKick.Invoke(null,new object[]{id}));}
            }
            else
            {
                var b=Img(x,y,72,72,new Color(0.1f,0.13f,0.14f,0.8f),lead);Frm(x,y,72,72,new Color(1,1,1,0.35f));
                Txt(x,y,72,72,"+",34,new Color(0.8f,0.8f,0.8f,lead?1f:0.4f),true,TextAlignmentOptions.Center);
                if(lead)Click(x,y,72,72,()=>{picking=true;pickTop=0;},b);
            }
        }
    }

    // Invite list (Lateralus 22 Nov): two tabs, Steam friends and players recently played with (from the hub). Only players online on
    // the same Freedom Arrow build can be invited; the others are listed with their status.
    static int pickTab;
    static List<(string id,string name)> friends=new();static float friendsAt=-100f;
    static List<(string id,string name)> SteamFriends()
    {
        if(Time.unscaledTime-friendsAt<20f)return friends;
        friendsAt=Time.unscaledTime;var list=new List<(string,string)>();
        try
        {
            var sf=AccessTools.TypeByName("Il2CppSteamworks.SteamFriends");var ff=AccessTools.TypeByName("Il2CppSteamworks.EFriendFlags");
            var flags=Enum.ToObject(ff,4);   // k_EFriendFlagImmediate
            int n=(int)AccessTools.Method(sf,"GetFriendCount").Invoke(null,new[]{flags});
            var byIndex=AccessTools.Method(sf,"GetFriendByIndex");var nameOf=AccessTools.Method(sf,"GetFriendPersonaName");
            for(int i=0;i<n&&i<500;i++)
            {
                var id=byIndex.Invoke(null,new object[]{i,flags});
                var raw=Traverse.Create(id).Field("m_SteamID").GetValue();
                list.Add((raw?.ToString()??"",nameOf.Invoke(null,new[]{id})?.ToString()??"?"));
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_PAGE Steam friends: "+(e.InnerException?.Message??e.Message));}
        friends=list.Where(x=>x.Item1.Length>0).OrderBy(x=>x.Item2,StringComparer.OrdinalIgnoreCase).ToList();
        return friends;
    }
    static void Picker(float now,JsonElement me,bool have)
    {
        var dim=new Color(0.75f,0.75f,0.75f);
        var info=fOnline?.GetValue(null)??fOnlineList?.GetValue(null);
        var all=info==null?Array.Empty<object>():(Traverse.Create(info).Property("players").GetValue() as Array)?.Cast<object>().ToArray()??Array.Empty<object>();
        var online=new Dictionary<string,object>();foreach(var p in all){var k=P(p,"steamId");if(!online.ContainsKey(k))online[k]=p;}
        var rows=new List<(string id,string name)>();
        if(pickTab==0)rows=SteamFriends();
        else try{if(have&&me.TryGetProperty("recentPlayers",out var rp))foreach(var x in rp.EnumerateArray())rows.Add((x.GetProperty("steamId").GetString()??"",x.GetProperty("name").GetString()??"?"));}catch{}
        rows=rows.Where(r=>r.id!=MySteam()).ToList();
        // online on the same build first
        rows=rows.OrderBy(r=>online.TryGetValue(r.id,out var o)&&P(o,"sameBuild")=="True"?0:online.ContainsKey(r.id)?1:2).ToList();
        Img(-200,-200,DW+400,DH+400,new Color(0,0,0,0.5f),true);   // blocks the page under the list
        Img(540,40,520,740,new Color(0.06f,0.07f,0.08f,0.99f),true);Frm(540,40,520,740,new Color(1,1,1,0.2f));
        Head(564,52,400,"INVITE TO YOUR GROUP");
        Choice(564,90,230,34,"Steam friends",pickTab==0,15,()=>{pickTab=0;pickTop=0;});
        Choice(804,90,230,34,"Recently played",pickTab==1,15,()=>{pickTab=1;pickTop=0;});
        int inv=rows.Count(r=>online.TryGetValue(r.id,out var o)&&P(o,"sameBuild")=="True");
        Txt(564,130,470,22,$"{rows.Count} players · {inv} online on your Freedom Arrow build",14,dim);
        const int Vis=11;pickTop=Math.Clamp(pickTop,0,Math.Max(0,rows.Count-Vis));
        if(rows.Count==0)Txt(564,160,470,30,pickTab==0?"No Steam friends found.":"Nobody yet. Players you meet in mod lobbies show up here.",15,dim,false,TextAlignmentOptions.MidlineLeft,true);
        for(int i=pickTop;i<Math.Min(rows.Count,pickTop+Vis);i++)
        {
            var (id,name)=rows[i];float y=158+(i-pickTop)*46;
            online.TryGetValue(id,out var o);bool same=o!=null&&P(o,"sameBuild")=="True",inParty=o!=null&&P(o,"inParty")=="True";
            Img(564,y,470,40,new Color(0,0,0,0.5f));
            var pic=SteamPic(id);if(pic!=null)Pic(566,y+2,36,36,pic,false);
            Txt(610,y,226,40,name,16,Color.white,true);
            Txt(776,y,124,40,o==null?"not in FA":!same?"other FA build":inParty?"in a group":P(o,"state"),13,o!=null&&same?Green:dim,false,TextAlignmentOptions.MidlineRight);
            if(same&&!inParty&&GroupCount()<MaxGroup)Choice(908,y+6,120,28,"Invite to group",false,14,()=>{mInvite.Invoke(null,new object[]{o,Time.unscaledTime});note="Invitation sent to "+name+".";noteUntil=Time.unscaledTime+6f;MelonLogger.Msg("FREEDOM_ARROW_RANKED group invite "+name);});
        }
        if(rows.Count>Vis)
        {
            Choice(564,670,60,30,"Prev",false,14,()=>pickTop-=Vis);Choice(974,670,60,30,"Next",false,14,()=>pickTop+=Vis);
            Txt(630,670,340,30,$"{pickTop+1}-{Math.Min(rows.Count,pickTop+Vis)} of {rows.Count}",13,dim,false,TextAlignmentOptions.Center);
        }
        Choice(680,736,240,32,"CLOSE",false,15,()=>picking=false);
    }

    // ---------- Who is online ----------
    static int onlineTop;static float nextOnline=-100f;static System.Reflection.MethodInfo mFetchOnline,mCompat;
    static object[] OnlinePlayers()
    {
        var info=fOnline?.GetValue(null)??fOnlineList?.GetValue(null);
        return info==null?Array.Empty<object>():(Traverse.Create(info).Property("players").GetValue() as Array)?.Cast<object>().Where(o=>o!=null).ToArray()??Array.Empty<object>();
    }
    // a layer of the page that a rebuild does not clear (the Who is online search box keeps its focus while you type)
    static RectTransform rankedKeep;
    static Transform RankedKeep()
    {
        if(Alive(rankedKeep))return rankedKeep;
        var go=new GameObject("FA_RankedKeep");rankedKeep=go.AddComponent<RectTransform>();rankedKeep.SetParent(root,false);
        rankedKeep.anchorMin=rankedKeep.anchorMax=new Vector2(0,1);rankedKeep.pivot=new Vector2(0,1);rankedKeep.anchoredPosition=Vector2.zero;rankedKeep.sizeDelta=new Vector2(DW,DH);
        return rankedKeep;
    }
    static void FetchOnline()
    {
        try
        {
            mFetchOnline??=AccessTools.Method(tApi,"FetchOnline");mCompat??=AccessTools.Method(tGame,"Compat");
            mFetchOnline?.Invoke(null,new[]{mCompat?.Invoke(null,null)});
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RANKED_PAGE online list: "+(e.InnerException?.Message??e.Message));}
    }
    // ONE Who is online renderer for the Ranked page and the FA Mod Lobbies page (Lateralus 2 Dec 18:1x: "We need to keep a single source of
    // truth for this menu"; 3 Dec 2026: "the design of who is online in the rank screen should share as single source of truth with the design
    // in the mod lobbies screen ... The designs look different"). Both pages call DrawOnline with their own place and width; the only
    // difference is the button (Lateralus 31 Dec 2026): INVITE TO GROUP on the Ranked page, INVITE TO LOBBY here (LobbyInvite.cs). Header: count line; search box; ALL / FRIENDS / RECENTLY PLAYED (one
    // choice; RECENTLY PLAYED = players met in a started hub lobby, hub GetRanked.recentPlayers, the list the invite picker already used).
    // Rows (ArrowQueue's look): avatar, state dot, name, "friend" / "played recently", state; under it "v<version> · <build code>"; another
    // build grey. The search box lives in the page's keep layer (not cleared by a rebuild), so typing keeps its focus.
    internal static string OnlineFilter="";internal static int OnlineView;   // 0 all, 1 friends, 2 recently played
    static readonly Dictionary<IntPtr,Il2CppTMPro.TMP_InputField> searchBoxes=new();
    static HashSet<string> RecentIds()
    {
        var res=new HashSet<string>();
        try{if(meJson.Length>0&&JsonDocument.Parse(meJson).RootElement.TryGetProperty("recentPlayers",out var rp))foreach(var x in rp.EnumerateArray())res.Add(x.GetProperty("steamId").GetString()??"");}catch{}
        return res;
    }
    internal static string OnlineSig()
    {
        try{var ps=OnlinePlayers();return string.Join(",",ps.Select(o=>P(o,"steamId")+P(o,"state")+P(o,"inParty")+P(o,"sameBuild")+(SteamPic(P(o,"steamId"))!=null?"p":"")))+"|"+onlineTop+"|"+OnlineView+"|"+SearchText()+"|"+RecentIds().Count+"|"+GroupCount()+"|"+LobbyInvite.Sig();}catch{return "";}
    }
    static string SearchText(){foreach(var b in searchBoxes.Values)if(b!=null&&!b.WasCollected&&b.gameObject.activeInHierarchy)return b.text??"";return "";}
    // the Mod Lobbies page asks the hub for its recently played list (the Ranked page asks every 5 s anyway)
    internal static void OnlineTick(float now){if(OnlineView==2&&now>=nextAsk){nextAsk=now+15f;Ask();}}
    internal static void DrawOnline(Transform body,Transform keep,float x,float y,float w,float h,bool group)
    {
        var keepCur=cur;
        if(font==null)font=FaUi.GameFont();
        try
        {
            cur=body;var box=Node("FA_WhoIsOnline",x,y,w,h);cur=box;
            OnlineBlock(keep,x,y,w,h,group);
        }
        finally{cur=keepCur;}
    }
    static void OnlineBlock(Transform keep,float bx,float by,float w,float h,bool group)
    {
        var dim=new Color(0.75f,0.75f,0.75f);var me=MySteam();
        var friendIds=new HashSet<string>(SteamFriends().Select(f=>f.id));var recent=RecentIds();
        var all=OnlinePlayers().GroupBy(o=>P(o,"steamId")).Select(g=>g.First())
            .OrderBy(o=>P(o,"steamId")==me?0:friendIds.Contains(P(o,"steamId"))?1:2).ThenBy(o=>P(o,"sameBuild")=="True"?0:1).ThenBy(o=>P(o,"name"),StringComparer.OrdinalIgnoreCase).ToList();
        int total=all.Count,same=all.Count(o=>P(o,"sameBuild")=="True");
        // header: count line left; search + chooser right
        string said=group?"":LobbyInvite.Note;var mates=group?null:LobbyInvite.Mates();bool inLobby=!group&&LobbyInvite.CanInvite;
        Txt(0,0,w-760,30,said.Length>0?said:$"{total} online with the mod · {same} on your build",15,said.Length>0?new Color(1f,0.75f,0.3f):dim);
        string[] labels={"ALL","FRIENDS","RECENTLY PLAYED"};float[] widths={76,120,200};float cx=w;
        for(int k=labels.Length-1;k>=0;k--)
        {
            cx-=widths[k];int v=k;bool on=OnlineView==k;
            var bg=Img(cx,0,widths[k],30,on?new Color(1,1,1,0.12f):new Color(0,0,0,0.45f),true);
            Frm(cx,0,widths[k],30,on?Green:new Color(1,1,1,0.3f));
            Txt(cx,0,widths[k],30,labels[k],14,on?Green:Color.white,true,TextAlignmentOptions.Center);
            Click(cx,0,widths[k],30,()=>{OnlineView=v;onlineTop=0;},bg);
            cx-=8;
        }
        SearchBox(keep,bx+cx-300,by,300,30);
        Img(0,38,w,1,new Color(1,1,1,0.15f));
        // filters
        string q=SearchText().Trim();
        if(q.Length>0)all=all.Where(o=>P(o,"name").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        if(OnlineView==1)all=all.Where(o=>friendIds.Contains(P(o,"steamId"))).ToList();
        if(OnlineView==2)all=all.Where(o=>recent.Contains(P(o,"steamId"))).ToList();
        const float Top=46,RowH=56,Gap=20;float colW=(w-Gap)/2;
        int perCol=Math.Max(3,(int)((h-Top-40)/RowH));int vis=perCol*2;
        onlineTop=Math.Clamp(onlineTop,0,Math.Max(0,(all.Count-1)/vis*vis));
        if(all.Count==0)Txt(0,Top+10,w,30,OnlineView==1?"No friends online with the mod.":OnlineView==2?"Nobody you played with recently is online.":q.Length>0?"No one matches.":"Nobody is online with the mod.",16,dim);
        for(int i=onlineTop;i<Math.Min(all.Count,onlineTop+vis);i++)
        {
            var o=all[i];int k=i-onlineTop;float x=(k/perCol)*(colW+Gap),y=Top+(k%perCol)*RowH;
            string id=P(o,"steamId"),name=P(o,"name"),st=P(o,"state");bool sb=P(o,"sameBuild")=="True",inParty=P(o,"inParty")=="True";
            var stText=st switch{"searching"=>"searching","lobby"=>"in a lobby","battle"=>"in battle",_=>"in the menu"};
            var stColor=st switch{"searching"=>new Color(0.45f,0.75f,1f),"lobby"=>new Color(1f,0.8f,0.3f),"battle"=>new Color(1f,0.45f,0.4f),_=>Green};
            Img(x,y,colW,RowH-6,new Color(1,1,1,sb?0.08f:0.04f));
            var pic=SteamPic(id);var ini=name.FirstOrDefault(char.IsLetterOrDigit);
            Img(x+2,y+2,46,46,Avatar[(ini==default(char)?0:ini)%Avatar.Length]);
            if(pic!=null)Pic(x+2,y+2,46,46,pic,false);else Txt(x+2,y+2,46,46,ini==default(char)?"?":char.ToUpperInvariant(ini).ToString(),18,Color.white,true,TextAlignmentOptions.Center);
            Img(x+60,y+10,9,9,sb?stColor:dim);
            // Labels have rich text off (names as typed), so "friend", "played recently" and the state are their own labels after the name
            // (the lobby page's columns are narrower: there the two marks stand in the second line, so that the button has room)
            float nameMax=group?Math.Min(460,colW-300):colW-76-12-100-170;
            var nm=Txt(x+76,y+2,nameMax,26,name+(id==me?" (you)":""),17,sb?Color.white:dim,true);
            float nx=x+76+Math.Min(nameMax,nm.GetPreferredValues(nm.text).x)+12;
            void Marks(ref float mx,float my)
            {
                if(friendIds.Contains(id)){var t=Txt(mx,my,80,24,"friend",13,new Color(0.91f,0.75f,0.33f));mx+=t.GetPreferredValues("friend").x+10;}
                if(recent.Contains(id)&&id!=me){var t=Txt(mx,my,140,24,"played recently",13,new Color(0.63f,0.78f,1f));mx+=t.GetPreferredValues("played recently").x+10;}
            }
            if(group)Marks(ref nx,y+4);
            Txt(nx,y+4,140,24,stText,14,sb?stColor:dim,true);
            var sub=string.Join(" · ",new[]{P(o,"ver").Length>0?"v"+P(o,"ver"):"",P(o,"code")}.Where(t=>t.Length>0));
            var second=Txt(x+76,y+27,Math.Min(500,colW-200),20,sb?sub:sub+" · another build",13,sb?Green:dim,true);
            if(!group)
            {
                float sx=x+76+second.GetPreferredValues(second.text).x+12;Marks(ref sx,y+25);
                if(id==me||!sb||st=="battle")continue;
                bool mate=mates.Contains(id),done=LobbyInvite.Invited(id);float bxx=x+colW-160;
                if(mate||done){Txt(bxx,y,150,RowH-6,mate?"in your lobby":"invited",13,mate?dim:Green,false,TextAlignmentOptions.MidlineRight);continue;}
                // without a lobby the button is grey; a click on it says what to do
                var bg=Img(bxx,y+10,150,30,new Color(0,0,0,inLobby?0.6f:0.3f),true);Frm(bxx,y+10,150,30,inLobby?new Color(Green.r,Green.g,Green.b,0.7f):new Color(1,1,1,0.2f));
                Txt(bxx,y+10,150,30,"INVITE TO LOBBY",13,inLobby?Green:new Color(0.62f,0.66f,0.65f,0.7f),true,TextAlignmentOptions.Center);
                Click(bxx,y+10,150,30,()=>LobbyInvite.Send(id,name),bg);continue;
            }
            if(id==me)continue;
            if(sb&&!inParty&&GroupCount()<MaxGroup)Choice(x+colW-160,y+10,150,30,"INVITE TO GROUP",false,14,()=>{mInvite.Invoke(null,new object[]{o,Time.unscaledTime});note="Invitation sent to "+name+".";noteUntil=Time.unscaledTime+6f;MelonLogger.Msg("FREEDOM_ARROW_RANKED group invite "+name);});
            else if(inParty)Txt(x+colW-130,y,120,RowH-6,"in a group",13,dim,false,TextAlignmentOptions.MidlineRight);
        }
        if(all.Count>vis)
        {
            float py=Top+perCol*RowH+4;
            Choice(0,py,70,30,"Prev",false,14,()=>onlineTop-=vis);Choice(w-70,py,70,30,"Next",false,14,()=>onlineTop+=vis);
            Txt(80,py,w-160,30,$"{onlineTop+1}-{Math.Min(all.Count,onlineTop+vis)} of {all.Count}",13,dim,false,TextAlignmentOptions.Center);
        }
    }
    // the page's search box, in its keep layer (page coordinates), made once per keep layer and moved to the header's spot
    static void SearchBox(Transform keep,float x,float y,float w,float h)
    {
        if(keep==null)return;
        if(!searchBoxes.TryGetValue(keep.Pointer,out var f)||f==null||f.WasCollected)
        {
            var keepCur=FaUi.Cur;FaUi.Cur=keep;
            try{f=FaUi.Input(x,y,w,h,FaUi.T("Search by name…","按名字搜索…"));}finally{FaUi.Cur=keepCur;}
            searchBoxes[keep.Pointer]=f;
        }
        var rt=f.GetComponent<RectTransform>();rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(w,h);keep.SetAsLastSibling();
        if(!f.gameObject.activeSelf)f.gameObject.SetActive(true);
    }
    internal static void HideSearch(Transform keep){if(keep!=null&&searchBoxes.TryGetValue(keep.Pointer,out var f)&&f!=null&&!f.WasCollected&&f.gameObject.activeSelf)f.gameObject.SetActive(false);}

    static void BoardBody(JsonElement me,bool have)
    {
        var dim=new Color(0.75f,0.75f,0.75f);
        Choice(0,76,140,38,"1v1",boardLadder=="1v1",17,()=>{boardLadder="1v1";selRow=-1;boardTop=0;});
        Choice(148,76,140,38,"Team",boardLadder=="team",17,()=>{boardLadder="team";selRow=-1;boardTop=0;});
        var json=boardLadder=="1v1"?board1:boardT;var mine=Mine(me,have,boardLadder);int s=Set;
        Txt(0,120,300,26,$"Updated every 30 s · {(boardLadder=="1v1"?"1v1":"Team (2v2 + 3v3 + 4v4)")}",15,Color.white);
        EpImg(302,122,14,22,s,mine.level);
        Txt(320,120,130,26,mine.place>0?$"YOUR RANK · {Ord(mine.place)}":"YOUR RANK · —",14,Green,true,TextAlignmentOptions.MidlineRight);
        Img(470,86,1,680,new Color(1,1,1,0.12f));
        if(json.Length==0){Txt(0,156,450,30,"Loading…",15,dim);return;}
        JsonElement b;try{b=JsonDocument.Parse(json).RootElement;}catch{return;}
        var rows=b.GetProperty("rows");int n=rows.GetArrayLength();
        const int Vis=13;boardTop=Math.Clamp(boardTop,0,Math.Max(0,n-Vis));
        if(n==0)Txt(0,156,450,30,"Nobody is rated yet. Win a ranked match to be first.",15,dim);
        for(int i=boardTop;i<Math.Min(n,boardTop+Vis);i++)
        {
            var r=rows[i];float y=152+(i-boardTop)*42;int k=i;
            bool me2=r.GetProperty("steamId").GetString()==MySteam();
            var bg=Img(0,y,450,40,i==selRow?new Color(1,1,1,0.2f):me2?new Color(0.42f,0.8f,0.38f,0.14f):new Color(0,0,0,0.45f),true);
            var name=r.GetProperty("name").GetString()??"?";var ini=name.FirstOrDefault(char.IsLetterOrDigit);
            var pic=SteamPic(r.GetProperty("steamId").GetString());
            Img(0,y,40,40,Avatar[(ini==default(char)?0:ini)%Avatar.Length]);
            if(pic!=null)Pic(0,y,40,40,pic,false);else Txt(0,y,40,40,ini==default(char)?"?":char.ToUpperInvariant(ini).ToString(),17,Color.white,true,TextAlignmentOptions.Center);
            Txt(48,y,280,40,name,16,Color.white,true);
            Txt(330,y,74,40,r.GetProperty("rating").GetDouble().ToString("0"),14,dim,false,TextAlignmentOptions.MidlineRight);
            EpImg(416,y+3,22,34,s,r.GetProperty("level").GetInt32());   // the epaulet replaces #1, #2, #3
            Click(0,y,450,40,()=>selRow=k,bg);
        }
        if(n>Vis)
        {
            Choice(0,152+Vis*42+6,60,28,"Prev",false,14,()=>boardTop-=Vis);Choice(390,152+Vis*42+6,60,28,"Next",false,14,()=>boardTop+=Vis);
            Txt(60,152+Vis*42+6,330,28,$"{boardTop+1}-{Math.Min(n,boardTop+Vis)} of {n}",13,dim,false,TextAlignmentOptions.Center);
        }
        Head(522,78,400,"PROFILE");
        JsonElement p=default;bool sel=false;
        if(selRow>=0&&selRow<n){p=rows[selRow];sel=true;}
        else foreach(var r in rows.EnumerateArray())if(r.GetProperty("steamId").GetString()==MySteam()){p=r;sel=true;break;}
        string pname;int lv,place,w,l;double rating,best;string last;
        if(sel){pname=p.GetProperty("name").GetString()??"?";lv=p.GetProperty("level").GetInt32();place=p.GetProperty("place").GetInt32();rating=p.GetProperty("rating").GetDouble();
            w=p.GetProperty("wins").GetInt32();l=p.GetProperty("losses").GetInt32();best=p.TryGetProperty("best",out var bb)?bb.GetDouble():rating;last=p.TryGetProperty("last",out var ll)?ll.GetString()??"":"";}
        else{pname="You";lv=mine.level;place=mine.place;rating=mine.rating;w=mine.wins;l=mine.losses;best=mine.best;last="";
            if(mine.recent.ValueKind==JsonValueKind.Array)foreach(var x in mine.recent.EnumerateArray())last+=x.GetProperty("win").GetBoolean()?"W":"L";}
        EpImg(526,118,90,166,s,lv);
        Txt(642,130,700,48,pname,34,Color.white,true);
        Txt(642,178,700,30,$"{RankName(lv,s)}  ·  Elo {rating:0}",21,new Color(0.92f,0.92f,0.92f));
        Txt(642,210,800,24,(place>0?$"{Ord(place)} · ":"not placed · ")+$"{SetNames[s]} epaulets"+(lv>=18?" · 2170+ is the top band; places 1-3 above it":""),14,dim);
        var bd=Band(rating,lv);float frac=lv>=18?1f:(float)Math.Clamp((rating-bd.from)/Math.Max(1,bd.to-bd.from),0,1);
        Img(642,238,520,8,new Color(1,1,1,0.15f));if(frac>0)Img(642,238,520*frac,8,Color.white);
        Txt(642,250,260,22,$"{RankName(lv,s)} {bd.from:0}",14,dim);
        Txt(902,250,260,22,lv>=18?"top band":$"{bd.to-rating:0} to {RankName(bd.next,s)} ({bd.to:0})",14,dim,false,TextAlignmentOptions.MidlineRight);
        Head(522,320,700,$"RANKED STATISTICS · {(boardLadder=="1v1"?"1V1":"TEAM")} · {SeasonLabel(me,have)}");
        int g=w+l;
        void Big(float x,string v,string lab){Txt(x,366,130,34,v,24,Color.white,true);Txt(x,400,130,22,lab,14,dim);}
        Big(522,g.ToString(),"Ranked matches");Big(662,g>0?$"{100.0*w/g:0}%":"-","Win rate");Big(772,$"{best:0}","Best Elo");Big(884,$"{w}-{l}","Wins-losses");
        Head(522,456,400,"LAST 10 RESULTS");
        if(last.Length==0)Txt(522,492,500,28,"No results yet.",15,dim);
        for(int k=0;k<Math.Min(10,last.Length);k++)
        {
            bool win=last[k]=='W';
            Img(522+k*32,492,26,26,win?new Color(0.25f,0.5f,0.25f):new Color(0.5f,0.15f,0.15f));
            Txt(522+k*32,492,26,26,win?"W":"L",13,win?new Color(0.75f,1f,0.7f):new Color(1f,0.6f,0.6f),true,TextAlignmentOptions.Center);
        }
        Txt(522,722,960,44,"Instead of #1, #2, #3 every row shows the player's rank epaulet. Place 1 wears rank 20, places 2-3 rank 19 (only at 2170 Elo or more); everyone else wears the rank of their Elo band.",13,dim,false,TextAlignmentOptions.TopLeft,true);
    }
}

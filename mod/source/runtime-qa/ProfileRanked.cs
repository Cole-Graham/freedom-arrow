using HarmonyLib;
using Il2CppCysharp.Threading.Tasks;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using MelonLoader;
using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
using LbTab = Il2CppBrokenArrow.BrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Leaderboard.LeaderboardTab;
using ContactCard = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Contacts.ContactCard;
using ContactCardModel = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Contacts.ContactCardModel;
using ContactOverview = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Contacts.ContactOverview;
using OverviewCard = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Overview.OverviewCard;
using OverviewTab = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Tabs.Overview.OverviewTab;
using ProfileScreen = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.ProfileScreen;
using ProfileUtils = Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Other.ProfileUtils;
using RestUserInfo = Il2CppNetworkCommon.RestApi.Models.RestUserInfo;
using NetItemType = Il2CppNetworkCommon.RestApi.Models.NetItemType;
using Selectable = Il2CppBrokenArrow.Client.Ecs.Utils.SelectableMonoBehaviour;
namespace FreedomArrow;
// FA ranked Elo and leaderboard in the game's Profile screen (End, 28 Nov 2026, thread 1576362885972492341: "Replace the shown ingame
// elo and leaderboard in the profile section with the ranked elo and leaderboard from FA").
// - Rating on the profile card (OverviewCard._playerRating, own Overview tab and the profile of a selected player): FA 1v1 and Team Elo.
// - Rank texts the game writes with ProfileUtils.SetRanking inside the Profile screen: the FA place instead of the BA place.
// - Leaderboard tab: the FA ladder (1v1 or Team, switch at the top of the list). The rows are the game's own ContactCard rows, made
//   from the BA profiles of the FA players (NetworkUserService.RequestUserInfos by Steam ID), so a click still opens that player's
//   profile. LeaderboardTab.InitTab inlines GetLeaderboardIds (0x2AEE70 calls its MoveNext 0x2B7670 directly), so the vanilla fill
//   still runs; every row it adds is removed, and the FA rows are built in its place.
// Data: GetRankedLeaderboard over ArrowQueue's connection (RankedMenu.AskBoards), asked every 30 s while a Profile text is shown.
// Players not on the FA board (top 200) show "not placed". Outside the Profile screen, BA's rating and rank texts are unchanged.
static partial class RankedMenu
{
    static void InstallProfile(HarmonyLib.Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(LbTab),nameof(LbTab.InitTab)),postfix:new HarmonyMethod(typeof(RankedMenu),nameof(BoardTabInit)));
        h.Patch(AccessTools.Method(typeof(OverviewCard),nameof(OverviewCard.Init),new[]{typeof(RestUserInfo),typeof(bool)}),postfix:new HarmonyMethod(typeof(RankedMenu),nameof(OverviewInit)));
        h.Patch(AccessTools.Method(typeof(ProfileUtils),nameof(ProfileUtils.SetRanking)),postfix:new HarmonyMethod(typeof(RankedMenu),nameof(RankingAfter)));
        MelonLogger.Msg("FREEDOM_ARROW_PROFILE installed: FA ranked Elo and leaderboard in the Profile screen");
    }

    // ---------- FA board data ----------
    record struct FaRow(int place,double rating,string name);
    static string parsed1="",parsedT="";
    static readonly Dictionary<string,FaRow> rows1=new(),rowsT=new();
    static readonly List<(string id,FaRow r)> list1=new(),listT=new();
    static float profAskAt=-100f;
    static string profLadder="1v1";
    static void ParseBoards()
    {
        var b1=board1;if(b1!=parsed1){parsed1=b1;ParseBoard(b1,rows1,list1);}
        var bt=boardT;if(bt!=parsedT){parsedT=bt;ParseBoard(bt,rowsT,listT);}
    }
    static void ParseBoard(string json,Dictionary<string,FaRow> d,List<(string,FaRow)> l)
    {
        d.Clear();l.Clear();if(json.Length==0)return;
        try
        {
            foreach(var r in JsonDocument.Parse(json).RootElement.GetProperty("rows").EnumerateArray())
            {
                var id=r.GetProperty("steamId").GetString()??"";if(id.Length==0)continue;
                var row=new FaRow(r.GetProperty("place").GetInt32(),r.GetProperty("rating").GetDouble(),r.GetProperty("name").GetString()??"?");
                d[id]=row;l.Add((id,row));
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE board: "+e.Message);}
    }
    static bool BoardsLoaded=>board1.Length>0||boardT.Length>0;
    static Dictionary<string,FaRow> RowsOf(string ladder)=>ladder=="1v1"?rows1:rowsT;
    static string LadderName(string ladder)=>ladder=="1v1"?"1v1":"Team";
    static string Waiting()=>error.Length>0&&!BoardsLoaded?"FA ranked: lobby server not connected":"FA ranked: loading…";
    static string SteamOf(RestUserInfo u){if(u==null)return "";var s=u.MarketId;if(string.IsNullOrEmpty(s))s=u.SteamId;return s??"";}

    // ---------- texts ----------
    // kind 0 = profile card rating, 1 = leaderboard row place, 2 = own line above the leaderboard, 3 = other rank text in the Profile screen
    static string ProfileText(int kind,string steam)
    {
        ParseBoards();
        if(!BoardsLoaded)return kind==1?"—":Waiting();
        bool in1=rows1.TryGetValue(steam,out var a),inT=rowsT.TryGetValue(steam,out var t);
        switch(kind)
        {
            case 0:return $"1v1 {(in1?a.rating.ToString("0"):"—")} · Team {(inT?t.rating.ToString("0"):"—")}";
            case 1:return RowsOf(profLadder).TryGetValue(steam,out var r)?r.place.ToString():"—";
            case 2:return RowsOf(profLadder).TryGetValue(steam,out var m)?$"Your FA {LadderName(profLadder)} rank: {Ord(m.place)} · {m.rating:0} Elo":$"Your FA {LadderName(profLadder)} rank: not placed yet";
            default:return $"FA rank · 1v1 {(in1?Ord(a.place):"not placed")} · Team {(inT?Ord(t.place):"not placed")}";
        }
    }
    static readonly Dictionary<IntPtr,(TextMeshProUGUI t,string steam,int kind)> profTexts=new();
    static void Track(TextMeshProUGUI t,string steam,int kind)
    {
        if(t==null||steam.Length==0)return;
        profTexts[t.Pointer]=(t,steam,kind);
        SetProfileText(t,ProfileText(kind,steam),kind);
    }
    static void SetProfileText(TextMeshProUGUI t,string s,int kind)
    {
        if(t.text!=s)t.SetText(s);
        if(kind==0&&!t.gameObject.activeSelf)t.gameObject.SetActive(true);   // BA hides the rating of players it has not calibrated
    }
    static T Up<T>(Transform x) where T:Component{for(;x!=null;x=x.parent){var c=x.GetComponent<T>();if(c!=null)return c;}return null;}
    static bool InProfile(Transform x)=>Up<ProfileScreen>(x)!=null||Up<LbTab>(x)!=null||Up<OverviewTab>(x)!=null||Up<ContactOverview>(x)!=null;

    // ---------- hooks ----------
    static bool loggedCard;
    static void OverviewInit(OverviewCard __instance,RestUserInfo __0)
    {
        try
        {
            var t=__instance?._playerRating;var steam=SteamOf(__0);if(t==null||steam.Length==0)return;
            Track(t,steam,0);
            if(!loggedCard){loggedCard=true;MelonLogger.Msg($"FREEDOM_ARROW_PROFILE profile card rating shows FA Elo (text box {t.rectTransform.rect.width:0}x{t.rectTransform.rect.height:0}, font {t.fontSize:0})");}
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE card: "+e.Message);}
    }
    static void RankingAfter(RestUserInfo __0,TextMeshProUGUI __1)
    {
        try
        {
            if(__1==null)return;var steam=SteamOf(__0);if(steam.Length==0)return;
            if(boardTab!=null&&!boardTab.WasCollected&&boardTab._clientRank!=null&&boardTab._clientRank.Pointer==__1.Pointer){var me=MySteam();Track(__1,me.Length>0?me:steam,2);return;}
            if(Up<ContactCard>(__1.transform)!=null){Track(__1,steam,1);return;}
            if(InProfile(__1.transform))Track(__1,steam,3);
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE rank text: "+e.Message);}
    }
    static LbTab boardTab;static float boardTabFrom;
    static void BoardTabInit(LbTab __instance)
    {
        boardTab=__instance;boardTabFrom=Time.unscaledTime;builtSig="";profAskAt=-100f;
        MelonLogger.Msg("FREEDOM_ARROW_PROFILE leaderboard tab opened: FA "+LadderName(profLadder)+" ladder");
    }

    // ---------- tick ----------
    static float nextProfileTick;
    static void ProfileTick(float now)
    {
        if(now<nextProfileTick)return;nextProfileTick=now+0.25f;
        bool shown=false;
        List<IntPtr> dead=null;
        foreach(var (k,v) in profTexts)
        {
            if(v.t==null||v.t.WasCollected){(dead??=new()).Add(k);continue;}
            var p=v.t.transform.parent;   // the parent: BA may have hidden the rating text itself
            if(!(p!=null?p.gameObject.activeInHierarchy:v.t.gameObject.activeInHierarchy))continue;
            shown=true;
            SetProfileText(v.t,ProfileText(v.kind,v.steam),v.kind);
        }
        if(dead!=null)foreach(var k in dead)profTexts.Remove(k);
        bool tabUp=boardTab!=null&&!boardTab.WasCollected&&boardTab.isActiveAndEnabled;
        if((shown||tabUp)&&now-profAskAt>30f){profAskAt=now;AskBoards();}
        if(tabUp)BoardTick(now);else if(boardTab!=null&&boardTab.WasCollected)boardTab=null;
    }

    // ---------- leaderboard tab ----------
    static readonly Dictionary<string,RestUserInfo> baInfo=new();   // Steam ID -> BA profile
    static UniTask<Il2CppReferenceArray<RestUserInfo>> infoTask;static string infoKey="";static float infoFrom;
    static string builtSig="";static readonly HashSet<IntPtr> ours=new();
    static readonly List<Il2CppSystem.Object> keepUi=new();
    static void BoardTick(float now)
    {
        var box=boardTab._clientsContainer;if(box==null)return;
        ParseBoards();
        var json=profLadder=="1v1"?board1:boardT;var list=profLadder=="1v1"?list1:listT;
        if(json.Length==0)
        {
            bool late=now-boardTabFrom>8f;
            if(builtSig!="wait"+late){builtSig="wait"+late;Clear(box);Header(box);
                Active(boardTab._contactLoader,!late);Active(boardTab._contactListEmpty,late);
                if(boardTab._clientRank!=null)boardTab._clientRank.SetText(Waiting());}
            RemoveForeign(box);return;
        }
        // BA profiles of the FA players (avatar, level, BA ID for the profile view); asked once per board change
        var key=profLadder+"|"+string.Join(",",list.Select(x=>$"{x.id}:{x.r.place}:{x.r.rating}"));   // not the json: its "updated" time changes on every answer
        if(infoKey!=key)
        {
            infoKey=key;infoTask=null;
            var ids=list.Select(x=>x.id).Where(id=>!baInfo.ContainsKey(id)).Take(200).ToArray();
            if(ids.Length>0)
            {
                try{var svc=boardTab._networkUserService;if(svc!=null){infoTask=svc.RequestUserInfos(new Il2CppStringArray(ids),true);infoFrom=now;}}
                catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE BA profiles: "+e.Message);}
            }
        }
        if(infoTask!=null)
        {
            bool done=false;
            try{done=infoTask.Status!=UniTaskStatus.Pending;}catch{done=true;}
            if(!done&&now-infoFrom<8f){Active(boardTab._contactLoader,true);RemoveForeign(box);return;}
            try
            {
                if(done){var res=infoTask.GetAwaiter().GetResult();if(res!=null)foreach(var u in res){var s=SteamOf(u);if(s.Length>0)baInfo[s]=u;}}
                else MelonLogger.Warning("FREEDOM_ARROW_PROFILE BA profiles not received after 8 s; rows without a profile are shown by name only");
            }
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE BA profiles: "+e.Message);}
            infoTask=null;
        }
        var sig=key+"|"+baInfo.Count;
        if(sig!=builtSig||box.Find("FA_LadderSwitch")==null)Build(box,list,sig);   // the tab can be made again
        RemoveForeign(box);
        Active(boardTab._contactLoader,false);Active(boardTab._contactListEmpty,list.Count==0);
        if(!box.gameObject.activeSelf)box.gameObject.SetActive(true);
    }
    static void Build(Transform box,List<(string id,FaRow r)> list,string sig)
    {
        builtSig=sig;Clear(box);Header(box);
        int missing=0;var me=MySteam();
        foreach(var (id,r) in list.Take(200))
        {
            try
            {
                if(!baInfo.TryGetValue(id,out var info)){info=Unknown(id,r.name);missing++;}
                var card=UnityEngine.Object.Instantiate(boardTab._contactCardPrefab,box);
                card.gameObject.SetActive(true);
                ours.Add(card.gameObject.Pointer);
                card.Init(new ContactCardModel(info,true));   // the game's SetRanking writes the place: RankingAfter puts the FA place there
                card.ShowRankBorder(id==me);
                var tab=boardTab;
                var sel=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<Selectable>>(new Action<Selectable>(s=>{try{if(tab!=null&&!tab.WasCollected)tab.OnContactSelected(s);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_PROFILE select: "+e.Message);}}));
                keepUi.Add(sel);
                card.OnSelected=card.OnSelected==null?sel:Il2CppSystem.Delegate.Combine(card.OnSelected,sel).Cast<Il2CppSystem.Action<Selectable>>();
            }
            catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_PROFILE row {id}: {e.Message}");}
        }
        if(boardTab._clientRank!=null)Track(boardTab._clientRank,me.Length>0?me:"-",2);
        MelonLogger.Msg($"FREEDOM_ARROW_PROFILE leaderboard {LadderName(profLadder)}: {list.Count} FA players, {list.Count-missing} with a BA profile, {missing} by name only");
    }
    static RestUserInfo Unknown(string id,string name)
    {
        var u=new RestUserInfo();u.Name=name;u.MarketId=id;u.SteamId=id;
        u.Customization=new Il2CppSystem.Collections.Generic.Dictionary<NetItemType,int>();
        return u;
    }
    // the switch above the rows: 1v1 | Team
    static void Header(Transform box)
    {
        var row=new GameObject("FA_LadderSwitch");var rt=row.AddComponent<RectTransform>();rt.SetParent(box,false);
        ours.Add(row.Pointer);
        var le=row.AddComponent<LayoutElement>();le.minHeight=le.preferredHeight=44;
        var hl=row.AddComponent<HorizontalLayoutGroup>();hl.spacing=8;hl.childForceExpandWidth=false;hl.childForceExpandHeight=true;hl.childControlWidth=true;hl.childControlHeight=true;
        hl.padding=new RectOffset(4,4,4,4);
        foreach(var (lad,label) in new[]{("1v1","FA 1v1"),("team","FA Team")})
        {
            bool on=profLadder==lad;
            var go=new GameObject("FA_Ladder_"+lad);var brt=go.AddComponent<RectTransform>();brt.SetParent(rt,false);
            var ble=go.AddComponent<LayoutElement>();ble.minWidth=ble.preferredWidth=150;
            var img=go.AddComponent<Image>();img.color=on?new Color(0.36f,0.06f,0.08f,0.95f):new Color(0,0,0,0.6f);
            var b=go.AddComponent<Button>();b.targetGraphic=img;
            var l=lad;var ua=DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(()=>{if(profLadder==l)return;profLadder=l;builtSig="";MelonLogger.Msg("FREEDOM_ARROW_PROFILE leaderboard switched to FA "+LadderName(l));}));
            keepUi.Add(ua);b.onClick.AddListener(ua);
            var tgo=new GameObject("Txt");var trt=tgo.AddComponent<RectTransform>();trt.SetParent(brt,false);trt.anchorMin=Vector2.zero;trt.anchorMax=Vector2.one;trt.offsetMin=trt.offsetMax=Vector2.zero;
            var t=tgo.AddComponent<TextMeshProUGUI>();var f=boardTab._clientRank;if(f!=null)t.font=f.font;
            t.fontSize=18;t.color=Color.white;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.enableWordWrapping=false;
            if(on)t.fontStyle=FontStyles.Bold;t.text=label;
        }
    }
    static void Clear(Transform box)
    {
        ours.Clear();keepUi.Clear();
        for(int i=box.childCount-1;i>=0;i--)UnityEngine.Object.Destroy(box.GetChild(i).gameObject);
    }
    // rows the game's own leaderboard fill adds (it runs on after the tab opens): removed
    static void RemoveForeign(Transform box)
    {
        for(int i=box.childCount-1;i>=0;i--){var go=box.GetChild(i).gameObject;if(!ours.Contains(go.Pointer))UnityEngine.Object.Destroy(go);}
    }
    static void Active(GameObject go,bool on){if(go!=null&&go.activeSelf!=on)go.SetActive(on);}
}

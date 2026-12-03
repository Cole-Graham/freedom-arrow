using System.Reflection;
using HarmonyLib;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Menu overhaul phase 4 (Lateralus 2 Dec 2026 16:5x, thread Lateralus3: "I think a native mod lobbies screen makes sense, implement all 4
// phases"): Mod Lobbies is an FA page in the game's own UI (FaPage), not ArrowQueue's MOD GAME window. ArrowQueue stays the data and network
// layer only: its hub connection fills Api.Lobbies / Api.OnlineList, and its Ui.JoinLobby / Ui.WatchLobby / Ui.CreateClicked do the joining,
// spectating and creating (presence, build checks and messages unchanged). The page is what ModPage showed after ModLobbyNoGroup (no group,
// no search): CREATE YOUR OWN LOBBY, ONLINE WITH THE MOD, the MOD LOBBIES list (PLAY / SPECTATE) and WHO IS ONLINE. Every way in
// (Play > Multiplayer, the lobby's LOBBY LIST button, ArrowQueue's own ModTab.Open) comes here through MenuNav. If an ArrowQueue member is
// missing, Ready is false and MenuNav opens ArrowQueue's window instead (logged).
static class ModLobbiesPage
{
    public static readonly FaPage Page=new("FA_ModLobbiesPage",1600,850);
    static Type tApi,tGame,tUi,tText,tSignal,tParty;
    static FieldInfo fLobbies,fLobbiesError,fLobbiesAt,fOnline,fOnlineList;
    static MethodInfo mHello,mFetchLobbies,mFetchOnline,mCompat,mCreate,mJoin,mWatch,mMode,pInLobby,pInGroup,pFollowing,pLive,pSteamId,pProduct,pProductVer;
    public static bool Ready;
    // Lateralus 2 Dec 19:1x: "We need filters on the mod lobby page, so players can filter out lobbies on PvE maps. Just a 'show PvE lobbies'
    // checkbox ... checked by default." Session setting, on at start; a lobby counts as PvE when its map name contains "PvE".
    static bool showPve=true;
    static bool IsPve(object r)=>S(r,"scenario").IndexOf("PvE",StringComparison.OrdinalIgnoreCase)>=0;
    static bool people;static int scroll;static string sig="";static float nextFetch,nextOnline,nextSig;
    static long lobbyAtOpen;static bool backToLobby;

    public static void Install()
    {
        static Type Ty(string n)=>AccessTools.TypeByName("ArrowQueue."+n);
        tApi=Ty("Api");tGame=Ty("Game");tUi=Ty("Ui");tText=Ty("Text");tSignal=Ty("Signal");tParty=Ty("Party");
        fLobbies=AccessTools.Field(tApi,"Lobbies");fLobbiesError=AccessTools.Field(tApi,"LobbiesError");fLobbiesAt=AccessTools.Field(tApi,"LobbiesAt");
        fOnline=AccessTools.Field(tApi,"Online");fOnlineList=AccessTools.Field(tApi,"OnlineList");
        mHello=AccessTools.Method(tApi,"HelloNow");mFetchLobbies=AccessTools.Method(tApi,"FetchLobbies");mFetchOnline=AccessTools.Method(tApi,"FetchOnline");
        mCompat=AccessTools.Method(tGame,"Compat");mCreate=AccessTools.Method(tUi,"CreateClicked");mJoin=AccessTools.Method(tUi,"JoinLobby");mWatch=AccessTools.Method(tUi,"WatchLobby");
        mMode=AccessTools.Method(tText,"Mode");pInLobby=AccessTools.PropertyGetter(tGame,"InLobby");pInGroup=AccessTools.PropertyGetter(tParty,"InGroup");
        pFollowing=AccessTools.PropertyGetter(tParty,"Following");pLive=AccessTools.PropertyGetter(tSignal,"Live");pSteamId=AccessTools.PropertyGetter(tGame,"MySteamId");
        pProduct=AccessTools.PropertyGetter(tGame,"Product");pProductVer=AccessTools.PropertyGetter(tGame,"ProductVersion");
        var need=new (string,object)[]{("Api.Lobbies",fLobbies),("Api.LobbiesError",fLobbiesError),("Api.LobbiesAt",fLobbiesAt),("Api.Online",fOnline),("Api.OnlineList",fOnlineList),
            ("Api.HelloNow",mHello),("Api.FetchLobbies",mFetchLobbies),("Api.FetchOnline",mFetchOnline),("Game.Compat",mCompat),("Ui.CreateClicked",mCreate),
            ("Ui.JoinLobby",mJoin),("Ui.WatchLobby",mWatch),("Game.InLobby",pInLobby),("Party.InGroup",pInGroup),("Party.Following",pFollowing)};
        var missing=need.Where(n=>n.Item2==null).Select(n=>n.Item1).ToList();
        Ready=missing.Count==0;
        Page.OnHidden=_=>{people=false;scroll=0;ShowKeep(false);};
        MenuNav.Health("mod_lobbies_page",Ready,Ready?"ArrowQueue data layer found":"missing "+string.Join(", ",missing));
    }

    static object Get(FieldInfo f){try{return f?.GetValue(null);}catch{return null;}}
    static bool Is(MethodInfo m){try{return m?.Invoke(null,null) is true;}catch{return false;}}
    static object P(object o,string n){if(o==null)return null;try{var t=o.GetType();return t.GetProperty(n)?.GetValue(o)??t.GetField(n)?.GetValue(o);}catch{return null;}}
    static string S(object o,string n)=>P(o,n)?.ToString()??"";
    static int I(object o,string n)=>P(o,n) is int i?i:0;
    static bool B(object o,string n)=>P(o,n) is true;
    static string Compat(){try{return mCompat.Invoke(null,null) as string??"";}catch{return "";}}
    static long LobbyId(){try{GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby.NetworkLobbyService>(out var l,false);return l?.LobbyId??0;}catch{return 0;}}

    public static bool Open(string from)
    {
        if(!Ready)return false;
        if(!Page.Show())return false;
        people=false;scroll=0;sig="";nextFetch=nextOnline=0;lobbyAtOpen=LobbyId();
        try{mHello.Invoke(null,null);}catch{}
        MenuNav.State($"Mod Lobbies opened from {from} (in a lobby: {lobbyAtOpen!=0})");
        return true;
    }

    public static void Tick()
    {
        if(backToLobby){backToLobby=false;MenuNav.SelectPlay("back to the lobby");}
        if(!Page.Shown)return;
        if(!FaUi.Alive(Page.Page)){Page.Shown=false;return;}
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Hangar_Scene"){Page.Hide("menu scene left");return;}
        long id=LobbyId();
        if(id!=0&&id!=lobbyAtOpen){Page.Hide("joined or created a lobby");backToLobby=true;return;}   // the game's lobby screen is on the Play tab
        float now=Time.unscaledTime;
        if(now>=nextFetch)
        {
            nextFetch=now+4f;
            try{if(people){mFetchOnline.Invoke(null,new object[]{Compat()});nextOnline=now+20f;}else mFetchLobbies.Invoke(null,new object[]{Compat(),now});}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES fetch: "+(e.InnerException??e).Message);}
        }
        if(!people&&now>=nextOnline){nextOnline=now+20f;try{mFetchOnline.Invoke(null,new object[]{Compat()});}catch{}}
        if(now<nextSig)return;nextSig=now+0.25f;
        var s=Signature(now);if(s==sig)return;sig=s;
        try{Build(now);}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_MOD_LOBBIES build: "+e);}
    }

    static object[] Arr(object a)=>a is Array x?x.Cast<object>().ToArray():Array.Empty<object>();
    static object Online()=>Get(fOnlineList)??Get(fOnline);
    static string Signature(float now)
    {
        var rows=Arr(Get(fLobbies));var ol=Online();
        string lob=string.Join(";",rows.Select(r=>S(r,"lobbyId")+S(r,"count")+S(r,"size")+S(r,"state")+S(r,"scenario")+B(r,"sameBuild")+B(r,"full")+B(r,"watchable")));
        string ppl=people?RankedMenu.OnlineSig()+"|"+(search!=null&&!search.WasCollected?search.text:"")+"|"+friendsOnly:"";
        float at=Get(fLobbiesAt) is float f?f:0;
        return $"{people}|{scroll}|{lob}|{ppl}|{I(ol,"total")}|{I(ol,"sameBuild")}|{Get(fLobbiesError)}|{Is(pLive)}|{Is(pInGroup)}|{Is(pFollowing)}|{(int)((now-at)/5)}|{LobbyId()!=0}|{FaUi.Chinese()}|{showPve}";
    }

    const int RowsShown=11;const float RowH=56,LeftW=420,RX=470,RW=1130;
    static void Build(float now)
    {
        Page.Clear();
        bool zh=FaUi.Chinese();string T(string en,string cn)=>zh?cn:en;
        if(people){PeoplePage(now,zh);return;}
        ShowKeep(false);
        // left column
        FaUi.Txt(0,0,LeftW,40,T("MOD LOBBIES","模组大厅"),30,FaUi.Main,true);
        FaUi.Txt(0,40,LeftW,24,T("Mod players only · Scenario lobbies only","仅模组玩家 · 仅剧本大厅"),15,FaUi.Dim);
        var plus=FaUi.Img(0,90,56,50,new Color(0,0,0,0.6f),true);FaUi.Frm(0,90,56,50,FaUi.Border);FaUi.Txt(0,90,56,50,"+",28,FaUi.Main,true,TextAlignmentOptions.Center);
        var bar=FaUi.Img(56,90,LeftW-56,50,new Color(1,1,1,0.06f),true);FaUi.Txt(76,90,LeftW-76,50,T("CREATE YOUR OWN LOBBY","创建你自己的大厅"),18,FaUi.Main,true);
        Action create=()=>{MenuNav.State("Mod Lobbies: CREATE YOUR OWN LOBBY");mCreate.Invoke(null,null);};
        FaUi.Click(0,90,56,50,create,plus,"create");FaUi.Click(56,90,LeftW-56,50,create,bar,"create");
        var ol=Online();
        FaUi.Txt(0,170,LeftW,26,T("ONLINE WITH THE MOD","在线模组玩家"),18,FaUi.Main,true);
        FaUi.Txt(0,196,140,60,ol==null?"—":I(ol,"total").ToString(),50,FaUi.Green,true);
        string product="";try{product=$"{pProduct?.Invoke(null,null)} {pProductVer?.Invoke(null,null)}".Trim();}catch{}
        FaUi.Txt(150,204,LeftW-150,50,ol==null?T("no connection to the queue server","无法连接匹配服务器"):T("your build: ","你的版本：")+I(ol,"sameBuild")+"\n"+product,15,FaUi.Dim,false,TextAlignmentOptions.TopLeft,true);
        if(LobbyId()!=0)FaUi.TextButton(0,300,LeftW,46,T("BACK TO YOUR LOBBY","返回你的大厅"),17,FaUi.Green,true,()=>{Page.Hide("back to lobby");MenuNav.SelectPlay("back to the lobby");},"back to lobby");
        FaUi.TextButton(0,360,LeftW,46,T("BACK","返回"),17,FaUi.Main,true,()=>{Page.Hide("back");MenuNav.SelectPlay("Mod Lobbies BACK");},"back");
        // FILTERS: one tick box for now (Lateralus 2 Dec 19:1x), the same box look as "Show in Mod Lobbies list"
        FaUi.Txt(0,440,LeftW,26,T("FILTERS","筛选"),18,FaUi.Main,true);
        var strip=FaUi.Img(0,472,LeftW,40,new Color(0,0,0,0.6f),true);
        var frame=FaUi.Img(10,480,24,24,Color.white);frame.sprite=FaUi.Tick(false);
        if(showPve){var tick=FaUi.Img(10,480,24,24,new Color(0.27f,0.9f,0.35f));tick.sprite=FaUi.Tick(true);}
        FaUi.Txt(44,472,LeftW-50,40,T("Show PvE lobbies","显示 PvE 大厅"),17,Color.white);
        FaUi.Click(0,472,LeftW,40,()=>{showPve=!showPve;scroll=0;MenuNav.State("Mod Lobbies filter: show PvE lobbies "+(showPve?"on":"off"));},strip,"pve filter");
        // right column: tabs, status, refresh
        FaUi.Tab(RX,0,230,40,T("MOD LOBBIES","模组大厅"),!people,()=>{people=false;scroll=0;nextFetch=0;sig="";},"tab lobbies");
        FaUi.Tab(RX+260,0,260,40,T("WHO IS ONLINE","在线玩家"),people,()=>{people=true;scroll=0;nextFetch=0;sig="";},"tab people");
        float at=Get(fLobbiesAt) is float f?f:0;
        string status=Get(fLobbiesError)!=null?T("no connection to the queue server","无法连接匹配服务器"):Is(pLive)?T("live","实时"):T("updated ","更新于 ")+(int)Mathf.Max(0,now-at)+T(" s ago"," 秒前");
        FaUi.Txt(RX+RW-420,0,280,40,status,15,FaUi.Dim,false,TextAlignmentOptions.MidlineRight);
        FaUi.TextButton(RX+RW-120,6,120,30,T("REFRESH","刷新"),14,FaUi.Main,true,()=>{nextFetch=0;nextOnline=0;try{mHello.Invoke(null,null);}catch{}},"refresh");
        FaUi.Txt(RX,48,RW,24,people?T("Players online with the mod. Grey: another build.","在线的模组玩家。灰色：其他版本。"):T("«Play» takes a seat, «Spectate» watches without one. Grey: another build.","「加入」占一个位置，「观战」不占位置。灰色：其他版本。"),15,FaUi.Dim);
        FaUi.HLine(RX,80,RW);
        if(people)People(ol,zh);else Lobbies(zh);
    }

    static void Pager(int total,bool zh)
    {
        if(total<=RowsShown)return;
        int pages=(total+RowsShown-1)/RowsShown,pg=scroll/RowsShown;
        float y=92+RowsShown*RowH+8;
        FaUi.TextButton(RX,y,120,30,"▲",14,FaUi.Main,pg>0,()=>{scroll=Math.Max(0,scroll-RowsShown);},"page up");
        FaUi.Txt(RX+130,y,200,30,(zh?"第 ":"page ")+(pg+1)+" / "+pages,14,FaUi.Dim,false,TextAlignmentOptions.Center);
        FaUi.TextButton(RX+340,y,120,30,"▼",14,FaUi.Main,pg<pages-1,()=>{scroll=Math.Min((pages-1)*RowsShown,scroll+RowsShown);},"page down");
    }

    static void Lobbies(bool zh)
    {
        string T(string en,string cn)=>zh?cn:en;
        var all=Arr(Get(fLobbies));var rows=showPve?all:all.Where(r=>!IsPve(r)).ToArray();
        if(rows.Length==0&&all.Length>0){FaUi.Txt(RX,200,RW,60,T($"No lobbies to show: {all.Length} PvE lobby(s) hidden by the filter.",$"没有可显示的大厅：{all.Length} 个 PvE 大厅已被筛选隐藏。"),20,FaUi.Main,false,TextAlignmentOptions.Center);return;}
        if(rows.Length==0){FaUi.Txt(RX,200,RW,60,T("No mod lobbies yet. Create your own lobby and you will be the first host.","还没有模组大厅。创建你自己的大厅，成为第一个房主。"),20,FaUi.Main,false,TextAlignmentOptions.Center);return;}
        bool inGroup=Is(pInGroup),following=Is(pFollowing);
        scroll=Math.Min(scroll,Math.Max(0,(rows.Length-1)/RowsShown*RowsShown));
        for(int i=0;i<RowsShown&&scroll+i<rows.Length;i++)
        {
            var r=rows[scroll+i];float y=92+i*RowH;bool same=B(r,"sameBuild"),full=B(r,"full");
            FaUi.Img(RX,y,RW,RowH-6,new Color(1,1,1,same?0.06f:0.03f));
            string mode=S(r,"mode");try{mode=mMode?.Invoke(null,new object[]{mode}) as string??mode;}catch{}
            FaUi.Txt(RX,y,64,RowH-6,mode,14,same?FaUi.Main:FaUi.Dim,true,TextAlignmentOptions.Center);
            FaUi.Txt(RX+78,y+4,RW-78-300,24,$"{S(r,"hostName")}   {I(r,"count")}/{I(r,"size")}",17,same?FaUi.Main:FaUi.Dim,true);
            string st=S(r,"state");
            string sub=st=="creating"?T("being created","正在创建"):full?T("full","已满"):T("gathering","招募中");
            if(S(r,"scenario") is string sc&&sc.Length>0)sub+=" · "+sc;else if(st=="creating")sub+=T(" · the host is picking the map"," · 房主正在选择地图");
            if(!same)sub+=T(" · another build"," · 其他版本");
            FaUi.Txt(RX+78,y+26,RW-78-300,20,sub,13,FaUi.Dim);
            var row=r;
            FaUi.TextButton(RX+RW-280,y+10,130,30,T("PLAY","加入"),14,FaUi.Green,same&&!full&&!inGroup,()=>{MenuNav.State($"Mod Lobbies: PLAY {S(row,"hostName")} {S(row,"lobbyId")}");mJoin.Invoke(null,new[]{row});},"play");
            FaUi.TextButton(RX+RW-140,y+10,130,30,T("SPECTATE","观战"),14,FaUi.Main,same&&B(r,"watchable")&&!following,()=>{MenuNav.State($"Mod Lobbies: SPECTATE {S(row,"hostName")} {S(row,"lobbyId")}");mWatch.Invoke(null,new[]{row});},"spectate");
        }
        Pager(rows.Length,zh);
    }

    // WHO IS ONLINE = the Ranked page's renderer (one source, RankedMenu.DrawOnline), full page width under the two tabs, no Invite buttons.
    // Lateralus 2 Dec 2026 19:4x ("I want the Who is online view to look like this again", ArrowQueue's 0.9.9c page): its subtitle, a search box
    // and FRIENDS ONLY at the top right, two columns of rows. The search box lives in Page.Keep, which a rebuild does not clear, so typing keeps
    // its focus; its text and the friends switch are in the page signature, so the list redraws as you type.
    static Il2CppTMPro.TMP_InputField search;static GameObject friendsBtn;static bool friendsOnly;
    static void PeoplePage(float now,bool zh)
    {
        string T(string en,string cn)=>zh?cn:en;
        FaUi.Tab(0,0,230,40,T("MOD LOBBIES","模组大厅"),false,()=>{people=false;scroll=0;nextFetch=0;sig="";ShowKeep(false);},"tab lobbies");
        FaUi.Tab(260,0,260,40,T("WHO IS ONLINE","在线玩家"),true,()=>{},"tab people");
        FaUi.TextButton(Page.DW-120,6,120,30,T("REFRESH","刷新"),14,FaUi.Main,true,()=>{nextFetch=0;nextOnline=0;try{mHello.Invoke(null,null);}catch{}},"refresh");
        FaUi.Txt(0,48,900,24,T("Players online with the mod. Grey: another build.","在线的模组玩家。灰色：其他版本。"),15,FaUi.Dim);
        ShowKeep(true);
        RankedMenu.OnlineFilter=search!=null&&!search.WasCollected?search.text??"":"";RankedMenu.OnlineFriendsOnly=friendsOnly;
        RankedMenu.DrawOnline(Page.Body,false);
    }
    static void ShowKeep(bool on)
    {
        if(!FaUi.Alive(Page.Keep))return;
        if(on&&(search==null||search.WasCollected))
        {
            var keep=FaUi.Cur;FaUi.Cur=Page.Keep;
            try
            {
                bool zh=FaUi.Chinese();
                search=FaUi.Input(Page.DW-480,44,300,30,zh?"按名字搜索…":"Search by name…");
                var go=new GameObject("Friends");var rt=go.AddComponent<RectTransform>();rt.SetParent(Page.Keep,false);friendsBtn=go;
                FaUi.Cur=rt;rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.anchoredPosition=Vector2.zero;rt.sizeDelta=new Vector2(Page.DW,80);
                DrawFriends();
            }
            finally{FaUi.Cur=keep;}
        }
        if(FaUi.Alive(Page.Keep)&&Page.Keep.gameObject.activeSelf!=on)Page.Keep.gameObject.SetActive(on);
    }
    static void DrawFriends()
    {
        if(!FaUi.Alive(friendsBtn))return;var keep=FaUi.Cur;FaUi.ClearChildren(friendsBtn.transform);FaUi.Cur=friendsBtn.transform;
        try{FaUi.TextButton(Page.DW-160,44,160,30,FaUi.T("FRIENDS ONLY","仅好友"),14,friendsOnly?FaUi.Green:FaUi.Main,friendsOnly,()=>{friendsOnly=!friendsOnly;scroll=0;DrawFriends();},"friends only");}
        finally{FaUi.Cur=keep;}
    }
    static void People(object ol,bool zh)
    {
        string T(string en,string cn)=>zh?cn:en;
        var ps=Arr(P(ol,"players"));
        if(ps.Length==0){FaUi.Txt(RX,200,RW,60,ol==null?T("No connection to the queue server.","无法连接匹配服务器。"):T("Nobody else is online with the mod.","没有其他模组玩家在线。"),20,FaUi.Main,false,TextAlignmentOptions.Center);return;}
        string me="";try{me=pSteamId?.Invoke(null,null)?.ToString()??"";}catch{}
        scroll=Math.Min(scroll,Math.Max(0,(ps.Length-1)/RowsShown*RowsShown));
        for(int i=0;i<RowsShown&&scroll+i<ps.Length;i++)
        {
            var p=ps[scroll+i];float y=92+i*RowH;bool same=B(p,"sameBuild");
            FaUi.Img(RX,y,RW,RowH-6,new Color(1,1,1,same?0.06f:0.03f));
            string st=S(p,"state");
            string state=st=="searching"?T("searching","搜索中"):st=="lobby"?T("in a lobby","在大厅"):st=="battle"?T("in battle","战斗中"):T("in the menu","在菜单");
            FaUi.Txt(RX+16,y+4,RW-300,24,S(p,"name")+(S(p,"steamId")==me?T(" (you)"," (你)"):""),17,same?FaUi.Main:FaUi.Dim,true);
            string build=string.Join(" · ",new[]{S(p,"pack"),S(p,"code")}.Where(x=>x.Length>0));
            FaUi.Txt(RX+16,y+26,RW-300,20,build+(same?"":T(" · another build"," · 其他版本")),13,FaUi.Dim);
            FaUi.Txt(RX+RW-260,y,250,RowH-6,state,15,st=="battle"?FaUi.Red:st=="lobby"?FaUi.Green:FaUi.Dim,false,TextAlignmentOptions.MidlineRight);
        }
        Pager(ps.Length,zh);
    }
}

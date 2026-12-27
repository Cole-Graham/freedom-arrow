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
    // Lateralus 17 Dec 2026 (thread Lateralus2): "a separate lobby system for PvE games". The page has three tabs: PvP LOBBIES, PLAYER vs. AI
    // LOBBIES and WHO IS ONLINE (this replaces the 2 Dec "Show PvE lobbies" filter). A lobby is Player vs. AI when its host made it with CREATE
    // PLAYER vs. AI LOBBY: it runs the map's "vs AI" twin (VsAiLobby.cs), whose name every player sees in the list. Old [FA] PvE maps
    // (hidden from the map lists, still installed) count too. The host's own lobby while it is still being created follows the button pressed.
    static bool IsPve(object r)=>IsPveName(S(r,"scenario"))||VsAiLobby.IsTwin(S(r,"scenario"))
        ||(S(r,"state")=="creating"&&VsAiLobby.Creating&&S(r,"hostName")==MyName());
    static string MyName(){try{return AccessTools.PropertyGetter(tGame,"MyName")?.Invoke(null,null) as string??"";}catch{return "";}}
    internal static bool IsPveName(string n)=>(n??"").IndexOf("PvE",StringComparison.OrdinalIgnoreCase)>=0;
    const int TabPvp=0,TabPve=1,TabPeople=2;
    static int tab;static bool people=>tab==TabPeople;static int scroll;static string sig="";static float nextFetch,nextOnline,nextSig;
    static long lobbyAtOpen;static bool backToLobby;

    public static void Install(HarmonyLib.Harmony h)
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
        if(Ready&&h!=null)
        {
            // Two postfixes on ArrowQueue (our bundled mod, not the game): they act only inside Create(), see SupportedPost / DefaultPost.
            var sup=AccessTools.Method(tGame,"SupportedScenarios");var def=AccessTools.Method(tGame,"DefaultMap");
            if(sup!=null)h.Patch(sup,postfix:new HarmonyMethod(typeof(ModLobbiesPage),nameof(SupportedPost)));
            if(def!=null)h.Patch(def,postfix:new HarmonyMethod(typeof(ModLobbiesPage),nameof(DefaultPost)));
            MenuNav.Health("mod_lobbies_create_kinds",sup!=null&&def!=null,sup!=null&&def!=null?"ArrowQueue Game.SupportedScenarios + Game.DefaultMap hooked (hidden PvE maps left out while creating)":"ArrowQueue Game.SupportedScenarios or DefaultMap not found: the create map list also shows the hidden PvE maps");
        }
        Page.OnHidden=_=>{TopPanel(false);tab=TabPvp;scroll=0;RankedMenu.HideSearch(Page.Keep);};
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
        tab=TabPvp;scroll=0;sig="";nextFetch=nextOnline=0;lobbyAtOpen=LobbyId();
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
        TopPanel(id!=0);
        float now=Time.unscaledTime;
        if(now>=nextFetch)
        {
            nextFetch=now+4f;
            try{if(people){mFetchOnline.Invoke(null,new object[]{Compat()});nextOnline=now+20f;}else mFetchLobbies.Invoke(null,new object[]{Compat(),now});}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES fetch: "+(e.InnerException??e).Message);}
        }
        if(people)RankedMenu.OnlineTick(now);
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
        string ppl=people?RankedMenu.OnlineSig():"";
        float at=Get(fLobbiesAt) is float f?f:0;
        return $"{tab}|{scroll}|{TopPanelLine()}|{lob}|{ppl}|{I(ol,"total")}|{I(ol,"sameBuild")}|{Get(fLobbiesError)}|{Is(pLive)}|{Is(pInGroup)}|{Is(pFollowing)}|{(int)((now-at)/5)}|{LobbyId()!=0}|{FaUi.Chinese()}";
    }

    const int RowsShown=11;const float RowH=56,LeftW=420,RX=470,RW=1130;
    static void Build(float now)
    {
        Page.Clear();
        bool zh=FaUi.Chinese();string T(string en,string cn)=>zh?cn:en;
        // left column
        FaUi.Txt(0,0,LeftW,40,T("MOD LOBBIES","模组大厅"),30,FaUi.Main,true);
        FaUi.Txt(0,40,LeftW,24,T("Mod players only · Scenario lobbies only","仅模组玩家 · 仅剧本大厅"),15,FaUi.Dim);
        // Lateralus 17 Dec: CREATE YOUR OWN LOBBY becomes CREATE PvP LOBBY and CREATE PLAYER vs. AI LOBBY. Both use ArrowQueue's own create flow
        // (search / group checks, map picker, private Scenario lobby); the map picker lists only that kind of map (CreateKind, see Install).
        CreateButton(90,T("CREATE PvP LOBBY","创建 PvP 大厅"),false);
        CreateButton(150,T("CREATE PvE LOBBY","创建 PvE 大厅"),true);
        var ol=Online();
        FaUi.Txt(0,230,LeftW,26,T("ONLINE WITH THE MOD","在线模组玩家"),18,FaUi.Main,true);
        FaUi.Txt(0,256,140,60,ol==null?"—":I(ol,"total").ToString(),50,FaUi.Green,true);
        string product="";try{product=$"{pProduct?.Invoke(null,null)} {pProductVer?.Invoke(null,null)}".Trim();}catch{}
        FaUi.Txt(150,264,LeftW-150,50,ol==null?T("no connection to the queue server","无法连接匹配服务器"):T("your build: ","你的版本：")+I(ol,"sameBuild")+"\n"+product,15,FaUi.Dim,false,TextAlignmentOptions.TopLeft,true);
        if(LobbyId()!=0)
        {
            FaUi.TextButton(0,340,LeftW,46,T("BACK TO YOUR LOBBY","返回你的大厅"),17,FaUi.Green,true,()=>{Page.Hide("back to lobby");MenuNav.SelectPlay("back to the lobby");},"back to lobby");
            FaUi.Txt(0,388,LeftW,24,TopPanelLine(),15,FaUi.Dim,false,TextAlignmentOptions.Center).richText=true;   // the hidden game panel's "Players ready n/n · …" line, with its colours (dev.7 showed the tags)
        }
        FaUi.TextButton(0,420,LeftW,46,T("BACK","返回"),17,FaUi.Main,true,()=>{Page.Hide("back");MenuNav.SelectPlay("Mod Lobbies BACK");},"back");
        // right column: tabs, status, refresh
        FaUi.Tab(RX,0,180,40,T("PvP LOBBIES","PvP 大厅"),tab==TabPvp,()=>{tab=TabPvp;scroll=0;nextFetch=0;sig="";},"tab pvp lobbies",new Color(0.93f,0.27f,0.25f));   // red (Lateralus 17 Dec)
        FaUi.Tab(RX+200,0,290,40,T("PvE LOBBIES","PvE 大厅"),tab==TabPve,()=>{tab=TabPve;scroll=0;nextFetch=0;sig="";},"tab player vs ai lobbies",new Color(0.33f,0.6f,1f));   // blue
        FaUi.Tab(RX+510,0,200,40,T("WHO IS ONLINE","在线玩家"),people,()=>{tab=TabPeople;scroll=0;nextFetch=0;sig="";},"tab people");
        float at=Get(fLobbiesAt) is float f?f:0;
        string status=Get(fLobbiesError)!=null?T("no connection to the queue server","无法连接匹配服务器"):Is(pLive)?T("live","实时"):T("updated ","更新于 ")+(int)Mathf.Max(0,now-at)+T(" s ago"," 秒前");
        FaUi.Txt(RX+RW-420,0,280,40,status,15,FaUi.Dim,false,TextAlignmentOptions.MidlineRight);
        FaUi.TextButton(RX+RW-120,6,120,30,T("REFRESH","刷新"),14,FaUi.Main,true,()=>{nextFetch=0;nextOnline=0;try{mHello.Invoke(null,null);}catch{}},"refresh");
        // Lateralus 3 Dec 2026 ("The who is online menu in the mod lobbies screen has the buttons move to the left, this is an incoherent
        // design"): the left column and the tabs stay in place on both tabs; WHO IS ONLINE is the shared renderer (RankedMenu.DrawOnline,
        // the same one the Ranked page uses) in the right column, without INVITE.
        if(people){RankedMenu.DrawOnline(Page.Body,Page.Keep,RX,48,RW,92+RowsShown*RowH+40-48,false);return;}
        RankedMenu.HideSearch(Page.Keep);
        FaUi.Txt(RX,48,RW,24,T("«Play» takes a seat, «Spectate» watches without one. Grey: another build.","「加入」占一个位置，「观战」不占位置。灰色：其他版本。"),15,FaUi.Dim);
        FaUi.HLine(RX,80,RW);
        Lobbies(zh);
    }

    // Lateralus 17 Dec 2026 ("propose a fix to the overlap of the back to lobby card on the mod lobbies menu", then option A "Do this"): while
    // this page is open in a lobby, the game's top-centre status panel (Pending / BACK TO LOBBY / Players ready) is faded out (not disabled,
    // so the game's lobby logic on it keeps running) and its ready line is shown under our BACK TO YOUR LOBBY. Restored when the page hides.
    static readonly List<CanvasGroup> faded=new();
    static void TopPanel(bool hide)
    {
        try
        {
            if(!hide){foreach(var cg in faded)if(cg!=null&&!cg.WasCollected){cg.alpha=1f;cg.blocksRaycasts=true;cg.interactable=true;}faded.Clear();return;}
            foreach(var tp in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.NetworkStatusTopPanel>())
            {
                var cg=tp.GetComponent<CanvasGroup>()??tp.gameObject.AddComponent<CanvasGroup>();
                if(cg.alpha>0f&&!faded.Contains(cg)){cg.alpha=0f;cg.blocksRaycasts=false;cg.interactable=false;faded.Add(cg);}
            }
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES top panel: "+e.Message);}
    }
    static string TopPanelLine()
    {
        try
        {
            foreach(var tp in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.NetworkStatusTopPanel>())
            {
                var parts=new List<string>();
                foreach(var t in new[]{tp._statusText,tp._bottomText})if(t!=null&&t.gameObject.activeInHierarchy&&!string.IsNullOrWhiteSpace(t.text))parts.Add(t.text.Trim());
                return string.Join(" · ",parts);
            }
        }
        catch{}
        return "";
    }

    static void CreateButton(float y,string label,bool pve)
    {
        var plus=FaUi.Img(0,y,56,50,new Color(0,0,0,0.6f),true);FaUi.Frm(0,y,56,50,FaUi.Border);FaUi.Txt(0,y,56,50,"+",28,FaUi.Main,true,TextAlignmentOptions.Center);
        var bar=FaUi.Img(56,y,LeftW-56,50,new Color(1,1,1,0.06f),true);FaUi.Txt(76,y,LeftW-76,50,label,18,FaUi.Main,true);
        Action create=()=>Create(pve);
        FaUi.Click(0,y,56,50,create,plus,pve?"create pve":"create pvp");FaUi.Click(56,y,LeftW-56,50,create,bar,pve?"create pve":"create pvp");
    }
    // Both buttons list the regular maps (Lateralus 17 Dec: "players should just be able to choose from the regular 1v1/2v2/3v3/4v4 map tabs").
    // The Player vs. AI button marks the lobby that is about to be made (VsAiLobby.BeginCreate). While CreateClicked runs (synchronous up to the
    // map picker), ArrowQueue's SupportedScenarios and DefaultMap leave out the hidden [FA] PvE maps.
    static int createKind=-1;
    static void Create(bool pve,bool unlisted=false)
    {
        MenuNav.State("Mod Lobbies: CREATE "+(pve?"PLAYER vs. AI":"PvP")+" LOBBY"+(unlisted?" (from the Play tab card: starts out of the list)":""));
        createKind=pve?TabPve:TabPvp;VsAiLobby.BeginCreate(pve);ModLobbyNoGroup.NextLobbyUnlisted(unlisted);
        try{mCreate.Invoke(null,null);}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES create: "+(e.InnerException??e).Message);}
        finally{createKind=-1;}
    }
    // "PvE" on the screen since 24 Dec 2026 (Osama: "Maybe instead of Player vs AI we call it PVE").
    // The Play tab's Player vs. AI card (Lateralus 20 Dec 2026, thread Lateralus UI, "go with A"): this page on its PLAYER vs. AI tab, then the
    // same create flow as CREATE PLAYER vs. AI LOBBY (map picker, then the lobby on the map's vs AI twin). The lobby starts out of the Mod
    // Lobbies list. A player who closes the map picker is on the PLAYER vs. AI tab, where co-op lobbies of other hosts are listed.
    public static void OpenVsAi()
    {
        if(!Open("the Play tab's Player vs. AI card")){MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES Player vs. AI card: the Mod Lobbies page did not open (ArrowQueue missing or not ready); no lobby made");return;}
        tab=TabPve;sig="";
        Create(true,true);
    }
    static int filterSaid;
    static void SupportedPost(object __result)
    {
        if(createKind<0||__result is not System.Collections.IList list)return;
        try
        {
            int before=list.Count;
            for(int i=list.Count-1;i>=0;i--){string n=ScenarioName(list[i]);if(IsPveName(n)||VsAiLobby.IsTwin(n))list.RemoveAt(i);}
            if(filterSaid++<3)MelonLogger.Msg($"FREEDOM_ARROW_MOD_LOBBIES create map list ({(createKind==TabPve?"Player vs. AI":"PvP")}): {list.Count} of {before} maps (hidden PvE maps left out)");
        }
        catch(Exception e){if(filterSaid++<3)MelonLogger.Warning("FREEDOM_ARROW_MOD_LOBBIES map filter: "+e.Message);}
    }
    static void DefaultPost(List<Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource> maps,ref Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource __result)
    {
        if(createKind<0)return;
        try{if(__result!=null&&(IsPveName(ScenarioName(__result))||VsAiLobby.IsTwin(ScenarioName(__result)))&&maps!=null&&maps.Count>0)__result=maps[0];}catch{}
    }
    static string ScenarioName(object s){try{return (s as Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource)?.MetaFile?.ScenarioName??P(s,"Name")?.ToString()??"";}catch{return "";}}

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
        bool pve=tab==TabPve;
        var rows=Arr(Get(fLobbies)).Where(r=>IsPve(r)==pve).ToArray();
        if(rows.Length==0){FaUi.Txt(RX,200,RW,60,pve?T("No PvE lobbies yet. Create one and you will be the first host.","还没有 PvE 大厅。创建一个，成为第一个房主。")
            :T("No PvP lobbies yet. Create one and you will be the first host.","还没有 PvP 大厅。创建一个，成为第一个房主。"),20,FaUi.Main,false,TextAlignmentOptions.Center);return;}
        bool inGroup=Is(pInGroup),following=Is(pFollowing);
        scroll=Math.Min(scroll,Math.Max(0,(rows.Length-1)/RowsShown*RowsShown));
        for(int i=0;i<RowsShown&&scroll+i<rows.Length;i++)
        {
            var r=rows[scroll+i];float y=92+i*RowH;bool ds=VsAiLobby.IsGpt(S(r,"scenario")),same=B(r,"sameBuild"),full=B(r,"full");
            FaUi.Img(RX,y,RW,RowH-6,new Color(1,1,1,same?0.06f:0.03f));
            string mode=S(r,"mode");try{mode=mMode?.Invoke(null,new object[]{mode}) as string??mode;}catch{}
            FaUi.Txt(RX,y,64,RowH-6,mode,14,same?FaUi.Main:FaUi.Dim,true,TextAlignmentOptions.Center);
            FaUi.Txt(RX+78,y+4,RW-78-300,24,$"{(ds?T(S(r,"hostName")+"'s Deepseek Lobby",S(r,"hostName")+" 的 Deepseek 大厅"):S(r,"hostName"))}   {I(r,"count")}/{I(r,"size")}",17,same?FaUi.Main:FaUi.Dim,true);
            string st=S(r,"state");
            string sub=st=="creating"?T("being created","正在创建"):full?T("full","已满"):T("gathering","招募中");
            if(ds)sub+=T(" · 3v3 against DeepSeek · random map"," · 3v3 对战 DeepSeek · 随机地图");else if(S(r,"scenario") is string sc&&sc.Length>0)sub+=" · "+sc;else if(st=="creating")sub+=T(" · the host is picking the map"," · 房主正在选择地图");
            if(!same)sub+=T(" · another build"," · 其他版本");
            FaUi.Txt(RX+78,y+26,RW-78-300,20,sub,13,FaUi.Dim);
            var row=r;
            FaUi.TextButton(RX+RW-280,y+10,130,30,T("PLAY","加入"),14,FaUi.Green,same&&!full&&!inGroup,()=>{MenuNav.State($"Mod Lobbies: PLAY {S(row,"hostName")} {S(row,"lobbyId")}");mJoin.Invoke(null,new[]{row});},"play");
            FaUi.TextButton(RX+RW-140,y+10,130,30,T("SPECTATE","观战"),14,FaUi.Main,same&&B(r,"watchable")&&!following&&!ds,()=>{MenuNav.State($"Mod Lobbies: SPECTATE {S(row,"hostName")} {S(row,"lobbyId")}");mWatch.Invoke(null,new[]{row});},"spectate");
        }
        Pager(rows.Length,zh);
    }

}

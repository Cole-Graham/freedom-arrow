using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The parts of the lobby screen without a search through the whole menu scene (Virgil V605 / V608, 30 Dec 2026). While a player was in a lobby,
// the lobby ticks looked for the slots, cards and panels with FindObjectsOfType four times a second, also while he was in the Armory. In Sam's
// dev.6 session that gave one slow frame of 80 to 90 ms every 0.16 s; the same is in 1.0.0c. The game's LobbyScreen holds all these parts
// itself, so only the parts under the screen that shows are read; no lobby screen shows = nothing is read.
// The whole-scene search stays: for a kind the check (below) finds outside the lobby screen, while the lobby launches (the game's voting pop-up
// has a team panel of its own), and when no lobby screen is known. A wrong guess here costs speed, never a lobby function.
static class LobbyParts
{
    // every lobby screen seen: MenuNav's hook on LobbyScreen.Init, the game's own NetworkScreen, and a search while none is known
    static readonly List<LobbyScreen> screens=new();static LobbyScreen last;static float nextLook;
    static bool InMenu=>UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Hangar_Scene";
    public static void Seen(LobbyScreen s){if(s!=null&&!screens.Contains(s))screens.Add(s);}
    static void Known()
    {
        screens.RemoveAll(s=>!FaUi.Alive(s));if(screens.Count>0)return;
        float now=Time.unscaledTime;if(now<nextLook)return;nextLook=now+5f;if(!InMenu)return;   // no search in a match
        try{var n=NetworkScreen.Instance;if(FaUi.Alive(n))Seen(n._lobby);}catch{}
        if(screens.Count==0)foreach(var s in UnityEngine.Object.FindObjectsOfType<LobbyScreen>())Seen(s);
    }
    // the lobby screen that shows, else null
    public static LobbyScreen Open{get{Known();foreach(var s in screens)if(s.gameObject.activeInHierarchy)return last=s;return null;}}
    // the one that shows, or the one that showed last
    public static LobbyScreen Screen=>Open??(FaUi.Alive(last)?last:null);

    // one kind of part: Whole = it is searched for in the whole scene, as before this file
    static class Kind<T> where T:Component{public static bool Whole;}
    static bool allWhole,launching;
    static bool Whole<T>() where T:Component=>allWhole||launching||Kind<T>.Whole;
    static bool Shows(Component c)=>FaUi.Alive(c)&&c.gameObject.activeInHierarchy;
    static List<T> Scene<T>() where T:Component{var l=new List<T>();if(InMenu)foreach(var c in UnityEngine.Object.FindObjectsOfType<T>())if(c!=null)l.Add(c);return l;}
    static List<T> Below<T>(params Component[] roots) where T:Component
    {
        var l=new List<T>();foreach(var r in roots)if(FaUi.Alive(r))foreach(var c in r.GetComponentsInChildren<T>(false))if(c!=null&&!l.Contains(c))l.Add(c);
        return l;
    }
    static List<T> One<T>(T c) where T:Component=>Shows(c)?new(){c}:new();
    static List<LobbySlotView> SlotsOf(LobbyScreen s)=>Below<LobbySlotView>(s._teamPanel?._team1Container,s._teamPanel?._team2Container);
    static List<TeamPanelEmptySlot> EmptyOf(LobbyScreen s)=>Below<TeamPanelEmptySlot>(s._teamPanel?._team1Container,s._teamPanel?._team2Container,s._teamWaitPanel);
    static List<TeamPanelPlayerInfo> PlayersOf(LobbyScreen s)
    {
        var l=Below<TeamPanelPlayerInfo>(s._teamPanel?._team1Container,s._teamPanel?._team2Container,s._teamWaitPanel);
        if(Shows(s._teamWaitPanel)&&s._teamWaitPanel._players!=null)foreach(var kv in s._teamWaitPanel._players)if(Shows(kv.Value)&&!l.Contains(kv.Value))l.Add(kv.Value);
        return l;
    }
    static List<T> Get<T>(Func<LobbyScreen,List<T>> under) where T:Component{if(Whole<T>())return Scene<T>();var s=Open;return s==null?new():under(s);}
    static T First<T>(List<T> l) where T:Component=>l.Count>0?l[0]:null;

    public static List<LobbySlotView> Slots()=>Get(SlotsOf);
    public static List<TeamPanelEmptySlot> EmptySlots()=>Get(EmptyOf);
    public static List<TeamPanelPlayerInfo> Players()=>Get(PlayersOf);
    public static LobbySettings Settings=>First(Get(s=>One(s._lobbySettings)));
    public static TeamPanelView Teams=>First(Get(s=>One(s._teamPanel)));
    public static TeamWaitPanel Wait=>First(Get(s=>One(s._teamWaitPanel)));
    public static List<LobbyForcesSettings> Forces()=>Get(s=>Below<LobbyForcesSettings>(s._lobbySettings));
    // the ready panel at the top middle, which other menu pages show too: kept when the game sets it up (PartySizeWarning's hook on OnInitialize)
    static readonly List<NetworkStatusTopPanel> tops=new();static float nextTop;
    public static void Seen(NetworkStatusTopPanel p){if(p!=null&&!tops.Contains(p))tops.Add(p);}
    static List<NetworkStatusTopPanel> TopsKnown()
    {
        tops.RemoveAll(p=>!FaUi.Alive(p));
        if(tops.Count==0&&Time.unscaledTime>=nextTop){nextTop=Time.unscaledTime+5f;foreach(var p in Scene<NetworkStatusTopPanel>())tops.Add(p);}
        return tops.FindAll(p=>p.gameObject.activeInHierarchy);
    }
    public static List<NetworkStatusTopPanel> TopPanels()=>Whole<NetworkStatusTopPanel>()?Scene<NetworkStatusTopPanel>():TopsKnown();

    // ---------- every half second in the menus ----------
    static float nextWatch,shownSince=-1f,blindSince=-1f;static bool compared,failed,looked;
    public static void Tick()
    {
        float now=Time.unscaledTime;if(failed||now<nextWatch)return;nextWatch=now+0.5f;
        try
        {
            GameServices.TryGetService<NetworkLobbyService>(out var lobby,false);bool inLobby=lobby!=null&&lobby.LobbyId!=0;
            launching=inLobby&&lobby.State?.Status==Il2CppNetworkCommon.Enums.LobbyStatus.Launching;
            if(!inLobby){shownSince=blindSince=-1f;return;}
            var s=Open;
            // The lobby page is on the screen and none of the known screens shows: another one is up (Virgil V615). LobbyScreenActive alone does not say so: the game keeps it while the player is
            // in the Armory (NetworkScreen.OnEnable reads it to open the same page again), so the page itself must show. No page known: as before, only while no screen is known.
            var page=NetworkScreen.Instance;
            if(s==null&&NetworkScreen.LobbyScreenActive&&(FaUi.Alive(page)?page.gameObject.activeInHierarchy:screens.Count==0))
            {
                if(blindSince<0f){blindSince=now;looked=false;}
                if(!looked&&now-blindSince>=2f)
                {
                    looked=true;int had=screens.Count;if(FaUi.Alive(page))Seen(page._lobby);foreach(var x in UnityEngine.Object.FindObjectsOfType<LobbyScreen>())Seen(x);
                    MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_PARTS lobby {lobby.LobbyId}: the lobby page shows but none of {had} known lobby screen(s); looked again, {screens.Count} known now, {(Open==null?"none":"one")} shows");
                }
                if(!allWhole&&now-blindSince>=10f){allWhole=true;MelonLogger.Warning($"FREEDOM_ARROW_LOBBY_PARTS lobby {lobby.LobbyId} shows for 10 s and none of {screens.Count} known lobby screen(s) does: whole-scene searches for the rest of the session, as before 1.0.1");}
            }
            else blindSince=-1f;
            if(s==null||launching){shownSince=-1f;return;}
            if(shownSince<0f)shownSince=now;
            if(!compared&&now-shownSince>=2f){compared=true;Compare(s);}   // the slots are built by then
        }
        catch(Exception e){failed=allWhole=true;launching=false;MelonLogger.Warning("FREEDOM_ARROW_LOBBY_PARTS off, whole-scene searches as before 1.0.1: "+e);}
    }
    // once a session: is everything of each kind that shows in the scene also found under the lobby screen? A kind that is not is searched for in the whole scene from now on
    static void Compare(LobbyScreen s)
    {
        var said=new List<string>();double ms=0;int kinds=0;
        void One_<T>(string name,List<T> under) where T:Component
        {
            long t=System.Diagnostics.Stopwatch.GetTimestamp();var scene=Scene<T>();ms+=(System.Diagnostics.Stopwatch.GetTimestamp()-t)*1000.0/System.Diagnostics.Stopwatch.Frequency;kinds++;
            int n=scene.Count(c=>under.Contains(c));said.Add($"{name} {n} of {scene.Count}");
            if(n==scene.Count)return;
            Kind<T>.Whole=true;var o=scene.First(c=>!under.Contains(c));string path=o.name;for(var p=o.transform.parent;p!=null;p=p.parent)path=p.name+"/"+path;
            MelonLogger.Warning($"FREEDOM_ARROW_LOBBY_PARTS {name}: {scene.Count-n} of {scene.Count} are not under the lobby screen (first: {path}); this kind keeps the whole-scene search");
        }
        One_("LobbySlotView",SlotsOf(s));One_("TeamPanelPlayerInfo",PlayersOf(s));One_("TeamPanelEmptySlot",EmptyOf(s));One_("TeamPanelView",One(s._teamPanel));One_("TeamWaitPanel",One(s._teamWaitPanel));
        One_("LobbySettings",One(s._lobbySettings));One_("LobbyForcesSettings",Below<LobbyForcesSettings>(s._lobbySettings));One_("NetworkStatusTopPanel",TopsKnown());
        MelonLogger.Msg($"FREEDOM_ARROW_LOBBY_PARTS under the lobby screen ({screens.Count} known): {string.Join(", ",said)} in the scene; one whole-scene search takes {ms/kinds:0.0} ms here");
    }
}

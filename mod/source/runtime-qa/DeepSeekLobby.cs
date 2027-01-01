using System.Collections;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppNetworkCommon.Messages.Clients;
using Il2CppNetworkCommon.Messages.Lobby;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// DeepSeek lobby (Osama 24 Dec 2026, thread 1567745029781454889): "Player vs Deepseek should open to a lobby except there's only 3 people. you can queue as any size such as a
// party of 1 or 2 or 3. If you queue with anything smaller than 3, the matchmaker puts you into a queue to find another player to fill the party to 3 ... If players want to queue as
// 1 or 2, they need to lock the slots before queueing up just like in vanilla, but obviuosly we're using our new lobby. We don't need to have a scenario selector, name should be
// #PLAYERNAME's Deepseek Lobby".
// Osama 26 Dec 2026: "you shouldn't be able to launch it by locking the slots, we want to HARD lock it to 3v3", "I should never be able to play anything other than a 3v3": three players
// against three bots or no start. No slot can be locked, and the PvE map list has no maps with the general.
// - The Play tab's DeepSeek card makes a normal private game lobby (ArrowQueue Flow.CreateOwn) on a random 3v3 map with an LLM general (VsAiLobby.IsGpt). It has the box
//   "Show in lobby list" of a PvP lobby, on by default (Osama 27 Dec 2026: "they should have the same options as the mulitplayer pvp to add them to the game list", "or make the game public"):
//   it stands under PvE LOBBIES, and PLAY there takes one of the three slots. Friends also come in with the game's own invites. The players' team has three slots, always open or taken; the other team has three bots.
// - Every PC in it calls the hub's DeepSeekSync once a second (hub/DeepSeek.cs). FIND MATCH: the hub looks for another searching party that fits; the smaller one gets the invite of the
//   other lobby, leaves its own and joins. No open slot left: the hub gives a start time (45 s to pick decks with strangers, 5 s without), everyone gets ready (by hand, or by itself when the time is up) and the host launches.
// - Our panel stands where the game's READY UP panel is in our lobbies: the left column under the flag rows (LobbyFrame.cs). The settings do nothing, and the map card
//   with its button is under a plain box (Osama 27 Dec 2026: "take off the map selection, the matchmaker chooses the map right?"; he had clicked the dead button 21 times; "replace it with a random 3v3 map or something like that"): the map is picked
//   at random when the lobby is made, and its picture and name stand there once the team is complete.
// - No spectator seats (Osama 28 Dec 2026, 15:21: "we should remove spectator slots for deepseek lobbies for next build"). In fight 10347271 the host watched and three others played: his PC runs the bots and paid them
//   nothing (FlatEconomy.WatchingHost). The wait list is hidden and cannot be entered (RankedDoor.cs), whoever stands in it takes a free slot, the host too; when the team is full the host's PC takes a fourth player
//   out of the lobby after 4 s. No launch while the host has no slot. Until then a fourth player watched as a neutral observer (27 Dec).
// No Harmony patch of its own. Logs: FREEDOM_ARROW_DEEPSEEK, state changes and the first errors.
static partial class DeepSeekLobby
{
    // Team sizes (Osama 31 Dec 2026, 17:29: "I want to allow people to play with deepseek with 2v2 and 4v4", "the game shouldn't start on its own, it should change the button to launch when the lobby is full"; 18:16: "Deep seek 1v1 is
    // ok"; Virgil V726, V736, V765). The size of a lobby is the size of its map (maps.json), so every PC in it knows it without a message. The host picks it in the pop-up (DeepSeekJoin.cs) or, while nobody is searched, in the lobby:
    // a new size draws a new map. 1v1 is the host alone: no open slot, in no list, and he can go to a bigger size. The host's LAUNCH starts the 5 s, nothing starts by itself; FIND MATCH stays on while the team is full, so when somebody
    // leaves the search goes on. The map of a full team stays; when somebody left and the team is full again a new one is drawn and everyone has to get ready again. Sizes = false: 3v3 and the old clock, as before.
    internal static readonly bool Sizes=true;const int Old=3;static int size=Old;
    internal static int TeamOf(string map)=>Sizes&&MapSizes.SizeOf(map) is {Length:3} s&&s[0] is >='1' and <='4'?s[0]-'0':Old;
    static List<ScenarioSource> Maps(int n)=>((IEnumerable)mMaps.Invoke(null,null)).Cast<ScenarioSource>().Where(s=>s?.Name!=null&&s.Name.Contains(VsAiLobby.DsMap,StringComparison.Ordinal)&&(MapSizes.SizeOf(s.Name)??"3v3")==$"{n}v{n}"
        &&!s.Name.Contains("Baltiisk")&&!s.Name.Contains("] Dam vs AI")&&MapDlc.CanHost(s.Name)).ToList();   // Osama 24 Dec 2026: "lets remove baltisk from the pool"; 27 Dec 01:46: "remove dam from the map pool...the AI seems so stupid there"
    static ScenarioSource Draw(List<ScenarioSource> maps){var pick=maps.Count>1?maps.Where(s=>s.Name!=lastMap).ToList():maps;var map=pick[new System.Random().Next(pick.Count)];lastMap=map.Name;return map;}
    // another map in the lobby that is open: the call the game's own map window makes (LobbyMapChange.cs)
    static Il2CppSystem.Action<bool,string> drawDone;static float drawAt=-100f;static bool redraw;static string mapSeen="",dlcMap="";
    static bool Redraw(NetworkLobbyService l,int n,string why)
    {
        if(!Ready()||!l.IsHost||!FaUi.Alive(settings)){Say($"no new map ({why}): the lobby screen is not known");return false;}
        var maps=Maps(n);if(maps.Count==0){Say($"no new map ({why}): no {n}v{n} map with an LLM general is installed");return false;}
        lastMap=l.State?.ScenarioMeta?.Name??lastMap;var map=Draw(maps);drawAt=Time.unscaledTime;tries.Clear();
        drawDone??=Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<bool,string>>(new Action<bool,string>((ok,err)=>Say("new map "+(ok?"set":"refused by the game: "+err))));
        Say($"new map ({why}): '{map.Name}' (one of {maps.Count})");settings.SetScenario(map,drawDone);return true;
    }
    static bool CanResize(NetworkLobbyService l,int n,int players)=>n!=size&&n>=players&&!search&&startAt<0f&&!launched&&hub.Coming==0&&Time.unscaledTime-drawAt>2f&&(size==1||solo||players<size);
    static void Resize(int n)
    {
        var l=Lobby();if(l?.State==null||here==0||!l.IsHost||!CanResize(l,n,Team(l).seated.Count))return;
        redraw=false;Redraw(l,n,$"size {size}v{size} -> {n}v{n}");
    }
    // every PC: the map of a full team has changed, so nobody is ready any more
    static void MapStep(NetworkLobbyService l,float now)
    {
        string map=l.State?.ScenarioMeta?.Name??"";size=TeamOf(map);if(!Sizes)return;
        if(size!=sizeSeen){sizeSeen=size;foreach(var g in hiddenUi)if(FaUi.Alive(g))g.SetActive(true);hiddenUi.Clear();nextLabels=0f;tries.Clear();}   // the seats of the new size show again, Labels hides the rest
        // a new host without the DLC of the map that is drawn (the old one left): another map, asked once for a map (MapDlc.cs)
        if(l.IsHost&&!launched&&startAt<0f&&map.Length>0&&map!=dlcMap&&now-drawAt>2f&&!MapDlc.CanHost(map)){dlcMap=map;Redraw(l,size,"the host does not have the DLC of this map");}
        int free=Team(l).free;if(l.IsHost&&!launched){if(free>0&&size>1&&mapFull)redraw=true;if(free==0&&redraw&&startAt<0f&&now-drawAt>2f){redraw=false;Redraw(l,size,"the team is full again");}}
        if(map!=mapSeen)
        {
            if(mapSeen.Length>0&&map.Length>0&&free==0&&mapFull&&size>1){int me=RankedMenu.MyClientId();if(!l.IsHost&&me>=0&&l.State.TryGetClientById(me,out var c)&&c?.Status==ClientLobbyStatus.Ready)l.ChangeClientReadyStatus(me,true);note=FaUi.T("New map: check your deck and ready up.","地图已更换：请检查卡组并重新准备。");noteUntil=now+12f;}
            mapSeen=map;
        }
        mapFull=free==0;
    }
    static bool mapFull;static int sizeSeen;
    // one PC tests a 2v2, 3v3 or 4v4: with an empty file UserData/FreedomArrow/deepseek-solo.txt a dev build counts the free seats as taken, so the host can launch alone. Releases and RCs never look for the file
    static bool solo;static void LookSolo()=>solo=Sizes&&Runtime.DevBuild&&File.Exists(Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"FreedomArrow","deepseek-solo.txt"));
    static MethodInfo mCreateOwn,mMaps,mStop,mJoin;static Type tInvite;
    static long here;static float createAt=-1f;static string lastMap="";
    public static bool Here=>here!=0;internal static bool Making=>createAt>0f;static float leftAt=-100f;
    public static bool JustLeft=>here!=0||moving||Time.unscaledTime-leftAt<4f;
    // players are on their way here, or the match starts, or it is a 1v1: nobody else comes in from the Mod Lobbies list
    internal static bool Hold=>here!=0&&(size==1||hub.Known&&hub.Coming>0||startAt>0f||launched);
    static int said,errs;
    static void Say(string s){if(said++<200)MelonLogger.Msg("FREEDOM_ARROW_DEEPSEEK "+s);}
    static void Err(string what,Exception e){if(errs++<8)MelonLogger.Warning($"FREEDOM_ARROW_DEEPSEEK {what}: {(e.InnerException??e).Message}");}
    static NetworkLobbyService Lobby(){try{GameServices.TryGetService<NetworkLobbyService>(out var l,false);return l;}catch{return null;}}

    static bool Ready()
    {
        if(mCreateOwn!=null)return true;
        var game=AccessTools.TypeByName("ArrowQueue.Game");var flow=AccessTools.TypeByName("ArrowQueue.Flow");var api=AccessTools.TypeByName("ArrowQueue.Api");tInvite=AccessTools.TypeByName("ArrowQueue.Invite");
        mMaps=game==null?null:AccessTools.Method(game,"SupportedScenarios");mJoin=game==null?null:AccessTools.Method(game,"Join");mStop=api==null?null:AccessTools.Method(api,"Stop");
        if(mMaps==null||mJoin==null||mStop==null||tInvite==null||flow==null)return false;
        return (mCreateOwn=AccessTools.Method(flow,"CreateOwn"))!=null;
    }

    // a new lobby: CREATE NEW LOBBY of the pop-up behind the Play tab's DeepSeek card (DeepSeekJoin.cs), and the Multiplayer page's LLM AI create button
    public static void Create(bool hidden=false,int n=Old)
    {
        float now=Time.unscaledTime;if(moving||createAt>0f&&now-createAt<15f)return;
        if(!Ready()){MelonLogger.Error("FREEDOM_ARROW_DEEPSEEK: ArrowQueue Flow.CreateOwn / Game.SupportedScenarios / Game.Join not found; no lobby made");return;}
        var maps=Maps(Sizes?n:Old);
        if(maps.Count==0){MelonLogger.Error("FREEDOM_ARROW_DEEPSEEK: no map with an LLM general is installed; no lobby made");return;}
        var map=Draw(maps);
        mStop.Invoke(null,new object[]{true,false});   // a ranked search of this player ends
        VsAiLobby.BeginCreate(true);ModLobbyNoGroup.NextLobbyUnlisted(hidden);createAt=now;
        Say($"create: a lobby on '{map.Name}' (one of {maps.Count} maps)");
        mCreateOwn.Invoke(null,new object[]{map,false,now});
    }

    // ---------- every frame in the menus ----------
    static float nextPass;
    public static void Tick()
    {
        try
        {
            float now=Time.unscaledTime;Panel(now);JoinTick(now);if(now<nextPass)return;nextPass=now+0.25f;
            var l=Lobby();long id=l?.LobbyId??0;
            if(moving){MoveStep(l,id,now);if(moving)return;}
            if(id==0){if(createAt>0f&&now-createAt>90f)createAt=-1f;if(here!=0)Left(now);if(now<goodbyeUntil)Sync(null,0,now);return;}
            if(here!=0&&here!=id)Left(now);
            if(createAt>0f&&l.IsHost&&VsAiLobby.IsGpt(l.State?.ScenarioMeta?.Name)){createAt=-1f;Enter(id,"made with the DeepSeek card");}
            if(!VsAiLobby.IsGpt(l.State?.ScenarioMeta?.Name))return;
            size=TeamOf(l.State?.ScenarioMeta?.Name);Sync(l,id,now);if(here!=id)return;MapStep(l,now);
            if(unseated&&SlotsOf(l,side).Any(s=>s!=null&&s.Status==LobbySlotStatus.Occupied&&s.ClientId==RankedMenu.MyClientId()))unseated=false;
            Seats(l,now);Labels(l);if(Shown){RankedMenu.HideManual();if(RankedMenu.HideWaitList())Say("wait list hidden");}else RankedMenu.ShowManual();Start(l,now);   // on another page the game's own bar is back: its BACK TO LOBBY is the way in
        }
        catch(Exception e){Err("tick",e);}
    }
    static void Enter(long id,string how){LookSolo();if(solo)Say("TEST: deepseek-solo.txt is there, free seats count as taken");here=id;mapSeen=dlcMap="";sizeSeen=0;mapFull=redraw=false;drawAt=-100f;search=play=false;startAt=-1f;launched=false;hub=default;hubAt=-1f;tries.Clear();outside.Clear();Say($"in DeepSeek lobby {id} ({how})");}
    static float goodbyeUntil=-1f;
    static void Left(float now)
    {
        Say($"left lobby {here}");if(unseated){unseated=false;if(!moving)Popup(FaUi.T("The last slot was taken before you got in.","最后一个位置已被占用。"));}here=0;leftAt=now;search=play=false;startAt=-1f;goodbyeUntil=now+10f;   // a host who was moved closes his lobby: his guests still ask where to go
        if(FaUi.Alive(settings)&&settings._lobbyName!=null)settings._lobbyName.enableAutoSizing=false;settings=null;
        RankedMenu.ShowManual();foreach(var g in hiddenUi)if(FaUi.Alive(g))g.SetActive(true);hiddenUi.Clear();
    }

    // ---------- the hub ----------
    struct Hub{public bool Known,Searching,Matched;public int Players,Coming,Open,Wait,Others,Waiting;public string Host;}
    static Hub hub;static float hubAt=-1f,nextSync,askedAt;static volatile string answer;
    static bool search,play;static float startAt=-1f;
    static bool Connected=>hubAt>0f&&Time.unscaledTime-hubAt<8f;
    static void Sync(NetworkLobbyService l,long id,float now)
    {
        if(answer is string a){answer=null;try{Take(a,l,id,now);}catch(Exception e){Err("answer",e);}if(moving)return;}
        if(now<nextSync)return;nextSync=now+(here!=0||l==null?1f:3f);askedAt=now;
        var r=new Dictionary<string,object>{["lobby"]=id==0?"":id.ToString()};
        if(l!=null&&here==id&&l.IsHost)
        {
            var (_,seated,free)=Team(l);r["host"]=true;r["listed"]=ModLobbyNoGroup.Listed;r["search"]=search;r["play"]=play;r["players"]=seated;r["free"]=free;if(Sizes){r["size"]=size;r["manual"]=true;}
            var i=l.GetInviteMessage();
            if(i!=null&&!string.IsNullOrEmpty(i.Ip)&&i.Port!=0)r["invite"]=new Dictionary<string,object>{["ip"]=i.Ip,["port"]=(int)i.Port,["proxyPort"]=(int)i.ProxyPort,["instanceId"]=(int)i.InstanceId,["password"]=i.Password??"",["md5"]=i.Md5??"",["lobbyType"]=(int)i.LobbyType};
        }
        RankedMenu.HubCall("DeepSeekSync",j=>answer=j,r);
    }
    static void Take(string json,NetworkLobbyService l,long id,float now)
    {
        using var d=JsonDocument.Parse(json);var r=d.RootElement;hubAt=now;
        if(!r.GetProperty("known").GetBoolean()){if(here==id&&id!=0&&l!=null&&!l.IsHost)startAt=-1f;return;}
        if(r.TryGetProperty("move",out var mv)&&mv.ValueKind==JsonValueKind.Object){BeginMove(mv,r.GetProperty("moveHost").GetString()??"",l,id,now);return;}
        if(id==0||r.TryGetProperty("host",out var host)==false)return;
        if(here!=id)Enter(id,"the host's lobby is a DeepSeek lobby");
        int I(string k)=>r.GetProperty(k).GetInt32();
        var was=hub;hub=new Hub{Known=true,Host=host.GetString()??"",Searching=r.GetProperty("searching").GetBoolean(),Matched=r.GetProperty("matched").GetBoolean(),Players=I("players"),Coming=I("coming"),Open=I("open"),Wait=I("waitSec"),Others=I("others"),Waiting=r.TryGetProperty("waiting",out var wt)&&wt.ValueKind==JsonValueKind.Number?wt.GetInt32():0};
        if(was.Players!=hub.Players||was.Searching!=hub.Searching||was.Coming!=hub.Coming)Say($"hub: {hub.Players} players, {hub.Coming} on the way, {hub.Open} open, searching {hub.Searching}");
        int ms=I("startMs");
        if(ms<0){if(startAt>0f&&!launched)Say("start cancelled");startAt=-1f;}
        else{float at=now+ms/1000f;if(startAt<0f)Say($"team complete: start in {ms/1000f:0} s");startAt=startAt<0f?at:Mathf.Min(startAt,at);}
    }

    // ---------- moving to the lobby the matchmaker found ----------
    static bool moving,wasHost;static float moveAt,nextMove;static long moveFrom;static object moveInvite;static string moveHost="";static bool joined;
    static void BeginMove(JsonElement mv,string host,NetworkLobbyService l,long id,float now)
    {
        if(!Ready())return;
        var inv=Activator.CreateInstance(tInvite,true);
        foreach(var f in tInvite.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic))
            if(mv.TryGetProperty(f.Name,out var v))f.SetValue(inv,f.FieldType==typeof(string)?v.GetString():v.GetInt32());
        joinMove=false;moveInvite=inv;moveHost=host;moveFrom=id;moveAt=now;nextMove=0f;joined=false;wasHost=l!=null&&id!=0&&l.IsHost;moving=true;search=play=false;startAt=-1f;goodbyeUntil=-1f;wayGone=false;wayAnswer=null;nextWay=now+1f;
        Say($"match found: moving from lobby {id} to {host}'s lobby{(wasHost?" (host: the guests go first)":"")}");
    }
    static void MoveStep(NetworkLobbyService l,long id,float now)
    {
        if(now-moveAt>45f){moving=false;EndJoin(l);if(JoinFailed(FaUi.T("Could not get into the lobby.","无法进入大厅。")))return;MoveFailed(FaUi.T("Could not join the team that was found. Try again.","无法加入找到的队伍，请重试。"),now,id);return;}
        if(id!=0&&id==moveFrom)
        {   // the guests ask once a second, so the host closes his lobby a little later
            if(now-moveAt>=(wasHost?2.5f:0f)&&now>=nextMove){nextMove=now+4f;Say($"leaving lobby {id}");l.ExitLobby();}
            return;
        }
        if(id!=0){moving=false;here=0;Say($"joined lobby {id} of {moveHost}");Enter(id,joinMove?"joined an open lobby":"found by the matchmaker");unseated=joinMove;joinMove=false;return;}
        if(here!=0){Left(now);goodbyeUntil=-1f;nextMove=now+1.5f;return;}   // the game closes the old lobby screen first
        if(now>=nextMove&&!joined){joined=true;Say($"joining {moveHost}'s lobby");mJoin.Invoke(null,new[]{moveInvite});}   // once: a second try while the first still connects opens the game's "already in a lobby" warning
    }

    // the game's own try to get in, and its "Loading..." box
    static void EndJoin(NetworkLobbyService l){try{l?.ExitLobby();if(GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.Popup.PopupService>(out var pop,false))pop?.ClosePopup();}catch(Exception e){Err("end the failed join",e);}}
    // a move of the matchmaker is over and he is in no lobby: the reason stands in the panel, FIND MATCH works again
    static void MoveFailed(string why,float now,long id=0){note=why;noteUntil=now+12f;Say("the move failed: "+why);if(here!=0&&id!=here)Left(now);goodbyeUntil=-1f;}

    // ---------- the slots ----------
    static TeamSide side=TeamSide.Alpha;   // the players' team
    static TeamSide Other(TeamSide s)=>s==TeamSide.Alpha?TeamSide.Bravo:TeamSide.Alpha;
    static LobbySlot[] SlotsOf(NetworkLobbyService l,TeamSide s)=>l.State?.Teams!=null&&l.State.Teams.TryGetValue(s,out var t)&&t?.Slots!=null?t.Slots.ToArray():Array.Empty<LobbySlot>();
    // the players' team, the Steam ids of the players in it and how many are missing for three
    static (TeamSide side,List<string> seated,int free) Team(NetworkLobbyService l)
    {
        int Humans(TeamSide s)=>SlotsOf(l,s).Count(x=>x!=null&&x.Status==LobbySlotStatus.Occupied&&!x.IsBot);
        if(l.State.TryGetClientById(l.State.HostId,out var h)&&h!=null&&h.TeamSide is TeamSide.Alpha or TeamSide.Bravo)side=h.TeamSide;
        else if(Humans(side)==0&&Humans(Other(side))>0)side=Other(side);
        var seated=new List<string>();var slots=SlotsOf(l,side);
        for(int i=0;i<Math.Min(size,slots.Length);i++)
        {
            var s=slots[i];if(s==null)continue;
            if(s.Status==LobbySlotStatus.Occupied&&!s.IsBot){string id="";if(l.State.TryGetClientById(s.ClientId,out var c)&&c!=null)id=RankedMenu.SteamOf(c);seated.Add(id.Length>0?id:"client"+s.ClientId);}
        }
        return (side,seated,solo&&seated.Count>0?0:Math.Max(0,size-seated.Count));   // every slot without a player is open, whatever the lobby has in it right now
    }
    // the players in the wait list (the game's team "NotDefined")
    static List<ClientInfo> Waiting(NetworkLobbyService l)
    {
        var r=new List<ClientInfo>();if(l.State?.Teams==null||!l.State.Teams.TryGetValue(TeamSide.NotDefined,out var t)||t?.Clients==null)return r;
        var e=t.Clients.GetEnumerator();var step=e.Cast<Il2CppSystem.Collections.IEnumerator>();
        while(step.MoveNext()){var c=e.Current.Value;if(c!=null&&!c.IsBot)r.Add(c);}
        return r;
    }
    static bool HostSits(NetworkLobbyService l)=>SlotsOf(l,side).Take(size).Any(s=>s!=null&&!s.IsBot&&s.Status==LobbySlotStatus.Occupied&&s.ClientId==l.State.HostId);
    static readonly Dictionary<int,float> outside=new();   // players without a slot in a full lobby, since when
    // the players in the three slots are ready; the host always counts as ready, and observers do not count
    static bool TeamReady(NetworkLobbyService l)=>SlotsOf(l,side).Take(size).All(s=>s!=null&&(solo&&s.Status!=LobbySlotStatus.Occupied||s.ClientId==l.State.HostId||l.State.TryGetClientById(s.ClientId,out var c)&&c!=null&&c.Status==ClientLobbyStatus.Ready));
    // Ready buttons (Lateralus 28 Dec 2026, thread Lateralus2: "are there ready buttons in the deepseek lobbies? there should be"): each team mate of the host has READY UP / CANCEL
    // READY in our panel as soon as he sits in a slot; the tick on his card shows it. The host's START needs all of them ready. After a search with strangers the clock still starts
    // the match by itself and makes everyone ready at its end, so nobody can hold it up; when all are ready before, the host can start at once.
    static (bool me,int ready,int mates) Ready(NetworkLobbyService l)
    {
        int id=RankedMenu.MyClientId(),ready=0,mates=0;bool me=false;
        foreach(var s in SlotsOf(l,side).Take(size))
            if(s!=null&&s.Status==LobbySlotStatus.Occupied&&!s.IsBot&&s.ClientId!=l.State.HostId&&l.State.TryGetClientById(s.ClientId,out var c)&&c!=null){mates++;if(c.Status==ClientLobbyStatus.Ready){ready++;me|=c.Id==id;}}
        return (me,ready,mates);
    }
    static float readyClick;
    static void ToggleReady()
    {
        var l=Lobby();int me=RankedMenu.MyClientId();float now=Time.unscaledTime;if(l?.State==null||me<0||now<readyClick||!l.State.TryGetClientById(me,out var c)||c==null)return;
        readyClick=now+1f;bool on=c.Status!=ClientLobbyStatus.Ready;l.ChangeClientReadyStatus(me,!on);Say(on?"READY UP":"CANCEL READY");   // the game sends the chosen deck with it
    }
    static readonly Dictionary<string,int> tries=new();static float nextSeats;
    static void Seats(NetworkLobbyService l,float now)
    {
        if(now<nextSeats)return;nextSeats=now+0.75f;
        var (mine,_,free)=Team(l);var ours=SlotsOf(l,mine);var theirs=SlotsOf(l,Other(mine));if(ours.Length==0||theirs.Length==0)return;
        // a player who came in on the other team or in the wait list takes a free slot of ours, the host too
        int me=RankedMenu.MyClientId();
        if(me>=0&&!launched&&l.State.TryGetClientById(me,out var ci)&&ci!=null&&(ci.TeamSide!=mine||Array.FindIndex(ours,s=>s!=null&&s.Status==LobbySlotStatus.Occupied&&s.ClientId==me)>=size))   // or his seat is gone: the host picked a smaller size
        {for(byte i=0;i<Math.Min(size,ours.Length);i++)if(ours[i]?.Status==LobbySlotStatus.Free){if(Try("seat",l.IsHost?60:10))l.ChangeClientSlot(mine,i);break;}}
        else tries.Remove("seat");
        if(!l.IsHost)return;
        bool Try(string what,int most){tries.TryGetValue(what,out int n);if(n>=most)return false;tries[what]=n+1;if(n==most-1)Say($"{what}: gave up after {most} tries");return true;}
        void Set(TeamSide s,int i,LobbySlotStatus to){if(!Try($"{s} {i} -> {to}",40))return;if(tries[$"{s} {i} -> {to}"]<=3)Say($"slot {s} {i} -> {to}");l.ChangeSlotStatus(s,(byte)i,to,0,0);}
        for(int i=0;i<ours.Length;i++)
        {
            var s=ours[i];if(s==null)continue;
            if(i>=size){if(s.Status==LobbySlotStatus.Free||s.Status==LobbySlotStatus.OccupiedByBot)Set(mine,i,LobbySlotStatus.Locked);continue;}
            if(s.Status is LobbySlotStatus.OccupiedByBot or LobbySlotStatus.Locked)Set(mine,i,LobbySlotStatus.Free);   // the lobby fills the bot slots of the map by itself; no slot stays locked
        }
        var waiting=free==0&&!launched?Waiting(l):new();foreach(int k in outside.Keys.Where(k=>waiting.All(w=>w.Id!=k)).ToList())outside.Remove(k);
        foreach(var w in waiting)if(w.Id!=me){if(!outside.TryGetValue(w.Id,out float since))outside[w.Id]=now;else if(now-since>=4f&&Try($"remove {w.Id}",5)){outside[w.Id]=now;l.KickClient(w.Id);Say($"the team is full and a DeepSeek lobby has no spectator seats: {w.Name} ({w.Id}) removed from the lobby");}}
        for(int i=0;i<theirs.Length;i++)
        {
            var s=theirs[i];if(s==null||s.Status==LobbySlotStatus.Inaccessible)continue;
            if(i<size){if(s.Status is LobbySlotStatus.Free or LobbySlotStatus.Locked&&Try($"bot {i}",40))VsAiLobby.AddBot(Other(mine),(byte)i);}
            else if(s.Status==LobbySlotStatus.Free)Set(Other(mine),i,LobbySlotStatus.Locked);
            else if(s.Status==LobbySlotStatus.OccupiedByBot)Set(Other(mine),i,tries.TryGetValue($"{Other(mine)} {i} -> Locked",out int n)&&n%4>=2?LobbySlotStatus.Free:LobbySlotStatus.Locked);   // a slot that keeps its bot is freed first
        }
    }

    // ---------- what the game's lobby screen shows ----------
    static readonly List<GameObject> hiddenUi=new();
    static string HostName(NetworkLobbyService l){var n=l?.State?.HostName;return string.IsNullOrEmpty(n)?hub.Host??"":n;}
    static string Title(NetworkLobbyService l)=>FaUi.T($"{HostName(l)}'s Deepseek Lobby",$"{HostName(l)} 的 Deepseek 大厅");
    static string MapLabel(string name){int i=(name??"").IndexOf(" vs AI",StringComparison.Ordinal);return (i<0?name??"":name[..i]).Replace("[FA] ","");}
    static LobbySettings settings;static float nextLabels;
    static void Labels(NetworkLobbyService l)
    {
        float now=Time.unscaledTime;if(now<nextLabels)return;nextLabels=now+0.25f;
        if(!Shown){var s=LobbyParts.Settings;if(s!=null)settings=s;}
        void Hide(GameObject g){if(g!=null&&g.activeSelf){g.SetActive(false);hiddenUi.Add(g);}}
        void Put(TextMeshProUGUI t,string s){if(t!=null&&t.text!=s)t.text=s;}
        if(FaUi.Alive(settings))
        {
            var name=settings._lobbyName;if(name!=null&&!name.enableAutoSizing){name.fontSizeMax=name.fontSize;name.fontSizeMin=9f;name.enableAutoSizing=true;}
            Put(name,Title(l));Put(settings._selectedMapScenario,MapLabel(l.State?.ScenarioMeta?.Name));
            Put(settings._scenarioDescription,FaUi.T("DeepSeek leads the enemy team. It has 1.5 x starting points and income.","DeepSeek 指挥敌方队伍，拥有 1.5 倍初始点数和收入。"));
            Hide(settings._publicOptionsButton?.gameObject);
        }
        foreach(var v in LobbyParts.Slots()){
            if(v==null)continue;if(v.Index>=size){Hide(v.gameObject);continue;}   // as many a side as the map is for
            if(v.EmptySlot is not {} es)continue;
            foreach(var b in new[]{es._botButton,es._lockButton,es._unlockButton})if(b!=null&&b.gameObject.activeSelf)b.gameObject.SetActive(false);   // no bots in the players' team, no locks
        }
    }
    // the lobby's settings and the slot locks do nothing here (RankedLobby.SettingsLocked, LobbyMapChange)
    public static bool Refuses(string what){if(!Here)return false;Say(what+" refused: a DeepSeek lobby has none");return true;}

    // ---------- start ----------
    static bool launched;static float readyTry,launchTry,nextBots,nextWhy;
    static void Start(NetworkLobbyService l,float now)
    {
        var (_,seated,free)=Team(l);
        if(l.IsHost&&free>0){play=false;if(!launched)startAt=-1f;}   // a player left: FIND MATCH again
        if(startAt<0f||launched)return;
        if(Sizes&&l.IsHost&&!TeamReady(l)){play=false;startAt=-1f;nextSync=0f;Say("start cancelled: not everyone is ready");return;}
        if(Sizes&&!l.IsHost)return;   // ready by hand only
        if(!l.IsHost)
        {
            int me=RankedMenu.MyClientId();
            if(startAt-now<=4f&&now>=readyTry&&me>=0&&l.State.TryGetClientById(me,out var ci)&&ci!=null&&ci.TeamSide==side&&ci.Status!=ClientLobbyStatus.Ready){readyTry=now+3f;l.ChangeClientReadyStatus(me);Say("ready");}
        }
        else if(now>=startAt&&now>=launchTry)
        {
            launchTry=now+1f;int bots=SlotsOf(l,Other(side)).Take(size).Count(x=>x!=null&&(x.Status==LobbySlotStatus.OccupiedByBot||x.Status==LobbySlotStatus.Occupied&&x.IsBot));
            if(seated.Count!=size&&!solo||bots!=size){if(now>=nextBots){nextBots=now+10f;Say($"no launch: {seated.Count} players against {bots} bots, a DeepSeek match here is {size}v{size}");}return;}
            if(!HostSits(l)){if(now>=nextBots){nextBots=now+10f;Say("no launch: the host has no slot, his PC would not pay the bots");}return;}
            if(TeamReady(l)){launched=true;l.ChangeLobbyStatus(LobbyStatus.Launching);Say($"host launched the match: {seated.Count} players on {MapLabel(l.State?.ScenarioMeta?.Name)}");}
            else if(now>=nextWhy){nextWhy=now+10f;Say($"no launch yet, not ready: {string.Join(", ",SlotsOf(l,side).Take(size).Where(s=>s!=null&&s.ClientId!=l.State.HostId).Select(s=>l.State.TryGetClientById(s.ClientId,out var c)&&c!=null?c:null).Where(c=>c!=null&&c.Status!=ClientLobbyStatus.Ready).Select(c=>$"{c.Name} ({c.Status})"))}");}
        }
    }

    // ---------- our panel, in the place of the game's READY UP panel ----------
    // Osama 27 Dec 2026: "It doesn't seem like that find match button is a native ui element?": the panel and the map box are children of the game's lobby screen (RankedMenu.LobbyLayer), as the box
    // "Show in lobby list" is. Before, they were on a canvas of ours over the whole menu, which is left only for the notes on another page (a match starts, moving to a team)
    static RectTransform layer;
    static void Off(){if(built.Length==0)return;built="";clock=null;if(FaUi.Alive(canvas))canvas.gameObject.SetActive(false);if(FaUi.Alive(layer))UnityEngine.Object.Destroy(layer.gameObject);layer=null;}
    static Canvas canvas;static (bool me,int ready,int mates) rd;static string built="";static bool panelOff;static TextMeshProUGUI clock;static string note="";static float noteUntil;
    const float PW=360,PH=186;static readonly Color Neon=new(0.22f,1f,0.08f),Blue=new(0.3f,0.42f,1f),Bg=new(0.055f,0.063f,0.075f,1f);
    static string Clock(float s){int n=Mathf.Max(0,Mathf.CeilToInt(s));return $"{n/60}:{n%60:00}";}
    static void Panel(float now)
    {
        if(panelOff)return;
        try
        {
            var l=here!=0?Lobby():null;bool host=l!=null&&here!=0&&l.IsHost;
            if(here==0&&!moving&&now>=noteUntil){Off();return;}
            int players=0,free=0;rd=default;if(here!=0&&l?.State!=null){var t=Team(l);players=t.seated.Count;free=t.free;rd=Ready(l);}
            string state=moving?"move":here==0?"note":launched?"launch":startAt>0f?"start":hub.Known&&hub.Coming>0?"coming":(host?search:hub.Searching)&&free>0?"search":free>0?"idle":"full";
            // Osama 27 Dec 2026: "the find a match button should be hidden when you leave the lobby and return when you get back to the lobby": on another menu page (Mod Lobbies, Arsenal) the panel is off.
            // Only a match that is about to start still shows, in the middle of the top edge
            if(shownHere!=Shown){shownHere=!shownHere;nextPass=0f;}   // the pass of this frame hides or shows the game's bar with it
            if(here!=0&&!moving&&!shownHere&&state!="start"&&state!="launch"){Off();return;}
            float top=ModLobbyNoGroup.ColumnTop;   // the two boxes push the flag rows, and the game's ready panel, down (LobbyFrame)
            if(top!=panelTop){panelTop=top;built="-";}
            string key=$"{shownHere}{RankedMenu.LobbyReady}|{state}|{host}|{players}|{free}|{hub.Matched}|{hub.Others}|{hub.Waiting}|{Connected}|{(l==null?"":HostName(l))}|{moveHost}|{FaUi.Chinese()}|{(now<noteUntil?note:"")}|{rd}|{size}{now-drawAt>2f}|{MapBox(l,free)}";
            if(key!=built||!FaUi.Alive(layer)&&!(FaUi.Alive(canvas)&&canvas.gameObject.activeSelf)){Build(state,host,players,free,l);built=key;}
            if(clock!=null)clock.text=state switch{"start"=>Clock(startAt-now),"search"=>Clock(host?now-searchFrom:hub.Wait+now-hubAt),_=>""};
        }
        catch(Exception e){panelOff=true;MelonLogger.Error("FREEDOM_ARROW_DEEPSEEK panel failed, off for this session (the game's own ready panel is back): "+e);RankedMenu.ShowManual();built="-";Off();}
    }
    static bool Shown=>FaUi.Alive(settings)&&settings.gameObject.activeInHierarchy;   // the lobby screen is open
    static bool shownHere;static float panelTop=602f,searchFrom;static Rect? mapBox;static string mapName="";static Sprite mapPic;
    // where the map card stands now and the name and the game's picture of the map once nobody is missing; all rebuild the panel when they change
    static string MapBox(NetworkLobbyService l,int free)
    {
        mapBox=here!=0&&RankedMenu.MapCard(out var r)?new Rect(Mathf.Round(r.x)-1f,Mathf.Round(r.y)-1f,Mathf.Round(r.width)+2f,Mathf.Round(r.height)+2f):null;
        mapName=l?.State!=null&&free==0?MapLabel(l.State.ScenarioMeta?.Name).Replace($"[{size}v{size}] ",""):"";mapPic=mapName.Length>0?RankedMenu.MapPicture():null;return $"{mapBox}{mapName}{(mapPic==null?IntPtr.Zero:mapPic.Pointer)}";
    }
    static void Build(string state,bool host,int players,int free,NetworkLobbyService l)
    {
        built="-";Off();layer=here!=0&&state!="move"&&shownHere?RankedMenu.LobbyLayer("FA DeepSeek Lobby Panel"):null;
        if(layer==null)
        {
            if(!FaUi.Alive(canvas))canvas=FaUi.Overlay("FA DeepSeek Lobby Note",30000);
            canvas.gameObject.SetActive(true);FaUi.ClearChildren(canvas.transform);
        }
        Transform home=layer!=null?layer:canvas.transform;var prev=FaUi.Cur;FaUi.Cur=home;
        try
        {
            // Osama 26 Dec 2026: "Searching and the timer should be in that lobby box but not in the button", "should be much bigger", "starting should be a different color, like a more neon color": a line of their own across the box, which grows for it; the button only cancels
            string wait=state switch{"search"=>FaUi.T("SEARCHING","匹配中"),"start"=>FaUi.T("STARTING","即将开始"),_=>null};
            bool sizes=Sizes&&host&&here!=0&&shownHere&&state is "idle" or "search" or "coming" or "full";float sy=sizes?40:0,ph=(wait==null?PH:PH+46)+sy;var root=FaUi.Node("Panel",0,0,PW,ph);bool inLobby=here!=0&&state!="move",left=inLobby&&shownHere;   // on the way to another lobby, or on another page: the middle of the top edge
            var at=left?new Vector2(0f,1f):new Vector2(0.5f,1f);root.anchorMin=root.anchorMax=root.pivot=at;root.anchoredPosition=left?new Vector2(20f,-panelTop):new Vector2(0f,-10f);FaUi.Cur=root;
            FaUi.Img(0,0,PW,ph,Bg,true);FaUi.Frm(0,0,PW,ph,new Color(0.24f,0.25f,0.27f),1.5f);FaUi.Img(0,0,5,ph,Blue);
            const float L=20;float w=PW-2*L;
            string title=state=="move"?FaUi.T($"JOINING {moveHost.ToUpperInvariant()}'S TEAM",$"正在加入 {moveHost} 的队伍"):l==null?"DEEPSEEK":Title(l);
            var head=FaUi.Txt(L,8,w,26,title,19,FaUi.Main,true);head.fontSizeMax=19;head.fontSizeMin=10;head.enableAutoSizing=true;
            if(inLobby)FaUi.Txt(L,34,w,22,FaUi.T($"{players} of {players+free} players",$"{players} / {players+free} 名玩家")+(rd.mates>0?FaUi.T($"  ·  {rd.ready} of {rd.mates} ready",$"  ·  {rd.ready} / {rd.mates} 已准备"):""),15,FaUi.Green,true);
            if(wait!=null){bool go=state=="start";FaUi.Txt(L,58+sy,w-104,46,wait,32,go?Neon:new Color(0.58f,0.68f,1f),true);clock=FaUi.Txt(L+w-110,58+sy,110,46,"",36,go?Neon:Color.white,true,TextAlignmentOptions.MidlineRight);}
            if(sizes)for(int i=1;i<=4;i++)
            {   // the team size: grey while players are searched, on their way or the team is full
                int n=i;float bw=(w-18)/4f,x=L+(i-1)*(bw+6);bool on=n==size,can=CanResize(l,n,players);var b=FaUi.Img(x,62,bw,30,on?Blue:new Color(0.13f,0.14f,0.15f),can);if(!on)FaUi.Frm(x,62,bw,30,new Color(0.3f,0.31f,0.33f),1f);
                FaUi.Txt(x,62,bw,30,$"{n}v{n}",15,on?Color.white:can?FaUi.Main:new Color(1,1,1,0.3f),true,TextAlignmentOptions.Center);if(can)FaUi.Click(x,62,bw,30,()=>Resize(n),b,$"deepseek size {n}v{n}");
            }
            bool all=free==0&&rd.ready==rd.mates&&(!Sizes||Time.unscaledTime-drawAt>2f),mate=!host&&here!=0&&rd.mates>0;
            float now0=Time.unscaledTime;string tip=state switch
            {
                "move" when joinMove=>FaUi.T("A slot is reserved for you.","已为你保留位置。"),
                "move"=>FaUi.T("A team was found. You leave this lobby and join theirs.","已找到队伍，你将离开此大厅并加入他们。"),
                "note"=>note,
                "idle"=>!Connected?FaUi.T("Not connected to the Freedom Arrow server. Trying again.","未连接到 Freedom Arrow 服务器，正在重试。")
                    :host&&Sizes?hub.Waiting>0?FaUi.T($"{hub.Waiting} {(hub.Waiting==1?"player is":"players are")} waiting in other DeepSeek lobbies. FIND MATCH brings you together.",$"另有 {hub.Waiting} 名玩家在其他 DeepSeek 大厅等待，点击「寻找比赛」即可组队。"):FaUi.T("Pick the team size. Invite friends, or FIND MATCH fills the open slots.","选择队伍规模。邀请好友，或用「寻找比赛」填满空位。")
                    :host?FaUi.T("DeepSeek is always 3v3. Invite friends, or FIND MATCH fills the open slots.","DeepSeek 对战固定为 3v3。邀请好友，或用「寻找比赛」填满空位。"):FaUi.T($"Waiting for {HostName(l)} to find a match.",$"等待 {HostName(l)} 开始匹配。"),
                "full" when now0<noteUntil=>note,
                "full" when host&&size==1=>FaUi.T("You alone against DeepSeek. Pick your deck, then start.","你将单独对抗 DeepSeek。选择卡组后开始。"),
                "full" when host&&Sizes=>all?FaUi.T("Everyone is ready. Pick your deck, then launch.","全员已准备。选择卡组后启动。"):FaUi.T("The team is complete. You can launch when your team mates are ready.","队伍已满。队友准备后即可启动。"),
                "full" when host=>all?FaUi.T("Everyone is ready. Pick your deck, then start.","全员已准备。选择卡组后开始。"):FaUi.T("The team is complete. You can start when your team mates are ready.","队伍已满。队友准备后即可开始。"),
                "full"=>rd.me?FaUi.T($"You are ready. {HostName(l)} starts the match.",$"你已准备。{HostName(l)} 将开始比赛。"):FaUi.T("Pick your deck, then press READY UP.","选择卡组，然后点击「准备」。"),
                "search"=>hub.Others>0?FaUi.T($"Looking for players. {hub.Others} more {(hub.Others==1?"is":"are")} searching.",$"正在寻找玩家，另有 {hub.Others} 人在匹配。"):FaUi.T("Looking for players. Nobody else is searching right now.","正在寻找玩家，目前没有其他人在匹配。"),
                "coming"=>FaUi.T("Player found, joining your lobby.","已找到玩家，正在加入你的大厅。"),
                "start" when Sizes=>host?FaUi.T("The match starts in a moment.","比赛即将开始。"):FaUi.T($"{HostName(l)} has launched the match.",$"{HostName(l)} 已启动比赛。"),
                "start" when hub.Matched&&host&&all=>FaUi.T("Everyone is ready. Start now, or the match starts by itself.","全员已准备。可立即开始，或等待自动开始。"),
                "start" when hub.Matched&&mate&&!rd.me=>FaUi.T("Pick your deck, then press READY UP. The match starts by itself when the time is up.","选择卡组，然后点击「准备」。时间结束后比赛将自动开始。"),
                "start"=>FaUi.T("Pick your deck. The match starts by itself.","选择你的卡组，比赛将自动开始。"),
                _=>FaUi.T("The match is starting.","比赛即将开始。"),
            };
            FaUi.Txt(L,ph-128,w,56,tip,14.5f,FaUi.Dim,false,TextAlignmentOptions.TopLeft,true);
            void Big(string text,Color c,Action a)
            {
                var b=FaUi.Img(L,ph-64,w,50,a==null?new Color(0.18f,0.19f,0.21f):c,a!=null);
                FaUi.Txt(L,ph-64,w,50,text,20,Color.white,true,TextAlignmentOptions.Center);
                if(a!=null)FaUi.Click(L,ph-64,w,50,a,b,"deepseek "+state);
            }
            if(left&&mapBox is Rect mc)
            {   // over the whole map card: no gear, and it takes the clicks. The picture of the map with its name comes when the team is complete (Osama: "it should show the map with the image when the map is selected?")
                FaUi.Cur=home;var box=FaUi.Node("Map",0,0,mc.width,mc.height);box.anchorMin=box.anchorMax=box.pivot=new Vector2(0f,1f);box.anchoredPosition=new Vector2(mc.x,-mc.y);FaUi.Cur=box;
                FaUi.Img(0,0,mc.width,mc.height,Bg,true);if(mapPic!=null){FaUi.Img(0,0,mc.width,mc.height,Color.white).sprite=mapPic;FaUi.Img(0,mc.height/2f-24,mc.width,48,new Color(0f,0f,0f,0.65f));}FaUi.Frm(0,0,mc.width,mc.height,new Color(0.24f,0.25f,0.27f),1.5f);
                bool shown=mapName.Length>0&&mapPic==null;if(shown)FaUi.Txt(10,mc.height/2f-34,mc.width-20,24,FaUi.T("MAP","地图"),15,FaUi.Dim,true,TextAlignmentOptions.Center);
                var mt=FaUi.Txt(10,mc.height/2f-(shown?8:17),mc.width-20,34,mapName.Length>0?mapName:FaUi.T($"RANDOM {size}v{size} MAP",$"随机 {size}v{size} 地图"),24,FaUi.Main,true,TextAlignmentOptions.Center);mt.fontSizeMax=24;mt.fontSizeMin=11;mt.enableAutoSizing=true;
                FaUi.Cur=root;
            }
            switch(state)
            {
                case "idle" or "search" or "coming" or "full" when mate:case "start" when mate&&hub.Matched&&!Sizes:
                    if(rd.me)Big(FaUi.T("CANCEL READY","取消准备"),new Color(0.2f,0.26f,0.5f),ToggleReady);else Big(FaUi.T("READY UP","准备"),new Color(0.13f,0.45f,0.2f),ToggleReady);break;
                case "idle":if(host)Big(FaUi.T("FIND MATCH","寻找比赛"),Blue,Connected?()=>{search=true;play=false;searchFrom=Time.unscaledTime;nextSync=0f;Say("FIND MATCH");}:null);else Big(FaUi.T("WAITING FOR THE HOST","等待房主"),Blue,null);break;
                case "full" when host&&Sizes:Big(size==1?FaUi.T("PLAY 1v1","开始 1v1"):all?FaUi.T("LAUNCH","启动"):now0-drawAt<=2f?FaUi.T("NEW MAP","更换地图"):FaUi.T($"WAITING: {rd.ready} OF {rd.mates} READY",$"等待准备：{rd.ready} / {rd.mates}"),FaUi.Red,Connected&&all?()=>{play=true;nextSync=0f;Say("LAUNCH");}:null);break;
                case "full":if(host)Big(all?FaUi.T("START","开始"):FaUi.T($"WAITING: {rd.ready} OF {rd.mates} READY",$"等待准备：{rd.ready} / {rd.mates}"),FaUi.Red,Connected&&all?()=>{play=true;search=false;nextSync=0f;Say("START");}:null);else Big(FaUi.T("WAITING FOR THE HOST","等待房主"),Blue,null);break;
                case "search":Big(host?FaUi.T("CANCEL","取消"):FaUi.T("WAITING FOR PLAYERS","等待玩家"),new Color(0.2f,0.26f,0.5f),host?Cancel:null);break;
                case "coming":Big(FaUi.T("PLAYER FOUND","已找到玩家"),Blue,null);break;
                case "start" when Sizes:Big(host?FaUi.T("CANCEL","取消"):FaUi.T("STARTING","即将开始"),new Color(0.45f,0.08f,0.1f),host?()=>{play=false;startAt=-1f;nextSync=0f;Say("launch cancelled");}:null);break;
                case "start" when host&&hub.Matched&&all:Big(FaUi.T("START NOW","立即开始"),FaUi.Red,()=>{startAt=Time.unscaledTime;Say("START NOW");});break;
                case "start":Big(host&&!hub.Matched?FaUi.T("CANCEL","取消"):FaUi.T("PICK YOUR DECK","选择卡组"),new Color(0.45f,0.08f,0.1f),host&&!hub.Matched?Cancel:null);break;
                case "launch":Big(FaUi.T("LAUNCHING","正在开始"),Blue,null);break;
                case "move":Big(FaUi.T("JOINING","正在加入"),Blue,null);break;
            }
        }
        finally{FaUi.Cur=prev;}
    }
    static void Cancel(){search=play=false;startAt=-1f;nextSync=0f;Say("cancelled");}
}

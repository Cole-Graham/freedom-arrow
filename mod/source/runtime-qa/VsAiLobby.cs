using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppInterop.Runtime;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Reflection;
namespace FreedomArrow;
// Player vs. AI lobbies (Lateralus 17 Dec 2026, thread Lateralus2): "a separate lobby system for PvE games", then "support adding/removing bots
// from lobbies dynamically including bots on human player's teams", "Are bots allowed only in Player vs. AI lobbies? ... Yes", "queue it all up".
// - A lobby is Player vs. AI when its host made it with CREATE PLAYER vs. AI LOBBY (Mod Lobbies page). It runs the "vs AI" twin of the map the
//   host picks (maps/scenarios/make_scenario.py twins: every player slot a bot slot, lobby slots open). The game makes a player a bot in the
//   match only on such a slot (dev.7 test, 17 Dec: on a normal map the lobby bots were dropped at the start). The twin's name puts the lobby in
//   the PLAYER vs. AI tab for every player; the map lists show only the base maps.
// - In a Player vs. AI lobby the host can put a bot in any free slot of either team (the game's own add-bot button on the empty slot, which the
//   game shows only in Skirmish lobbies) and remove it (an FA remove button on the bot card; the card's own kick button is wired too). Both call
//   NetworkLobbyService.ChangeSlotStatus(side, slot, OccupiedByBot / Free), which the lobby server accepted in a Scenario lobby (17 Dec).
// - PvP lobbies never get these buttons, so a PvP lobby never has bots.
// Not yet: the AI that plays the bots (FA Commander, Phase 1); until then bots in a match stand still.
// Logs: install line, the first adds / removes / map swaps, the first errors.
static class VsAiLobby
{
    public static bool IsTwin(string name)=>!string.IsNullOrEmpty(name)&&name.Contains(" vs AI ",StringComparison.Ordinal);
    // "vs AI DeepSeek" maps (Osama 23 Dec 2026: "make a new dev version that has some ... vs Chatgpt", "lets make them 3v3"): their own twins, opened
    // by the DeepSeek card only (DeepSeekLobby.cs; until 26 Dec also a section of the PvE map list). DeepSeek is the general of the side without players and that side has 1.5 x income (FlatEconomy.cs; Osama 23 Dec 04:24: "we should give it 1.5x income not 2x"). In every build since 0.9.16-rc.2.
    // GptStart: 1.5 x starting points as well ("1.5x starting points for llm in the dev and later live builds", Osama 23 Dec 18:39; UnevenStart.cs)
    // both without a word from the server; the server can set others (StartNumbers.cs, AiTune.cs income_factor and start_factor)
    public const float GptIncome=1.5f,GptStart=1.5f;
    // the name since 1.0.0-dev.12 (Osama 29 Dec 2026: "the deepseek maps still say chatgpt"); the old one is still known, for lobbies of older builds in the list and maps left on a PC
    public const string DsMap=" vs AI DeepSeek ";
    public static bool IsGpt(string name)=>!string.IsNullOrEmpty(name)&&(name.Contains(DsMap,StringComparison.Ordinal)||name.Contains(" vs AI ChatGPT ",StringComparison.Ordinal));
    // the side DeepSeek plays: the one without players while the other side has some
    public static TeamSide? GptSide(Il2CppBrokenArrow.Client.Ecs.Configs.GameSessionContext s,string map)
    {
        if(!IsGpt(map)||s?._players==null)return null;bool a=false,b=false;
        foreach(var kv in s._players){var p=kv.Value;if(p==null||p.IsBot)continue;if(p.TeamSide==TeamSide.Alpha)a=true;else if(p.TeamSide==TeamSide.Bravo)b=true;}
        return a==b?null:a?TeamSide.Bravo:TeamSide.Alpha;
    }
    public static string TwinName(string name){if(string.IsNullOrEmpty(name)||IsTwin(name))return name;int i=name.LastIndexOf(' ');return i<0?name:name[..i]+" vs AI"+name[i..];}
    static long vsAiLobby;static float createAt=-1f;static bool createPve;
    public static bool Creating=>createPve&&createAt>0f&&Time.unscaledTime-createAt<120f;
    public static void BeginCreate(bool pve){createPve=pve;createAt=Time.unscaledTime;}
    static NetworkLobbyService Lobby(){try{GameServices.TryGetService<NetworkLobbyService>(out var l,false);return l;}catch{return null;}}
    static long LobbyId(){try{return Lobby()?.LobbyId??0;}catch{return 0;}}
    static FieldInfo fPoll;static MethodInfo mByName;
    static string PollScenario(){try{return fPoll?.GetValue(null) as string??"";}catch{return "";}}
    // the host's lobby is Player vs. AI when it was made with the Player vs. AI button or runs a twin
    public static bool Current{get{long id=LobbyId();return id!=0&&(id==vsAiLobby||IsTwin(PollScenario()));}}
    static int said,errs;
    static void Say(string s){if(said++<16)MelonLogger.Msg("FREEDOM_ARROW_VS_AI "+s);}
    static void Err(string what,Exception e){if(errs++<5)MelonLogger.Warning($"FREEDOM_ARROW_VS_AI {what}: {(e.InnerException??e).Message}");}

    public static void Install(HarmonyLib.Harmony h)
    {
        var flow=AccessTools.TypeByName("ArrowQueue.Flow");var game=AccessTools.TypeByName("ArrowQueue.Game");
        fPoll=AccessTools.Field(AccessTools.TypeByName("ArrowQueue.Api"),"PollScenario");mByName=game==null?null:AccessTools.Method(game,"ScenarioByName");
        var own=flow==null?null:AccessTools.Method(flow,"CreateOwn");
        if(own!=null)h.Patch(own,prefix:new HarmonyMethod(typeof(VsAiLobby),nameof(BeforeCreateOwn)));
        bool ok=own!=null&&mByName!=null&&fPoll!=null;
        MenuNav.Health("vs_ai_lobby",ok,ok?"ArrowQueue Flow.CreateOwn hooked (a Player vs. AI lobby is made on the map's vs AI twin); add/remove bot buttons in Player vs. AI lobbies"
            :"ArrowQueue Flow.CreateOwn / Game.ScenarioByName / Api.PollScenario not found: Player vs. AI lobbies run the normal map and bots are dropped at the start");
    }
    public static Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource Twin(Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource s)
    {
        if(s==null||IsTwin(s.Name))return s;
        try
        {
            var tw=mByName?.Invoke(null,new object[]{TwinName(s.Name)}) as Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource;
            if(tw!=null){Say($"map '{s.Name}' -> its Player vs. AI twin '{tw.Name}'");return tw;}
            Say($"map '{s.Name}' has no vs AI twin installed: the lobby runs it as it is (bots are dropped at the start)");
        }
        catch(Exception e){Err("twin",e);}
        return s;
    }
    // a map picked inside a Player vs. AI lobby goes to the lobby as its twin
    public static Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource ForLobby(Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource s)=>Current?Twin(s):s;
    static void BeforeCreateOwn(ref Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenarioSource s){try{if(Creating)s=Twin(s);}catch(Exception e){Err("create",e);}}

    // host: the lobby made after CREATE PLAYER vs. AI LOBBY is the Player vs. AI lobby
    public static void Tick()
    {
        try
        {
            if(createAt>0f)
            {
                var l=Lobby();long id=l?.LobbyId??0;
                if(id!=0&&l.IsHost)
                {
                    if(createPve&&vsAiLobby!=id){vsAiLobby=id;Say($"lobby {id} is a Player vs. AI lobby (made with CREATE PLAYER vs. AI LOBBY, map '{PollScenario()}')");}
                    createAt=-1f;
                }
                else if(Time.unscaledTime-createAt>120f)createAt=-1f;
            }
            BotDecks.InLobby(LobbyId());Forget();if(Current)Slots();else BotDecks.HideAll();   // the slot views may be used again by the next lobby (Virgil V971)
            if(LobbyId()!=0){Names();BotCards();}
        }
        catch(Exception e){Err("tick",e);}
    }
    static int adds,removes;

    // the host's add / remove buttons: the game's own, shown and wired here
    static readonly HashSet<IntPtr> wired=new();
    static readonly List<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>> keep=new();
    static float nextSlots;
    // What the FA Commander needs at the start of the match (it runs only on the host of a Player vs. AI lobby): the bot slots the host kept
    // ("Alpha|1", "Bravo|0", ...), read from the lobby every pass while the host is in it. Phantom bots (empty slots of the twin map) are not in it.
    public static readonly HashSet<string> LaunchBots=new();public static string LaunchMap="";public static float LaunchAt=-1f;
    // the bots' lobby names ("Vladimir", ...) by slot, read from the bot cards on every PC in a lobby (dev.9 test: "the bot names should match
    // the names they use in the lobby"); the Tab rows and the commander's log use them in the match
    public static readonly Dictionary<string,string> BotNames=new();
    static float nextNames;
    static void Names()
    {
        float now=Time.unscaledTime;if(now<nextNames)return;nextNames=now+1f;
        // Bot names (Lateralus 19 Dec: "when adding bots to a player vs. AI lobby, all the bots have the same name"). The lobby server keeps
        // every bot at name 0 whatever name we send (dev.11 log: "bot added: Alpha slot 2 (name 1)", then the slot read name 0 again), so
        // names cannot travel through the lobby. Each PC works them out the same way instead: the bot's country (the players' country for
        // bots on their team, a drawn one for the enemy, or the lobby's nation buttons: BotNations.cs, as the commander decides decks), then that country's name list (vanilla
        // AiConfig.AiNames for Russia and USA, an FA list for China), starting at a place set by the lobby id so every lobby differs, one
        // name per slot. BotCards() writes them onto the bot cards; the Tab list, end screen and logs use the same names.
        var l=Lobby(); var cfg=Il2CppBrokenArrow.Client.Ecs.Configs.GameConfig.Instance?.AiConfig; if(l==null)return;
        try
        {
            BotNames.Clear();   // this lobby's bots only (a bigger earlier lobby must not leave names behind)
            TeamSide human=TeamSide.Alpha; int country=2;
            foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
                if(l.State.Teams.TryGetValue(side,out var td)&&td?.Slots!=null)
                    foreach(var s in td.Slots) if(s!=null&&s.Status==LobbySlotStatus.Occupied&&!s.IsBot){human=side; if((int)s.Country>0)country=(int)s.Country; goto found;}
            found:
            long seed=Math.Abs(LobbyId()%997),nationSeed=NationSeed(l);var nations=Nations(l);
            foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
            {
                if(!l.State.Teams.TryGetValue(side,out var td)||td?.Slots==null)continue;
                int i=0; foreach(var s in td.Slots){ var list=NamesOf(cfg,BotNations.Of(nations?[side],i,nationSeed,side==human,country)); if(s!=null&&s.Status==LobbySlotStatus.OccupiedByBot&&list.Length>0)BotNames[$"{side}|{i}"]=list[(int)((seed+i+(side==TeamSide.Bravo?5:0))%list.Length)]; i++; }
            }
        }
        catch(Exception e){Err("names",e);}
    }
    static readonly string[] ChinaNames={"Wang Wei","Li Jun","Zhang Lei","Liu Yang","Chen Hao","Yang Bo","Zhao Gang","Huang Tao","Zhou Qiang","Wu Feng","Xu Ming","Sun Jian"};
    static string[] NamesOf(Il2CppBrokenArrow.Client.Ecs.AI.AiConfig cfg,int country)
    {
        if(country==4)return ChinaNames;
        try{ if(cfg?.AiNames!=null&&cfg.AiNames.TryGetValue((Il2CppNetworkCommon.Enums.Country)country,out var arr)&&arr!=null&&arr.Length>0){var r=new string[arr.Length];for(int i=0;i<arr.Length;i++)r[i]=arr[i];return r;} }catch{}
        return ChinaNames;
    }
    // The "BATTLE STARTS IN" preview screen (Lateralus 19 Dec, dev.19: "the names in the battle start screen are not different either")
    // is in the battle scene, where the lobby pass above does not run, so the game's own names showed there. This pass runs in the battle
    // scene only before the battle starts (room status not InProcess), twice a second, and writes the same names onto the bot cards:
    // through their LobbySlotView (side and slot) when the screen uses it, else onto each side's bot cards (TeamPanelEmptySlot bot
    // blocks) in screen order against the side's bot slots in slot order. Nothing runs once the battle is in process.
    static float nextPreview; static int previewLogs;
    internal static void PreviewTick()
    {
        if(BotNames.Count==0)return;
        float now=Time.unscaledTime;if(now<nextPreview)return;nextPreview=now+0.5f;
        try
        {
            GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm,false);
            var st=gm?._networkRoomService?.State?.Status;
            if(st==null||st==Il2CppNetworkCommon.Enums.RoomStatus.InProcess)return;
            int done=0;
            foreach(var sv in UnityEngine.Object.FindObjectsOfType<LobbySlotView>())
            {
                if(sv==null||sv.Status!=LobbySlotStatus.OccupiedByBot)continue;
                var txt=sv.EmptySlot?._botName; var n=BotName(sv.TeamSide.ToString(),sv.Index,null);
                if(txt!=null&&n!=null){if(txt.text!=n)txt.text=n;done++;}
            }
            string how="slot cards";
            if(done==0)
            {
                how="bot blocks";
                foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
                {
                    var names=BotNames.Where(kv=>kv.Key.StartsWith(side+"|")).OrderBy(kv=>int.Parse(kv.Key.Split('|')[1])).Select(kv=>kv.Value).ToList();
                    var cards=UnityEngine.Object.FindObjectsOfType<TeamPanelEmptySlot>().Where(e=>e!=null&&e._teamSide==side&&e._botBlock!=null&&e._botBlock.activeInHierarchy&&e._botName!=null)
                        .OrderBy(e=>-e.transform.position.y).ToList();   // top to bottom = slot order on screen
                    for(int i=0;i<cards.Count&&i<names.Count;i++){if(cards[i]._botName.text!=names[i])cards[i]._botName.text=names[i];done++;}
                }
            }
            if(done>0&&previewLogs++<2)Say($"battle start screen: {done} bot names written ({how}, room status {st})");
        }
        catch(Exception e){Err("preview names",e);}
    }
    // writes the names onto the lobby's bot cards (the card's own name text is the bot block of the empty-slot view); the card list is
    // refreshed twice a second, the text only when it differs, so no flicker and no scene search per frame
    static readonly List<LobbySlotView> botViews=new(); static float nextViews;
    static void BotCards()
    {
        float now=Time.unscaledTime;
        if(now>=nextViews){nextViews=now+0.5f;botViews.Clear();foreach(var sv in LobbyParts.Slots())if(sv!=null&&sv.Status==LobbySlotStatus.OccupiedByBot)botViews.Add(sv);}
        foreach(var sv in botViews)
        {
            if(sv==null||sv.WasCollected||sv.Status!=LobbySlotStatus.OccupiedByBot)continue;
            var txt=sv.EmptySlot?._botName; var n=BotName(sv.TeamSide.ToString(),sv.Index,null);
            if(txt!=null&&n!=null&&txt.text!=n)txt.text=n;
        }
    }
    public static string BotName(string side,int slot,string fallback)=>BotNames.TryGetValue($"{side}|{slot}",out var n)?n:fallback;
    // Osama 27 Dec 2026 ("let's make sure ... that the commander is working"), first 3-player DeepSeek match, fight 10325681: the commander ran on all three PCs. The game gives a guest no unit for what he buys (0 units known), so each guest's copy bought a long-range SAM per bot every 21 s, for nothing: 142 Patriots stood at the bots' spawn after 9 min. And the squads of the host's bots got out of their rides 13 s and 35 s into the battle and walked, which no match with one commander shows.
    // FIND MATCH first makes every player a lobby of his own; the slots recorded there still counted 15 min later in the lobby he was moved to. In a lobby of somebody else they are forgotten.
    static void Forget()
    {
        if(LaunchAt<0f)return;
        var l=Lobby();if(l?.State==null||l.LobbyId==0||l.IsHost)return;
        int me=RankedMenu.MyClientId();if(me<0||l.State.HostId==me||!l.State.TryGetClientById(me,out var ci)||ci==null||!l.State.TryGetClientById(l.State.HostId,out var host)||host==null)return;   // on the way out of his own lobby: keep them
        LaunchBots.Clear();launchNations=null;LaunchAt=-1f;StartNumbers.Forget();MelonLogger.Msg($"FREEDOM_ARROW_VS_AI in lobby {l.LobbyId} of {host.Name}: the bots of this PC's own lobby are forgotten, the host's commander plays the bots");
    }
    // the nation buttons of the lobby at the start of the match and the seed of its lobby and map (BotNations.cs)
    static Dictionary<TeamSide,List<int>> launchNations;static long launchSeed;static string nationsSaid="";
    static long NationSeed(NetworkLobbyService l)=>BotNations.Seed(l?.LobbyId??0,l?.State?.ScenarioMeta?.Name);
    static Dictionary<TeamSide,List<int>> Nations(NetworkLobbyService l)=>l?.State?.Options==null?null:new(){[TeamSide.Alpha]=RankedMenu.Allowed(l,TeamSide.Alpha),[TeamSide.Bravo]=RankedMenu.Allowed(l,TeamSide.Bravo)};
    public static List<int> LaunchNations(TeamSide side)=>launchNations?[side]??new();
    public static int BotNation(TeamSide side,int slot,bool own,int host)=>BotNations.Of(LaunchNations(side),slot,launchSeed,own,host);
    static void RecordNations(NetworkLobbyService l)
    {
        var n=Nations(l);if(n==null)return;   // no options in the lobby state: keep what it said last
        launchNations=n;launchSeed=NationSeed(l);
        string say=$"nations the bots may play: Alpha [{BotNations.Text(n[TeamSide.Alpha])}], Bravo [{BotNations.Text(n[TeamSide.Bravo])}]";
        if(say!=nationsSaid){nationsSaid=say;Say(say);}
    }
    static void Record(NetworkLobbyService l)
    {
        RecordNations(l);
        LaunchBots.Clear();
        foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})
            if(l.State?.Teams!=null&&l.State.Teams.TryGetValue(side,out var td)&&td?.Slots!=null)
                for(int i=0;i<td.Slots.Length;i++)if(td.Slots[i]!=null&&td.Slots[i].Status==LobbySlotStatus.OccupiedByBot)LaunchBots.Add($"{side}|{i}");
        LaunchMap=PollScenario();LaunchAt=Time.unscaledTime;if(IsGpt(LaunchMap))StartNumbers.Ask();
    }
    static void Slots()
    {
        float now=Time.unscaledTime;if(now<nextSlots)return;nextSlots=now+0.2f;
        var l=Lobby();if(l==null||!l.IsHost){BotDecks.HideAll();return;}
        try{Record(l);}catch(Exception e){Err("record",e);}
        if(DeepSeekLobby.Here){BotDecks.HideAll();return;}   // its slots are its own (DeepSeekLobby.Seats)
        try{GptBots(l,now);}catch(Exception e){Err("chatgpt bots",e);}
        foreach(var sv in LobbyParts.Slots())
        {
            if(sv==null||!sv.isActiveAndEnabled)continue;
            if(sv.Status!=LobbySlotStatus.OccupiedByBot&&removeButtons.TryGetValue(sv.Pointer,out var x)&&x!=null&&!x.WasCollected&&x.activeSelf)x.SetActive(false);   // X only on bot slots
            if(sv.Status!=LobbySlotStatus.OccupiedByBot)BotDecks.Hide(sv);
            if(sv.Status==LobbySlotStatus.Free&&sv.EmptySlot is {} es&&es.BotButton is {} add)
            {
                if(!add.gameObject.activeSelf)add.gameObject.SetActive(true);
                try{add.SetInteractable(true,true);}catch{}
                var side=sv.TeamSide;byte idx=sv.Index;
                Wire(add,()=>AddBot(side,idx));
            }
            else if(sv.Status==LobbySlotStatus.OccupiedByBot&&sv.BotSlot is {} bs)
            {
                var side=sv.TeamSide;byte idx=sv.Index;
                // dev.8 test: on a vs AI map the lobby fills every open slot with a bot by itself (the map's slots are bot slots). Only the
                // bots the host adds stay: a bot the host did not add is taken out once per map and slot, so the lobby starts with none.
                string key=$"{PollScenario()}|{side}|{idx}";
                if(!added.Contains($"{side}|{idx}")&&cleared.Add(key)){RemoveBot(side,idx,"filled in by the lobby, not added by the host");continue;}
                // dev.8 test: "sometimes the slot lock button doesn't disappear when a bot is added" - the empty-slot view stays on over the bot card
                // dev.10 test: "the red x still makes the rest of the bot cards invisible". Switching the empty-slot view off was the cause: in
                // these lobbies the bot card (name, avatar, patch) is that view's _botBlock. Only its lock/unlock buttons are hidden now.
                if(sv.EmptySlot is {} es2)
                    foreach(var b2 in new[]{es2._lockButton,es2._unlockButton})
                        if(b2!=null&&b2.gameObject.activeSelf)b2.gameObject.SetActive(false);
                RemoveButton(sv,()=>RemoveBot(side,idx));
                BotDecks.Button(sv,side,idx);
                if(bs.KickButton is {} kick)Wire(kick,()=>RemoveBot(side,idx));
            }
        }
    }
    static readonly HashSet<string> added=new(),cleared=new();
    // "vs AI ChatGPT" map: its bots, as many as the map is for, join the side without players by themselves, once per lobby and map; the host can still remove them
    static readonly HashSet<string> gptDone=new();static float nextGpt;static int gptTries;
    static void GptBots(NetworkLobbyService l,float now)
    {
        string map=l.State?.ScenarioMeta?.Name??"";if(!IsGpt(map)||now<nextGpt||l.State?.Teams==null)return;   // not PollScenario: it is empty while the lobby is not in the Mod Lobbies list (Osama, dev.3)
        string key=LobbyId()+"|"+map;if(gptDone.Contains(key))return;nextGpt=now+1f;
        bool Humans(TeamSide s){if(l.State.Teams.TryGetValue(s,out var t)&&t?.Slots!=null)foreach(var x in t.Slots)if(x!=null&&x.Status==LobbySlotStatus.Occupied&&!x.IsBot)return true;return false;}
        bool a=Humans(TeamSide.Alpha),b=Humans(TeamSide.Bravo);if(a==b)return;var side=a?TeamSide.Bravo:TeamSide.Alpha;
        if(!l.State.Teams.TryGetValue(side,out var td)||td?.Slots==null)return;int n=Math.Min(DeepSeekLobby.TeamOf(map),td.Slots.Length),have=0;bool asked=false;
        for(byte i=0;i<n;i++)
        {
            var s=td.Slots[i];if(s==null)continue;
            if(s.Status==LobbySlotStatus.OccupiedByBot){added.Add($"{side}|{i}");have++;}
            else if(s.Status==LobbySlotStatus.Free&&!asked){AddBot(side,i);asked=true;}   // one a second: each gets its own name
        }
        if(have==n||++gptTries>=12){gptDone.Add(key);gptTries=0;Say($"DeepSeek map '{map}': {have} of {n} bots on {side}");}
    }
    // A slot view is reused when its state changes, so the click reads the slot's side and index when it fires.
    static readonly Dictionary<long,Action> act=new();
    static void Wire(Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.UiButton b,Action a)
    {
        act[(long)b.Pointer]=a;
        if(!wired.Add(b.Pointer))return;
        var ptr=(long)b.Pointer;
        var d=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>>(new Action<GameObject,PointerEventData.InputButton>((go,btn)=>
        {
            if(btn!=PointerEventData.InputButton.Left||!Current)return;
            try{if(act.TryGetValue(ptr,out var f))f();}catch(Exception e){Err("click",e);}
        }));
        keep.Add(d);b.add_ClickEvent(d);
    }
    // dev.7 test (Lateralus: "there is no way to remove a bot once they are added"): the bot card's own kick button stays hidden outside Skirmish
    // lobbies. The host gets an FA remove button (X) at the top right of the bot card; one per card, its click reads the slot when it fires.
    static readonly Dictionary<IntPtr,GameObject> removeButtons=new();
    static void RemoveButton(LobbySlotView bs,Action a)
    {
        var root=bs.transform as RectTransform;if(root==null)return;
        if(removeButtons.TryGetValue(bs.Pointer,out var go)&&go!=null&&!go.WasCollected){act[go.GetInstanceID()]=a;if(!go.activeSelf)go.SetActive(true);go.transform.SetAsLastSibling();return;}
        var prev=FaUi.Cur;
        try
        {
            var host=new GameObject("FA_RemoveBot");var hr=host.AddComponent<RectTransform>();hr.SetParent(root,false);
            hr.anchorMin=hr.anchorMax=new Vector2(1,1);hr.pivot=new Vector2(1,1);hr.anchoredPosition=new Vector2(-10,-10);hr.sizeDelta=new Vector2(34,34);hr.SetAsLastSibling();
            host.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout=true;   // dev.9 test: as a layout child the X squeezed the bot card out of sight
            FaUi.Cur=hr;int key=host.GetInstanceID();act[key]=a;
            var bg=FaUi.Img(0,0,34,34,new Color(0.55f,0.08f,0.08f,0.85f),true);FaUi.Frm(0,0,34,34,new Color(1,0.4f,0.4f,0.9f));
            FaUi.Txt(0,0,34,34,"X",20,Color.white,true,Il2CppTMPro.TextAlignmentOptions.Center);
            FaUi.Click(0,0,34,34,()=>{if(Current&&act.TryGetValue(key,out var f))f();},bg,"remove bot");
            removeButtons[bs.Pointer]=host;
        }
        catch(Exception e){Err("remove button",e);}
        finally{FaUi.Cur=prev;}
    }

    internal static void AddBot(TeamSide side,byte idx)
    {
        var l=Lobby();if(l==null||!l.IsHost)return;
        byte name=FreeBotName(l);
        l.ChangeSlotStatus(side,idx,LobbySlotStatus.OccupiedByBot,0,name);added.Add($"{side}|{idx}");
        if(adds++<3)Say($"bot added: {side} slot {idx} (name {name})");
    }
    static void RemoveBot(TeamSide side,byte idx)=>RemoveBot(side,idx,"host pressed X");
    static void RemoveBot(TeamSide side,byte idx,string why)
    {
        var l=Lobby();if(l==null||!l.IsHost)return;
        l.ChangeSlotStatus(side,idx,LobbySlotStatus.Free,0,0);added.Remove($"{side}|{idx}");
        BotDecks.Forget(side,idx);
        if(removes++<6)Say($"bot removed: {side} slot {idx} ({why})");
    }
    // a bot name index not used by another bot in this lobby (dev.7: every bot got name 0)
    static byte FreeBotName(NetworkLobbyService l)
    {
        var used=new HashSet<byte>();
        try{foreach(var side in new[]{TeamSide.Alpha,TeamSide.Bravo})if(l.State.Teams.TryGetValue(side,out var td)&&td?.Slots!=null)foreach(var s in td.Slots)if(s!=null&&s.Status==LobbySlotStatus.OccupiedByBot)used.Add(s.BotNameIdx);}catch{}
        for(byte i=0;i<32;i++)if(!used.Contains(i))return i;
        return 0;
    }
}

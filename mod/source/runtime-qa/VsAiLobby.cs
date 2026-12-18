using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppInterop.Runtime;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppNetworkCommon.Enums;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
namespace FreedomArrow;
// Player vs. AI lobbies (Lateralus 17 Dec 2026, thread Lateralus2): "a separate lobby system for PvE games", then "support adding/removing bots
// from lobbies dynamically including bots on human player's teams", "Are bots allowed only in Player vs. AI lobbies? ... Yes", "queue it all up".
// - A lobby is Player vs. AI when its host made it with CREATE PLAYER vs. AI LOBBY (Mod Lobbies page). The host's PC remembers the lobby id.
// - The host's lobby report to the hub (ArrowQueue Signal.Report, a postfix) gets Marker after the map name, so the Mod Lobbies list of every
//   player puts the lobby in the PLAYER vs. AI tab. Nothing else reads the report's map name.
// - In a Player vs. AI lobby the host can put a bot in any free slot of either team (the game's own add-bot button on the empty slot, which the
//   game shows only in Skirmish lobbies) and remove it again (the bot card's kick button). Both call the game's
//   NetworkLobbyService.ChangeSlotStatus(side, slot, OccupiedByBot / Free): the lobby server accepted both in a Scenario lobby on 17 Dec
//   (work/ai-brain-1217/lobbybot-run1.log, [FA] [2v2] Chkalovsk Airbase, a bot on Bravo and Alpha, then Alpha's removed).
// - PvP lobbies never get these buttons, so a PvP lobby never has bots.
// Not yet: the AI that plays the bots (FA Commander, Phase 1); until then bots in a match stand still.
// Logs: install line, the first 3 marks / adds / removes, the first error of each kind.
static class VsAiLobby
{
    public const string Marker=" · vs AI";
    static long vsAiLobby;static float createAt=-1f;static bool createPve;
    public static bool Creating=>createPve&&createAt>0f&&Time.unscaledTime-createAt<120f;
    public static void BeginCreate(bool pve){createPve=pve;createAt=Time.unscaledTime;}
    static NetworkLobbyService Lobby(){try{GameServices.TryGetService<NetworkLobbyService>(out var l,false);return l;}catch{return null;}}
    static long LobbyId(){try{return Lobby()?.LobbyId??0;}catch{return 0;}}
    public static bool Current{get{long id=LobbyId();return id!=0&&id==vsAiLobby;}}
    static int said,errs;
    static void Say(string s){if(said++<12)MelonLogger.Msg("FREEDOM_ARROW_VS_AI "+s);}
    static void Err(string what,Exception e){if(errs++<5)MelonLogger.Warning($"FREEDOM_ARROW_VS_AI {what}: {(e.InnerException??e).Message}");}

    public static void Install(HarmonyLib.Harmony h)
    {
        var report=AccessTools.Method(AccessTools.TypeByName("ArrowQueue.Signal"),"Report");
        if(report!=null)h.Patch(report,postfix:new HarmonyMethod(typeof(VsAiLobby),nameof(AfterReport)));
        MenuNav.Health("vs_ai_lobby",report!=null,report!=null?"ArrowQueue Signal.Report hooked (Player vs. AI mark on the host's lobby report); add/remove bot buttons in Player vs. AI lobbies"
            :"ArrowQueue Signal.Report not found: Player vs. AI lobbies are listed under PvP for other players");
    }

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
                    if(createPve&&vsAiLobby!=id){vsAiLobby=id;Say($"lobby {id} is a Player vs. AI lobby (made with CREATE PLAYER vs. AI LOBBY)");}
                    createAt=-1f;
                }
                else if(Time.unscaledTime-createAt>120f)createAt=-1f;
            }
            if(Current)Slots();
        }
        catch(Exception e){Err("tick",e);}
    }

    static void AfterReport(Dictionary<string,object> __result)
    {
        try
        {
            if(!Current||__result==null||!__result.TryGetValue("scenario",out var s)||s is not string map||map.EndsWith(Marker,StringComparison.Ordinal))return;
            __result["scenario"]=map+Marker;
            if(marks++<3)Say($"lobby report marked Player vs. AI: '{map}{Marker}'");
        }
        catch(Exception e){Err("report",e);}
    }
    static int marks,adds,removes;

    // the host's add / remove buttons: the game's own, shown and wired here
    static readonly HashSet<IntPtr> wired=new();
    static readonly List<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>> keep=new();
    static float nextSlots;
    static void Slots()
    {
        float now=Time.unscaledTime;if(now<nextSlots)return;nextSlots=now+0.2f;
        var l=Lobby();if(l==null||!l.IsHost)return;
        foreach(var sv in UnityEngine.Object.FindObjectsOfType<LobbySlotView>())
        {
            if(sv==null||!sv.isActiveAndEnabled)continue;
            if(sv.Status==LobbySlotStatus.Free&&sv.EmptySlot is {} es&&es.BotButton is {} add)
            {
                if(!add.gameObject.activeSelf)add.gameObject.SetActive(true);
                try{add.SetInteractable(true,true);}catch{}
                var side=sv.TeamSide;byte idx=sv.Index;
                Wire(add,()=>AddBot(side,idx));
            }
            else if(sv.Status==LobbySlotStatus.OccupiedByBot&&sv.BotSlot is {} bs&&bs.KickButton is {} kick)
            {
                if(!kick.gameObject.activeSelf)kick.gameObject.SetActive(true);
                try{kick.SetInteractable(true,true);}catch{}
                var side=sv.TeamSide;byte idx=sv.Index;
                Wire(kick,()=>RemoveBot(side,idx));
            }
        }
    }
    // A slot view is reused when its state changes, so the click reads the slot's side and index when it fires.
    static readonly Dictionary<IntPtr,Action> act=new();
    static void Wire(Il2CppBrokenArrow.Client.Ecs.UI.BaseElements.UiButton b,Action a)
    {
        act[b.Pointer]=a;
        if(!wired.Add(b.Pointer))return;
        var ptr=b.Pointer;
        var d=DelegateSupport.ConvertDelegate<Il2CppSystem.Action<GameObject,PointerEventData.InputButton>>(new Action<GameObject,PointerEventData.InputButton>((go,btn)=>
        {
            if(btn!=PointerEventData.InputButton.Left||!Current)return;
            try{if(act.TryGetValue(ptr,out var f))f();}catch(Exception e){Err("click",e);}
        }));
        keep.Add(d);b.add_ClickEvent(d);
    }
    static void AddBot(TeamSide side,byte idx)
    {
        var l=Lobby();if(l==null||!l.IsHost)return;
        byte name=FreeBotName(l);
        l.ChangeSlotStatus(side,idx,LobbySlotStatus.OccupiedByBot,0,name);
        if(adds++<3)Say($"bot added: {side} slot {idx} (name {name})");
    }
    static void RemoveBot(TeamSide side,byte idx)
    {
        var l=Lobby();if(l==null||!l.IsHost)return;
        l.ChangeSlotStatus(side,idx,LobbySlotStatus.Free,0,0);
        if(removes++<3)Say($"bot removed: {side} slot {idx}");
    }
    // a bot name index not used by another bot in this lobby (the game keeps the used ones in LobbyAiNameIdxReserved)
    static byte FreeBotName(NetworkLobbyService l)
    {
        try{var used=NetworkLobbyService.LobbyAiNameIdxReserved;for(byte i=0;i<32;i++)if(used==null||!used.Contains(i))return i;}catch{}
        return 0;
    }
}

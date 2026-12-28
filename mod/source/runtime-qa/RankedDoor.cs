using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.TeamPanel;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Messages.Clients;
using MelonLoader;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
namespace FreedomArrow;
// Ranked lobbies are for the players of the match only (Lateralus 28 Dec 2026, thread Lateralus2: "we need to remove the wait list area from ranked lobbies, or just
// disable/stop players from being able to join it... and somehow prevent people from joining ranked lobbies through steam invite or discord/web invite links").
// - Wait list: its panel is hidden, its enter button does nothing, and a player who stands in it goes back to a free slot of his team.
// - Invites: the lobby has the same address and password for everyone, so an invite cannot be told apart from the hub's own. The invite buttons and the Steam
//   invite are off, the web link stays empty, and Steam's "Join Game" is taken away (rich presence "connect").
// - Whoever still comes in (a link from before, Steam before the ranked phase was known) is removed by the host's PC within a second: the hub names the players of
//   the match (GetRanked match.players). Without that list (a hub from before 28 Dec 2026) nobody is removed.
// Voice (same day: "also voice chat needs to be between both players in 1v1 ranked"): TeamVoice sends only to the own team in a battle; in a ranked 1v1 both hear each other.
// Hooks: TeamWaitPanel.OnEnterInWaitingListClick, GameMarketService.InviteFriendToGame, UrlListenerService.GenerateInvite (clicks); TeamVoice Peers.Targets and
// Peers.MayHear (per voice packet). None runs for units. Logs: FREEDOM_ARROW_RANKED_DOOR.
static partial class RankedMenu
{
    static readonly HashSet<string> matchPlayers=new();static readonly Dictionary<int,float> removedAt=new();
    static int matchTeam=-1;static bool rankedDuel,doorBroken,voiceSaid;static float nextDoor,nextConnect,outAt=-1f,nextBack;static MethodInfo mPresence;static int doorLogs;
    static void Door(string s){if(doorLogs++<40)MelonLogger.Msg("FREEDOM_ARROW_RANKED_DOOR "+s);}
    static void InstallDoor(HarmonyLib.Harmony h)
    {
        void Hook(string what,MethodInfo m,string pre,string post=null)
        {
            if(m==null){MelonLogger.Warning($"FREEDOM_ARROW_RANKED_DOOR {what} not found: not hooked");return;}
            try{h.Patch(m,pre==null?null:new HarmonyMethod(typeof(RankedMenu),pre),post==null?null:new HarmonyMethod(typeof(RankedMenu),post));MelonLogger.Msg("FREEDOM_ARROW_RANKED_DOOR hooked "+what);}
            catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_RANKED_DOOR {what}: {e.Message}");}
        }
        Hook("TeamWaitPanel.OnEnterInWaitingListClick",AccessTools.Method(typeof(TeamWaitPanel),"OnEnterInWaitingListClick"),nameof(WaitListClick));
        Hook("GameMarketService.InviteFriendToGame",AccessTools.Method(typeof(GameMarketService),"InviteFriendToGame"),nameof(InviteClick));
        Hook("UrlListenerService.GenerateInvite",AccessTools.Method(typeof(Il2CppBrokenArrow.Core.UrlListenerService),"GenerateInvite"),nameof(LinkMade));
        var peers=AccessTools.TypeByName("TeamVoice.Peers");
        Hook("TeamVoice Peers.Targets",peers==null?null:AccessTools.Method(peers,"Targets"),nameof(VoiceTargets));
        Hook("TeamVoice Peers.MayHear",peers==null?null:AccessTools.Method(peers,"MayHear"),null,nameof(VoiceHeard));
        var steam=AccessTools.TypeByName("ArrowQueue.Steam");mPresence=steam==null?null:AccessTools.Method(steam,"SetPresence");
        if(mPresence==null)MelonLogger.Warning("FREEDOM_ARROW_RANKED_DOOR ArrowQueue Steam.SetPresence not found: Steam's Join Game stays on in ranked");
    }
    static bool WaitListClick()=>!RankedRefuses("wait list")&&!DeepSeekLobby.Refuses("wait list");   // DeepSeek lobbies have no wait list either (Osama 28 Dec 2026)
    static bool InviteClick()=>!RankedRefuses("Steam invite");
    static bool LinkMade(ref string __result){if(!RankedRefuses("invite link"))return true;__result="";return false;}

    static void DoorMatch(JsonElement m)
    {
        matchPlayers.Clear();removedAt.Clear();outAt=-1f;nextConnect=0f;rankedDuel=rankedFormat=="1v1";
        matchTeam=m.TryGetProperty("team",out var t)&&t.TryGetInt32(out int n)?n:-1;
        if(m.TryGetProperty("players",out var ps)&&ps.ValueKind==JsonValueKind.Array)foreach(var p in ps.EnumerateArray())if(p.GetString() is {Length:>0} id)matchPlayers.Add(id);
        Door(matchPlayers.Count>0?$"{matchPlayers.Count} players in the match":"the hub gives no player list: nobody is removed from this lobby");
    }
    // every pass of LobbyTick while in the ranked lobby
    static void DoorTick(NetworkLobbyService lobby,ClientInfo me,float now)
    {
        if(doorBroken||launched||lobby?.State==null||now<nextDoor)return;nextDoor=now+0.5f;
        try
        {
            if(HideWaitList())Door("wait list hidden");
            foreach(var s in UnityEngine.Object.FindObjectsOfType<TeamPanelEmptySlot>()){var g=s._inviteButton?.gameObject;if(g!=null&&g.activeSelf){g.SetActive(false);hiddenUi.Add(g);}}
            if(now>=nextConnect){nextConnect=now+5f;mPresence?.Invoke(null,new object[]{"connect",""});}   // the game sets it when it enters a lobby
            Back(lobby,me,now);
            if(lobby.IsHost)Outsiders(lobby,me,now);
        }
        catch(Exception e){doorBroken=true;MelonLogger.Warning("FREEDOM_ARROW_RANKED_DOOR off for this session: "+(e.InnerException??e).Message);}
    }
    // the panel of the wait list and the observers; ShowManual brings it back
    internal static bool HideWaitList()
    {
        bool did=false;
        foreach(var w in UnityEngine.Object.FindObjectsOfType<TeamWaitPanel>())
        {
            var cg=w.GetComponent<CanvasGroup>()??w.gameObject.AddComponent<CanvasGroup>();
            if(cg.alpha>0f||cg.blocksRaycasts){cg.alpha=0f;cg.blocksRaycasts=false;cg.interactable=false;fadedUi.Add(cg);did=true;}
        }
        return did;
    }
    static void Back(NetworkLobbyService lobby,ClientInfo me,float now)
    {
        if(me==null||me.TeamSide is TeamSide.Alpha or TeamSide.Bravo){outAt=-1f;return;}
        if(outAt<0f)outAt=now;if(now-outAt<3f||now<nextBack||matchTeam<0)return;nextBack=now+2f;   // ArrowQueue seats a player who has just come in by itself
        var side=matchTeam==0?TeamSide.Alpha:TeamSide.Bravo;if(!lobby.State.Teams.TryGetValue(side,out var td)||td?.Slots==null)return;
        for(int i=0;i<td.Slots.Length;i++)if(td.Slots[i]!=null&&td.Slots[i].Status==LobbySlotStatus.Free){lobby.ChangeClientSlot(side,(byte)i);Door($"out of the wait list, to {side} slot {i}");return;}
    }
    static void Outsiders(NetworkLobbyService lobby,ClientInfo me,float now)
    {
        if(matchPlayers.Count==0||me==null||mLobbyClients==null)return;
        var clients=new List<(ClientInfo c,string id)>();
        if(mLobbyClients.Invoke(null,null) is System.Collections.IEnumerable all)foreach(var o in all)if(o is ClientInfo c&&!c.IsBot)clients.Add((c,SteamOf(c)));
        // a Steam id can be unknown for a moment: such a client goes only when every player of the match is here
        bool complete=matchPlayers.All(p=>clients.Any(x=>x.id==p));
        foreach(var (c,id) in clients)
        {
            if(c.Id==me.Id||(id.Length>0?matchPlayers.Contains(id):!complete)||removedAt.TryGetValue(c.Id,out var t)&&now-t<3f)continue;
            removedAt[c.Id]=now;lobby.KickClient(c.Id);Door($"{c.Name} ({(id.Length>0?id:"no Steam id")}) is not in this match: removed from the lobby");
        }
    }
    static void VoiceTargets(ref bool __0){if(rankedDuel&&__0){__0=false;if(!voiceSaid){voiceSaid=true;Door("ranked 1v1: voice goes to the opponent too");}}}
    static void VoiceHeard(ref bool __result){if(rankedDuel)__result=true;}
}

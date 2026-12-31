using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd.Tabs.Scores;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Replays;
namespace FreedomArrow;

// 2 Dec 2026 (Lateralus, thread 1568104480459722894: a replay's result screen puts both players under Friendly forces, from the replay end
// and from Replays → OPEN FIGHT RESULT; live end screens are right). For a replay ScoresTab.InitReplayAsync (inlined into InitTab in 27085931)
// files each player of Details.FightStatistic.Data by ClientStatistic.TeamId: 0 → Friendly (Alpha), 1 → Enemy (Bravo), anything else → by
// ReplayModel.ClientAlphaIds/ClientBravoIds. The live end screen files players by their room team instead, so it never reads TeamId. In the
// ArrowReplay records TeamId is 0 for every player, so all of them land under Friendly. This sets TeamId from the record's own team lists
// (Summary participants, then ClientAlphaIds/ClientBravoIds) before the tab is built. Old records are fixed too; nothing is written to the file.
// FREEDOM_ARROW_REPLAY_TEAMS: one line per result screen with the players changed.
// Spectators (Lateralus 30 Dec 2026: "post game screen in replays should not show spectators"): the server's statistics have an entry for each spectator
// too, with TeamId 0 like everyone, so a spectator got a row under Friendly and Alpha's score (fight 10359733: 4v4, "9 players, 1 not in the record's team
// lists"). An entry that is on no team list and did nothing at all gets TeamId 100 (TeamSide.Spectators): InitReplayAsync makes no row for a TeamId that is
// not 0 or 1 when the id is in neither list. A player who left and is missing from the lists has numbers and keeps the row.
static class ReplayTeams
{
    public static void Install(HarmonyLib.Harmony h)
    {
        var init=AccessTools.Method(typeof(ScoresTab),"InitTab")??throw new MissingMethodException("ScoresTab.InitTab");
        h.Patch(init,prefix:new HarmonyMethod(typeof(ReplayTeams),nameof(BeforeInit)));
        MelonLogger.Msg("FREEDOM_ARROW_REPLAY_TEAMS installed: replay result screens take each player's team from the record");
    }

    static void BeforeInit(ScoresTab __instance)
    {
        try
        {
            var m=__instance._endScreen?._model;
            if(m==null||!m.IsReplay)return;
            var data=m.Details?.FightStatistic?.Data;var rep=m.Replay;
            if(data==null||rep==null)return;
            var team=new Dictionary<long,int>();
            try
            {
                var s=m.Replay.Summary?.ToObject(Il2CppInterop.Runtime.Il2CppType.Of<ReplaySummary>())?.TryCast<ReplaySummary>();
                var ps=s?.Participants;
                if(ps!=null)for(int i=0;i<ps.Length;i++){var p=ps[i];if(p!=null&&(p.TeamSide==TeamSide.Alpha||p.TeamSide==TeamSide.Bravo))team[p.Id]=(int)p.TeamSide;}
            }
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_REPLAY_TEAMS: participants not read, using the team id lists: "+e.Message);}
            if(rep.ClientAlphaIds!=null)foreach(int id in rep.ClientAlphaIds)team.TryAdd(id,(int)TeamSide.Alpha);
            if(rep.ClientBravoIds!=null)foreach(int id in rep.ClientBravoIds)team.TryAdd(id,(int)TeamSide.Bravo);
            var changed=new List<string>();int unknown=0,spectators=0;
            foreach(var kv in data)
            {
                var cs=kv.Value;if(cs==null)continue;
                if(!team.TryGetValue(kv.Key,out int t)){if(Idle(cs)){spectators++;cs.TeamId=(int)TeamSide.Spectators;}else unknown++;continue;}
                if(cs.TeamId!=t){changed.Add($"{cs.Name} {cs.TeamId}->{(t==0?"Alpha":"Bravo")}");cs.TeamId=t;}
            }
            // FA's final conquest score from the match record (MatchRecord.cs; the server's statistics are 0 : 0 after a surrender)
            try{var rec=FreedomArrow.Conquest.MatchRecord.ForReplay(rep.Id);if(rec?.alpha is int ra&&rec.bravo is int rb)FreedomArrow.Conquest.Prototype.ApplyScore(m.Details.FightStatistic,ra,rb,"replay "+rep.Id);}
            catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RESULT_SCORE replay: "+e.Message);}
            MelonLogger.Msg($"FREEDOM_ARROW_REPLAY_TEAMS fight {rep.Id}: {data.Count} players, {changed.Count} moved{(changed.Count>0?" ("+string.Join(", ",changed)+")":"")}"
                +(spectators>0?$", {spectators} spectator(s) without a row":"")
                +(unknown>0?$", {unknown} not in the record's team lists (left as they are)":""));
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_REPLAY_TEAMS failed, the screen shows the record as it is: "+e.Message);}
    }

    // no trace of play in the server's numbers (TotalSpawnedUnitScore is 0 for players too, so it proves nothing)
    static bool Idle(Il2CppNetworkCommon.Messages.Clients.ClientStatistic c)=>c.Destruction==0&&c.Losses==0&&c.DamageDealt==0&&c.DamageReceived==0&&c.ObjectivesCaptured==0&&c.SupplyPointsConsumed==0;
}

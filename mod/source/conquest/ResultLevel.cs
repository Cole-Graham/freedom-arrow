using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.BattleEnd;
using Il2CppNetworkCommon.Enums;
namespace FreedomArrow.Conquest;
// Lateralus 21 Nov 2026 (thread 1572962048705429598): "the vanilla game also differentiates between "major" and "minor" victories. For our game mode,
// we want a Major victory be a conquest lead great than 30%" ... "queue both". The server picks the level itself (its War Goals table on the
// native victory-point gap; our SendEndGame carries only the team), so every FA win showed "Minor victory". The result screen's model
// (BattleEndScreenModel, built only by its (winnerTeam, fightStatistics, isScenarioLobby) constructor: one direct native caller in 1.2.2.1)
// keeps a writable VictoryLevel. This postfix keeps the server's winner and side (victory or defeat for this player) and sets the size from the
// final FA score: Major when the leader has more than MajorVictoryMarginPercent (30) % more points than the other side, else Minor. Draws,
// total, technical and desertion results are left alone. Display only: the server's stored level does not change.
public sealed partial class Prototype
{
    static int? finalAlpha,finalBravo;static DateTime finalAt;static bool resultHookBroken;
    static void RecordFinal(){if(ledger==null)return;finalAlpha=ledger.TotalAlpha;finalBravo=ledger.TotalBravo;finalAt=DateTime.UtcNow;try{MatchRecord.Final(finalAlpha.Value,finalBravo.Value);}catch{}}
    static void InstallResultLevel()
    {
        var ctor=typeof(BattleEndScreenModel).GetConstructors().FirstOrDefault(c=>c.GetParameters() is var p&&p.Length>=3&&p[0].ParameterType==typeof(TeamSide)&&p[1].ParameterType.Name=="FightStatistic")   // BA 27034064 added 3 parameters
            ??throw new MissingMethodException("BattleEndScreenModel(TeamSide, FightStatistic, bool)");
        instance!.HarmonyInstance.Patch(ctor,prefix:new HarmonyMethod(typeof(Prototype),nameof(ResultScoreBefore)),postfix:new HarmonyMethod(typeof(Prototype),nameof(ResultLevelAfter)));
        Log("hook_registered",new{type=typeof(BattleEndScreenModel).FullName,name=".ctor(TeamSide, FightStatistic, bool)"});
    }
    // Lateralus 2 Dec 2026 (0.9.10-dev.5, Bravo surrendered): "The conquest score is not showing in the post-game screen, me and bandit scored 14".
    // At a time-up end the server's statistics carry the conquest points; after a surrender they came as 0 : 0. The final FA score this PC
    // counted (RecordFinal at the end message) goes into the statistics before the screen is built: TeamMatchPoints (the two boxes) and, when
    // the server gave every player 0, each player's VictoryPoints (SCORE column) = their team's points. Replays: ReplayTeams.cs, from MatchRecord.
    static void ResultScoreBefore(Il2CppNetworkCommon.Messages.Clients.FightStatistic __1)
    {
        if(resultHookBroken||__1==null||finalAlpha is not int a||finalBravo is not int b||(DateTime.UtcNow-finalAt).TotalSeconds>600)return;
        try{ApplyScore(__1,a,b,"live");}catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_RESULT_SCORE: "+e.Message);}
    }
    internal static void ApplyScore(Il2CppNetworkCommon.Messages.Clients.FightStatistic st,int a,int b,string what)
    {
        var tp=st.TeamMatchPoints;int sa=0,sb=0;
        if(tp!=null){tp.TryGetValue(TeamSide.Alpha,out sa);tp.TryGetValue(TeamSide.Bravo,out sb);tp[TeamSide.Alpha]=a;tp[TeamSide.Bravo]=b;}
        bool allZero=true;var data=st.Data;
        if(data!=null)foreach(var kv in data)if(kv.Value!=null&&kv.Value.VictoryPoints!=0)allZero=false;
        int moved=0;
        if(allZero&&data!=null)foreach(var kv in data){var cs=kv.Value;if(cs==null)continue;int t=cs.TeamId==0?a:cs.TeamId==1?b:0;if(t!=0){cs.VictoryPoints=t;moved++;}}
        MelonLogger.Msg($"FREEDOM_ARROW_RESULT_SCORE {what}: server {sa}:{sb} -> FA {a}:{b}{(allZero?$", {moved} player score(s) set to their team's":"")}");
    }
    static void ResultLevelAfter(BattleEndScreenModel __instance)
    {
        if(resultHookBroken||__instance==null||finalAlpha is not int a||finalBravo is not int b||(DateTime.UtcNow-finalAt).TotalSeconds>600)return;
        try
        {
            var level=__instance.VictoryLevel;
            bool win=level is VictoryLevelType.MinorVictory or VictoryLevelType.MajorVictory;
            bool loss=level is VictoryLevelType.MinorDefeat or VictoryLevelType.MajorDefeat;
            if(!win&&!loss)return;
            int hi=Math.Max(a,b),lo=Math.Min(a,b);
            bool major=(long)hi*100>(long)lo*(100+config.MajorVictoryMarginPercent);
            var set=win?(major?VictoryLevelType.MajorVictory:VictoryLevelType.MinorVictory):(major?VictoryLevelType.MajorDefeat:VictoryLevelType.MinorDefeat);
            __instance.VictoryLevel=set;
            Log("result_level",new{server=level.ToString(),shown=set.ToString(),alpha=a,bravo=b,config.MajorVictoryMarginPercent,winner=__instance.WinnerTeam.ToString()});
            finalAlpha=finalBravo=null;
        }
        catch(Exception e){resultHookBroken=true;MelonLogger.Error("FREEDOM_ARROW_RESULT_LEVEL_FAILED: the server's level is shown. "+e.Message);}
    }
}

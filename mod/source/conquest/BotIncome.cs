using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

namespace FreedomArrow.Conquest;
// "Bot income" of a Player vs. AI lobby (Lateralus 28 Dec 2026, thread 1568104480459722894: "regular Freedom Arrow AI lobbies to have a configuration setting for bot income that effects all bots in the game ... I wouldn't want the
// players on a bot's team to also get extra income", then "100% to 200%"). An option of the "vs AI" maps themselves (make_scenario.py bot_income), so the game shows it in Additional settings, sends it to every PC of the lobby and
// keeps it in the match and its replay (28 Dec logs: 107 vs AI matches had their options, the same on every PC that uploaded). It took the place of the game's Income slider, which our flat income overrides.
// Used by FlatEconomy.cs (bots only, on both teams) and DestructionScore.cs. Income only: starting points and K/D income stay. Not on the "vs AI ChatGPT" maps. No hook.
static class BotIncome
{
    // English, then Chinese: LangNames.cs shows the half of the game's language. The same texts are in maps/scenarios/make_scenario.py
    internal const string Title = "Bot income (%) AI收入（%）", Text = "Flat income of every bot on both teams. 100 is the normal 200 per minute. Players are not affected. 双方所有AI的固定收入，100为正常的每分钟200。玩家收入不变。";
}
public sealed partial class Prototype
{
    static IntPtr botIncomeFor; static float botIncome = 1f; static int botIncomeErrors;
    // the factor on the flat income of every bot in this match, 1 while it is not known and on every other map
    static float BotIncomeFactor(GameSessionContext session)
    {
        if (session == null) return 1f; if (session.Pointer == botIncomeFor) return botIncome;
        try
        {
            var state = CurrentRoom()?.State; string map = state?.ScenarioMeta?.Name ?? ScenariosService.ActiveScenario?.Name ?? ""; if (map == "") return 1f;
            if (!FreedomArrow.VsAiLobby.IsTwin(map) || FreedomArrow.VsAiLobby.IsGpt(map)) { botIncomeFor = session.Pointer; return botIncome = 1f; }
            var options = ScenariosService.ActiveScenario?.MetaFile?.PublicOptions; if (state == null || options == null) return 1f;   // still loading
            int percent = TeamIncomeRule.Lowest; string from = "this map has no such setting";
            for (int i = 0; i < options.Count; i++)
            {
                var o = options[i]; if (o == null || o.Name != BotIncome.Title) continue;
                percent = o.DefaultValue; from = "default"; var set = state.ScenarioPublicOptions;
                if (set != null && set.TryGetValue(o.Uid, out var v) && v != null) { percent = v.Value; from = "lobby setting"; }
                break;
            }
            botIncome = TeamIncomeRule.BotFactor(percent); botIncomeFor = session.Pointer;
            MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_BOT_INCOME {map}: every bot gets x{botIncome} of the flat income ({from}); players x1"));
        }
        catch (Exception e) { if (botIncomeErrors++ < 3) MelonLogger.Warning("FREEDOM_ARROW_BOT_INCOME not read, bots get the normal income: " + e.Message); botIncomeFor = session.Pointer; botIncome = 1f; }
        return botIncome;
    }
}

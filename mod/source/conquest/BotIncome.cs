using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

namespace FreedomArrow.Conquest;
// "Bot income" of a Player vs. AI lobby (Lateralus 28 Dec 2026, thread 1568104480459722894: "regular Freedom Arrow AI lobbies to have a configuration setting for bot income that effects all bots in the game ... I wouldn't want the
// players on a bot's team to also get extra income", then "100% to 200%"). An option of the "vs AI" maps themselves (make_scenario.py bot_income), shown by our own box in the lobby (LobbyOptionsBox.cs), so the game sends it to every PC of the lobby and
// keeps it in the match and its replay (28 Dec logs: 107 vs AI matches had their options, the same on every PC that uploaded). It took the place of the game's Income slider, which our flat income overrides.
// Used by FlatEconomy.cs (bots only, on both teams), DestructionScore.cs and, since 22:14 ("starting points should automatically be decided by the income % slider"), UnevenStart.cs: a bot's starting points grow by the same percent. K/D income stays. Not on the "vs AI ChatGPT" maps. No hook.
static class BotIncome
{
    // English, then Chinese: LangNames.cs shows the half of the game's language. The same texts are in maps/scenarios/make_scenario.py
    internal const float StartPoints = 1500f;   // the maps' own number (common.py START_POINTS), for the lobby's text only
    internal const string Title = "Bot income (%) AI收入（%）", Text = "Income and starting points of every bot on both teams. 100 is the normal 200 per minute and 1500 to start. Players are not affected. 双方所有AI的收入和初始点数，100为正常的每分钟200和初始1500。玩家不受影响。";
}
public sealed partial class Prototype
{
    internal static float FlatPerMinute => Math.Max(0f, config.FixedIncomePerMinute);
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
            MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_BOT_INCOME {map}: every bot gets x{botIncome} of the flat income and of the starting points ({from}); players x1"));
        }
        catch (Exception e) { if (botIncomeErrors++ < 3) MelonLogger.Warning("FREEDOM_ARROW_BOT_INCOME not read, bots get the normal income: " + e.Message); botIncomeFor = session.Pointer; botIncome = 1f; }
        return botIncome;
    }
}

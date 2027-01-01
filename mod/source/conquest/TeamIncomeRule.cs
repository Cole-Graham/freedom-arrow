namespace FreedomArrow.Conquest;
// What a team was paid until now, as plain numbers: the divisor of the destruction score (Lateralus 28 Dec 2026, thread 1568104480459722894: the score uses "the real average income" of both teams, bots with more
// income included, DeepSeek too). No game types: mod/economy-tests checks this file.
static class TeamIncomeRule
{
    // the lobby's "Bot income" slider in percent; 1 = the normal income
    public const int Lowest = 100, Highest = 200, Step = 25;
    public static float BotFactor(int percent) => Math.Clamp(percent, Lowest, Highest) / 100f;
    // the factor on one bot's flat income. leavers (TeamSizeRule.Leavers) = the share of a player who left; that is a share of the normal income, so a bot's extra part does not grow with it
    public static float WithLeavers(float botFactor, float leavers) => leavers > 0f ? 1f + (botFactor - 1f) / leavers : botFactor;
    // one side: bonus = TeamSizeRule.Bonus, botStart / botIncome = the bots' factors. K/D income and the share of those who left stay out, as before (DestructionScore.cs)
    public static double Side(int humans, int bots, double start, double perMinute, double minutes, double bonus, double botStart = 1, double botIncome = 1)
        => humans * bonus * (start + perMinute * minutes) + bots * bonus * (start * botStart + perMinute * botIncome * minutes);
    public static double Average(double alpha, double bravo) => (alpha + bravo) / 2;
    // what a player's game counts with at the tick of second `tick`: the newest report that is at least one tick old, so that it has reached every PC; false = none yet
    public static bool Pick(IEnumerable<KeyValuePair<int, (float start, float income)>> reports, double tick, int lag, out (float start, float income) got)
    {
        int best = 0; got = default; foreach (var r in reports) if (r.Key > best && r.Key <= tick - lag + 0.5) { best = r.Key; got = r.Value; } return best > 0;
    }
}
// The average income factor of the general's side from the start of the battle on. The server changes the factor during the match (income.py: 1.1 to 2.0)
sealed class PaidFactor
{
    double sum, at; float now;
    public PaidFactor(float first) => now = first;
    public void Add(float factor, double seconds) { if (seconds > at) { sum += now * (seconds - at); at = seconds; } now = factor; }
    public float Average => at > 0 ? (float)Math.Round(sum / at, 3) : now;
}

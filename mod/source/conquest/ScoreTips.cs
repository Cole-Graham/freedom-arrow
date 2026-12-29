using System.Globalization;
namespace FreedomArrow.Conquest;
// The texts of the score box tooltips (Lateralus 27 Dec 2026, thread Lateralus UI: "We need more tooltips on the UI elements for our new
// conquest/destruction design", then "I want B" = the rule + live numbers, and "the destruction trade lead tooltip should show the full math";
// preview work/hud-tooltips-1227). No Unity here: mod/economy-tests
// prints and checks these texts. ScoreTipsUi.cs puts them on the HUD.
// 28 Dec 2026, Lateralus: "show too much math and the linebreaks are bad. I only wanted the math breakdown for the destruction tooltip, and even that needs
// to have better linebreaks". So: the math only in the trade lead tooltip, one step on each line; everywhere else at most three short lines. The game breaks a
// line after about 31 letters (257 units), so every line here is shorter than that and breaks where the sentence does; economy-tests checks the length.
// L / R = the left (own team, blue) and right (enemy, red) half of the score box. A spectator or replay viewer is on neither side: "Blue team" / "Red team".
public enum ScoreTip { Clock, Round, FlagL, FlagR, SkullL, SkullR, LeadL, LeadR, Total, BarL, BarR, Zones }
public sealed class ScoreTipState
{
    public Ledger Ledger { get; init; }
    public double Shown { get; init; }              // match seconds as the HUD clock shows them
    public bool BravoLeft { get; init; }            // the local player is Bravo
    public bool Observer { get; init; }
    public bool Zh { get; init; }
    public IReadOnlyList<Zone> Zones { get; init; } = Array.Empty<Zone>();
    public TickForecast Next { get; init; }
    public double Lead { get; init; }               // value lead, > 0 = Alpha ahead (Prototype.TradeNow)
    public int LeadTenths { get; init; }            // the next tick's destruction, as if Round 3 were on
    public bool LeadKnown { get; init; }            // false in a replay with a match record: only the awards are known
    public DestructionInput Input { get; init; }    // what LeadTenths was computed from (losses, team income)
}
public static class ScoreTips
{
    const string Green = "#7DF299", Blue = "#78BEFF", Red = "#FF8C7D", Gold = "#FFD53C", Grey = "#A0A8A2";
    const string Gap = "\n<size=45%> </size>\n";                    // half an empty line between two blocks
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    static string C(string color, string text) => $"<color={color}>{text}</color>";
    static string Clock(double seconds) { int s = (int)Math.Ceiling(Math.Max(0, seconds)); return $"{s / 60}:{s % 60:00}"; }
    static string N(double v) => Math.Round(Math.Abs(v)).ToString("#,0", Ci);
    static string Tenths(int t) => "+" + (t / 10.0).ToString("0.0", Ci);
    public static (string Title, string Text) Build(ScoreTip tip, ScoreTipState s)
    {
        var l = s.Ledger; var c = l.Config; bool zh = s.Zh, obs = s.Observer;
        int tick = c.TickSeconds, limit = l.ScoreLimit;
        double nextIn = Math.Max(0, l.NextTick - s.Shown);
        bool ticks = !l.Finished && l.NextTick <= l.Duration;            // a scoring tick is still to come
        bool window = l.InDestructionWindow(l.NextTick);
        // names: at the start of a sentence, and inside one
        string mine = obs ? (zh ? "蓝队" : "Blue team") : zh ? "我方" : "Your team", theirs = obs ? (zh ? "红队" : "Red team") : zh ? "敌方" : "The enemy";
        string mineIn = obs ? (zh ? "蓝队" : "the blue team") : zh ? "我方" : "your team", theirsIn = obs ? (zh ? "红队" : "the red team") : zh ? "敌方" : "the enemy";
        string Head(bool left, string en, string cn)                      // "Conquest" / "Enemy conquest"; an observer: "Blue conquest" / "Red conquest"
        {
            if (zh) return (left ? (obs ? "蓝队" : "") : theirs) + cn;
            string of = left ? (obs ? "Blue " : "") : obs ? "Red " : "Enemy ";
            return of.Length == 0 ? en : of + char.ToLowerInvariant(en[0]) + en[1..];
        }
        int conL = s.BravoLeft ? l.Bravo : l.Alpha, conR = s.BravoLeft ? l.Alpha : l.Bravo;
        int desL = s.BravoLeft ? l.DestructionBravo : l.DestructionAlpha, desR = s.BravoLeft ? l.DestructionAlpha : l.DestructionBravo;
        int addL = s.Next == null ? 0 : s.BravoLeft ? s.Next.Bravo : s.Next.Alpha, addR = s.Next == null ? 0 : s.BravoLeft ? s.Next.Alpha : s.Next.Bravo;
        string NextIn(bool some, string points) => !ticks ? "" : (zh ? $"{Clock(nextIn)} 后 {C(some ? Green : Grey, points)}" : $"{C(some ? Green : Grey, points)} in {Clock(nextIn)}") + "\n";
        bool lead = Math.Abs(s.Lead) >= 0.5, leadLeft = lead && s.Lead > 0 != s.BravoLeft;
        switch (tip)
        {
            case ScoreTip.Clock:
            {
                int? w = l.CurrentWinner; bool left = w is int side && side == (s.BravoLeft ? 1 : 0);
                string now = w == null ? C(Grey, zh ? "现在结束：平局。" : "Now: it would be a draw.")
                    : zh ? C(left ? Green : Red, $"现在结束：{(left ? mine : theirs)}获胜。") : C(left ? Green : Red, $"Now: {(left ? mineIn : theirsIn)} would win.");
                return (zh ? "剩余时间" : "Time left", (zh ? $"时间到时，分数高的队伍获胜。\n领先不足 {c.TimeWinMarginPercent}% 为平局。"
                    : $"Most points at 0:00 wins.\nA lead under {c.TimeWinMarginPercent}% is a draw.") + "\n" + now);
            }
            case ScoreTip.Round:
            {
                double r3 = c.DestructionRoundStart(l.Duration); bool has3 = r3 > c.OpeningDelaySeconds; int of = has3 ? 3 : 2;
                string At(int round, double seconds) => zh ? $"第 {round} 回合：{C(Green, Clock(seconds))} 后" : $"Round {round} in {C(Green, Clock(seconds))}";
                if (s.Shown < c.OpeningDelaySeconds)
                    return (zh ? $"第 1 回合（共 {of} 回合）：初次接触" : $"Round 1 of {of}: First contact", (zh ? "区域还不计分。" : "Zones do not score yet.") + "\n" + At(2, c.OpeningDelaySeconds - s.Shown));
                if (has3 && s.Shown >= r3)
                    return zh ? ("第 3 回合（共 3 回合）：摧毁", $"区域和摧毁每 {tick} 秒计分。") : ("Round 3 of 3: Destruction", $"Zones and destruction score\nevery {tick} seconds.");
                return (zh ? $"第 2 回合（共 {of} 回合）：征服" : $"Round 2 of {of}: Conquest", (zh ? $"区域每 {tick} 秒计分。" : $"Zones score every {tick} seconds.") + (has3 ? "\n" + At(3, r3 - s.Shown) : ""));
            }
            case ScoreTip.FlagL: case ScoreTip.FlagR:
            {
                bool left = tip == ScoreTip.FlagL; int add = left ? addL : addR;
                return (Head(left, "Conquest", "征服") + (ticks ? "" : (zh ? "：" : ": ") + (left ? conL : conR).ToString(Ci)),
                    NextIn(add > 0, "+" + add) + (zh ? $"区域总价值更高的队伍\n每 {tick} 秒得分。" : $"The team with more zone value\nscores every {tick} seconds."));
            }
            case ScoreTip.SkullL: case ScoreTip.SkullR:
            {
                bool left = tip == ScoreTip.SkullL, ahead = lead && leadLeft == left; int add = ahead ? s.LeadTenths : 0;
                double from = l.Duration - c.DestructionWindowSeconds - s.Shown;
                return (Head(left, "Destruction", "摧毁") + (ticks ? "" : (zh ? "：" : ": ") + (left ? desL : desR).ToString(Ci)),
                    (window || !ticks ? NextIn(add > 0, Tenths(add)) : (zh ? $"{C(Green, Clock(from))} 后开始计分" : $"Starts in {C(Green, Clock(from))}") + "\n")
                    + (zh ? $"交换领先的队伍\n每 {tick} 秒得分。" : $"The team ahead on trades\nscores every {tick} seconds."));
            }
            case ScoreTip.LeadL: case ScoreTip.LeadR:
            {
                bool left = tip == ScoreTip.LeadL;
                string title = Head(left, "Trade lead", "交换领先") + (s.LeadKnown ? (zh ? "：" : ": ") + N(s.Lead) : "");
                string when = C(Grey, window ? (zh ? $"每 {tick} 秒计分。" : $"Scores every {tick} seconds.")
                    : zh ? $"最后 {c.DestructionWindowSeconds / 60} 分钟才计分。" : $"Scores in the last {c.DestructionWindowSeconds / 60} minutes.");
                string points = C(left ? Green : Red, "= " + Tenths(s.LeadTenths));
                if (!s.LeadKnown || s.Input == null || s.Next == null)      // a replay with a match record
                    return (title, NextIn(true, Tenths(s.LeadTenths)) + when);
                // the math, the numbers of Ledger.TradeForecast: who lost what, then the points, one step a line
                double lostL = s.BravoLeft ? s.Input.LostBravo : s.Input.LostAlpha, lostR = s.BravoLeft ? s.Input.LostAlpha : s.Input.LostBravo;
                string avg = ((conL + addL + conR + addR) / 2.0).ToString("0.#", Ci), rate = c.DestructionRate.ToString("0.###", Ci);
                string lossL = C(Red, zh ? $"{mine}损失 {N(lostL)}" : $"{mine} lost {N(lostL)}"), lossR = C(Blue, zh ? $"{theirs}损失 {N(lostR)}" : $"{theirs} lost {N(lostR)}");
                return (title, (left ? lossR + "\n" + lossL : lossL + "\n" + lossR) + Gap
                    + (zh ? $"{N(s.Lead)} 交换领先\n/ {N(s.Input.TeamIncome)} 队伍收入\nx {avg} 平均征服分\nx {rate} 系数\n{points} 每 {tick} 秒"
                          : $"{N(s.Lead)} trade lead\n/ {N(s.Input.TeamIncome)} team income\nx {avg} average conquest score\nx {rate} fixed rate\n{points} every {tick} seconds") + Gap + when);
            }
            case ScoreTip.Total:
            {
                int need = Math.Max(0, limit - conL - desL);
                return zh ? ($"总分：{conL + desL} 比 {conR + desR}", $"先到 {limit} 分的队伍获胜。\n{C(Green, $"{mine}还差 {need} 分。")}")
                    : ($"Total: {conL + desL} to {conR + desR}", $"First to {limit} points wins.\n{C(Green, $"{mine} needs {need} more.")}");
            }
            case ScoreTip.BarL: case ScoreTip.BarR:
            {
                bool left = tip == ScoreTip.BarL; int total = left ? conL + desL : conR + desR;
                string name = left ? mine : obs ? theirs : zh ? theirs : "Enemy";
                return zh ? ($"{name}：{total} / {limit} 分", $"{(left ? C(Blue, "蓝色") : C(Red, "红色"))}：征服\n{C(Gold, "金色")}：摧毁")
                    : ($"{name}: {total} of {limit} points", $"{(left ? C(Blue, "Blue") : C(Red, "Red"))}: conquest\n{C(Gold, "Gold")}: destruction");
            }
            default:
            {
                int side = s.BravoLeft ? 1 : 0, a = 0, b = 0, n = 0, both = 0;
                foreach (var z in s.Zones) { if (z.Owner == side) a++; else if (z.Owner is 0 or 1) b++; else n++; if (z.Contested) both++; }
                string count = zh ? $"{mine} {a}，{theirs} {b}，中立 {n}" : obs ? $"{a} blue, {b} red, {n} neutral" : $"{a} yours, {b} enemy, {n} neutral";
                return (zh ? "区域" : "Zones", count + (zh ? "\n争夺中的区域不计分。" : "\nContested zones do not score.")
                    + (both == 0 ? "" : "\n" + C(Gold, zh ? $"目前争夺中：{both}" : $"Contested now: {both}")));
            }
        }
    }
}

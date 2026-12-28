using System.Globalization;
namespace FreedomArrow.Conquest;
// The texts of the score box tooltips (Lateralus 27 Dec 2026, thread Lateralus UI: "We need more tooltips on the UI elements for our new
// conquest/destruction design", then "I want B" = the rule + live numbers, and "the destruction trade lead tooltip should show the full math";
// preview work/hud-tooltips-1227). No Unity here: mod/economy-tests
// prints and checks these texts. ScoreTipsUi.cs puts them on the HUD.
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
        double windowIn = l.Duration - c.DestructionWindowSeconds - s.Shown;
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
        int heldL = s.Next == null ? 0 : s.BravoLeft ? s.Next.BravoHeld : s.Next.AlphaHeld, heldR = s.Next == null ? 0 : s.BravoLeft ? s.Next.AlphaHeld : s.Next.BravoHeld;
        int addL = s.Next == null ? 0 : s.BravoLeft ? s.Next.Bravo : s.Next.Alpha, addR = s.Next == null ? 0 : s.BravoLeft ? s.Next.Alpha : s.Next.Bravo;
        bool lead = Math.Abs(s.Lead) >= 0.5, leadLeft = lead && s.Lead > 0 != s.BravoLeft;
        switch (tip)
        {
            case ScoreTip.Clock:
            {
                int? w = l.CurrentWinner; bool left = w is int side && side == (s.BravoLeft ? 1 : 0);
                string now = w == null ? C(Grey, zh ? "现在结束：平局。" : "Now: it would be a draw.")
                    : zh ? C(left ? Green : Red, $"现在结束：{(left ? mine : theirs)}获胜。") : C(left ? Green : Red, $"Now: {(left ? mineIn : theirsIn)} would win.");
                return (zh ? "剩余时间" : "Time left", (zh ? $"时间结束时，分数高的队伍获胜。领先不足 {c.TimeWinMarginPercent}% 为平局。"
                    : $"The team with more points wins when time runs out. A lead under {c.TimeWinMarginPercent}% is a draw.") + "\n" + now);
            }
            case ScoreTip.Round:
            {
                double r3 = c.DestructionRoundStart(l.Duration); bool has3 = r3 > c.OpeningDelaySeconds; int of = has3 ? 3 : 2;
                if (s.Shown < c.OpeningDelaySeconds)
                    return zh ? ($"第 1 回合（共 {of} 回合）：初次接触", $"可以占领区域，但还不计分。\n{C(Green, Clock(c.OpeningDelaySeconds - s.Shown))} 后进入第 2 回合，区域开始计分。")
                        : ($"Round 1 of {of}: First contact", $"You can capture zones, but they do not score yet.\nRound 2 starts in {C(Green, Clock(c.OpeningDelaySeconds - s.Shown))}. Then zones score.");
                if (has3 && s.Shown >= r3)
                    return zh ? ("第 3 回合（共 3 回合）：摧毁", $"区域和摧毁都每 {tick} 秒计分。") : ("Round 3 of 3: Destruction", $"Zones and destruction both score every {tick} seconds.");
                string later = !has3 ? "" : zh ? $"\n{C(Green, Clock(r3 - s.Shown))} 后进入第 3 回合，摧毁也开始计分。" : $"\nRound 3 starts in {C(Green, Clock(r3 - s.Shown))}. Then destruction scores too.";
                return zh ? ($"第 2 回合（共 {of} 回合）：征服", $"区域每 {tick} 秒计分。" + later) : ($"Round 2 of {of}: Conquest", $"Zones score every {tick} seconds." + later);
            }
            case ScoreTip.FlagL: case ScoreTip.FlagR:
            {
                bool left = tip == ScoreTip.FlagL; int add = left ? addL : addR;
                string title = Head(left, "Conquest", "征服") + (zh ? "：" : ": ") + (!ticks ? (left ? conL : conR).ToString(Ci)
                    : zh ? $"{Clock(nextIn)} 后 {C(add > 0 ? Green : Grey, "+" + add)}" : $"{C(add > 0 ? Green : Grey, "+" + add)} in {Clock(nextIn)}");
                string Zoned(bool own, bool first) => zh ? C(own ? Blue : Red, $"{(own ? mine : theirs)}区域 {(own ? heldL : heldR)}")
                    : C(own ? Blue : Red, (obs ? (own ? (first ? "Blue" : "blue") : first ? "Red" : "red") : own ? (first ? "Your" : "your") : first ? "Enemy" : "enemy") + $" zones {(own ? heldL : heldR)}");
                string math = heldL == heldR ? $"{Zoned(true, true)} - {Zoned(false, false)} = 0" + (zh ? "，双方都不得分" : ": nobody scores")
                    : heldL > heldR ? $"{Zoned(true, true)} - {Zoned(false, false)} = {C(Green, "+" + addL)}" + (zh ? $"（{mine}）" : $" for {mineIn}")
                    : $"{Zoned(false, true)} - {Zoned(true, false)} = {C(Red, "+" + addR)}" + (zh ? $"（{theirs}）" : $" for {theirsIn}");
                return (title, (zh ? $"每 {tick} 秒，区域总价值更高的队伍获得差值分数。" : $"Every {tick} seconds, the team with more zone value scores the difference.") + "\n" + math);
            }
            case ScoreTip.SkullL: case ScoreTip.SkullR:
            {
                bool left = tip == ScoreTip.SkullL, ahead = lead && leadLeft == left; int add = ahead ? s.LeadTenths : 0;
                string head = Head(left, "Destruction", "摧毁"); int minutes = c.DestructionWindowSeconds / 60;
                if (!window && ticks)
                {
                    string soon = !lead ? (zh ? "目前双方交换相等。" : "Nobody is ahead now.") : zh ? $"如果现在计分：{(leadLeft ? mine : theirs)}每次 {Tenths(s.LeadTenths)}" : $"If it counted now: {Tenths(s.LeadTenths)} each time for {(leadLeft ? mineIn : theirsIn)}";
                    return zh ? ($"{head}：{Clock(windowIn)} 后开始", $"最后 {minutes} 分钟内，交换领先的队伍每 {tick} 秒得分。\n{C(Grey, soon)}")
                        : ($"{head}: starts in {Clock(windowIn)}", $"In the last {minutes} minutes, the team that is ahead on trades scores every {tick} seconds.\n{C(Grey, soon)}");
                }
                string title = head + (zh ? "：" : ": ") + (!ticks ? (left ? desL : desR).ToString(Ci)
                    : zh ? $"{Clock(nextIn)} 后 {C(add > 0 ? Green : Grey, Tenths(add))}" : $"{C(add > 0 ? Green : Grey, Tenths(add))} in {Clock(nextIn)}");
                string who = !lead ? C(Grey, zh ? "目前双方交换相等。" : "Nobody is ahead now.") : zh ? C(leadLeft ? Blue : Red, $"{(leadLeft ? mine : theirs)}领先" + (s.LeadKnown ? $" {N(s.Lead)}" : "") + "。")
                    : C(leadLeft ? Blue : Red, $"{(leadLeft ? mine : theirs)} is ahead" + (s.LeadKnown ? $" by {N(s.Lead)}" : "") + ".");
                return (title, (zh ? $"交换领先的队伍每 {tick} 秒得分。" : $"The team that is ahead on trades scores every {tick} seconds.") + "\n" + who);
            }
            case ScoreTip.LeadL: case ScoreTip.LeadR:
            {
                bool left = tip == ScoreTip.LeadL;
                string title = Head(left, "Trade lead", "交换领先") + (s.LeadKnown ? (zh ? "：" : ": ") + N(s.Lead) : "");
                string state = C(Grey, window ? (zh ? $"每 {tick} 秒计分并更新。" : $"Scores and updates every {tick} seconds.")
                    : zh ? $"剩余 {Clock(c.DestructionWindowSeconds)} 时开始计分。每 {tick} 秒更新。" : $"Scores from {Clock(c.DestructionWindowSeconds)} left. Updates every {tick} seconds.");
                string arrows = zh ? "箭头：1 个低于 +0.5，2 个至 +1.5，3 个高于 +1.5" : "Arrows: 1 under +0.5, 2 up to +1.5, 3 over +1.5";
                if (!s.LeadKnown || s.Input == null || s.Next == null)      // a replay with a match record
                    return (title, (zh ? $"下次得分（对局记录）：{C(Green, Tenths(s.LeadTenths))}" : $"Next points (match record): {C(Green, Tenths(s.LeadTenths))}") + "\n" + arrows);
                // the full math, the numbers of Ledger.TradeForecast
                double lostL = s.BravoLeft ? s.Input.LostBravo : s.Input.LostAlpha, lostR = s.BravoLeft ? s.Input.LostAlpha : s.Input.LostBravo;
                double average = (conL + addL + conR + addR) / 2.0; string avg = average.ToString("0.#", Ci), rate = c.DestructionRate.ToString("0.###", Ci), inc = N(s.Input.TeamIncome);
                string lossL = C(Red, zh ? $"{mine}损失：{N(lostL)}" : $"{mine} lost: {N(lostL)}"), lossR = C(Blue, zh ? $"{theirs}损失：{N(lostR)}" : $"{theirs} lost: {N(lostR)}");
                return (title, (left ? lossR + "\n" + lossL : lossL + "\n" + lossR)
                    + (zh ? $"\n平均征服分（含下次）：{avg}\n队伍至今收入：{inc}\n" : $"\nAverage conquest score after the next tick: {avg}\nTeam income so far: {inc}\n")
                    + $"{avg} x {N(s.Lead)} / {inc} x {rate} = {C(left ? Green : Red, Tenths(s.LeadTenths))}\n" + arrows + "\n" + state);
            }
            case ScoreTip.Total:
            {
                int leadTen = ticks && window && lead ? s.LeadTenths : 0, tenL = leadLeft ? leadTen : 0, tenR = leadLeft ? 0 : leadTen;
                if (!ticks) addL = addR = 0;
                string Row(string color, string name, int con, int add, int des, int ten)
                {
                    string a = add > 0 ? " " + C(Green, $"(+{add})") : "", d = ten > 0 ? " " + C(Green, $"({Tenths(ten)})") : "";
                    return C(color, zh ? $"{name}：征服 {con}{a} + 摧毁 {des}{d}" : $"{name}: conquest {con}{a} + destruction {des}{d}");
                }
                string rows = Row(Blue, mine, conL, addL, desL, tenL) + "\n" + Row(Red, theirs, conR, addR, desR, tenR);
                if (addL + addR + leadTen > 0)
                    rows += "\n" + C(Grey, zh ? $"括号内：{Clock(nextIn)} 后的得分。" + (leadTen > 0 ? "总分按整数显示。" : "") : $"In brackets: the next tick, in {Clock(nextIn)}." + (leadTen > 0 ? " The total shows whole points." : ""));
                int need = Math.Max(0, limit - conL - desL);
                return zh ? ($"总分：{conL + desL} 比 {conR + desR}", $"{rows}\n先到 {limit} 分的队伍获胜。{C(Green, $"{mine}还差 {need} 分。")}")
                    : ($"Total: {conL + desL} to {conR + desR}", $"{rows}\nThe first team to {limit} points wins. {C(Green, $"{mine} needs {need} more.")}");
            }
            case ScoreTip.BarL: case ScoreTip.BarR:
            {
                bool left = tip == ScoreTip.BarL; int total = left ? conL + desL : conR + desR;
                string name = left ? mine : obs ? theirs : zh ? theirs : "Enemy";
                return zh ? ($"{name}：{total} / {limit} 分", $"{(left ? C(Blue, "蓝色") : C(Red, "红色"))}：征服。{C(Gold, "金色")}：摧毁。")
                    : ($"{name}: {total} of {limit} points", $"{(left ? C(Blue, "Blue") : C(Red, "Red"))}: conquest. {C(Gold, "Gold")}: destruction.");
            }
            default:
            {
                int side = s.BravoLeft ? 1 : 0, a = 0, b = 0, n = 0, both = 0;
                foreach (var z in s.Zones) { if (z.Owner == side) a++; else if (z.Owner is 0 or 1) b++; else n++; if (z.Contested) both++; }
                string title = zh ? $"区域：{mine} {a}，{theirs} {b}，中立 {n}" : obs ? $"Zones: {a} blue, {b} red, {n} neutral" : $"Zones: {a} yours, {b} enemy, {n} neutral";
                return (title, (zh ? "地图上显示每个区域的价值（+2、+4 等）。\n区域内同时有双方部队时，双方都不得分。" : "The map shows the value of each zone (+2, +4 ...).\nA zone with units of both teams inside scores for nobody.")
                    + (both == 0 ? "" : "\n" + C(Gold, zh ? $"目前争夺中：{both}" : $"Contested now: {both}")));
            }
        }
    }
}

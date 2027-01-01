using HarmonyLib;
using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Statistic;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.Economy;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room;
using Il2CppNetworkCommon.Enums;

namespace FreedomArrow.Conquest;
// Reverse upkeep (Lateralus 10 Dec 2026 00:0x PST, thread Lateralus3: "a player can receive up to an extra 20 income per minute if their k/d ratio
// is below 1.0 ... reach +20 when their k/d reaches 0.60 ... in team games ... the total k/d of the entire team, and all players should get the
// income bonus"). Added to FlatEconomy's per-player rate. Ceiling raised from +20 to +30 (Lateralus 11 Dec 2026 19:4x PST, thread Lateralus:
// "increase the k/d comeback income ceiling from +20 to +30").
// - K/D = team points destroyed / team points lost, the scoreboard's K/D (value, not unit count). No losses yet = no bonus.
// - bonus/min = 30 x clamp((1 - kd) / 0.4, 0, 1): 0 at 1.0, +15 at 0.8, +30 at 0.6 and below. Every player of the team, bots included. Uneven teams and leavers: x KdScale.
// - Online: the server's per-player DestructionScore / LossesScore (NetworkRoomService.ShortStatistic, the Tab list's numbers), summed per team.
//   This client only sees its own shots' deaths (ShellHitSystem calls StatisticService.OnUnitDeath only for _isMyOrOfflineShot), so it can't count.
// - Online with empty server statistics (vs AI matches): FaTally.cs's per-PC loss tally.
// - Offline: StatisticService.OnUnitDeath(killer, victim, cost) postfix adds cost to the victim's team losses; a team's kills = the other team's losses.
// Logging: one install line, the first 3 bonuses, one line a minute while a bonus is paid, first error once, then the bonus turns itself off.
public sealed partial class Prototype
{
    // Public so the HUD tooltip (KdIncomeHud.cs) shows the same numbers.
    public const float KdBonusMax = 30f, KdFull = 0.6f, KdNone = 1.0f;
    static readonly Dictionary<TeamSide, float> offlineLosses = new();
    // Last team K/D and bonus per team, for the HUD (KdIncomeHud.cs): written each economy update, read on the same Unity thread.
    public static readonly Dictionary<TeamSide, (float kd, float bonus)> KdState = new();
    // the K/D bonus grows like the flat income: x larger side / own side, x the share of those who left (Lateralus 31 Dec 2026 22:09: "can we scale the K/D comeback income as well"; 2 against 3: up to +45). KdState keeps the bonus without it
    public static float KdScale(TeamSide side) => sideIncome.TryGetValue(side, out var f) ? f.bonus * f.leavers : 1f;
    static bool kdFailed; static int kdLogs; static int kdMinute = -1; static IntPtr kdSession;
    static void InitializeKdIncome()
    {
        try
        {
            Patch(typeof(StatisticService), "OnUnitDeath", null, nameof(KdDeathAfter));
            MelonLogger.Msg($"FREEDOM_ARROW_KD_INCOME installed: team K/D below {KdNone} adds up to +{KdBonusMax}/min (full at {KdFull}); online from the server's ShortStatistic, offline from StatisticService.OnUnitDeath (postfix)");
        }
        catch (Exception e) { kdFailed = true; MelonLogger.Error("FREEDOM_ARROW_KD_INCOME_FAILED install: no K/D bonus. " + e.Message); }
    }
    public static void KdDeathAfter(int killerId, int victimId, int unitCost)
    {
        if (kdFailed) return;
        try
        {
            var game = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance;
            var session = game?.GameSession; if (session == null) return;
            if (session.Pointer != kdSession) { offlineLosses.Clear(); kdSession = session.Pointer; }
            foreach (var pair in session._players)
            {
                var p = pair.Value; if (p == null || (p.UID != victimId && p.NetID != victimId)) continue;
                offlineLosses[p.TeamSide] = (offlineLosses.TryGetValue(p.TeamSide, out var v) ? v : 0f) + unitCost;
                if (kdLogs < 3) Log("kd_income_death", new { killerId, victimId, unitCost, team = p.TeamSide.ToString(), matched = p.UID == victimId ? "UID" : "NetID" });
                return;
            }
        }
        catch (Exception e) { KdFail(e); }
    }
    // Per-minute bonus for each team from team destruction / losses; empty when nothing applies.
    static Dictionary<TeamSide, float> KdBonuses(PlayerEconomyService service)
    {
        var result = new Dictionary<TeamSide, float>();
        if (kdFailed) return result;
        try
        {
            var destroyed = new Dictionary<TeamSide, float>(); var lost = new Dictionary<TeamSide, float>();
            var stats = service._netRoomService?.ShortStatistic?.Data;
            string source;
            if (service._netRoomService != null)
            {
                if (stats == null) return result;
                source = "server";
                foreach (var pair in service._session._players)
                {
                    var p = pair.Value; if (p == null) continue;
                    if (!stats.TryGetValue(p.NetID, out var s) && !stats.TryGetValue(p.UID, out s)) continue;
                    if (s == null) continue;
                    destroyed[p.TeamSide] = (destroyed.TryGetValue(p.TeamSide, out var d) ? d : 0f) + s.DestructionScore;
                    lost[p.TeamSide] = (lost.TryGetValue(p.TeamSide, out var l) ? l : 0f) + s.LossesScore;
                }
                // vs AI matches (dev.9 test, Lateralus 17 Dec): the server counted nothing, for players or bots. Then the FA tally
                // (FaTally.cs: every player's losses from unit count and value on this PC); a team's kills = the other team's losses.
                if (destroyed.Values.Sum() + lost.Values.Sum() <= 0f)
                {
                    var fa = FreedomArrow.FaTally.TeamLosses();
                    if (fa.Values.Sum() > 0f)
                    {
                        source = "fa-tally"; destroyed.Clear(); lost.Clear();
                        foreach (var t in fa) { lost[t.Key] = t.Value; foreach (var o in fa) if (o.Key != t.Key) destroyed[t.Key] = (destroyed.TryGetValue(t.Key, out var d) ? d : 0f) + o.Value; }
                    }
                }
            }
            else
            {
                source = "local";
                // On a vs AI map the FA tally, as online: OnUnitDeath also comes for every missile shot down in flight, 100 points each, and does not say what died (test match g111, 25 Dec 2026: the side with 1.5 x the income got
                // about 1,100 to 1,350 points too much of this bonus). From the start of the match, not from the first counted loss: else the number falls back at that moment
                var tally = FreedomArrow.FaTally.TeamLosses(); bool fa = FreedomArrow.FaTally.Counting; if (fa) source = "fa-tally"; else if (service._session.Pointer != kdSession) return result;
                var losses = fa ? tally : offlineLosses;
                foreach (var t in losses)
                {
                    lost[t.Key] = t.Value;
                    foreach (var o in losses) if (o.Key != t.Key) destroyed[t.Key] = (destroyed.TryGetValue(t.Key, out var d) ? d : 0f) + o.Value;
                }
            }
            // Two-team games where one side has no stats under its players' IDs (AI bots in vs-AI games and replays, Lateralus 10 Dec 18:2x: the
            // AI's K/D 0.75 got no bonus): that side's destroyed = the other side's lost, and its lost = the other side's destroyed.
            foreach (var (a, b) in new[] { (TeamSide.Alpha, TeamSide.Bravo), (TeamSide.Bravo, TeamSide.Alpha) })
                if (!lost.ContainsKey(a) && lost.TryGetValue(b, out var lb)) { lost[a] = destroyed.TryGetValue(b, out var db) ? db : 0f; destroyed[a] = lb; }
            KdState.Clear();
            foreach (var t in lost)
            {
                if (t.Value <= 0f) continue;
                float kd = (destroyed.TryGetValue(t.Key, out var d) ? d : 0f) / t.Value;
                float bonus = KdBonusMax * Math.Clamp((KdNone - kd) / (KdNone - KdFull), 0f, 1f);
                KdState[t.Key] = (kd, bonus);
                if (bonus <= 0f) continue;
                result[t.Key] = bonus;
                int minute = (int)UnityEngine.Time.unscaledTime / 60;
                if (kdLogs < 3 || minute != kdMinute)
                {
                    kdLogs++; kdMinute = minute;
                    Log("kd_income_bonus", new { team = t.Key.ToString(), source, destroyed = d, lost = t.Value, kd, bonusPerMinute = bonus });
                }
            }
        }
        catch (Exception e) { KdFail(e); result.Clear(); KdState.Clear(); }
        return result;
    }
    static void KdFail(Exception e)
    {
        if (kdFailed) return;
        kdFailed = true;
        MelonLogger.Error("FREEDOM_ARROW_KD_INCOME_FAILED: K/D income bonus turned off for this session. " + e.Message);
    }
}

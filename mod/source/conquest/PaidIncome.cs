using System.Collections.Concurrent;
using System.Text.Json;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow.Conquest;
// What the DeepSeek general's side was really paid, for the destruction score (Lateralus 31 Dec 2026 18:42, thread Lateralus4: "make sure all the income tweaks Osama is doing for AI matches account for team size discrepancies, and destruction
// scoring"). The server moves his income during the match (income.py, 1.1 to 2.0); the score counted with the 1.5 of the build. 31 matches that reached round 3: real average 1.18 to 1.92, so a payout was up to 15 % too big or 11 % too small.
// - Only the host's PC pays the bots and knows the factor. At each scoring tick it reports the average so far (and the starting factor) to the matchmaking server (hub GeneralPaid), which keeps it for this fight; only the first reporter may write.
// - Every PC reads the reports every 10 s and counts a tick with the newest report that is at least one tick old: the same number everywhere. No report (an old hub, no connection): 1.5, as before.
// - A replay takes the recorded awards. No hook. Logs: FREEDOM_ARROW_PAID_INCOME at the first report and in the destruction window; the first error.
public sealed partial class Prototype
{
    static readonly ConcurrentDictionary<int, (float start, float income)> paidReports = new();
    static PaidFactor paidFactor; static long paidFight; static int paidTick, paidErrors; static float paidNext; static (float start, float income) paidSaid;
    static void PaidOpen(long fight) { if (fight == paidFight) return; paidFight = fight; paidFactor = null; paidTick = 0; paidSaid = default; paidReports.Clear(); }
    // the host, at every economy update
    static void PaidAdd(float factor, double seconds)
    {
        long fight = CurrentRoom()?.State?.FightId ?? 0; if (fight == 0) return; PaidOpen(fight);
        (paidFactor ??= new PaidFactor(factor)).Add(factor, seconds);
    }
    static void PaidFrame()
    {
        if (paidErrors > 2 || Time.unscaledTime < paidNext) return; paidNext = Time.unscaledTime + 2f;
        try
        {
            var room = CurrentRoom(); long fight = room?.State?.FightId ?? 0; if (fight == 0 || room.IsReplay || ledger == null || ledger.Finished || view == null || !FreedomArrow.VsAiLobby.IsGpt(RoomMap(room))) return;
            PaidOpen(fight); int tick = (int)(ledger.Elapsed / config.TickSeconds) * config.TickSeconds; bool report = paidFactor != null && tick > paidTick;
            if (!report && Time.unscaledTime < paidAsk) return; paidAsk = Time.unscaledTime + 10f;
            void Answer(string j)
            {
                try { if (fight != paidFight) return; foreach (var r in JsonDocument.Parse(j).RootElement.GetProperty("reports").EnumerateArray()) paidReports[r[0].GetInt32()] = (r[1].GetSingle(), r[2].GetSingle()); }
                catch (Exception e) { PaidFail(e); }
            }
            if (FreedomArrow.RankedMenu.HubCall("GeneralPaid", Answer, fight.ToString(), report ? tick : 0, report ? GptStartPaid : 0f, report ? paidFactor.Average : 0f) && report) paidTick = tick;
        }
        catch (Exception e) { PaidFail(e); }
    }
    static float paidAsk;
    static void PaidFail(Exception e) { if (paidErrors++ == 0) MelonLogger.Warning("FREEDOM_ARROW_PAID_INCOME: " + e.Message); }
    // the general's factors for the payout of this second
    static (float start, float income) PaidFor(double seconds)
    {
        bool known = TeamIncomeRule.Pick(paidReports, seconds, config.TickSeconds, out var p); if (!known) p = (FreedomArrow.VsAiLobby.GptStart, FreedomArrow.VsAiLobby.GptIncome);
        if (p != paidSaid && ledger != null && (paidSaid == default || ledger.InDestructionWindow(seconds)))
        { paidSaid = p; MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_PAID_INCOME payout at {seconds:0} s: the general's side counts with start x{p.start:0.###}, income x{p.income:0.###} ({(known ? "reported by the host" : "no report, the numbers of the build")})")); }
        return p;
    }
}

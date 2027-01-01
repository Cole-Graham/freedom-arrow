using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;

namespace FreedomArrow.Conquest;
// Destruction score inputs (Lateralus 11 Dec 2026, thread Lateralus2; spec work/trade-score-1211/SPEC.md). The rule itself is in
// Ledger.DestructionTenths (Scoring.cs, host-tested); this file reads the game:
// - Value lost per team over the whole match: online the server's per-player LossesScore (NetworkRoomService.ShortStatistic, the same numbers the
//   Tab list and the K/D bonus use); offline the StatisticService.OnUnitDeath tally (KdIncome.cs). A side with no stats under its players' IDs
//   (AI bots) takes the other side's DestructionScore as its losses.
// - The tick uses the losses read at the PREVIOUS tick: ShortStatistic reaches each PC at a slightly different moment, and a 30 s old snapshot
//   is the same everywhere, so every PC (each one sends the result online) computes the same award.
// - Team income = the average of what the two teams were paid (TeamIncomeRule.cs): start points + flat income per minute x combat minutes at the tick for each player and bot, with the team-size
//   bonus, the lobby's "Bot income" (BotIncome.cs) and the real income of the DeepSeek general's side (PaidIncome.cs; Lateralus 28 and 31 Dec 2026). Comeback and leaver bonuses are left out on purpose:
//   they differ between PCs. Start points: the recorded start of the first player (UnevenStart), else 1500 (maps/scenarios/common.py).
// - Replays: the live PC writes each window tick's award (tenths) into the match record (MatchRecord.Destruction); a replay with that record
//   replays it exactly. Without a record it computes from the replay's own statistics.
// Logs: destruction_inputs once per match, destruction_tick per window tick; FREEDOM_ARROW_DESTRUCTION first error once (then 0 for the session).
public sealed partial class Prototype
{
    static DestructionInput destructionSnapshot;
    static float destructionStart;
    static bool destructionFailed, destructionSaid, destructionTallySaid;
    static IntPtr destructionSession;
    const float DefaultStartPoints = 1500f;
    static void ResetDestruction() { destructionSnapshot = null; destructionTeams = null; destructionStart = 0; destructionSaid = false; destructionTallySaid = false; }
    // Losses per team now, or null when there is nothing to read yet.
    static (double alpha, double bravo, string source)? ReadLosses()
    {
        var game = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance;
        var session = game?.GameSession; if (session == null) return null;
        GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GameMode.GameModeService>(out var gm, false);
        var room = gm?._networkRoomService;
        var destroyed = new Dictionary<TeamSide, double>(); var lost = new Dictionary<TeamSide, double>();
        string source;
        if (room != null)
        {
            var stats = room.ShortStatistic?.Data; if (stats == null) return null;
            source = room.IsReplay ? "replay server" : "server";
            foreach (var pair in session._players)
            {
                var p = pair.Value; if (p == null) continue;
                if (!stats.TryGetValue(p.NetID, out var s) && !stats.TryGetValue(p.UID, out s)) continue;
                if (s == null) continue;
                destroyed[p.TeamSide] = (destroyed.TryGetValue(p.TeamSide, out var d) ? d : 0) + s.DestructionScore;
                lost[p.TeamSide] = (lost.TryGetValue(p.TeamSide, out var l) ? l : 0) + s.LossesScore;
            }
            // vs AI (dev.16 test, Lateralus 19 Dec 2026: "the destruction phase didn't seem to work in a vs. AI battle"): the server counts
            // nothing there, for players or bots, so every window tick gave both teams 0 (log: TradeLead 0 from 35:00 to the end). Same
            // fallback as the K/D bonus (KdIncome.cs, dev.9): the FA tally of each team's losses from the game's death records (FaTally.cs).
            if (destroyed.Values.Sum() + lost.Values.Sum() <= 0)
            {
                var fa = FreedomArrow.FaTally.TeamLosses();
                if (fa.Values.Sum() > 0f)
                {
                    source = "fa-tally"; destroyed.Clear(); lost.Clear(); foreach (var t in fa) lost[t.Key] = t.Value;
                    if (!destructionTallySaid) { destructionTallySaid = true; Log("destruction_inputs", new { source, lostAlpha = lost.GetValueOrDefault(TeamSide.Alpha), lostBravo = lost.GetValueOrDefault(TeamSide.Bravo) }); }
                }
            }
        }
        else
        {
            source = "local";
            // on a vs AI map the FA tally, as online and as the K/D bonus (KdIncome.cs): no missiles
            var fa = FreedomArrow.FaTally.TeamLosses(); if (FreedomArrow.FaTally.Counting) source = "fa-tally"; else if (session.Pointer != kdSession) return (0, 0, source); else fa = offlineLosses;
            foreach (var t in fa) lost[t.Key] = t.Value;
        }
        foreach (var (a, b) in new[] { (TeamSide.Alpha, TeamSide.Bravo), (TeamSide.Bravo, TeamSide.Alpha) })
            if (!lost.ContainsKey(a) && destroyed.TryGetValue(b, out var db)) lost[a] = db;
        return (lost.TryGetValue(TeamSide.Alpha, out var la) ? la : 0, lost.TryGetValue(TeamSide.Bravo, out var lb) ? lb : 0, source);
    }
    // Destruction test (Lateralus 19 Dec 2026: "I need an easy way to test the destruction UI features, without having to play a game all the
    // way to the 10 minute mark"). Ctrl+F9 in a dev build starts Round 3 now: the destruction window is stretched to cover the rest of the
    // match from the next scoring tick (from the first tick after Round 1 if Round 1 is still on). Press again to put the window back.
    // Only offline or in a vs AI match with one human (this PC's settings then score everything; never PvP). This process only: a new
    // match always starts with the packaged window. Awards scale with the conquest points held, so the first awards are small.
    static int? destructionTestWindow;
    static bool DestructionTestAllowed(View v)
    {
        if (!FreedomArrow.Runtime.DevBuild || v == null || ledger == null) return false;
        if (!v.Service._isOnline) return true;
        var session = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession; if (session == null) return false;
        int humans = 0; foreach (var pair in session._players) if (pair.Value != null && !pair.Value.IsBot) humans++;
        return humans == 1 && FreedomArrow.VsAiLobby.IsTwin(MapName(v));
    }
    static void DestructionTest(View v)
    {
        if (destructionTestWindow != null) { EndDestructionTest("Ctrl+F9 again"); return; }
        if (!DestructionTestAllowed(v)) { MelonLogger.Msg("FREEDOM_ARROW_DESTRUCTION_TEST refused: dev builds, offline or vs AI with one human only"); return; }
        if (config.DestructionRate <= 0) { MelonLogger.Msg("FREEDOM_ARROW_DESTRUCTION_TEST refused: DestructionRate is 0"); return; }
        double start = ledger.NextTick <= config.OpeningDelaySeconds ? config.OpeningDelaySeconds + config.TickSeconds : ledger.NextTick;
        int window = (int)Math.Ceiling(ledger.Duration - start);
        if (window <= 0 || window >= ledger.Duration) { MelonLogger.Msg($"FREEDOM_ARROW_DESTRUCTION_TEST refused: no scoring tick left (next tick {ledger.NextTick:0} s of {ledger.Duration:0} s)"); return; }
        destructionTestWindow = config.DestructionWindowSeconds; config.DestructionWindowSeconds = window;
        MelonLogger.Msg($"FREEDOM_ARROW_DESTRUCTION_TEST on: destruction window {destructionTestWindow} -> {window} s, Round 3 from {start:0} s of match time (next tick {ledger.NextTick:0} s)");
        Log("destruction_test", new { on = true, packagedWindow = destructionTestWindow, window, start, ledger.NextTick, ledger.Duration });
    }
    static void EndDestructionTest(string why)
    {
        if (destructionTestWindow is not int packaged) return;
        config.DestructionWindowSeconds = packaged; destructionTestWindow = null;
        MelonLogger.Msg($"FREEDOM_ARROW_DESTRUCTION_TEST off ({why}): destruction window back to {packaged} s");
        Log("destruction_test", new { on = false, why, window = packaged });
    }
    // players and bots of each side; kept once the sizes of the match are fixed, so that every PC divides by the same number to the end
    static (int humansA, int botsA, int humansB, int botsB)? destructionTeams;
    static (int humansA, int botsA, int humansB, int botsB)? DestructionTeams()
    {
        if (destructionTeams != null) return destructionTeams;
        int ha = 0, ba = 0, hb = 0, bb = 0; var room = CurrentRoom();
        if (TeamSizes(room, out int a, out int b))   // TeamSize.cs: players + the lobby's bots
        {
            if (saved.Bots.Length > 0) { ba = saved.Bots.Count(x => x.StartsWith("Alpha|")); bb = saved.Bots.Count(x => x.StartsWith("Bravo|")); }
            else { foreach (var kv in room.State.AllClientsWithBots) { var c = kv.Value; if (c == null || c.IsBot) continue; if (c.TeamSide == TeamSide.Alpha) ha++; else if (c.TeamSide == TeamSide.Bravo) hb++; } ba = a - ha; bb = b - hb; }
            ba = Math.Clamp(ba, 0, a); bb = Math.Clamp(bb, 0, b); var t = (a - ba, ba, b - bb, bb); if (saved.Fixed) destructionTeams = t; return t;
        }
        var session = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession;
        if (session == null) return null;
        foreach (var pair in session._players) { var p = pair.Value; if (p == null) continue; if (p.TeamSide == TeamSide.Alpha) { if (p.IsBot) ba++; else ha++; } else if (p.TeamSide == TeamSide.Bravo) { if (p.IsBot) bb++; else hb++; } }
        return (ha, ba, hb, bb);   // offline and replays: not cached, the session fills while it loads
    }
    // The average of what the two teams were paid (TeamIncomeRule.cs; Lateralus 28 Dec 2026, thread 1568104480459722894), with "Bot income" and what the general's side was really paid: the server moves its income during
    // the match, only the host knows it, and every PC must get the same score, so the host reports it and all take the same report (PaidIncome.cs, Lateralus 31 Dec 2026). No report: the 1.5 x of the build.
    static double TeamIncome(double combatSeconds)
    {
        if (destructionStart <= 0) foreach (var v in unevenStart.Values) if (v > 0) { destructionStart = v; break; }
        float start = destructionStart > 0 ? destructionStart : DefaultStartPoints;
        if (DestructionTeams() is not var (ha, ba, hb, bb)) return 0;
        var session = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession; float bots = BotIncomeFactor(session);
        var gpt = FreedomArrow.VsAiLobby.GptSide(session, ScenariosService.ActiveScenario?.Name ?? "");
        var paid = gpt == null ? default : PaidFor(combatSeconds);
        double Side(int humans, int bot, int enemy, TeamSide side) => TeamIncomeRule.Side(humans, bot, start, Math.Max(0f, config.FixedIncomePerMinute), combatSeconds / 60.0, TeamSizeRule.Bonus(humans + bot, enemy),
            gpt == side ? paid.start : bots, gpt == side ? paid.income : bots);
        double a = Side(ha, ba, hb + bb, TeamSide.Alpha), b = Side(hb, bb, ha + ba, TeamSide.Bravo);
        return a <= 0 ? b : b <= 0 ? a : TeamIncomeRule.Average(a, b);
    }
    // The input for the tick scheduled at ledger.NextTick: the previous tick's losses (or the replay record).
    static DestructionInput DestructionForTick(View candidate)
    {
        if (destructionFailed || ledger == null || config.DestructionRate <= 0) return null;
        try
        {
            var session = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.GameSession;
            if (session != null && session.Pointer != destructionSession) { ResetDestruction(); destructionSession = session.Pointer; }
            double tick = ledger.NextTick;
            if (candidate.Service._networkRoomService?.IsReplay == true && ledger.InDestructionWindow(tick))
            {
                var rec = MatchRecord.ForReplay(candidate.Service._networkRoomService?.State?.FightId ?? 0);
                var ev = rec?.destruction?.FirstOrDefault(e => Math.Abs(e.t - tick) < 0.5);
                if (ev != null) return new DestructionInput { RecordedAlphaTenths = ev.a, RecordedBravoTenths = ev.b };
            }
            if (destructionSnapshot == null) return null;
            return new DestructionInput { LostAlpha = destructionSnapshot.LostAlpha, LostBravo = destructionSnapshot.LostBravo, TeamIncome = TeamIncome(tick) };
        }
        catch (Exception e) { DestructionFail(e); return null; }
    }
    // After every scoring tick (and once at the start): keep this moment's losses for the next tick.
    static void TakeDestructionSnapshot()
    {
        if (destructionFailed || config.DestructionRate <= 0) return;
        try
        {
            if (ReadLosses() is not var (a, b, source)) return;
            destructionSnapshot = new DestructionInput { LostAlpha = a, LostBravo = b };
            if (!destructionSaid)
            {
                destructionSaid = true;
                Log("destruction_inputs", new { source, lostAlpha = a, lostBravo = b, teams = DestructionTeams()?.ToString(), botIncome, start = destructionStart > 0 ? destructionStart : DefaultStartPoints,
                    config.DestructionRate, config.DestructionWindowSeconds });
            }
        }
        catch (Exception e) { DestructionFail(e); }
    }
    static void NoteDestructionAward(Award award, View candidate)
    {
        if (!award.Window) return;
        Log("destruction_tick", new { award.Scheduled, award.TradeLead, award.TeamIncome, alpha = award.DestructionAlphaTenths, bravo = award.DestructionBravoTenths,
            totalAlpha = award.DestructionTotalAlphaTenths, totalBravo = award.DestructionTotalBravoTenths, award.Recorded, conquestAlpha = award.TotalAlpha, conquestBravo = award.TotalBravo });
        if (!award.Recorded && candidate.Service._networkRoomService?.IsReplay != true)
            try { MatchRecord.Destruction(award.Scheduled, award.DestructionAlphaTenths, award.DestructionBravoTenths); } catch { }
    }
    // HUD: next tick's destruction in tenths, from the same snapshot the tick will use.
    static (int alpha, int bravo) PendingDestruction(View candidate)
    {
        if (destructionFailed || ledger == null || zones == null) return (0, 0);
        try
        {
            var input = DestructionForTick(candidate);
            if (input?.RecordedAlphaTenths is int ra && input.RecordedBravoTenths is int rb) return (ra, rb);
            return ledger.PendingDestructionTenths(ledger.Forecast(zones), input);
        }
        catch (Exception e) { DestructionFail(e); return (0, 0); }
    }
    // HUD trade strip: (lead, tenths per tick, lead known). Lead > 0 = Alpha ahead. A replay with a match record has only the recorded awards.
    static (double lead, int tenths, bool known) TradeNow(View candidate)
    {
        if (destructionFailed || ledger == null || zones == null) return (0, 0, false);
        try
        {
            var input = DestructionForTick(candidate);
            if (input?.RecordedAlphaTenths is int ra && input.RecordedBravoTenths is int rb) return (ra - rb, Math.Max(ra, rb), false);
            var (lead, tenths) = ledger.TradeForecast(ledger.Forecast(zones), input);
            return (lead, tenths, true);
        }
        catch (Exception e) { DestructionFail(e); return (0, 0, false); }
    }
    static void DestructionFail(Exception e)
    {
        if (destructionFailed) return;
        destructionFailed = true;
        MelonLogger.Error("FREEDOM_ARROW_DESTRUCTION: " + e.Message + " (destruction score stays where it is for this session)");
    }
}

using MelonLoader;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppNetworkCommon.Enums;
using Il2CppBrokenArrow.Client.Ecs.Configs;

namespace FreedomArrow.Conquest;
// Starting points for uneven teams (Lateralus 11 Dec 2026, thread Lateralus UI: "when going into a 1v2, the income is double for the player with
// no team mate but I forgot to say the starting points also needs to be double (and triple in 1vs3, etc.)", "fix this for PvE and multiplayer
// games that start uneven from the lobby"). Same factor as the income (FlatEconomy.cs) and cards (DesertionCards.cs): larger side / own side,
// roster = every client and bot on Alpha / Bravo (Roster).
// - Native: ScenarioController.LoadTeamsAndPlayers (0x7CBED0, one caller: ScenarioController.Initialize) gives every PlayerInfo its start
//   value: GameConfig.DefaultPlayerMoney or the scenario/lobby option, written to Points (+0x40) and TotalMatchPoints (+0x54) (0x7CC3CD-0x7CC3D5).
// - FA: a postfix there records each player's start value and adds start x (factor - 1) to Points and TotalMatchPoints, once per player per
//   battle. If the lobby roster is not readable yet, the economy update (FlatEconomy.EconomyBefore) retries until it is; the amount is the
//   recorded start, so anything spent meanwhile does not matter.
// - Freedom Arrow maps only; the sizes and the points of a player who comes back: TeamSize.cs (28 Dec 2026).
// - Every PC does it for every player of the smaller side, as with the income. The server accepts the client's points (no server_money_set in the
//   16 Nov online test, ServerMoney.cs). A PC sends only its own player's points (SendClientPointsValidation), never a bot's: the host buys with the points on its own PC, and what a guest works out for a bot has no effect. Offline Skirmish has no network room, so it is not covered, as with income and cards.
// - "vs AI ChatGPT" maps: every bot of ChatGPT's side gets start x (StartNumbers.Start - 1) on top, on the host the server's number, else VsAiLobby.GptStart (1.5), once, on every PC (Osama 23 Dec 2026). At battle load, else at the first economy update or when the
//   commander takes its bots, whichever first knows the map and the players: before the opening is planned.
// - Player vs. AI lobbies: ApplyBotStart, the lobby's "Bot income" percent on the start of every bot (28 Dec 2026).
// - A smaller side of bots: the extra part grows with the team size too, start x factor x bonus, as the income does (Lateralus 31 Dec 2026 18:42; before, 1 bot against 3 got 5,250, now 6,750).
// Hook: one postfix, once per battle. Logs: install, each raised player, the first error (then off).
public sealed partial class Prototype
{
    static readonly Dictionary<IntPtr, float> unevenStart = new();
    static readonly HashSet<IntPtr> unevenStartDone = new();
    static IntPtr unevenStartSession;
    static bool unevenStartFailed, unevenStartPending;
    static void InitializeUnevenStart()
    {
        try
        {
            Patch(typeof(ScenarioController), "LoadTeamsAndPlayers", null, nameof(UnevenStartAfter));
            MelonLogger.Msg("FREEDOM_ARROW_UNEVEN_START installed: ScenarioController.LoadTeamsAndPlayers (postfix): starting points x larger side / own side");
        }
        catch (Exception e) { unevenStartFailed = true; MelonLogger.Error("FREEDOM_ARROW_UNEVEN_START_FAILED install: starting points not scaled. " + e.Message); }
    }
    public static void UnevenStartAfter(GameSessionContext __0)
    {
        if (unevenStartFailed || __0 == null) return;
        try
        {
            unevenStart.Clear(); unevenStartDone.Clear();
            unevenStartSession = __0.Pointer;
            foreach (var pair in __0._players) if (pair.Value != null) unevenStart[pair.Value.Pointer] = pair.Value.Points.Value;
            unevenStartPending = unevenStart.Count > 0;
            gptStartDone.Clear();
            if (GiveBackPoints(__0)) { unevenStartPending = false; gptStartDone.UnionWith(unevenStart.Keys); return; }   // TeamSize.cs: back in a match this PC was in
            ApplyUnevenStart(__0, "battle load"); ApplyGptStart(__0, "battle load");
        }
        catch (Exception e) { unevenStartFailed = true; MelonLogger.Error("FREEDOM_ARROW_UNEVEN_START: " + e.Message + " (off for this session)"); }
    }
    static readonly HashSet<IntPtr> gptStartDone = new();
    internal static float GptStartPaid = FreedomArrow.VsAiLobby.GptStart;   // what this match got; the general's estimate counts with it
    internal static void ApplyGptStart(GameSessionContext session, string why)
    {
        if (unevenStartFailed || session == null || session.Pointer != unevenStartSession) return;
        try
        {
            if (gptStartDone.Count > 0 || FreedomArrow.VsAiLobby.GptSide(session, Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name ?? "") is not TeamSide side) return;
            float factor = GptStartPaid = FreedomArrow.StartNumbers.Start;
            foreach (var pair in session._players)
            {
                var p = pair.Value; if (p == null || p.TeamSide != side || !p.IsBot || !unevenStart.TryGetValue(p.Pointer, out float start) || start <= 0f || !gptStartDone.Add(p.Pointer)) continue;
                float add = start * (factor - 1f) * TeamBonus(side.ToString()), before = p.Points.Value; p.Points = before + add; p.TotalMatchPoints += add;
                MelonLogger.Msg($"FREEDOM_ARROW_CHATGPT_START {why}: bot {p.UID} ({side}): start {start:0} x{factor:0.##}, points {before:0} -> {p.Points.Value:0}");
            }
        }
        catch (Exception e) { unevenStartFailed = true; MelonLogger.Error("FREEDOM_ARROW_CHATGPT_START: " + e.Message + " (off for this session)"); }
    }
    // "Bot income" of a Player vs. AI lobby (BotIncome.cs; Lateralus 28 Dec 2026, thread 1568104480459722894: "starting points should automatically be decided by the income % slider"): every bot of both teams gets start x (percent - 1) on
    // top, once, on every PC. When the commander takes its bots or at the first economy update, whichever comes first with the lobby's setting readable; not at battle load, where the room and the map may still be loading.
    internal static void ApplyBotStart(GameSessionContext session, string why)
    {
        if (unevenStartFailed || session == null || session.Pointer != unevenStartSession || gptStartDone.Count > 0) return;
        float factor = BotIncomeFactor(session); if (factor <= 1.001f) return;
        try
        {
            foreach (var pair in session._players)
            {
                var p = pair.Value; if (p == null || !p.IsBot || p.TeamSide is not (TeamSide.Alpha or TeamSide.Bravo) || !unevenStart.TryGetValue(p.Pointer, out float start) || start <= 0f || !gptStartDone.Add(p.Pointer)) continue;
                float add = start * (factor - 1f) * TeamBonus(p.TeamSide.ToString()), before = p.Points.Value; p.Points = before + add; p.TotalMatchPoints += add;
                MelonLogger.Msg($"FREEDOM_ARROW_BOT_START {why}: bot {p.UID} ({p.TeamSide}): start {start:0} x{factor:0.##}, points {before:0} -> {p.Points.Value:0}");
            }
        }
        catch (Exception e) { unevenStartFailed = true; MelonLogger.Error("FREEDOM_ARROW_BOT_START: " + e.Message + " (off for this session)"); }
    }
    // Also from FlatEconomy.EconomyBefore, every economy update while a player is still waiting for the roster.
    static void ApplyUnevenStart(GameSessionContext session, string why)
    {
        if (unevenStartFailed || !unevenStartPending || session == null || session.Pointer != unevenStartSession) return;
        try
        {
            var room = CurrentRoom(); if (room != null && RoomMap(room) != "" && !BonusMap(room)) { unevenStartPending = false; return; }   // Workshop missions keep their own balance (TeamSize.cs)
            foreach (var side in playingSides)
            {
                if (!Roster(room, side, out int own, out int enemy, out _, out _)) continue;   // roster not readable yet: try again later
                float factor = TeamSizeRule.Bonus(own, enemy);
                foreach (var pair in session._players)
                {
                    var p = pair.Value;
                    if (p == null || p.TeamSide != side || !unevenStart.TryGetValue(p.Pointer, out float start) || !unevenStartDone.Add(p.Pointer)) continue;
                    if (factor <= 1.001f || start <= 0f) continue;
                    float add = start * (factor - 1f), before = p.Points.Value;
                    p.Points = before + add;
                    p.TotalMatchPoints += add;
                    MelonLogger.Msg($"FREEDOM_ARROW_UNEVEN_START {why}: player {p.UID} ({side}{(p.IsBot ? ", bot" : "")}) own side {own}, other side {enemy}: start {start:0} x{factor:0.###}, points {before:0} -> {p.Points.Value:0}");
                }
            }
            unevenStartPending = unevenStartDone.Count < unevenStart.Count;
        }
        catch (Exception e) { unevenStartFailed = true; MelonLogger.Error("FREEDOM_ARROW_UNEVEN_START: " + e.Message + " (off for this session)"); }
    }
}

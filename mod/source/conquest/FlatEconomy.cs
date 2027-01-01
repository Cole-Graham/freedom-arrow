using System.Reflection;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Economy;
using Il2CppBrokenArrow.Client.Ecs.Utils;

namespace FreedomArrow.Conquest;
public sealed partial class Prototype
{
    static readonly EconomyWindow economyWindow = new();
    static readonly List<(PlayerInfo player, float rate)> economyRates = new();
    // economy audit (EconomyAudit.cs): each player's points before the native income tick and the K/D share of the rate set for it
    static readonly List<(PlayerInfo player, float before, float kdShare)> auditTick = new();
    static Func<bool> economyGuard, economyOnlineGuard, economyRuntime;
    static int economyThread;
    static int economyDepth;
    static IntPtr economySession;
    static bool economyFailed;
    static volatile bool economyConflict;
    static volatile bool economyForeignThread;
    static int economyLogBucket = -1;
    static string economyLastReason = "";
    static readonly Dictionary<Il2CppNetworkCommon.Enums.TeamSide, (float bonus, float leavers)> sideIncome = new();
    static readonly Il2CppNetworkCommon.Enums.TeamSide[] playingSides = { Il2CppNetworkCommon.Enums.TeamSide.Alpha, Il2CppNetworkCommon.Enums.TeamSide.Bravo };

    // 0.6 dev.3: FlatIncomeMod 0.9.16 has no income code (read from its decompiled source), so only the engine counts.
    static bool IsEconomyWriter(Assembly a) => a.GetName().Name is "FreedomArrow.Engine";
    static void EconomyAssemblyLoaded(object sender, AssemblyLoadEventArgs e)
    { if (IsEconomyWriter(e.LoadedAssembly)) economyConflict = true; }
    static void InitializeEconomy()
    {
        if (config.FixedIncomePerMinute == 0) return;
        economyConflict = AppDomain.CurrentDomain.GetAssemblies().Any(IsEconomyWriter);
        AppDomain.CurrentDomain.AssemblyLoad += EconomyAssemblyLoaded;
        BindEconomyGuards();
        Patch(typeof(PlayerEconomyService), "Update", nameof(EconomyBefore), nameof(EconomyAfter));
        Log("economy_registered", new { perMinute = config.FixedIncomePerMinute,
            perSimulationSecond = EconomyWindow.PerSecond(config.FixedIncomePerMinute),
            scope = "local setup battles and private scenario lobbies; online execution unverified" });
    }
    static void BindEconomyGuards()
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (economyGuard == null && a.GetName().Name == "BALocalSkirmish")
            {
                economyGuard = BindBool(a, "BALocalSkirmish.Core", "IsGuardedLocalBattle");
                economyOnlineGuard = BindBool(a, "BALocalSkirmish.Core", "IsOnlineScenarioBattle");
            }
            if (economyRuntime == null && a.GetName().Name == "FreedomArrow.Runtime")
                economyRuntime = BindBool(a, "FreedomArrow.Runtime", "IsApplied");
        }
    }
    static Func<bool> BindBool(Assembly a, string type, string name)
    {
        var p = a.GetType(type)?.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        return p?.PropertyType == typeof(bool) && p.GetMethod != null
            ? (Func<bool>)p.GetMethod.CreateDelegate(typeof(Func<bool>)) : null;
    }
    static EconomyState ReadEconomy() => new(PlayerEconomyService.UseIncomeCurve,
        PlayerEconomyService.CurrentGlobalUpkeepModifier, PlayerEconomyService.CurrentUpkeepFloor);
    static void WriteEconomy(EconomyState s)
    {
        PlayerEconomyService.UseIncomeCurve = s.Curve;
        PlayerEconomyService.CurrentGlobalUpkeepModifier = s.Upkeep;
        PlayerEconomyService.CurrentUpkeepFloor = s.Floor;
    }
    static IntPtr CurrentEconomySession()
    {
        var game = GameController.Instance;
        return game == null || game.GameSession == null ? IntPtr.Zero : game.GameSession.Pointer;
    }
    static void CloseEconomy(IntPtr current, string reason)
    {
        if (!economyWindow.Active && economyRates.Count == 0) { economyDepth = 0; return; }
        if (current != IntPtr.Zero && current != economySession)
        {
            economyWindow.Discard(); economyRates.Clear();
            economyDepth = 0;
            Log("economy_scope_discarded", new { reason, explanation = "new session owns native values" });
            return;
        }
        // Restore rates only while the original session is still current. Keep references local
        // to the update window; never write discarded player wrappers after a scene transition.
        // Restore global policy first. A failed player setter must not leave zero-upkeep
        // statics active while the native update is refused pending another cleanup attempt.
        economyWindow.End(WriteEconomy);
        if (current == economySession)
            foreach (var p in economyRates) if (p.player.PlayerIncome.Value != p.rate) p.player.PlayerIncome = p.rate;
        economyRates.Clear();
        economyDepth = 0;
    }
    static void EconomyFrame()
    {
        if (config.FixedIncomePerMinute == 0) return;
        economyThread = Environment.CurrentManagedThreadId;
        try
        {
            if (economyForeignThread)
                EconomyFault(new InvalidOperationException("Economy Update observed on another thread; override disabled"));
            if (economyWindow.Active || economyRates.Count != 0)
            {
                EconomyFault(new InvalidOperationException("Economy postfix did not close its scope; restoring before further overrides"));
                CloseEconomy(CurrentEconomySession(), "frame cleanup after skipped postfix");
            }
            if (economyGuard == null || economyRuntime == null) BindEconomyGuards();
        }
        catch (Exception e) { EconomyFault(e); }
    }
    static void EconomyFault(Exception e)
    {
        if (!economyFailed) Log("economy_failed", new { e.Message, scopePending = economyWindow.Active });
        economyFailed = true;
    }
    static bool EconomyAllowed(PlayerEconomyService service, out string reason)
    {
        reason = "";
        if (config.FixedIncomePerMinute == 0) reason = "disabled";
        else if (!initialized || economyFailed || !config.Enabled) reason = "plugin not ready"; // A scoring fault must not stop flat income.
        else if (economyThread == 0 || Environment.CurrentManagedThreadId != economyThread) reason = "not the observed Unity update thread";
        else if (economyConflict) reason = "another known economy writer is loaded";
        else if (economyRuntime?.Invoke() is not true) reason = "gameplay payload not applied";
        else if (service == null || service._session == null) reason = "no economy session";
        else if (service._netRoomService == null && economyGuard?.Invoke() is not true) reason = "Local Skirmish guard not initialized";
        else if (service._netRoomService != null && economyOnlineGuard?.Invoke() is not true) reason = "network session is not a private-rule scenario lobby";
        else if (service._netRoomService != null && !(service._netRoomService.NetUserRoomStateHandler?.IncomeMultiplayer > 0)) reason = "network income multiplier unavailable";
        else if (CurrentEconomySession() != service._session.Pointer) reason = "economy session is not the current game";
        return reason.Length == 0;
    }
    // A host who only watches (Virgil, NOTE190; fight 10347271, 28 Dec 2026, Osama: "I don't feel like one of hte AI is buying anymore"). The game multiplies every income on this PC by IncomeMultiplayer, which it works out for the local
    // player's own team: 0 until the battle runs, then players of that team / those of them who play. For a spectator that is no team that plays. In all 4 logged matches whose host sat with the spectators (26 to 28 Dec) the bots
    // got +0 a minute, with a seated host never. The bots' income is worked out on the host's PC, so there the factor is 1, as for a full team. Only while the battle runs, only for a host who is on neither side
    static bool watchingHostSaid;
    static void WatchingHost(PlayerEconomyService service)
    {
        var room = service?._netRoomService; var state = room?.State; var h = room?.NetUserRoomStateHandler;
        if (state == null || h == null || room.IsReplay || state.Status != Il2CppNetworkCommon.Enums.RoomStatus.InProcess || h.IncomeMultiplayer == 1f) return;
        int me = FreedomArrow.RankedMenu.MyClientId(); if (me <= 0 || state.HostId != me) return;
        var team = GameController.Instance?.GameSession?.CurrentPlayer?.TeamSide; if (team is null or Il2CppNetworkCommon.Enums.TeamSide.Alpha or Il2CppNetworkCommon.Enums.TeamSide.Bravo) return;
        float was = h.IncomeMultiplayer; h.IncomeMultiplayer = 1f;
        if (!watchingHostSaid) { watchingHostSaid = true; MelonLoader.MelonLogger.Msg($"FREEDOM_ARROW_ECONOMY this PC hosts the match and watches as {team}: income factor {was} -> 1, so that the bots are paid"); }
    }
    static IntPtr gptSaid, testSaid; static float gptIncomeSaid;
    static int inactiveSaid;
    public static bool EconomyBefore(PlayerEconomyService __instance, out bool __state)
    {
        __state = false;
        if (economyThread == 0) return true;
        if (Environment.CurrentManagedThreadId != economyThread)
        {
            economyForeignThread = true; // Report on the Unity thread; no worker-side log/native writes.
            return System.Threading.Volatile.Read(ref economyDepth) == 0;
        }
        try
        {
            // A nested call must not close its caller's scope. OnUpdate owns cleanup if a
            // postfix was skipped; refuse this call until that same-thread cleanup runs.
            if (economyDepth != 0) { EconomyFault(new InvalidOperationException("Nested or unfinished economy update")); return false; }
            WatchingHost(__instance);
            if (!EconomyAllowed(__instance, out string reason))
            {
                if (reason != economyLastReason && inactiveSaid++ < 12) MelonLoader.MelonLogger.Msg("FREEDOM_ARROW_ECONOMY flat income off: " + reason);   // in the uploaded log too
                if (reason != economyLastReason) { Log("economy_inactive", new { reason }); economyLastReason = reason; }
                return true; // Native economy remains responsible when this override is inactive.
            }
            economyLastReason = ""; // A later loss of the same guard must produce a fresh log.
            economySession = __instance._session.Pointer;
            economyRates.Clear();
            int humans = 0, bots = 0;
            foreach (var pair in __instance._session._players)
            {
                var player = pair.Value; // Same dictionary and entries as native Update; no filter.
                economyRates.Add((player, player.PlayerIncome.Value));
                if (player.IsBot) bots++; else humans++;
            }
            economyDepth = 1;
            economyWindow.Begin(ReadEconomy, WriteEconomy);
            float rate = EconomyWindow.PerSecond(config.FixedIncomePerMinute);
            // Native online income is PlayerIncome x IncomeMultiplayer (PlayerEconomyService.Update 0x77CD90, mulss at 0x77D0A0). The game works that multiplier out from the local player's team and
            // applies it to every player of this PC, the host's enemy bots too: with a teammate gone the humans had 300 a minute and DeepSeek's bots 450 instead of 300 (fight 10337735, 28 Dec 2026).
            // So on Freedom Arrow maps the whole rate is divided by it, and our own numbers count (TeamSize.cs; Lateralus 28 Dec 2026): x larger side / own side, x who joined / who is here for the side
            // that lost somebody. Every other map keeps the game's own split. The K/D bonus gets the same two factors (KdScale). See docs/engine/desertion.md.
            float divide = __instance._netRoomService != null ? __instance._netRoomService.NetUserRoomStateHandler.IncomeMultiplayer : 1f;
            var kdBonus = KdBonuses(__instance);   // KdIncome.cs (Lateralus 10 Dec): team K/D below 1.0 adds up to +30/min
            var netRoom = __instance._netRoomService; bool ours = netRoom != null && BonusMap(netRoom);
            foreach (var side in playingSides) sideIncome[side] = ours ? IncomeFactors(netRoom, side) : (1f, 1f);
            ApplyGptStart(__instance._session, "economy update"); ApplyBotStart(__instance._session, "economy update"); ApplyUnevenStart(__instance._session, "economy update");   // UnevenStart.cs: starting points, once per player
            SaveMatch(__instance._session, netRoom);
            // "vs AI ChatGPT" maps (Osama 23 Dec 2026: "we should give it 1.5x income"): the side without players; same rule on every PC
            var gpt = FreedomArrow.VsAiLobby.GptSide(__instance._session, Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name ?? "");
            // the server can set the factor on the PC that asks the general (Osama 28 Dec 2026; AiTune.cs income_factor). A line at the first update of a match and each time it changes
            float gptIncome = gpt == null ? 1f : FreedomArrow.Commander.GptIncome(__instance._session.Pointer);
            if (gpt != null && (__instance._session.Pointer != gptSaid || gptIncome != gptIncomeSaid))
            {
                string was = __instance._session.Pointer == gptSaid ? FormattableString.Invariant($"{gptIncomeSaid} -> ") : ""; gptSaid = __instance._session.Pointer; gptIncomeSaid = gptIncome;
                MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_ECONOMY income of the general's side ({gpt}): x {was}{gptIncome}, {config.FixedIncomePerMinute * gptIncome:0} a minute for each bot, K/D income not counted"));
                Log("economy_chatgpt", new { side = gpt.ToString(), factor = gptIncome, flatPerMinute = config.FixedIncomePerMinute });
            }
            if (gpt != null && ledger != null && FreedomArrow.Commander.Pays(__instance._session.Pointer)) PaidAdd(gptIncome, ledger.Elapsed);   // PaidIncome.cs: for the destruction score
            float botIncomeNow = BotIncomeFactor(__instance._session);   // the lobby's "Bot income" (BotIncome.cs): bots on both teams, never a player
            foreach (var entry in economyRates)
            {
                var f = sideIncome.TryGetValue(entry.player.TeamSide, out var u) ? u : (bonus: 1f, leavers: 1f); float side = gpt == entry.player.TeamSide ? gptIncome : entry.player.IsBot ? TeamIncomeRule.WithLeavers(botIncomeNow, f.leavers) : 1f;
                // an offline test match of the LLM general against a richer enemy (CommanderGeneral.cs TestIncome); never online
                float test = __instance._netRoomService == null ? FreedomArrow.Commander.TestIncome(entry.player.TeamSide, entry.player.IsBot) : 1f; side *= test;
                if (test != 1f && __instance._session.Pointer != testSaid) { testSaid = __instance._session.Pointer; Log("economy_test_income", new { side = entry.player.TeamSide.ToString(), factor = test, flatPerMinute = config.FixedIncomePerMinute * test }); }
                float r = TeamSizeRule.Rate(rate * side, f.bonus, f.leavers, ours ? divide : 1f); if (kdBonus.TryGetValue(entry.player.TeamSide, out var bonus)) r += Math.Max(0f, bonus) * KdScale(entry.player.TeamSide) / 60f / divide;
                if (entry.player.PlayerIncome.Value != r) entry.player.PlayerIncome = r;
                float kdPart = kdBonus.TryGetValue(entry.player.TeamSide, out var kb) ? Math.Max(0f, kb) * KdScale(entry.player.TeamSide) / 60f / divide : 0f;
                auditTick.Add((entry.player, entry.player.Points.Value, r > 0f ? kdPart / r : 0f));
            }
            int bucket = (int)UnityEngine.Time.unscaledTime / 10;
            if (bucket != economyLogBucket)
            {
                economyLogBucket = bucket;
                Log("economy_scope_prepared", new { perMinute = config.FixedIncomePerMinute,
                    perSecond = rate, humans, bots, originalRates = economyRates.Select(p => new { uid = p.player.UID, perSecond = p.rate }).ToArray(),
                    note = "scenario income bonuses are overridden within this call; this is not a credit measurement" });
            }
            __state = true;
            return true;
        }
        catch (Exception e)
        {
            EconomyFault(e);
            try { CloseEconomy(CurrentEconomySession(), "prefix rollback"); } catch (Exception restore) { EconomyFault(restore); }
            return !economyWindow.Active && economyRates.Count == 0;
        }
    }
    // The game credits income when its one-second timer fires (_updateTimer): then the time it holds goes down. Sold planes pay in the same moment (PlaneSale.IncomeTimer)
    static bool incomeTimerFailed;
    static readonly FreedomArrow.RefundClock incomeClock = new(); static readonly CutTime cutTime = new(); static IntPtr cutSession; static float cutSaidAt, cutSeconds, cutPoints; static bool lostFailed;
    // the income timer after this update; NaN = not known
    static float IncomeTimer(PlayerEconomyService service)
    {
        if (incomeTimerFailed || Environment.CurrentManagedThreadId != economyThread) return float.NaN;
        try { return service._updateTimer.CurrentTick; }
        catch (Exception e) { incomeTimerFailed = true; MelonLoader.MelonLogger.Warning("FREEDOM_ARROW_ECONOMY income timer not readable, sold planes pay on their own: " + e.Message); return float.NaN; }
    }
    // Seconds this PC has lost since the last income tick, in the update that pays (CutTime); 0 in every other. Not in a replay, nothing while the battle is paused
    static float LostSeconds(PlayerEconomyService service, bool tick)
    {
        var session = service._session; if (session.Pointer != cutSession) { cutSession = session.Pointer; cutTime.Take(); cutSeconds = cutPoints = 0f; }
        if (service._netRoomService?.IsReplay == true) return 0f;
        float game = UnityEngine.Time.deltaTime;
        if (game >= UnityEngine.Time.maximumDeltaTime - 0.0005f) cutTime.Frame(UnityEngine.Time.unscaledDeltaTime, game, session.TimeScale);   // only a frame the game has cut: small differences of the two clocks on a fast PC must not add up
        return tick ? cutTime.Take() : 0f;
    }
    // once a minute, when a second or more was lost
    static void SayLost()
    {
        float now = UnityEngine.Time.unscaledTime; if (cutSeconds < 1f || now < cutSaidAt + 60f) return; cutSaidAt = now;
        MelonLoader.MelonLogger.Msg(FormattableString.Invariant($"FREEDOM_ARROW_ECONOMY this PC ran under 10 frames a second and lost {cutSeconds:0.0} s of game time: the player got {cutPoints:0} points for it, bots nothing")); cutSeconds = cutPoints = 0f;
    }
    public static void EconomyAfter(PlayerEconomyService __instance, bool __state)
    {
        float timer = IncomeTimer(__instance); bool tick = !float.IsNaN(timer) && incomeClock.Ticked(timer);
        try
        {
            float lost = __state && !lostFailed ? LostSeconds(__instance, tick) : 0f;
            if (__state) foreach (var (p, before, kd) in auditTick)
            {
                float got = p.Points.Value - before;
                // the income of this second once more for each lost second
                if (lost > 0f && got > 0f && !p.IsBot) { float add = got * lost; p.Points = p.Points.Value + add; p.TotalMatchPoints += add; got += add; if (p.Pointer == __instance._session.CurrentPlayer?.Pointer) cutPoints += add; }
                FreedomArrow.EconomyAudit.Income(p, got, kd);
            }
            if (lost > 0f) { FreedomArrow.PlaneSale.LostSeconds(lost); cutSeconds += lost; }
            SayLost();
        }
        catch (Exception e) { if (!lostFailed) { lostFailed = true; MelonLoader.MelonLogger.Warning("FREEDOM_ARROW_ECONOMY lost time of a slow PC is not paid in this session: " + e.Message); } }
        finally { if (__state) auditTick.Clear(); }
        if (!float.IsNaN(timer)) FreedomArrow.PlaneSale.IncomeTimer(timer);
        if (!__state) return;
        if (!economyWindow.Active && economyRates.Count == 0) return;
        try { CloseEconomy(__instance?._session?.Pointer ?? IntPtr.Zero, "normal postfix"); }
        catch (Exception e) { EconomyFault(e); }
    }
    public void OnDeinitializeMelon()
    {
        try { if (economyWindow.Active || economyRates.Count != 0) CloseEconomy(CurrentEconomySession(), "plugin unload"); }
        catch (Exception e) { EconomyFault(e); }
        AppDomain.CurrentDomain.AssemblyLoad -= EconomyAssemblyLoaded;
    }
}

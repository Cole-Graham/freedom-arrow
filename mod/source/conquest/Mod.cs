using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.GameMode;
using Il2CppBrokenArrow.Client.Ecs.UI.HUD.GameModes.WarGoals;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.MissionResolver;
using Il2CppNetworkCommon.Enums;
using Il2CppNetworkCommon.Messages.GameModes;
using NativeScores = Il2CppSystem.Collections.Generic.Dictionary<Il2CppNetworkCommon.Enums.TeamSide, int>;
using NativeZones = Il2CppSystem.Collections.Generic.List<Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript>;
using NativeOwners = Il2CppSystem.Collections.Generic.Dictionary<Il2CppNetworkCommon.Enums.TeamSide, Il2CppSystem.Collections.Generic.HashSet<int>>;

namespace FreedomArrow.Conquest;

// Batch (Lateralus, 8 November 2026): this code is now inside FreedomArrow.Runtime.dll, not its own DLL. Runtime is the only
// MelonLoader mod and passes it the MelonLoader events. It keeps its own Harmony ID and log name, so UnpatchSelf after a
// conquest failure removes only conquest hooks, never the data hooks.
public sealed partial class Prototype
{
    public const string HarmonyId = "freedomarrow.conquestbatch";
    public readonly HarmonyLib.Harmony HarmonyInstance = new(HarmonyId);
    public readonly MelonLogger.Instance LoggerInstance = new("Freedom Arrow Conquest");
    public MelonInfoAttribute Info { get; }
    public Prototype(MelonInfoAttribute info) => Info = info;
    static readonly string Root = Path.Combine(MelonEnvironment.GameRootDirectory, "UserData", "FAConquestPrototype");
    static readonly string ConfigFile = Path.Combine(Root, "settings.json");
    static readonly string WeightOverridesFile = Path.Combine(Root, "weights-overrides.json");
    static Settings config = new();
    // FA zone point value (settings MapZoneWeights) for the FA Commander's zone choice (Lateralus 17 Dec: "take into account our zone values")
    public static int ZoneWeight(string map, int uid) => config.Weight(map, uid);
    static Prototype instance;
    static PropertyInfo localGuard, onlineGuard;
    static View view;
    static Ledger ledger;
    static List<Zone> zones = new();
    static bool ready, faulted, initialized;
    static string status = "Waiting for verified offline Local Skirmish";
    static string logPath = "";
    static int sequence;
    static long match;
    static double lastTelemetry = -10;

    // Public hooks prevent private generated-wrapper access problems when Harmony emits a trampoline.
    public void OnInitializeMelon()
    {
        instance = this;
        Directory.CreateDirectory(Root);
        logPath = Path.Combine(Root, $"events-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}.jsonl");
        try
        {
            config = JsonSerializer.Deserialize<Settings>(File.ReadAllText(ConfigFile), Settings.Json) ?? throw new InvalidDataException("Missing settings");
            config.Validate();
            VerifyInputs();
            if(File.Exists(WeightOverridesFile))
            {
                var overrides=JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,int>>>(File.ReadAllText(WeightOverridesFile),Settings.Json)
                    ??throw new InvalidDataException("Invalid saved weight overrides");
                foreach(var map in overrides)config.MapZoneWeights[map.Key]=map.Value;
                config.Validate();
                Log("saved_weights_loaded",overrides);
            }
            if (!config.Enabled) { status = "Disabled in settings.json"; Log("disabled", new { }); return; }
            // Do not compete with the other task's scoring/economy experiment or ActualArrow hooks.
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                // 0.6 dev.3: FlatIncomeMod 0.9.16 ships with FA. It has no income or scoring code, so it no longer blocks.
                if(a.GetName().Name=="FreedomArrow.Engine" && a.GetType("FreedomArrow.Engine")?.GetProperty("UsesConquestBatch")?.GetValue(null) is not true)
                    throw new InvalidOperationException("Engine has not delegated its mode/timer/phase hooks to ConquestBatch");
            }
            Patch(typeof(GameModeService), "SetWarGoalsMode", nameof(SetWar), null);
            Patch(typeof(GameModeService), "SetConquestGameMode", nameof(SetConquest), null);
            Patch(typeof(WarGoalsMode), "OnTimerTick", nameof(WarTimerBefore), nameof(WarTimerAfter));
            Patch(typeof(ConquestMode), "OnTimerTick", nameof(ConquestTimerBefore), nameof(ConquestTimerAfter));
            Patch(typeof(WarGoalsMode), "CalculateEndPhase", nameof(PhaseBefore), nameof(WarPhaseAfter));
            Patch(typeof(ConquestMode), "CalculateEndPhase", nameof(PhaseBefore), nameof(ConquestPhaseAfter));
            Patch(typeof(WarGoalsMode), "GetWinner", nameof(WarWinner), nameof(WarWinnerAfter));
            Patch(typeof(ConquestMode), "GetWinner", nameof(ConquestWinner), nameof(ConquestWinnerAfter));
            Patch(typeof(GameModeService), "OnWinnerFound", nameof(WinnerFoundBefore), null);
            Patch(typeof(GameModeService), "OfflineTick", nameof(OfflineTickBefore), null);
            Patch(typeof(GameModeService), "StopGameMode", null, nameof(Stopped));
            Patch(typeof(Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService), "OnServerEndGameMessage", nameof(ServerEndGame), null);
            Patch(typeof(Il2CppBrokenArrow.MissionEditor.Systems.ObjectiveZoneSystem), "UpdateZones", nameof(FixtureZonesBefore), null);
            InstallOvalCapture();
            Patch(typeof(WarGoalsPanel), "Update", null, nameof(UpdateNativeUi));
            Patch(typeof(WarGoalsPanel), "SetPhase", null, nameof(UpdateNativeUi));
            Patch(typeof(WarGoalsPanel), "SetEndPhaseMessage", null, nameof(UpdateNativeUi));
            // Lateralus 16 Nov 2026: zone values showed on the loading screen after "Return to main menu". Hide them as soon as a leave is confirmed.
            // The confirm callbacks of the leave popups (a cancelled popup never calls them).
            foreach(var leave in new[]{"ReturnToHangar","LeaveMatch","Quit"})
                try{Patch(typeof(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.EscapeMenu),leave,nameof(LeavingMatch),null);}
                catch(Exception e){MelonLogger.Warning($"FREEDOM_ARROW_LEAVE_HOOK_MISSING: {leave}: "+e.Message);}
            try{InstallResultLevel();}catch(Exception e){MelonLogger.Error("FREEDOM_ARROW_RESULT_LEVEL_FAILED: not installed. "+e.Message);}
            InitializeEconomy();
            InitializeKdIncome();
            InitializeUnevenStart();   // Lateralus 11 Dec 2026: starting points x larger side / own side
            InitializeDesertionCards();   // Lateralus 10 Dec 2026: more cards when a teammate abandons
            try { InstallCombatHooks(); }
            catch (Exception e) { StopCombat(e); }
            try { InstallFireStats(); }
            catch (Exception e) { fireOff = true; LoggerInstance.Error("FREEDOM_ARROW_FIRE_STATS_FAILED: " + e.Message); }
            try { InstallSquadReload(); }
            catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_SQUAD_RELOAD_FAILED: " + e.Message); }
            try { InstallShotLog(); }
            catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_SHOT_LOG_FAILED: " + e.Message); }
            try { InstallVersionLabel(); } catch (Exception e) { MelonLogger.Error("FREEDOM_ARROW_VERSION_LABEL_FAILED: " + e.Message); }
            try { InstallCardRounding(); }
            catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_CARD_ROF_FAILED: " + e.Message); }
            try { InstallCardLauncherRof(); }
            catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_CARD_LAUNCHER_ROF_FAILED: " + e.Message); }
            try { InstallCameraZoomLock(); }
            catch (Exception e) { LoggerInstance.Error("FREEDOM_ARROW_CAMERA_ZOOM_LOCK_FAILED: " + e.Message); }
            try { InstallPilotRescue(); }
            catch (Exception e) { pilotOff = true; LoggerInstance.Error("FREEDOM_ARROW_PILOT_RESCUE_FAILED: " + e.Message); }
            try { InstallSupplyStart(); }
            catch (Exception e) { supplyStartOff = true; LoggerInstance.Error("FREEDOM_ARROW_SUPPLY_START_FAILED: UnitEcsBuilder.InitializeAbilities / NetworkUnitSpawner.AddResupplyAbility disabled. " + e.Message); }
            InstallPilotTargets();
            try { InstallPilotKd(); }
            catch (Exception e) { pilotKdOff = true; LoggerInstance.Error("FREEDOM_ARROW_PILOT_KD_FAILED: " + e.Message); }
            try { InstallOverpressureBlend(); }
            catch (Exception e) { opBlendOff = true; LoggerInstance.Error("FREEDOM_ARROW_OVERPRESSURE_BLEND_FAILED: " + e.Message); }
            try { InstallLaserArmour(); }
            catch (Exception e) { laserArmourOff = true; LoggerInstance.Error("FREEDOM_ARROW_LASER_ARMOUR_FAILED: " + e.Message); }
            try { InstallHarmSeeker(); }
            catch (Exception e) { harmOff = true; LoggerInstance.Error("FREEDOM_ARROW_HARM_FAILED: " + e.Message); }
            try { InstallAlertVolume(); }
            catch (Exception e) { alertOff = true; LoggerInstance.Error("FREEDOM_ARROW_ALERT_VOLUME_FAILED: " + e.Message); }
            ready = true; initialized = true;
            Log("initialized", new { config, implementation = "native mode retained; custom VP ledger; native final result" });
            LoggerInstance.Msg("Conquest prototype ready; scoring requires the pinned Local Skirmish guard and an offline game-mode service.");
        }
        catch (Exception e)
        {
            HarmonyInstance.UnpatchSelf();
            Fail(e);
        }
    }
    static void Patch(Type type, string name, string before, string after)
    {
        var method = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
        instance!.HarmonyInstance.Patch(method,
            prefix: before == null ? null : new HarmonyMethod(typeof(Prototype), before),
            postfix: after == null ? null : new HarmonyMethod(typeof(Prototype), after));
        Log("hook_registered", new { type = type.FullName, name });
    }
    static readonly List<string> interopMismatch = new();
    static void VerifyInputs()
    {
        var pins = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Root, "compatibility.json")))!;
        foreach (var pin in pins)
        {
            string path = Path.Combine(MelonEnvironment.GameRootDirectory, pin.Key.Replace('/', Path.DirectorySeparatorChar));
            // Both standard and extracted-game layouts are supported, without guessing a different DLL.
            if (pin.Key == "GameAssembly.dll" && !File.Exists(path)) path = Path.Combine(MelonEnvironment.GameRootDirectory, "BrokenArrow_Data", pin.Key);
            // 18 Dec 2026 (Lateralus "go", thread 1583499670162907299): since BA 1.5.0 the interop that MelonLoader generates on a player's PC
            // differs from ours in about 30% of sessions (same ML 0.7.3; one player passed, then failed after a regeneration). A mismatch here
            // turned off every hook below for the session. GameAssembly.dll stays a hard pin; generated interop is now logged, not fatal.
            if (pin.Value.StartsWith(BuildFingerprint.Prefix, StringComparison.Ordinal))
            {
                string got = BuildFingerprint.Compute(File.ReadAllBytes(path), true);
                if (got != pin.Value.Substring(BuildFingerprint.Prefix.Length))
                {
                    interopMismatch.Add(pin.Key);
                    MelonLogger.Warning($"FREEDOM_ARROW_INTEROP_FINGERPRINT {pin.Key}: computed {got}, pinned {pin.Value.Substring(BuildFingerprint.Prefix.Length)}; GameAssembly.dll matches, so the prototype continues");
                }
                continue;
            }
            BuildFingerprint.Verify(pin.Key, File.ReadAllBytes(path), pin.Value);
        }
        Log("compatibility_verified", new { pins, interopMismatch });
    }
    // why Guarded is false, for the replay diagnostics (Lateralus 3 Dec 2026 20:4x: "build dev.8 with all necessary logging so I can debug the
    // replays properly"): every input of the guard in one string
    internal static string GuardDetail(GameModeService service)
    {
        string g="?";
        try{Guarded(service);var guard=service==null?null:service._isOnline?onlineGuard:localGuard;g=guard==null?"missing":guard.GetValue(null)?.ToString()??"null";}catch(Exception e){g="error "+e.Message;}
        bool net=false,scen=false;try{net=Il2CppBrokenArrow.ScriptEngine.Network.NetworkScenarioStorage.IsNetwork;scen=Il2CppBrokenArrow.ScriptEngine.Network.NetworkScenarioStorage.ScenarioMode;}catch{}
        return $"ready {ready}, faulted {faulted}, enabled {config?.Enabled}, runtime applied {FreedomArrow.Runtime.IsApplied}, service {(service!=null)}, online {service?._isOnline}, "+
            $"{(service?._isOnline==true?"online":"local")} guard {g}, NetworkScenarioStorage.IsNetwork {net}, ScenarioMode {scen}";
    }
    static bool Guarded(GameModeService service)
    {
        if (!ready || faulted || !config.Enabled || service == null) return false;
        // 0.9.0-dev.13 (perf probe, Osama 15 Nov "optimize our game"): this ran several times a frame and searched every loaded
        // assembly by name (one AssemblyName object each) to find this same DLL. The conquest code is built into the runtime DLL.
        if(!FreedomArrow.Runtime.IsApplied)return false;
        if (localGuard == null)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BALocalSkirmish")?.GetType("BALocalSkirmish.Core");
            localGuard = type?.GetProperty("IsGuardedLocalBattle", BindingFlags.Public | BindingFlags.Static);
            onlineGuard = type?.GetProperty("IsOnlineScenarioBattle", BindingFlags.Public | BindingFlags.Static);
        }
        var guard = service._isOnline ? onlineGuard : localGuard;
        return guard?.PropertyType == typeof(bool) && guard.GetValue(null) is true;
    }
    public static void SetWar(GameModeService __instance, WarGoalsModeData data)
    {
        BeginModeLifetime();
        try
        {
            if (!Guarded(__instance)) { MelonLogger.Msg("FREEDOM_ARROW_MODE_SKIPPED WarGoalsMode: "+GuardDetail(__instance)); return; }
            if(config.PhasePolicy == "continuous") throw new InvalidOperationException("Continuous phase policy was audited only for ConquestMode");
            Reset("new WarGoalsMode");
            if(config.TestDurationSeconds>0)data.TimeLimitSec=config.TestDurationSeconds;
            data.VictoryPointsDestructionCompensation = 0; data.VictoryPointsConquestCompensation = 0;
            data.VictoryPointsFlatCompensation = false;
            Log("mode_configuration", new { mode = "WarGoalsMode", duration = data.TimeLimitSec });
        }
        catch (Exception e) { Fail(e); }
    }
    public static void SetConquest(GameModeService __instance, ConquestModeData data)
    {
        BeginModeLifetime();
        try
        {
            if (!Guarded(__instance)) { MelonLogger.Msg("FREEDOM_ARROW_MODE_SKIPPED ConquestMode: "+GuardDetail(__instance)); return; }
            Reset("new ConquestMode");
            if(config.TestDurationSeconds>0)data.TimeLimitInSec=config.TestDurationSeconds;
            data.IsDestructionEnabled = false; data.IsCompensationEnabled = false; data.CompensationDestruction = 0;
            // False starts a countdown on full capture. Match the unreachable native lead in maps/scenarios/common.py.
            data.DeathByScore = true;
            data.SuddenDeathScore = 1_000_000;
            Log("mode_configuration", new { mode = "ConquestMode", duration = data.TimeLimitInSec,
                config.PhasePolicy,config.Ending,config.ScoreLimit,data.DeathByScore,data.SuddenDeathScore,data.IsDestructionEnabled,data.IsCompensationEnabled });
        }
        catch (Exception e) { Fail(e); }
    }
    static string mapByZonesLogged;
    static string MapName(View candidate)
    {
        string native=ScenariosService.ActiveScenario?.Name;
        if(native==null&&!candidate.Service._isOnline)throw new InvalidOperationException("No active local scenario");
        var ids=candidate.ZoneIds();
        string map=config.ResolveMap(native??Settings.OnlineUnknownMap,ids);
        // Lateralus 23 Nov 2026 ("queue 2"): the game gave no scenario name online, so the map was looked up by its zone IDs. Written once
        // per result to MelonLoader's log (uploaded with the player logs) so we can see whether this ever happens and on which map.
        string line=native!=null?null:"zones "+string.Join(",",ids.OrderBy(i=>i))+" -> "+(map==Settings.OnlineUnknownMap?"not identified: default zone values":map);
        if(line!=null&&line!=mapByZonesLogged){mapByZonesLogged=line;MelonLogger.Warning("FREEDOM_ARROW_MAP_BY_ZONES: no scenario name online; "+line);}
        return map;
    }
    static bool Prepare(View candidate)
    {
        if(dispatching||candidate.Pointer==retiredModePointer||candidate.Pointer==endingModePointer)return false;
        if (!Guarded(candidate.Service) || !candidate.Service._gameModeIsActive) return false;
        if(candidate.Conquest==null&&(config.PhasePolicy=="continuous"||config.Ending=="score_or_time"))
            throw new InvalidOperationException("Continuous and score-limit adapters require audited ConquestMode");
        var current = candidate.Service.CurrentGameMode;
        if (current == null || current.Pointer != candidate.Pointer) return false;
        if (candidate.Service.Timers.TryGetValue(TimerType.DeploymentPhase, out float deployment) && deployment > 0) return false;
        if (view == null || view.Pointer != candidate.Pointer)
        {
            DiscardModeFixture("new ledger");EndDestructionTest("new match");pendingEnding=null;terminalStarted=false;ledgerEpoch++;
            fixtureUsedThisMatch=false;nativePhaseCalls=0;continuousTimerCalls=0;lastModeSample=-1;lastTelemetry=-10;lastUiSecond=-1;
            uiEnabled=false;RestoreNativeUi();uiFault=false;
            var activeName = MapName(candidate);
            view = candidate;
            modeServicePointer=candidate.Service.Pointer;
            // Online FA maps start conquest with the deployment pause and add the deployment to the time limit (scenarios/common.py
            // deployment_in_time_limit; Lateralus 16 Nov 2026 "the match-clock DOES run during deployment"). The ledger and the shown
            // clock leave it out: they start at 0 when deployment ends.
            deployInClock=candidate.Service._isOnline&&config.OnlineDeploySeconds>0&&candidate.Duration>config.OnlineDeploySeconds?config.OnlineDeploySeconds:0;
            ledger = new Ledger(config, activeName, candidate.Duration-deployInClock);
            Log("deployment_in_clock",new{native=candidate.Duration,ledger=ledger.Duration,deployInClock});
            resumeGap=-1;fightId=0;TryResume(candidate,activeName);
            if(config.PhasePolicy == "continuous")uiEnabled=true;
            StartSetup(candidate);
            clockOffset=-1;
            Log("match_started", new { mode = candidate.Name, map = activeName, online = candidate.Service._isOnline, duration = candidate.Duration, config });
            Log("zone_weights",new{map=activeName,zones=candidate.ReadZones().Select(z=>new{id=z.Uid,weight=config.Weight(activeName,z.Uid)})});
            try{Log("zone_geometry",candidate.Geometry());}catch(Exception e){Log("zone_geometry_unavailable",new{message=e.Message});}
        }
        return true;
    }
    static double deployInClock;
    // Reconnect score (Lateralus 28 Nov 2026 13:1x/15:1x, options 1 + 4): every online FA match saves its score to resume-score.json at each
    // scoring tick, keyed by the server's FightId (the same on every PC), map and length. A PC that comes back to the same match (network
    // drop or game restart) continues from that score; the ticks it was away count as missed. resumeGap = those ticks (-1: nothing resumed).
    static readonly string ResumeFile=Path.Combine(Root,"resume-score.json");
    static long fightId;static int resumeGap=-1;static bool resumePending;
    static void TryResume(View candidate,string map)
    {
        try
        {
            if(!candidate.Service._isOnline)return;
            // Lateralus 2 Dec 2026 (0.9.10-dev.5 replay of fight 10018375): a replay has the same fight id as the live match, so it resumed the
            // live score file (0:14 at 330 s) at its start and the ledger stopped ("Clock moved backwards"). Replays neither resume nor save.
            if(candidate.Service._networkRoomService?.IsReplay==true)return;
            fightId=candidate.Service._networkRoomService?.State?.FightId??0;
            if(fightId==0||!File.Exists(ResumeFile))return;
            var s=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(ResumeFile));
            if(s.GetProperty("fight").GetInt64()!=fightId||s.GetProperty("map").GetString()!=map||Math.Abs(s.GetProperty("duration").GetDouble()-ledger!.Duration)>0.01)return;
            string was=s.TryGetProperty("version",out var wv)?wv.GetString()??"":"",isNow=FreedomArrow.Runtime.DiagnosticPackageVersion;
            if(was.Length>0&&was!=isNow){updatedFrom=was;updatedUntil=Time.unscaledTime+30f;MelonLogger.Warning($"FREEDOM_ARROW_REJOIN: fight {fightId} was played with {was}, this game has {isNow}: unit data can differ from the other players'");}
            int Tenths(string name)=>s.TryGetProperty(name,out var v)?v.GetInt32():0;
            ledger!.Resume(s.GetProperty("alpha").GetInt32(),s.GetProperty("bravo").GetInt32(),s.GetProperty("nextTick").GetDouble(),s.GetProperty("elapsed").GetDouble(),
                Tenths("destructionAlpha"),Tenths("destructionBravo"));
            resumePending=true;
            Log("score_resumed",new{fightId,map,ledger.Alpha,ledger.Bravo,ledger.DestructionAlphaTenths,ledger.DestructionBravoTenths,ledger.Elapsed,ledger.NextTick});
            MelonLogger.Msg($"FREEDOM_ARROW_REJOIN: score resumed for fight {fightId}: {ledger.Alpha}:{ledger.Bravo} at {ledger.Elapsed:0} s");
        }
        catch(Exception e){MelonLogger.Warning("FREEDOM_ARROW_REJOIN: saved score not used: "+e.Message);}
    }
    static void SaveResume()
    {
        if(fightId==0||ledger==null)return;
        try
        {
            string tmp=ResumeFile+".tmp";
            File.WriteAllText(tmp,JsonSerializer.Serialize(new{fight=fightId,version=FreedomArrow.Runtime.DiagnosticPackageVersion,map=ledger.Map,duration=ledger.Duration,alpha=ledger.Alpha,bravo=ledger.Bravo,nextTick=ledger.NextTick,elapsed=ledger.Elapsed,destructionAlpha=ledger.DestructionAlphaTenths,destructionBravo=ledger.DestructionBravoTenths,utc=DateTime.UtcNow}));
            File.Move(tmp,ResumeFile,true);
        }
        catch(Exception e){fightId=0;MelonLogger.Warning("FREEDOM_ARROW_REJOIN: score not saved, saving off for this match: "+e.Message);}
    }
    // The shown score lacks points: joined mid-match with nothing to resume, or resumed with ticks missed while away.
    internal static bool ScoringOver=>ledger!=null&&ledger.Finished;   // won by points or time is up
    // for the general of the AI team (CommanderTruth.cs, score_told); null while no scoring match runs
    internal static (int alpha,int bravo,int limit,int round,int next,int every,int left,bool lead)? ScoreNow()
    {
        if(ledger==null||view==null||ledger.Finished)return null;double e=ledger.Elapsed,r3=config.DestructionRoundStart(ledger.Duration);
        return (ledger.TotalAlpha,ledger.TotalBravo,config.Ending=="score_or_time"?ledger.ScoreLimit:0,e<config.OpeningDelaySeconds?1:r3>config.OpeningDelaySeconds&&e>=r3?3:2,(int)Math.Max(0,ledger.NextTick-e),config.TickSeconds,(int)Math.Max(0,ledger.Duration-e),config.Scoring=="advantage");
    }
    static bool ScoreIncomplete=>ledger!=null&&view!=null&&view.Service._isOnline&&(ledger.JoinedLate||resumeGap>0);
    static bool Observe(View candidate, float remaining)
    {
        if (!Prepare(candidate)) return false;
        // Everyone ready (DeployReady.cs, Lateralus 2 Dec 2026): deployment ended ReadyEarly seconds before the 3:00 that the native clock
        // includes, so those seconds come off the native time BEFORE the cap. dev.6 capped first and subtracted after: the clock jumped to
        // 42:59 at the ready start and stood there 2 min until the native time fell below 45:00 (Lateralus vs AI test, 2 Dec 16:5x); scoring
        // was 2 min late too.
        // dev.10 test: the native clock stands at the full time until 3:00 of deployment has passed, so after an early start the battle
        // clock is FA's own (DeployReady.BattleSinceEarlyGo); the old "native - saved seconds" stays only as the fallback.
        if (deployInClock>0&&ReadyEarly>0&&BattleSinceEarlyGo() is double since) remaining=(float)Math.Max(0,ledger!.Duration-since);
        else if (deployInClock>0&&ReadyEarly>0) remaining=(float)Math.Max(0,remaining-ReadyEarly);
        if (deployInClock>0) remaining=(float)Math.Min(remaining,ledger!.Duration);   // the deployment part of the native clock
        // Lateralus 16 Nov 2026 (test4): the clock showed 24:59 during deployment. The room server's clock starts a moment before the
        // script's deployment wait, so it crosses the full time just before deployment ends. Hold it at full time while the banner runs.
        if (deployInClock>0&&OnlineSetupLeft()!=null) remaining=(float)ledger!.Duration;
        if (!float.IsFinite(remaining) || remaining < -5 || remaining > ledger!.Duration + 0.01)
            throw new InvalidOperationException("Unexpected GameMode countdown value");
        ValidateModeFixture();
        zones = candidate.ReadZones();
        int missed = ledger!.MissedTicks;
        bool ticked=false;
        if (destructionSnapshot == null) TakeDestructionSnapshot();   // the first reading; later ones are taken right after each tick
        var destructionInput = DestructionForTick(candidate);
        foreach (var award in ledger.Advance(ledger.Duration - Math.Max(0, remaining), zones, destructionInput))
        { Log("conquest_tick", new { award, zones, map = ledger.Map, synthetic=fixtureUsedThisMatch }); NoteDestructionAward(award, candidate); ticked=true; }
        if (ticked) TakeDestructionSnapshot();
        if(resumePending){resumePending=false;resumeGap=ledger.MissedTicks;ticked=true;Log("score_resume_gap",new{missedTicks=resumeGap,ledger.Alpha,ledger.Bravo,ledger.Elapsed});}
        if(ticked)SaveResume();
        // The offset smooths the first seconds of a match this client saw start. A client that joined mid-match (reconnect) takes the server
        // time as it is: before 28 Nov the offset was the whole elapsed time, so the clock restarted at 45:00 (Lateralus, ranked game).
        if(clockOffset<0){clockOffset=candidate.Service._isOnline&&!joinedRunning&&ledger.Elapsed<=config.OnlineDeploySeconds+15?ledger.Elapsed:0;clockStart=Time.unscaledTime;
            Log("clock_offset",new{clockOffset,joinedRunning,elapsed=ledger.Elapsed,ledger.JoinedLate});}
        if (ledger.MissedTicks != missed) Log("conquest_ticks_missed", new { total = ledger.MissedTicks, elapsed = ledger.Elapsed, next = ledger.NextTick });
        Publish();
        QueueScoreLimitEnding();
        LogModeSnapshot(false);
        status = $"{candidate.Name} | A {ledger.TotalAlpha} : {ledger.TotalBravo} B | combat {ledger.Elapsed:F1}s | next tick in {Math.Max(0,ledger.NextTick-ledger.Elapsed):F1}s";
        if (ledger.Elapsed - lastTelemetry >= 5)
        {
            lastTelemetry = ledger.Elapsed;
            Log("clock_and_zones", new { remaining, elapsed = ledger.Elapsed, next = ledger.NextTick, zones });
        }
        return true;
    }
    static void Publish()
    {
        if (ledger == null || view == null || !Guarded(view.Service)) return;
        var points = view.Points ?? throw new InvalidOperationException("Native VP dictionary missing");
        points[TeamSide.Alpha] = ledger.TotalAlpha; points[TeamSide.Bravo] = ledger.TotalBravo;   // conquest + rounded destruction (DestructionScore.cs)
        var destruction = view.Destruction;
        if (destruction != null) { destruction[TeamSide.Alpha] = 0; destruction[TeamSide.Bravo] = 0; }
        var panel=view.Panel;if(panel!=null)panel.SetVictoryPoints(points);
    }
    public static void WarTimerBefore(WarGoalsMode __instance, TimerType type, float timer)
    { try { if(__instance.Pointer!=retiredModePointer)NoteLabelMode(new View(__instance)); if (type == TimerType.GameMode) Observe(new View(__instance), timer); } catch (Exception e) { Fail(e); } }
    public static bool ConquestTimerBefore(ConquestMode __instance, TimerType type, float timer)
    {
        if(__instance.Pointer!=retiredModePointer)NoteLabelMode(new View(__instance));
        if(type==TimerType.GameMode&&__instance.Pointer==retiredModePointer)return false;
        if(type==TimerType.GameMode&&continuousModePointer==__instance.Pointer&&(faulted||terminalStarted))
        {UpdateInvalidMatchClock(timer);return false;}
        if(type==TimerType.GameMode&&__instance.Pointer==endingModePointer)return false;
        try
        {
            if(type!=TimerType.GameMode)return true;
            var candidate=new View(__instance);
            bool observed=Observe(candidate,timer);
            if(!observed)
            {
                // Quitting a match ends the guard before the mode stops. Native phases stay blocked for this mode, and the next match starts clean.
                if(continuousModePointer==__instance.Pointer){retiredModePointer=__instance.Pointer;Log("match_left",new{timer});return false;}
                return true;
            }
            if(config.PhasePolicy!="continuous")return true;
            continuousModePointer=__instance.Pointer;
            // Audited GameMode branch updates phase UI/audio, awards and phase-end events.
            // Keep deployment/other timers and the native service clock/result path intact.
            var panel=candidate.Panel;if(panel!=null)panel.SetTime(Math.Max(0,timer));
            continuousTimerCalls++;
            return false;
        }
        catch(Exception e){Fail(e);return continuousModePointer!=__instance.Pointer;}
    }
    public static void WarTimerAfter(WarGoalsMode __instance) => Restore(new View(__instance));
    public static void ConquestTimerAfter(ConquestMode __instance) => Restore(new View(__instance));
    public static void PhaseBefore()
    { if (ready && !faulted && ledger != null && view != null && Guarded(view.Service)) { nativePhaseCalls++;Log("native_phase_begin", new { customAlpha = ledger.Alpha, customBravo = ledger.Bravo }); } }
    public static void WarPhaseAfter(WarGoalsMode __instance) => Restore(new View(__instance), true);
    public static void ConquestPhaseAfter(ConquestMode __instance) => Restore(new View(__instance), true);
    static void Restore(View candidate, bool phase = false)
    {
        try
        {
            if (view == null || view.Pointer != candidate.Pointer || !Guarded(candidate.Service)) return;
            if (phase) Log("native_phase_awards_replaced", new { native = candidate.ReadPoints(), customAlpha = ledger!.Alpha, customBravo = ledger.Bravo });
            Publish();
        }
        catch (Exception e) { Fail(e); }
    }
    // FA ends matches by score or time, including while the server confirms an online result.
    static bool Winner(View candidate, bool timeEnd, ref TeamSide result)
    {
        if(dispatching||candidate.Pointer==retiredModePointer||candidate.Pointer==endingModePointer)
        {result=TeamSide.NotDefined;Log("winner_evaluation_suppressed",new{timeEnd,dispatching,reason="terminal or retired mode"});return false;}
        try
        {
            if (!Prepare(candidate)) return true;
            if (!candidate.Service.Timers.TryGetValue(TimerType.GameMode, out float remaining))
                throw new InvalidOperationException("GameMode timer missing at winner evaluation");
            Observe(candidate, remaining);
            if (!timeEnd || remaining > 0) { result = TeamSide.NotDefined; return false; }
            terminalStarted=true;pendingEnding=null;endingModePointer=candidate.Pointer;nativeResultStarted=true;HideLabels("time limit");
            // The native time-up result ignores the FA ledger and gave draws below the score limit (Lateralus, 12 November 2026).
            // OfflineTick passes this result on to its result delegate.
            result = ledger!.TimeWinner is int side ? (TeamSide)side : TeamSide.Neutral;
            Publish(); Log("time_up_result", new { alpha = ledger.TotalAlpha, bravo = ledger.TotalBravo, conquestAlpha = ledger.Alpha, conquestBravo = ledger.Bravo, config.TimeWinMarginPercent, result = result.ToString(), remaining, synthetic=fixtureUsedThisMatch });
            return false;
        }
        catch (Exception e) { Fail(e); return true; }
    }
    public static bool WarWinner(WarGoalsMode __instance, bool timeEnd, ref TeamSide __result) => Winner(new View(__instance), timeEnd, ref __result);
    public static bool ConquestWinner(ConquestMode __instance, bool timeEnd, ref TeamSide __result) => Winner(new View(__instance), timeEnd, ref __result);
    public static void ServerEndGame() { try{serverEndedFight=CurrentRoom()?.State?.FightId??0;}catch{} try{RecordFinal();HideLabels("server end game");Log("server_end_game",new{alpha=ledger?.Alpha,bravo=ledger?.Bravo,elapsed=ledger?.Elapsed});}catch(Exception e){Fail(e);} }
    public static void Stopped(GameModeService __instance)
    {
        ClearLabelMode();
        if(view==null||modeServicePointer!=__instance.Pointer)return;
        EndSetup("match stopped");
        CloseStateLog();
        retiredModePointer=view.Pointer;
        RecordFinal();
        try{Log("match_stopped",new{alpha=ledger?.Alpha,bravo=ledger?.Bravo,elapsed=ledger?.Elapsed,invalid=faulted,
            winnerEvaluations,winnerFoundCalls,stoppedCalls=++stoppedCalls});}
        catch(Exception e){Fail(e);}
        finally{try{Reset("match stopped");}catch(Exception e){Fail(e);}}
    }
    static void Reset(string reason)
    { lateEndLogged=false;DiscardModeFixture(reason);pendingEnding=null;terminalStarted=false;fixtureUsedThisMatch=false;nativePhaseCalls=0;continuousTimerCalls=0;lastModeSample=-1;uiEnabled=false;RestoreNativeUi();uiFault=false;view = null;ledger = null;zones.Clear();lastTelemetry = -10;match++;status = "Waiting for combat timer";Log("reset",new{reason}); }
    static void Fail(Exception e)
    {
        if (faulted) return;
        faulted = true; ready = false;
        pendingEnding=null;terminalStarted=true;config.ShowOverlay=true;
        InvalidateHudPresentation();
        status = "PROTOTYPE INACTIVE / RESULT INVALID: " + e.Message;
        Log("prototype_fault", new { error = e.ToString(), action = "No further custom writes; abandon this experiment match" });
        MelonLogger.Error(status);
    }
    static void Log(string kind, object data)
    {
        if (string.IsNullOrEmpty(logPath)) return;
        try { File.AppendAllText(logPath, JsonSerializer.Serialize(new { sequence = ++sequence, match, ledgerEpoch, requestedProfile, synthetic=fixtureUsedThisMatch, kind, utc = DateTime.UtcNow, data }) + "\n"); }
        catch (Exception e)
        {
            faulted = true; ready = false;
            pendingEnding=null;terminalStarted=true;
            InvalidateHudPresentation();
            status = "PROTOTYPE INACTIVE / RESULT INVALID: evidence log failed";
            MelonLogger.Error(status + ": " + e.Message);
        }
    }
    // Typed adapters keep native access explicit and compilation checks the real generated interfaces.
    sealed class View
    {
        readonly WarGoalsMode war;
        readonly ConquestMode conquest;
        public ConquestMode Conquest => conquest;
        public NativeZones LiveZones => Zones;
        public NativeOwners CapturedOwners => Owners;
        public View(WarGoalsMode mode) { war = mode; }
        public View(ConquestMode mode) { conquest = mode; }
        public IntPtr Pointer => war != null ? war.Pointer : conquest!.Pointer;
        public string Name => war != null ? "WarGoalsMode" : "ConquestMode";
        public GameModeService Service => war != null ? war._gameModeService : conquest!._gameModeService;
        public double Duration => war != null ? war._initData.TimeLimitSec : conquest!._initData.TimeLimitInSec;
        public NativeScores Points => war != null ? war._victoryPoints : conquest!._victoryPoints;
        public NativeScores Destruction => war != null ? war._destructionPoints : conquest!._destructionPoints;
        public WarGoalsPanel Panel => war != null ? war._uiPanel : conquest!._uiPanel;
        NativeZones Zones => war != null ? war._zones : conquest!._zones;
        NativeOwners Owners => war != null ? war._capturedZones : conquest!._capturedZones;
        public object ReadPoints() => new { alpha = Points[TeamSide.Alpha], bravo = Points[TeamSide.Bravo] };
        public object Geometry()
        {
            var result=new List<object>();
            foreach(var zone in Zones)
            {
                var p=zone.transform.position;
                result.Add(new{id=zone.Data.UID,x=p.x,y=p.y,z=p.z});
            }
            return result;
        }
        public List<int> ZoneIds()
        {
            var result=new List<int>();
            if(Zones!=null)foreach(var zone in Zones)if(zone?.Data!=null)result.Add(zone.Data.UID);
            return result;
        }
        // Each zone's value on its icon (ZoneLabels.cs). Returns the number of zones that have one.
        public int DrawWeights(string map,Settings config)
        {
            if(Zones==null)return 0;
            IEnumerable<(ObjectiveZoneScript,int)> All(){foreach(var zone in Zones)if(zone?.Data!=null)yield return(zone,config.Weight(map,zone.Data.UID));}
            return ZoneLabels.Place(All());
        }
        public List<Zone> ReadZones()
        {
            if (Zones == null || Owners == null) throw new InvalidOperationException("Native zones/owners missing");
            var result = new List<Zone>();
            foreach (var zone in Zones)
            {
                if (zone == null || zone.Data == null) throw new InvalidOperationException("Invalid native zone");
                int id = zone.Data.UID;
                bool a = Owners.TryGetValue(TeamSide.Alpha, out var aa) && aa != null && aa.Contains(id);
                bool b = Owners.TryGetValue(TeamSide.Bravo, out var bb) && bb != null && bb.Contains(id);
                if (a && b) throw new InvalidOperationException("Zone belongs to both teams");
                bool insideA = false, insideB = false;
                if (zone.TeamsInside != null) foreach (var team in zone.TeamsInside)
                {
                    if (team.Value <= 0 || team.Key == null) continue;
                    insideA |= team.Key.TeamSide == TeamSide.Alpha;
                    insideB |= team.Key.TeamSide == TeamSide.Bravo;
                }
                result.Add(new Zone(id, a ? 0 : b ? 1 : 101, insideA && insideB));
            }
            return result;
        }
    }
}

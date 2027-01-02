// FA Commander v1: the C# AI for Player vs. AI lobbies (Lateralus 17 Dec 2026, thread Lateralus2: "implement the brain in C#", "I want our A.I.
// to be able to play any deck", then "Start working on giving the bots decks, and start working on the rest of the C# brain").
// Plan: work/ai-brain-1217/PROPOSAL.md; the game calls it uses were checked offline in Phase 0 (work/ai-brain-1217/PHASE0.md).
// Runs only on the PC that hosted the Player vs. AI lobby, only in a match on a "vs AI" twin map, and only for the bots the host kept in the
// lobby (VsAiLobby.LaunchBots). No Harmony patches: it reads the game state and calls the game's own event-bus delegates.
// Rebuilt 22 Dec 2026 (Lateralus: "Don't be afraid to tear up some or all of the foundations"). Parts:
// - AiDeck.cs: a bot's deck and loadouts. AiBuy.cs: what it buys next, every buying rule. AiOps.cs: its battle group on the ground. None of them uses a
//   game type, so tools/ai-sim tests them in seconds.
// - This file: match setup, what the game says (units, riders, radars, fuel, supply, spotted enemies), spawning, supply, AA, artillery, aircraft, repair.
// - CommanderGround.cs: the battle group's orders, detachments, the ai-track file of offline tests. CommanderWatch.cs: anti-tank and recon teams in buildings.
// How to test a change: tools/ai-sim/README.md. No change is done before a tracked match shows it.
using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.AI;
using Il2CppBrokenArrow.Client.Ecs.AI.Systems;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.ScriptEngine.Nodes.Spawn;
using Il2CppBrokenArrow.MissionEditor.Inspector;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.SpawnPoint;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Role = FreedomArrow.AiRole;
using Card = FreedomArrow.AiCard;
namespace FreedomArrow;

internal static partial class Commander
{
    static void Log(string s) => MelonLogger.Msg("FA_COMMANDER " + s);
    // the limit of a kind of log line in a player's game; an offline test match is read to its end (Osama 24 Dec 2026: changes are proven in real matches), so there it is 3,000
    static bool Few(int n, int most) => n < (offlineTest ? 3000 : most);
    static int errs; static void Err(string what, Exception e) { if (errs++ < 8) MelonLogger.Warning($"FA_COMMANDER {what}: {(e.InnerException ?? e).Message}"); }

    // Decks and loadouts: AiDeck.cs. What to buy next and Lateralus's buying rules: AiBuy.cs. Both are tested offline on every deck (tools/ai-sim).
    // No unit limit for the ordinary bots (the general's: CommanderLimits.cs, Osama 29 Dec 2026): a bot is limited only by its points, as a player is (Lateralus 17 Dec: "the only limit should be the points each bot gets
    // (same as players, 1500 starting, 200 minute, k/d teamwide bonus, and income from recouping sale of planes)"). The economy mods pay bots
    // like players (dev.9 log: each bot spent ~2,350 in its first ~4.5 min = 1,500 + 200/min).
    const float BuyEvery = 3f, OrderEvery = 6f;

    sealed class TaskForce { public int Escorts = -1; public float AirSince = -99f, AirSeen = -99f, AirIn = -99f, AirEnd = -99f, AirPause, AirAsk = -99f; public readonly List<int> Units = new(); public int Zone; public float OrderedAt = -99f; public bool Support; public Role Kind; public bool Front, FrontSlot, Home, Stocked, Hurt, Followed; public BattleGroup Ward; public string Placed = ""; public readonly Dictionary<int, Role> Mates = new(); public Vector3 Shift; public Vector3 Spot, Aim; public float Wiggle, ArtyNext, ArtyAmmoAt; public int Side, ArtyMoves; public readonly List<int> Riders = new(); public int Stage; public float StageAt; public float FuelFull, LastFuel = -1f, LastFuelAt, Burn, Speed; public Vector3 LastPos; public float LastPosAt; public bool AbOff; public float BombAt = -999f; public TaskForce EscortOf; public float StillAt, StaysAt = -99f; public Vector3 StillPos; }
    sealed class Bot
    {
        public readonly BotForces Army = new(); public BattleGroup Group; public Bot() { Group = Army.G[0]; }   // Group: A, or the group being planned (CommanderForces.cs)
        public readonly Dictionary<int, (float at, Vector3 to)> Scouts = new(); public readonly Dictionary<int, float> NoWatch = new(); public readonly Dictionary<int, float> EmptyAt = new(), RadarAsk = new(), RadarOnAt = new(); public readonly List<float> PlanesLost = new();
        public PlayerInfo P; public int Uid, TeamUid; public string Side = ""; public int Country; public string Deck = ""; public int[] Specs = Array.Empty<int>();
        public readonly List<Card> Cards = new(); public Vector3 Spawn; public int SpawnPoint;
        public readonly List<(int uid, Vector3 pos)> Spawns = new(), HeliSpawns = new(), PlaneSpawns = new(); public readonly List<Vector3> EnemySpawns = new(); public int Index; public Vector3 Goal; public int EnemyTeamUid;
        public readonly Dictionary<int, Role> Units = new(); public readonly List<TaskForce> Forces = new();
        public float NextRetreat, RaidAt; public Raid Raid; public readonly Dictionary<int, Watcher> Watch = new(); public readonly Dictionary<int, ReconJob> Recon = new(); public readonly Dictionary<int, float> Garrison = new(); public readonly Dictionary<int, int> RadarNo = new(); public float NextBuy, NextOrder, NextReport; public int Buys, Orders, Spent; public NodeSpawnMultiUnits Sink; public Role PendingRole; public float SinkAt;
        public bool SawEnemyArty; public float LastCounterBattery = -999f, NoStrikeAt = -999f; public AiBuy Plan; public AiBuy.Buy Bought; public readonly Dictionary<int, int> Used = new(), Counted = new();   // Used: card's unit -> bought minus returned; Counted: unit UID -> its card's unit
       
        public readonly Dictionary<int, float> Value = new();
        public readonly HashSet<int> Infantry = new(), StaticRadar = new(); 
        public readonly Dictionary<int, (int zone, Vector3 at)> HealTruck = new(); public readonly Dictionary<int, float> HealAsk = new(), HealTold = new();   // CommanderHeal.cs
        public readonly HashSet<int> SeadPlanes = new(), StrikePlanes = new(), RadarDry = new(), GunPlanes = new(); public float FighterAt = -999f, NextPark; public readonly HashSet<int> CoverPlanes = new(), CoverHelis = new(), AaHelis = new(); 
        public readonly Dictionary<int, int> SupplyTo = new(); public readonly Dictionary<int, float> AmmoFull = new(); public float RearNeed, OnHand; public string DefendWhy = ""; public float IdleLog, ObservedAt; public readonly Dictionary<int, int> Bombs = new(); public float BattleAt = -1f; public readonly Dictionary<int, float> CarrierHp = new(); public readonly HashSet<int> TruckLoaded = new(); public float NextUnloadCheck;
        public HashSet<int> Live = new(); public readonly HashSet<int> NoPilot = new(), PilotIds = new(); public float NextPilots;   // CommanderPilots.cs
        public float FrontShare = -1f, FrontSide, FrontAt; public Vector3 Depot, DepotAim, EnemySpawn; public bool DepotSet; public float DepotKg; public string StockLogged = ""; public readonly HashSet<int> CargoLogged = new(), Rearming = new(), Dying = new(); public readonly Dictionary<int, float> AmmoCheck = new(); public readonly Dictionary<int, (int t, float at, int stage, Vector3 goal)> Pickup = new(); public readonly Dictionary<int, float> PickupFollow = new(); public readonly Dictionary<int, int> HomeT = new(); public readonly SortedDictionary<string, int> Stat = new(), SpentBy = new(), LostBy = new(); public readonly Dictionary<int, Vector3> LastPos = new(); public readonly Dictionary<int, float> TruckHold = new(); public readonly Dictionary<int, int> TruckHolds = new(); public readonly Dictionary<int, float> PullBack = new(); public readonly Dictionary<int, float> Range = new(); public readonly Dictionary<int, float> DroppedAt = new(), MaxHp = new(), Retreating = new(), SmokeAt = new(), SprintAt = new(), Hp = new(); public readonly Dictionary<int, (float at, string how)> RetreatSmoke = new(); public readonly Dictionary<int, (float at, int charges)> SmokeOrdered = new();
        public readonly HashSet<int> CargoTrucks = new(); public readonly Dictionary<int, (int zone, Vector3 at)> Cover = new();
        // transports carrying this bot's riders: where they drop them (zone point or armour group), how near, and when unload was last ordered
        public readonly Dictionary<int, (Vector3 at, float range)> DropAt = new(); public readonly Dictionary<int, float> UnloadAt = new(), OutAt = new(); public readonly HashSet<int> WasAboard = new(); public int Unloads, RadarOns;
        // Lateralus 21 Dec 2026 (thread Lateralus4, 15 AI fixes): early supply kg, mortars bought early, LR SAM / SPAAG units, rear-zone cappers,
        // repair arrival and progress
        public readonly HashSet<int> Mortars = new(), LrSam = new(), Spaag = new(), Bombers = new();
        public readonly Dictionary<int, (int u, float at)> Cappers = new(); public readonly Dictionary<int, float> ArtyDry = new(); public readonly Dictionary<int, Vector3> RepairAt = new(); public readonly Dictionary<int, float> RepairArrive = new(), RepairBestHp = new(), RepairProgressAt = new();
    }

    static ScenarioController sc; static IntPtr scPtr; static float loadedAt; static bool active;
    static readonly List<Bot> bots = new();
    static readonly System.Random rng = new(); static string testFlag = "";

    static ObjectiveZoneScript[] zones;
    static string zoneMap; static readonly Dictionary<int, int> zoneValues = new();
    static int ZoneValue(ObjectiveZoneScript z)
    {
        string map = Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name ?? "";
        if (map != zoneMap) { zoneValues.Clear(); zoneMap = map; }
        int uid = z.Data.UID;
        if (!zoneValues.TryGetValue(uid, out int v))
        {
            try { v = FreedomArrow.Conquest.Prototype.ZoneWeight(map, uid); } catch { v = 2; }
            zoneValues[uid] = v; if (zoneValues.Count <= 15) Log($"zone {z.Data.HUDText}: {v} points ('{map}')");
        }
        return v;
    }
    internal static bool Plays(int uid) => active && bots.Any(b => b.Uid == uid);
    internal static bool Active => active;
    // ground weapons of each bot plane's chosen loadout, by unit UID (BotPlaneGuns reads it; the default loadout when not listed)
    internal static readonly Dictionary<int, bool> PlaneGround = new(), PlaneAir = new();
    // Losses and kills: FaTally.cs (every player, every PC). The OnUnitDeath kill credit that was here never ran online (dev.9 test) and is gone.
    static bool offlineTest, marksTest;   // marksTest: the flag file says "marks", the watching player counts as a team mate
    internal static void Tick()
    {
        try
        {
            // Osama 20 Dec 2026 (thread 1567745029781454889, dev.24: "the AI on the cherny map are bugged", the second Player vs. AI match of one
            // game session): ScenarioController.Unload sets _unloaded and leaves Loaded true (GameAssembly 1.5.0, RVA 0x7DFE90), so the
            // battle's controller looked loaded for ever. The commander never went off after a battle (it kept ticking the dead bots in the
            // menu: "bot 8: Object reference not set") and never started for the next battle. An unloaded controller is no battle.
            if (sc == null || sc.Pointer == IntPtr.Zero || !sc.Loaded || sc._unloaded)
            {
                GameServices.TryGetService<ScenarioController>(out var s, false);
                if (s == null || !s.Loaded || s._unloaded)
                {
                    if (active || sc != null) Log("battle over: commander off");
                    sc = null; scPtr = IntPtr.Zero; active = false; bots.Clear(); return;
                }
                if (s.Pointer == scPtr) return;
                sc = s; scPtr = s.Pointer; loadedAt = Time.unscaledTime; active = false; bots.Clear(); airPos.Clear(); airHalt.Clear(); letGo.Clear(); homeTurn.Clear(); airReach.Clear(); planeSeenAt.Clear(); pictureBroken = false; depotStill.Clear(); legs.Clear(); press.Clear(); hadAam.Clear(); planeHp.Clear(); homeQuiet.Clear(); homeTrips.Clear(); tripFrom.Clear(); wrongs.Clear(); tripHalt.Clear(); tripDrive.Clear(); homeSeen.Clear(); strikeIdle.Clear(); SamPlaneReset(); FightReset(); LimitsReset(); CapsReset(); LanesReset(); hitAt.Clear(); threatAt.Clear(); raidTold.Clear(); guardSeen.Clear(); guardAt.Clear(); guardHigh.Clear(); helos.Clear(); jets.Clear(); sorties.Clear(); climb.Clear(); heightAt.Clear(); burnAt.Clear(); planeAimed.Clear(); spareAt.Clear(); capCheck.Clear(); pilots.Clear(); bombRuns.Clear(); noPrecision.Clear(); heldZone.Clear(); refusedLog.Clear(); gunFired.Clear(); GunsReset(); tripSeen.Clear(); tripDump.Clear(); nothingLogs = 0; gunHad.Clear(); shotLogs = ownFireLogs = 0; ownFireAt = 0f; ownFireBroken = false; gunMoved.Clear(); barrages.Clear(); gunChecks.Clear(); aaFlight.Clear(); line.Clear(); saving.Clear(); savedAt.Clear(); zones = null; PlaneGround.Clear(); PlaneAir.Clear(); talls.Clear(); views.Clear(); eyes.Clear(); noDoor.Clear(); parked.Clear(); squadAmmo.Clear(); squadStill.Clear(); fuelTime.Clear(); hpWas.Clear(); minds.Clear(); intents.Clear(); r1At.Clear(); armed.Clear(); onWay.Clear(); leftSince.Clear(); parkSent.Clear(); hunted.Clear(); raidFails.Clear(); shares.Clear(); MarksReset();
                string map = sc.ScenarioData?.FileName ?? "";
                offlineTest = false;
                try { offlineTest = System.IO.File.Exists(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FACommander-offline-test.flag")) && Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService == null; } catch { }
                try { squadTest = SquadMap(map) && Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService == null; } catch { squadTest = false; } offlineTest |= squadTest;   // CommanderSquadTest.cs
                if (offlineTest) Log($"'{map}': OFFLINE TEST (flag file, no network): commander plays every bot of this local match");
                else {
                if (!VsAiLobby.IsTwin(map)) return;
                if (VsAiLobby.LaunchAt < 0 || Time.unscaledTime - VsAiLobby.LaunchAt > 900f || VsAiLobby.LaunchBots.Count == 0)
                { Log($"'{map}': this PC did not host the Player vs. AI lobby (or it kept no bots); the host's commander plays the bots"); return; }
                // and once more by the match itself (Osama 27 Dec 2026: three PCs played the same bots, see VsAiLobby.Forget): its host must be this player
                GameServices.TryGetService<Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService>(out var room, false); int host = room?.State?.HostId ?? 0, me = RankedMenu.MyClientId();
                if (room?.IsReplay == true) { Log($"'{map}': a replay, commander off"); return; }   // 30 Dec 2026, 00:01: he watched the recording of his own match within 15 minutes of it, and the general was asked and bought units into the recording
                if (host > 0 && me > 0 && host != me) { MelonLoader.MelonLogger.Warning($"FA_COMMANDER '{map}': the host of this match is player {host}, this PC is {me}: commander stays off, the host's commander plays the bots"); return; }
                Log($"'{map}': host of the match {host}, this PC {me}");
                }
                llm = null; active = true; AiConfig.IsBotAIEnabledInScenario = true;   // the engine groups detected enemies only with this on (Phase 0, run 5)
                LogAiConfig();
                Log($"'{map}': commander on for lobby bots [{string.Join(", ", VsAiLobby.LaunchBots)}]");
            }
            if (!active) return;
            var bus = sc._eventBus; var session = sc._gameSession; if (bus == null || session == null) return;
            ListenMoves(bus);
            float now = Time.unscaledTime;
            if (bots.Count == 0) { if (now - loadedAt > 10f) Setup(bus, session); return; }
            bool paused = true; try { paused = bus.Gameplay.GetGameOnPause.Invoke(); } catch { paused = session.IsPaused; }
            if (paused) { if (bots[0].BattleAt < 0f) { Deploy(session, now); General(bus, now, -1f); ReadyCheck(session); } return; }   // deployment pause: nothing is bought or ordered until the battle runs; the bots mark their targets
            listening = false;   // pings do not count after the deployment
            foreach (var bb in bots) if (bb.BattleAt < 0f) { bb.BattleAt = now; bb.Group.ZoneSince = now; }   // first unpaused tick = end of deployment
            // dev.9 test: this was a scene-wide FindObjectsOfType every frame (125-256k objects); the zones are fixed for the match
            Inbounds(now);
            if (!bots.Any(b => now >= b.NextBuy || now >= b.NextOrder || now >= b.NextReport || now >= b.NextUnloadCheck)) return;
            if (zones == null || zones.Length == 0 || zones.Any(z => z == null)) zones = UnityEngine.Object.FindObjectsOfType<ObjectiveZoneScript>();
            Houses(now); Track(now); LookAround(zones, now); General(bus, now, now - bots[0].BattleAt); Direct(bus, now, now - bots[0].BattleAt); if (llm != null) Tows(bus, bots.Where(b => b.Side == llmSide).ToList(), now); OrderPings(session, now, now - bots[0].BattleAt); Fires(bus, now, now - bots[0].BattleAt);
            if (squadTest && !SquadTestTick(bus, now)) return;
            foreach (var b in bots)
            {
                plusNow = b.Army.G[0].Plus; menNow = 0; theBus = bus;
                try
                {
                    if (now >= b.NextBuy) { b.NextBuy = now + (b.Group.Plus && now - b.BattleAt < 10f ? 0.25f : BuyEvery); Census(bus, b); Buy(bus, b); }   // the general's opening list at once (Osama 23 Dec 2026: "it didn't buy a full opener"; one every 3 s took 33 s)
                    if (now >= b.NextOrder || now >= b.NextOrder - OrderEvery + 1.5f && b.Army.Groups().Any(g => g.AskSince >= 0f) || (AiRules.OpeningRace.On(b.Group.Plus) && now - b.BattleAt < 20f && now >= b.NextOrder - OrderEvery + 1.5f)) { b.NextOrder = now + OrderEvery; Census(bus, b); Orders(bus, b, zones); }
                    if (now >= b.NextReport) { b.NextReport = now + 60f; Report(bus, b, zones); }
                    if (now >= b.NextUnloadCheck) { b.NextUnloadCheck = now + 1f; ReadState(); KeepPass(now); if (b.DropAt.Count > 0) Unloads(bus, b, now); Engaged(bus, b, now); AirAlert(bus, b, now); Rules(b, now); Save(bus, b, now); SmokeJobs(bus, b, now); PlanesHome(bus, b, now); PlaneGuard(bus, b, now); PlaneLook(b, now); Planes(bus, b, now); Pilots(bus, b, now); Panic(bus, b, now); KeepRadars(bus, b); Observe(bus, b, now); if (now >= b.NextRetreat) { b.NextRetreat = now + 2f; Retreats(bus, b, now, zones); } }   // every second: unload, squads under fire to cover, radar keeper
                }
                catch (Exception e) { Err($"bot {b.Uid}", e); }
            }
        }
        catch (Exception e) { Err("tick", e); }
    }

    // ---- setup: which players are the host's bots, their faction, deck and spawn ----
    static void Setup(EcsEventBus bus, GameSessionContext session)
    {
        GameServices.TryGetService<DataBaseService>(out var db, false);
        if (db == null) { Log("no database service; commander off"); active = false; return; }
        gameDb = null; int hostCountry = 2; var me = session.CurrentPlayer;
        try { if (me != null && SharedPlayerDeck.TryGetDeck(me.UID, out var hd) && hd != null) hostCountry = hd.CountryID; } catch { }
        // offline tests: "country=1" in the flag file sets the faction of the human's side (1 Russia, 2 USA, 4 China)
        marksTest = false; testFlag = "";
        if (offlineTest) try { string flag = System.IO.File.ReadAllText(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FACommander-offline-test.flag")); marksTest = flag.Contains("marks"); var m = System.Text.RegularExpressions.Regex.Match(flag, @"country=(\d)"); if (m.Success) hostCountry = int.Parse(m.Groups[1].Value); testFlag = flag; } catch { }
        FreedomArrow.Conquest.Prototype.ApplyGptStart(session, "commander start"); FreedomArrow.Conquest.Prototype.ApplyBotStart(session, "commander start");
        SmokeSettings();
        KeepReset(testFlag); GeneralReset(testFlag, VsAiLobby.GptSide(session, Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name ?? "")?.ToString() ?? "", session.Pointer);
        foreach (var kv in session._players)
        {
            var p = kv.Value; if (p == null || !p.IsBot) continue;
            string side = p.TeamSide.ToString(); string slot = BotSlot(p.PlayerName, side);
            if (slot == null || (!offlineTest && !VsAiLobby.LaunchBots.Contains(slot))) continue;   // a phantom bot (empty slot of the twin map): left alone
            var b = new Bot { P = p, Uid = p.UID, TeamUid = p.TeamUid, Side = side }; b.Army.Init(p.UID, llmSide != "" && side == llmSide);
            foreach (var o in session._players) if (o.Value != null && o.Value.TeamSide != p.TeamSide) { b.EnemyTeamUid = o.Value.TeamUid; break; }
            // the nation buttons of the lobby (Lateralus 28 Dec 2026), without a choice there the host's nation for his team and a drawn one for the other: BotNations.cs
            bool own = side == (me?.TeamSide.ToString() ?? "Alpha"); int slotNo = int.Parse(slot.Split('|')[1]);
            b.Country = offlineTest ? BotNations.Offline(own, hostCountry) : VsAiLobby.BotNation(p.TeamSide, slotNo, own, hostCountry);
            BuildDeck(db, b, offlineTest ? null : BotDecks.Of(slot));
            b.SpawnPoint = SpawnPointFor(b.TeamUid, out b.Spawn); SpawnPointFor(b.EnemyTeamUid, out b.EnemySpawn); SpawnPoints(b); b.Index = bots.Count(x => x.Side == side);
            // Home is a ground spawn (Osama 23 Dec 2026, Dam: "they did buy them but sent them the wrong way?"). SpawnPointFor takes the team's first spawn point in the file, on Dam for Alpha the one for planes, thousands off the map:
            // the front line, the depots and all three long-range SAMs were placed on the way there. The normal AI still has it, until Osama or Lateralus want it changed
            if (AiRules.GroundHome.On(b.Army.G[0].Plus)) { if (b.Spawns.Count > 0 && !b.Spawns.Any(x => x.uid == b.SpawnPoint)) { Log($"bot {b.Uid}: home was {b.Spawn:F0}, not a ground spawn; now {b.Spawns[0].pos:F0}"); (b.SpawnPoint, b.Spawn) = b.Spawns[0]; } if (b.EnemySpawns.Count > 0 && !b.EnemySpawns.Any(x => Flat(x, b.EnemySpawn) < 5f)) b.EnemySpawn = b.EnemySpawns[0]; }
            b.Goal = b.Spawn;
            float t = Time.unscaledTime; b.NextBuy = t + 1f + bots.Count; b.NextOrder = t + 4f + bots.Count; b.NextReport = t + 60f;
            bots.Add(b);
            Log($"bot {VsAiLobby.BotName(side, int.Parse(slot.Split('|')[1]), p.PlayerName)} ({p.PlayerName}) uid {p.UID} {side}: country {b.Country} (lobby allows {(offlineTest ? "ANY" : BotNations.Text(VsAiLobby.LaunchNations(p.TeamSide)))}), deck '{b.Deck}' {b.Cards.Count} cards, {b.Spawns.Count} ground / {b.HeliSpawns.Count} helicopter / {b.PlaneSpawns.Count} plane spawn points of its team");
        }
        // the LLM plays the sizes of its lobby: 1v1 to 4v4 since 31 Dec 2026 (Osama: "2v2 and 4v4", "Deep seek 1v1 is ok"), 3v3 only before (22 Dec: "I want to lock it to 3v3 to make it worth the spend"). A map without a size gets no general, and each side keeps as many as the size says
        string llmMap = Il2CppBrokenArrow.MissionEditor.MissionResolver.ScenariosService.ActiveScenario?.Name ?? ""; int most = System.Text.RegularExpressions.Regex.Match(llmMap, FreedomArrow.DeepSeekLobby.Sizes ? @"\[([1-4])v\1\]" : @"\[(3)v3\]") is { Success: true } fits ? fits.Groups[1].Value[0] - '0' : 0;
        if (llmSide != "" && most == 0) { llm = null; foreach (var b in bots) { b.Army.Init(b.Uid, false); b.Plan.Plus = false; } Log($"no general on '{llmMap}': off in this match, no model is asked"); }
        else if (llmSide != "") foreach (var x in bots.Where(q => bots.Count(y => y.Side == q.Side && y.Uid < q.Uid) >= most).ToList()) { bots.Remove(x); Log($"bot {x.Uid} ({x.Side}) left idle: {most} a side"); }
        if (squadTest) SquadTestSetup();
        if (offlineTest)   // even teams (Lateralus 22 Dec 2026: "do 5v4 where you are the 5th player on the first team but not participating"): the bigger side leaves its last bots idle
            while (bots.Select(b => b.Side).Distinct().Count() == 2 && bots.GroupBy(b => b.Side).Max(x => x.Count()) > bots.GroupBy(b => b.Side).Min(x => x.Count()))
            { var x = bots.Last(b => b.Side == bots.GroupBy(q => q.Side).OrderByDescending(q => q.Count()).First().Key); bots.Remove(x); Log($"bot {x.Uid} ({x.Side}) left idle: even teams"); }
        if (bots.Count == 0) { Log("none of the host's lobby bots is a bot player in this match; commander off"); active = false; }
    }
    static string BotSlot(string name, string side)
    {   // scenario players are "Alpha Player 1".."Bravo Player 5"; lobby slot index = number - 1
        if (string.IsNullOrEmpty(name) || !name.StartsWith(side + " Player ")) return null;
        return int.TryParse(name[(side.Length + 8)..], out int n) ? $"{side}|{n - 1}" : null;
    }
    // the game's database as AiDeck sees it
    sealed class GameDb : IAiDb
    {
        readonly DataBaseService db; readonly Dictionary<int, AiUnit> units = new(); readonly Dictionary<int, List<AiUnit>> specs = new();
        internal GameDb(DataBaseService d) { db = d; }
        AiUnit Of(Units u)
        {
            if (u == null) return null; if (units.TryGetValue(u.Id, out var a)) return a;
            return units[u.Id] = new AiUnit { Id = u.Id, Name = u.Name ?? "", Cost = u.Cost, OriginalCost = u.OriginalCost, Type = (int)u.Type, Role = (int)u.Role, Category = (int)u.CategoryType, Seats = u.InfantrySlots, Country = u.CountryId, Stealth = u.Stealth, Shown = u.DisplayInArmory, IsMod = u.IsUnitModification, StaticRadar = HasStaticRadar(u) };
        }
        public IEnumerable<AiUnit> Spec(int s) { if (!specs.TryGetValue(s, out var l)) specs[s] = l = Each(db.GetUnitsBySpecializationId(s)).Select(Of).Where(u => u != null).ToList(); return l; }
        public IEnumerable<AiUnit> Country(int c) => Each(db.GetAllUnits()).Where(x => x != null && x.CountryId == c).Select(Of).ToList();
        public AiUnit Get(int id) { if (units.TryGetValue(id, out var a)) return a; try { return Of(db.GetUnitById(id, false)); } catch { return null; } }
    }
    static GameDb gameDb;
    static void PlanFor(Bot b) => b.Plan = new AiBuy(b.Cards, rng) { Plus = b.Group.Plus, Bot = b.Uid, Limit = id => LimitOf(b, id) };
    // for the deck list on the bot cards of the lobby (BotDecks.cs): why no bot can play this deck, null: it can. The same reading as below
    static GameDb lobbyDb;
    internal static string BotDeckProblem(string code)
    {
        try
        {
            if (lobbyDb == null) { GameServices.TryGetService<DataBaseService>(out var db, false); if (db == null) return null; lobbyDb = new GameDb(db); }
            return PlayableDeck(lobbyDb, DeckCodes.Decode(code), out _).Any(c => c.U.Infantry || c.U.Vehicle) ? null : FaUi.T("no ground unit a bot can play", "没有AI可用的地面单位");
        }
        catch (Exception e) { return e.Message; }
    }
    static List<AiCard> PlayableDeck(GameDb db, DeckCodes.Decoded d, out string said) => AiDeck.FromDeck(db, d.Cards.Select(k => new AiDeck.DeckCard { Unit = k.Unit, Ride = k.Transport, Opts = k.Mods, RideOpts = k.TransportMods }), new List<int> { d.Spec1, d.Spec2 }, out said);
    static void BuildDeck(DataBaseService db, Bot b, string chosen)
    {
        gameDb ??= new GameDb(db); var names = new Dictionary<int, string>();
        foreach (var s in Each(db.GetSpecializationsByCountryId(b.Country))) if (s != null && s.ShowInHangar && !AiDeck.InDevelopment(s.Id, (s.Name ?? "") + " " + (s.UIName ?? ""))) names[s.Id] = s.Name ?? "";
        // the deck the host chose for this bot in the lobby (BotDecks.cs); anything wrong with it: the bot gets a drawn deck as always
        if (chosen != null)
            try
            {
                var d = DeckCodes.Decode(chosen); var cs = PlayableDeck(gameDb, d, out string said);
                if (!cs.Any(c => c.U.Infantry || c.U.Vehicle)) throw new InvalidOperationException("no ground unit in it a bot can play");
                b.Country = d.Country; b.Specs = new[] { d.Spec1, d.Spec2 }; b.Deck = "chosen by the host"; b.Cards.AddRange(cs); PlanFor(b);
                Log($"bot {b.Uid}: deck chosen by the host, country {d.Country}, specs {d.Spec1}+{d.Spec2}: {said}"); return;
            }
            catch (Exception e) { b.Cards.Clear(); Log($"bot {b.Uid}: the deck the host chose can not be used ({e.Message}), a drawn one instead"); }
        // vanilla's bot profiles (AiConfig.AiProfilePresets, Russia and USA only) are spec 11 "Editor" (hidden) + one real spec; China has FA's own pairs
        var profiles = new List<(string name, int a, int b)>();
        try { var all = Il2CppBrokenArrow.Client.Ecs.Configs.GameConfig.Instance?.AiConfig?.AiProfilePresets; if (all != null) foreach (var p in all) if (p != null && (int)p.Country == b.Country) profiles.Add((p.TechName, p.Spec2Id, 0)); }
        catch (Exception e) { Err("profile", e); }
        if (b.Country == 4) profiles.AddRange(AiDeck.ChinaProfiles);
        // Both AIs (until 23 Dec 23:04 only the LLM's team; Osama then: "what did I say about Baltic spec?"). The US with its five own specs: USMC, Armored, Airborne, Stryker, SOF (Osama 23 Dec 2026: "make sure the AI never uses the baltic
        // battalion when it is selected to play the US, only use the 5 US specs"). Baltic, Blue Dragon and ROC are USA in the game's data too
        if (b.Country == 2) foreach (var k in names.Keys.Where(k => k is not (3 or 4 or 5 or 6 or 13)).ToList()) names.Remove(k);
        // quick_mortar_deck (Osama 31 Dec 2026, 21:11: "the AI should always have one mortar at least", 22:00: "I mean one that has a low aim time"; Virgil V808): a deck drawn for a bot of the general has a mortar with smoke shells that aims in 6 s or less, else it is
        // drawn again. A rule and no list of names: what the cards make of it tomorrow, it follows. A deck the host chose stays (above), a deck fixed by a test too. Ten draws at most
        bool quick = AiRules.QuickMortarDeck.On(b.Group.Plus) && StartNumbers.QuickMortarDeck; string profile, log; List<int> pick; List<AiCard> drawn;
        for (int draw = 1; ; draw++)
        {
        pick = AiDeck.PickSpecs(gameDb, names.Keys.ToList(), profiles, rng, out profile, AiRules.ArmourDecks.On(b.Group.Plus) ? AiDeck.ArmourWeight : 1);
        // an offline test match again with the same decks: "decks=3:17+21,4:20+21" in the flag file (Osama 23 Dec 2026: "can we watch deepseek play that same match?", "map and spec")
        if (offlineTest && System.Text.RegularExpressions.Regex.Match(testFlag ?? "", $@"[=,]{b.Uid}:(\d+)\+(\d+)") is { Success: true } fixedDeck)
        {
            var same = new List<int> { int.Parse(fixedDeck.Groups[1].Value), int.Parse(fixedDeck.Groups[2].Value) };
            if (same.All(names.ContainsKey)) { pick = same; profile = "fixed by the test"; } else Log($"bot {b.Uid}: test deck {string.Join("+", same)} is not possible for country {b.Country}, a random one instead");
        }
        if (AiRules.PlaneBudget.On(b.Group.Plus) && profile != "fixed by the test") pick = AiDeck.WithBombs(gameDb, names.Keys.ToList(), pick, b.Country, rng, ref profile);
        drawn = AiDeck.Build(gameDb, pick, b.Country, true, out log); bool has = drawn.Any(c => c.Mortar && AiFacts.SmokeSalvo(c.U.Id) > 0 && AiAdvance.Quick(AiFacts.SmokeAim(c.U.Id)));
        if (!quick || has || profile == "fixed by the test" || draw >= 10) { if (!has && quick) Log($"bot {b.Uid}: no_quick_mortar in deck '{string.Join(" + ", pick.Select(s => names[s]))}' ({profile}), it stays"); break; }
        Log($"bot {b.Uid}: draw {draw} thrown away, no quick mortar with smoke shells: {string.Join(" + ", pick.Select(s => names[s]))} ({string.Join("+", pick)})");
        }
        b.Deck = string.Join(" + ", pick.Select(s => names[s])); b.Cards.AddRange(drawn); PlanFor(b); b.Specs = pick.ToArray();
        Log($"bot {b.Uid}: deck '{b.Deck}' (bot profile {profile}, specs {string.Join("+", pick)}): {log}");
    }
    internal static IEnumerable<T> Each<T>(Il2CppSystem.Collections.Generic.IEnumerable<T> src)
    {
        if (src == null) yield break;
        var en = src.GetEnumerator(); var ie = en.TryCast<Il2CppSystem.Collections.IEnumerator>();
        while (ie != null && ie.MoveNext()) yield return en.Current;
    }

    // ---- census: the bot's living units (CountUnits by player) ----
    // squads the bot does not know, in its cargo group for 5 s: taken in, whatever way they were missed
    static readonly Dictionary<int, float> strays = new(); static int strayLogs;
    static void Strays(EcsEventBus bus, Bot b, HashSet<int> live)
    {
        if (!AiRules.SquadsKnown.On(b.Group.Plus)) return; float now = Time.unscaledTime; var cq = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "FACMDC" + b.Uid, CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
        var r = bus.Gameplay.CountUnits.Invoke(ref cq); if (r == null) return;
        foreach (var u in r)
        {
            if (b.Units.ContainsKey(u) || !live.Contains(u)) { strays.Remove(u); continue; } if (!strays.TryGetValue(u, out float since)) { strays[u] = now; continue; } if (now - since < 5f) continue;
            strays.Remove(u); b.Units[u] = Role.Inf; b.Infantry.Add(u); b.Value[u] = 50f; var tf = new TaskForce { Kind = Role.Inf, StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf); S(b, "stray_squad"); if (Few(strayLogs++, 40)) Log($"bot {b.Uid}: squad {u} was not known to the bot, taken in");
        }
    }
    static void Census(EcsEventBus bus, Bot b)
    {
        var live = new HashSet<int>(); var q = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };   // dev.9: riders were counted as lost
        var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) live.Add(x); b.Live = live;
        // units from the last buy: the spawn callback put their UIDs in the sink node
        if (b.Sink != null && b.Sink.Units != null)
        {
            var got = b.Sink.Units.GetList?.TryCast<Il2CppSystem.Collections.Generic.List<int>>();
            // The LLM's team buys its opener at once, a unit every 0.25 s, and read this list when only the vehicle was in it: its squads were never known to the bot. They got out somewhere, had no orders and stood in the open
            // (Osama 23 Dec 2026, Dam: "a bunch of infantry on A just sit in the open"; matches g42-g48: one or two vehicles of each bot's opener). Now it waits until the vehicle and all its squads are there, 3 s at most
            if (AiRules.SquadsKnown.On(b.Group.Plus) && got != null && got.Count > 0 && b.Bought != null && got.Count < (b.Bought.Ride != null ? 2 : 1) + b.Bought.Extra.Count && Time.unscaledTime - b.SinkAt < 3f) got = null;
            if (got != null && got.Count > 0)
            {
                var tf = new TaskForce { Support = b.PendingRole is Role.Arty or Role.AA or Role.Supply, Kind = b.PendingRole, StageAt = Time.unscaledTime };
                var buy = b.Bought; var card = buy.Card; int made = card.UnitId;
                float range = card.R == Role.AA ? AiFacts.HighRange(made) : card.R == Role.Arty ? AiFacts.GroundRange(made) : 0f;
                foreach (var u in got)
                {
                    if (range > 0f) b.Range[u] = range; if (card.Sead) b.SeadPlanes.Add(u); if (card.R == Role.Air && card.Burn > 0f) fuelTime[u] = card.Burn; if (card.R == Role.Air && card.Cover && AiRules.BestOpeningFighter.On(b.Group.Plus) && Tune.OpenFighter.For(b.Uid) >= 0.5f) airReach[u] = card.AirReach; if (card.Strike && !card.Sead) b.StrikePlanes.Add(u); if (card.R == Role.Air && AiFacts.StrongGun(card.U.Id)) b.GunPlanes.Add(u);
                    if (card.Cover) (card.R == Role.Heli ? b.CoverHelis : b.CoverPlanes).Add(u); if (card.AaHeli) b.AaHelis.Add(u); if (card.LrSam) b.LrSam.Add(u); if (card.Mortar) b.Mortars.Add(u); if ((card.Spaag || buy.Guard) && !buy.FrontAa) b.Spaag.Add(u);
                    if (card.Items != null && card.R == Role.Air) { PlaneGround[u] = card.Ground; PlaneAir[u] = card.AirMix; }
                }
                if (b.PendingRole == Role.AirAssault)
                {   // riders = the new units in this bot's cargo group; the rest is the helicopter
                    var cq = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "FACMDC" + b.Uid, CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
                    var cargo = new HashSet<int>(); var cr = bus.Gameplay.CountUnits.Invoke(ref cq); if (cr != null) foreach (var x in cr) cargo.Add(x);
                    foreach (var u in got) if (cargo.Contains(u)) tf.Riders.Add(u);
                }
                if (b.PendingRole == Role.Arty) Autofire(bus, b, got);
                if (b.PendingRole == Role.AA)
                {   // static or not: the unit's RadarAbilityComponent.IsStatic (dev.16: the card check missed IRIS-T SLM, NASAMS and S-300V4); the card if unreadable
                    ReadState(true); var mobile = new List<int>();
                    foreach (var u in got) { bool st = radars.TryGetValue(u, out var rs) ? rs.stat : card.StaticRadar; if (st) b.StaticRadar.Add(u); else mobile.Add(u); }
                    if (mobile.Count > 0) Radar(bus, b, mobile, true);
                }
                // squads of this buy = the new units in the bot's cargo group; the other unit is their vehicle or helicopter
                int ride = 0;
                if (buy.Ride != null)
                {
                    var iq = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "FACMDC" + b.Uid, CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
                    var ir = bus.Gameplay.CountUnits.Invoke(ref iq); var cargo = new HashSet<int>(); if (ir != null) foreach (var x in ir) cargo.Add(x);
                    foreach (var u in got) if (cargo.Contains(u)) b.Infantry.Add(u); else ride = u;
                    if (ride != 0) { if (buy.Ride.Role == AiUnit.CargoTruck) b.CargoTrucks.Add(ride); foreach (var u in got) if (b.Infantry.Contains(u)) b.HomeT[u] = ride; }   // each squad's own transport (re-board)
                }
                foreach (var u in got) if (u != ride) b.Counted[u] = card.U.Id;   // the ride is not a card of its own
                int squads = Math.Max(1, got.Count - (ride != 0 ? 1 : 0)); float ridePrice = ride != 0 ? buy.RidePrice > 0 ? buy.RidePrice : AiDeck.Price(buy.Ride) : 0f;
                foreach (var u in got)
                {
                    b.Value[u] = u == ride ? ridePrice : (buy.Cost - ridePrice) / squads;
                    if (tf.Riders.Contains(u)) { b.Units[u] = Role.Inf; continue; }
                    // the vehicle counts as an IFV or a transport in the mix, not as its squad's role
                    b.Units[u] = u == ride && b.PendingRole != Role.AirAssault ? (buy.Ride.Role == AiUnit.IFV || buy.RideArmed ? Role.Ifv : Role.Transport) : b.PendingRole; tf.Units.Add(u);
                }
                if (card.Swap > 0 && swapLogs < 10)
                    foreach (var u in got) { try { if (bus.Gameplay.GetUnitInfo.Invoke(u, out string name, out _)) { swapLogs++; Log($"bot {b.Uid}: unit-swap {card.U.Name} -> unit {card.Swap} requested; the game made '{name}'"); } } catch (Exception x) { Err("swap check", x); } }
                if (buy.Scout) { foreach (var u in got) { b.Units[u] = card.U.Type == 8 ? Role.Heli : Role.Recon; b.Scouts[u] = (-99f, Vector3.zero); } } else { tf.Front = buy.FrontAa; if (buy.For > 0 && !buy.FrontAa) foreach (var u in tf.Units) b.Army.Join(u, buy.For); if (buy.Req == null && !buy.Sent && !buy.FrontAa) foreach (var u in tf.Units) JoinLane(b, u, "new"); if (buy.FrontAa) foreach (var x in buy.Extra) if (x.R != Role.AA && x.UnitId != card.UnitId) tf.Mates[x.UnitId] = x.R; if (!(AiRules.AaHelis.On(b.Group.Plus) && card.AaHeli)) b.Forces.Add(tf); }
                b.Sink = null;
            }
        }
        if (b.Sink == null) Strays(bus, b, live); ReadRefunds();
        foreach (var u in b.Units.Keys.ToList()) if (!live.Contains(u))
            {   // lost or sold (FaTally counts the loss)
                {   // AI match report: losses by role and cause (units sold or sent home are Role.Other or a plane group marked Home first)
                    var lr = b.Units[u]; bool homePlane = lr == Role.Air && b.Forces.Any(f => f.Home && f.Units.Contains(u));
                    if (lr != Role.Other && !homePlane)
                    {
                        b.LostBy[lr.ToString()] = b.LostBy.GetValueOrDefault(lr.ToString()) + 1;
                        float tnow = Time.unscaledTime; if (lr is Role.Armor or Role.Ifv) LostExposed(b, u); if (lr == Role.Arty) GunLost(b, u, tnow);
                        if (lastRide.TryGetValue(u, out var rt) && tnow - rt < 3f) S(b, "squad_lost_aboard");
                        if (lr == Role.Air) { b.PlanesLost.Add(tnow); FighterLost(b, u); } if (threatAt.TryGetValue(u, out float backed) && tnow - backed < 30f) S(b, "tank_threat_lost_30s");
                        if (lr == Role.Air && letGo.TryGetValue(u, out var gone)) S(b, tnow - gone.at <= 20f ? "plane_lost_within_20s_of_release" : "plane_lost_later_than_20s_after_release"); if (lr == Role.Air) S(b, lastFuel.TryGetValue(u, out var lf) && lf < 0.03f ? "plane_lost_out_of_fuel" : "plane_lost");
                        if (lr == Role.Supply) S(b, b.DroppedAt.ContainsKey(u) ? "truck_lost_after_drop" : "truck_lost_before_drop");
                        if (b.Retreating.ContainsKey(u)) S(b, "lost_while_retreating");
                    }
                    if (b.LrSam.Contains(u)) SamLook(b, u, 0f, Time.unscaledTime, true); PlaneGone(b, u, Time.unscaledTime); LegGone(b, u, Time.unscaledTime); HomeEnd(b, u, Time.unscaledTime);
                    lastRide.Remove(u); lastFuel.Remove(u);
                }
                Gone(b, u); b.LastPos.Remove(u); b.TruckHold.Remove(u);
                b.Units.Remove(u); b.Value.Remove(u); b.Infantry.Remove(u); b.StaticRadar.Remove(u); b.DropAt.Remove(u); b.UnloadAt.Remove(u); b.SeadPlanes.Remove(u); b.StrikePlanes.Remove(u); b.GunPlanes.Remove(u); b.CoverPlanes.Remove(u); b.CoverHelis.Remove(u); b.AaHelis.Remove(u); PlaneGround.Remove(u); PlaneAir.Remove(u); b.SupplyTo.Remove(u); b.AmmoFull.Remove(u); b.CarrierHp.Remove(u); b.TruckLoaded.Remove(u); b.DroppedAt.Remove(u); b.MaxHp.Remove(u); b.Retreating.Remove(u); b.Range.Remove(u); b.SmokeAt.Remove(u); b.Dying.Remove(u); b.RetreatSmoke.Remove(u); b.SmokeOrdered.Remove(u); b.SprintAt.Remove(u); b.CargoTrucks.Remove(u); b.Cover.Remove(u); b.RadarDry.Remove(u); b.PickupFollow.Remove(u); b.HomeT.Remove(u); b.PullBack.Remove(u); b.LrSam.Remove(u); b.Spaag.Remove(u); b.RepairAt.Remove(u); b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u); b.ArtyDry.Remove(u); b.OutAt.Remove(u); b.WasAboard.Remove(u); b.TruckHolds.Remove(u); b.Bombs.Remove(u); b.Garrison.Remove(u); b.Watch.Remove(u); b.RadarNo.Remove(u); b.RadarOnAt.Remove(u); hunted.Remove(u);
            }
        foreach (var tf in b.Forces) { tf.Units.RemoveAll(u => !b.Units.ContainsKey(u)); }
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.AirAssault && f.Units.Count == 0).ToList())
        {   // helicopter lost: the surviving riders become a normal infantry task force
            tf.Riders.RemoveAll(u => !b.Units.ContainsKey(u));
            if (tf.Riders.Count > 0) { var inf = new TaskForce { Kind = Role.Inf }; inf.Units.AddRange(tf.Riders); b.Forces.Add(inf); }
        }
        b.Forces.RemoveAll(tf => tf.Units.Count == 0);
        // one ground force per bot: its battle group (AiOps). Helicopters join small forces; planes stay on their own (a new bomber that
        // joined an old plane went home with it when that one was low on fuel: tracked match 4).
        var line = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).ToList();
        foreach (var f in line.Skip(1)) { line[0].Units.AddRange(f.Units); b.Forces.Remove(f); }
        foreach (var small in b.Forces.Where(f => f.Kind is Role.Heli && f.Units.Count < 4).ToList())
        {
            var into = b.Forces.FirstOrDefault(f => f != small && f.Kind == small.Kind && f.Units.Count + small.Units.Count <= 10); if (into == null) continue;
            into.Units.AddRange(small.Units); b.Forces.Remove(small);
        }
    }

    // Artillery is fired by vanilla's artillery AI (AiArtillerySystem: enemy groups and counter-battery spots from AiTargetDetectionSystem,
    // targets by value, relocation after firing), switched on per unit with the vanilla ArtilleryAutofire ability, as a player's auto-fire
    // toggle does (VANILLA-AI.md; Lateralus 17 Dec "queue your recommendations"). The commander only places artillery behind the front.
    static int artyLogs;
    static void Autofire(EcsEventBus bus, Bot b, Il2CppSystem.Collections.Generic.List<int> got)
    {
        var ids = new List<int>(); foreach (var u in got) ids.Add(u);
        try
        {
            CmdAbility(bus, Ints(ids), NodeAbilityEnum.ArtilleryAutofire, true, true);
            if (artyLogs++ < 3) Log($"bot {b.Uid}: artillery auto-fire on for [{string.Join(",", ids)}] (vanilla artillery AI)");
        }
        catch (Exception e) { Err("autofire", e); }
    }
    // AA radar on (dev.11 test: "they never turn the radar on their anti-air on"); vanilla Skirmish scripts switch it on for their AA groups
    // (setAbilityState Radar, 90 times in Kadaga, Ruda and Airport Skirmish)
    static int radarLogs;
    static void Radar(EcsEventBus bus, Bot b, Il2CppSystem.Collections.Generic.List<int> got, bool on)
    {
        var ids = new List<int>(); foreach (var u in got) ids.Add(u); Radar(bus, b, ids, on);
    }
    static void Radar(EcsEventBus bus, Bot b, List<int> ids, bool on)
    {
        if (ids.Count == 0) return;
        try
        {
            CmdAbility(bus, Ints(ids), NodeAbilityEnum.Radar, on, true);
            if (radarLogs++ < 8) Log($"bot {b.Uid}: AA radar {(on ? "on" : "off")} for [{string.Join(",", ids)}]{(b.StaticRadar.Contains(ids[0]) ? " (static radar)" : "")}");
        }
        catch (Exception e) { Err("radar", e); }
    }
    // Static radars (ability IsRadarStatic: "Radar SHORAD Static", "Radar LongRange Static") work only when the unit stands still; mobile
    // ones (IsRadar, not static) work on the move. Read from the unit's default, active and listed abilities.
    static bool HasStaticRadar(Units u)
    {
        try
        {
            if (u.DefaultAbilities != null && u.DefaultAbilities.IsRadar && u.DefaultAbilities.IsRadarStatic) return true;
            if (u.ActiveAbilities != null && u.ActiveAbilities.IsRadar && u.ActiveAbilities.IsRadarStatic) return true;
            if (u.Abilities != null) foreach (var a in u.Abilities) if (a != null && a.IsRadar && a.IsRadarStatic) return true;
        }
        catch { }
        return false;
    }
    // ---- what the game itself says about riders and radars (dev.16 test, Lateralus 19 Dec: "the AI still doesn't seem to want to unload
    // infantry or turn radar AA on") ----
    // CountUnits with IncludeCargo off still returns riders sitting in a vehicle: GameplayService.OnCountUnitsBuffer (0x203F60, build 27471703)
    // only ADDS each container's UnitsInside when IncludeCargo is on; its base list already holds them. So in dev.16 every air assault
    // "landed" 6 s after its order and its helicopter was sold, and the minute report showed riders as on foot. The game's components say it
    // instead: LoadedComponent on a rider (ContainerEntity = its vehicle) and RadarAbilityComponent on a radar unit (Active, RequestedActive,
    // IsStatic), matched to script UIDs by EditorObjectDataComponent.UID. One pass over the units, at most once a second; if a component
    // cannot be read, this turns itself off with one log line and the old CountUnits checks are used.
    static Il2CppDefaultEcs.EntitySet unitSet; static IntPtr unitSetWorld; static bool stateBroken; static float stateAt = -9f; static int stateLogs;
    static readonly Dictionary<int, int> aboard = new();   // rider UID -> its vehicle's UID (0 = vehicle not found)
    static readonly Dictionary<int, (bool on, bool asked, bool stat)> radars = new();
    // plane fuel, 0..1 (FuelComponent CurrentFuel / MaxFuel; dev.19 test: the script fuel query GetUnitsFuel never fell, so no bot plane was ever
    // sent home for fuel and 14 ran dry in one match)
    static int outOfRangeLogs;
    static void S(Bot b, string key, int n = 1) => b.Stat[key] = b.Stat.GetValueOrDefault(key) + n;   // AI match report counters
    static readonly Dictionary<int, float> lastRide = new(), lastFuel = new();
    static readonly Dictionary<int, Il2CppDefaultEcs.Entity> entByUid = new();
    // Supply drop (Lateralus 19 Dec: "I have yet to ever see a bot actually unload supplies from a cargo vehicle"). The script unload order
    // (UnloadCommandData) only unloads riders. The vanilla AI's own call for supply is LuaUnit.UnloadSupplyAtPoint(position, range): it gives the
    // unit an UnloadCommand built with supplyOnlyUnload = true at a random point within range of the position (read from GameAssembly,
    // 27387233 RVA 0x2652F0); the truck drives there and drops its cargo as a supply cache. Same call here, through a LuaUnit handle.
    static Il2CppBrokenArrow.Client.Ecs.Utils.EntitiesHelper entHelper; static bool dropBroken; static int dropFails; static int supDropLogs;   // own log budget: in dev.22 the shared supply budget hid all but 3 drop lines
    static bool DropSupply(int uid, Vector3 at, int range)
    {
        if (dropBroken) return false;
        try
        {
            if (!entByUid.TryGetValue(uid, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>()) return false;
            if (entHelper == null || entHelper.WasCollected) GameServices.TryGetService(out entHelper, false);
            if (entHelper == null) return false;
            var ud = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.UnitData;
            new Il2CppBrokenArrow.MissionEditor.LuaBridge.LuaUnit(uid, e, ud, entHelper).UnloadSupplyAtPoint(at, range);
            return true;
        }
        catch (Exception ex) { if (dropFails++ >= 3) dropBroken = true; Log("supply drop order failed: " + (ex.InnerException ?? ex).Message); return false; }
    }   // last time a unit was seen aboard, last fuel ratio (for loss causes)
    // Contacts (Lateralus 19 Dec: "just relying on zones seems insufficient to me"): what each side's units are fighting, from live combat
    // state, every 2 s: every enemy unit a weapon of that side is targeting (its units see it), and every enemy shooter aiming at one of that
    // side's units from within its round's range. Kept per 150-unit map cell for 60 s. Threats() adds them to the contested zones and the
    // engine's groups (empty most of the time in dev.20).
    static readonly Dictionary<string, Dictionary<long, (Vector3 at, float t)>> contacts = new(); static float contactAt; static bool contactBroken; static int contactLogs;
    static void AddContact(string side, Vector3 at, float now)
    {
        if (!contacts.TryGetValue(side, out var d)) contacts[side] = d = new();
        long k = ((long)Mathf.RoundToInt(at.x / 150f) << 32) ^ (uint)Mathf.RoundToInt(at.z / 150f); d[k] = (at, now);
    }
    static void Contacts(Dictionary<long, Il2CppDefaultEcs.Entity> entOf, float now)
    {
        if (contactBroken || weaponSet == null || now - contactAt < 2f) return; contactAt = now;
        try
        {
            var wl = weaponSet._entities; int wn = Math.Min(weaponSet.Count, wl?.Length ?? 0); int added = 0;
            for (int i = 0; i < wn; i++)
            {
                var we = wl[i]; if (!we.IsAlive || !we.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent>()) continue;
                long tk = NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent, long>(we, "Target"); if (tk == 0 || !entOf.TryGetValue(tk, out var te)) continue;
                var wc = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.WeaponComponent>(we); if (wc == null) continue;
                var su = wc.GetUnitEntity(); if (!su.IsAlive || !su.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>() || !te.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>()) continue;
                var suc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su); var tuc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(te);
                // ground fighting only: aircraft, helicopters and missiles as shooter or target would mark the sky over the bot's own rear
                bool Air(Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent uc) { var ty = (int)(uc?.UnitData?.Type ?? 0); return (ty & (8 | 16 | 128 | 256 | 512)) != 0; }
                if ((int)(suc?.UnitData?.Type ?? 0) == 16 && (int)(tuc?.UnitData?.Type ?? 0) == 16 && suc.Owner?.TeamSide != tuc.Owner?.TeamSide && uidByEnt.TryGetValue(tk, out int hu)) hunted[hu] = now;   // plane on plane
                if (Air(suc) || Air(tuc)) continue;
                var so = suc?.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>();
                var to = tuc?.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>();
                if (so == null || to == null || so.TeamSide == to.TeamSide) continue;
                var sp = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(su, "Position");
                var tp = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(te, "Position");
                AddContact(so.TeamSide.ToString(), tp, now); added++;   // the shooter's side sees the target
                var am = wc.SelectedAmmunition; float range = am == null ? 0f : am.GroundRange > 0f ? am.GroundRange : Math.Max(am.LowAltRange, am.HighAltRange);
                if (range > 0f && Vector3.Distance(sp, tp) <= range && NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent, bool>(we, "CanAim"))
                    AddContact(to.TeamSide.ToString(), sp, now);        // the target's side is being engaged from there
            }
            foreach (var d in contacts.Values) foreach (var k in d.Where(kv => now - kv.Value.t > 60f).Select(kv => kv.Key).ToList()) d.Remove(k);
            if (contactLogs++ < 6 || contactLogs % 150 == 0) Log($"contacts: {added} targeted enemy units this pass; cells held: {string.Join(", ", contacts.Select(c => c.Key + " " + c.Value.Count))}");
        }
        catch (Exception e) { contactBroken = true; Log("contact reader off (threats use zones and engine groups only): " + (e.InnerException ?? e).Message); }
    }
    // The enemy picture (Lateralus 22 Dec 2026: "90% of the things I told you to improve never seem to actually take any effect in game"). Bombing runs,
    // anti-tank attacks, bomber purchases, dashes from armour and aircraft defence all wait for a known enemy group, and they used the engine's
    // AiTargetDetectionSystem groups. In his dev.34 match those were empty for his team in 6 of 8 minute reports: the engine only makes a group from
    // units within 60 of each other that cost 100 or more together. Now each side knows every enemy ground unit its units see (FogOfWarComponent.
    // VisibleTo, the game's own spotting, no cheating), for 30 s after it was last seen. Units within 300 of each other form a group. Pilots and crews
    // cost 0 and are left out. The engine's groups are used only when the spotting state cannot be read.
    static readonly Dictionary<string, float> planeSeenAt = new();   // by side: an enemy plane last seen
    static float Money(EcsEventBus bus, Bot o) { try { return bus.Gameplay.GetMoney.Invoke(o.Uid); } catch { return 0f; } }
    internal sealed class Seen { public Vector3 At, Vel; public float T, ByFar; public int Cost, Role, Uid, Type, Unit; public string Name = "", By = ""; }   // By, ByFar: what kind of our unit sees it and from how far (CommanderFireLog.cs)   // Unit and Name: the id of its card, for planes and squads, and its name, for planes
    static readonly Dictionary<string, Dictionary<long, Seen>> helos = new(); static readonly Dictionary<string, Dictionary<long, Seen>> seen = new(); static readonly Dictionary<long, (string side, int cost, int role, int type)> unitInfo = new();
    static readonly Dictionary<string, List<(Vector3 at, int cost, bool armour, int best)>> pictures = new(); static float pictureAt; static bool pictureBroken; static int pictureLogs;
    static void Picture(float now)
    {
        if (pictureBroken || unitSet == null || now - pictureAt < 2f) return; pictureAt = now;
        try
        {
            var list = unitSet._entities; int n = Math.Min(unitSet.Count, list?.Length ?? 0); int spotted = 0, ground = 0; SpotsBegin(); WorthBegin();
            for (int i = 0; i < n; i++)
            {
                var e = list[i]; if (!e.IsAlive) continue; long k = System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e);
                var u = Info(e, k); if (u.cost <= 0 || u.type is not (2 or 4 or 8 or 16) || u.side == "") continue; if (u.type < 8) ground++; SpotsAlive(e, k, u); WorthAdd(e, k, u);
                if (!e.Has<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.FogOfWarComponent>()) continue;
                var to = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.FogOfWarComponent>(e).VisibleTo; if (to == null || to.Count == 0) continue;
                string by = "", eye = ""; float eyeFar = 0f; foreach (var o in to) { var oe = o; if (!oe.IsAlive) continue; var oi = Info(oe, System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref oe)); if (oi.side != "" && oi.side != u.side) { by = oi.side; if (u.type < 8 && oe.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>() && e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>()) { eye = LogKind(oi.role, oi.type); eyeFar = Flat(NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(oe, "Position"), NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position")); } break; } }
                if (by == "") continue; SightWatch.Saw(by, now); if (by == llmSide) Spotted(e, k, u, now);
                if (u.type >= 8) { if (u.type == 16) planeSeenAt[by] = now; var sky = u.type == 8 ? helos : jets; if (!sky.TryGetValue(by, out var hd)) sky[by] = hd = new(); var card = u.type == 16 ? NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.UnitData : null; hd[k] = new Seen { At = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position"), T = now, Cost = u.cost, Role = u.role, Type = u.type, Unit = card?.Id ?? 0, Name = card?.HUDName ?? "" }; continue; }   // helicopters and planes apart: only the LLM's team reads them
                spotted++;
                if (!seen.TryGetValue(by, out var d)) seen[by] = d = new();
                var pos = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position"); var vel = d.TryGetValue(k, out var was) && now - was.T is > 0.5f and < 7f ? (pos - was.At) / (now - was.T) * 0.6f + was.Vel * 0.4f : Vector3.zero;
                d[k] = new Seen { At = pos, Vel = vel, T = now, Cost = u.cost, Role = u.role, Uid = uidByEnt.GetValueOrDefault(k), Type = u.type, Unit = u.type == 2 ? CardOf(e, k) : 0, By = eye, ByFar = eyeFar };
            }
            var alive = new HashSet<long>(); for (int i = 0; i < n; i++) { var e = list[i]; if (e.IsAlive) alive.Add(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)); }
            SpotsEnd(now, alive); SightWatch.Tick(now, unitSet, e => unitInfo.TryGetValue(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e), out var i) ? i.side : "");
            foreach (var hd in helos.Values.Concat(jets.Values)) foreach (var k in hd.Where(x => now - x.Value.T > 20f || !alive.Contains(x.Key)).Select(x => x.Key).ToList()) hd.Remove(k);
            foreach (var (side, d) in seen)
            {
                foreach (var k in d.Where(x => now - x.Value.T > 75f || !alive.Contains(x.Key)).Select(x => x.Key).ToList()) d.Remove(k);
                var groups = new List<(Vector3 at, int cost, bool armour, int best)>(); var left = d.Values.Where(x => now - x.T <= 30f).OrderByDescending(x => x.Cost).ToList();   // battle groups remember 75 s (Known)
                while (left.Count > 0)
                {
                    var c = left[0]; var near = left.Where(x => Flat(x.At, c.At) < 300f).ToList(); left.RemoveAll(near.Contains);
                    var mid = Vector3.zero; foreach (var x in near) mid += x.At; mid /= near.Count;
                    var target = near.Where(x => x.Uid > 0).OrderByDescending(x => x.Role is >= 30 and < 40 ? x.Cost / 2 : x.Cost).FirstOrDefault();   // a vehicle before a squad of the same value
                    groups.Add((mid, near.Sum(x => x.Cost), near.Any(x => x.Role is AiUnit.Tank or AiUnit.IFV), target?.Uid ?? 0));
                }
                pictures[side] = groups;
            }
            if (pictureLogs++ < 4 || pictureLogs % 60 == 0) Log($"enemy picture: {spotted} of {ground} ground units spotted now; known: {string.Join(", ", seen.Select(x => $"{x.Key} {x.Value.Count} units in {pictures.GetValueOrDefault(x.Key)?.Count ?? 0} groups"))}");
        }
        catch (Exception e) { pictureBroken = true; pictures.Clear(); Log("enemy picture off (the engine's enemy groups are used): " + (e.InnerException ?? e).Message); }
    }
    static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
    static (string side, int cost, int role, int type) Info(Il2CppDefaultEcs.Entity e, long k)
    {
        if (unitInfo.TryGetValue(k, out var i)) return i; i = ("", 0, 0, 0);
        if (e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>())
        {
            var u = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e); var o = u.Owner; var d = u.UnitData;
            if (o != null && d != null) i = (o.TeamSide.ToString(), IsPilot(d.Id) ? 0 : d.Cost, (int)d.Role, (int)d.Type); else return i;
            // test only: do units shoot at pilots by themselves when a pilot is worth something? (cost 0 since 16 Dec 2026; the game drops targets whose value, cost x damage, is not above 0)
            if (offlineTest && IsPilot(d.Id) && d.Cost == 0) { d.Cost = 10; Log($"test: pilot unit {d.Id} costs 10"); }   // not set up yet: asked again next time
        }
        return unitInfo[k] = i;
    }
    static readonly Dictionary<int, float> fuelRatio = new(), fuelRed = new(), tankOf = new(); static readonly HashSet<int> cruisers = new(); static bool fuelBroken; static int fuelLogs;
    static readonly Dictionary<int, float> cargoKg = new();
    static readonly Dictionary<int, int> seatsOf = new(), unitIdOf = new();   // bot units: infantry seats (UnitData.InfantrySlots), unit id   // cargo truck UID -> supply aboard (SupplyCargoComponent.CurrentWeight)
    static Il2CppDefaultEcs.EntitySet cargoSet; static bool cargoBroken;
    // Supply caches on the ground (SupplyDataComponent on an entity that is not a unit; the pools FREEDOM_ARROW_SUPPLY_WATCH logs): place and kg
    // left. Offline test 20 Dec: after a 15,000 kg drop the bot bought the next truck 12 s later, because the stock came from the script
    // query GetSuppliesCount, which did not return the kg in the caches. The stock is now read from the caches themselves.
    static Il2CppDefaultEcs.EntitySet cacheSet; static bool cacheBroken; static readonly List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> caches = new(); static int cacheLogs;
    static bool CachesKnown => !cacheBroken && cacheSet != null;
    static float CacheKg(Vector3 at, float within, out int n)
    {
        float kg = 0f; n = 0;
        foreach (var c in caches) if (Vector3.Distance(new Vector3(c.at.x, 0, c.at.z), new Vector3(at.x, 0, at.z)) < within) { kg += c.kg; n++; }
        return kg;
    }
    // The bot's supply dumps: every cache with 50 kg or more on its side of the front (up to 300 past it) with no known enemy within 700. The dumps of
    // its teammates count too: any unit of the team can use them.
    static List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> Dumps(Bot b)
    {
        var axis = b.EnemySpawn - b.Spawn; axis.y = 0f; float len = axis.magnitude; if (len < 100f) return new(); var dir = axis / len; float front = Math.Max(0.1f, b.FrontShare) * len + 300f; var th = Threats(b);
        return caches.Where(c => c.kg >= 50f && Vector3.Dot(c.at - b.Spawn, dir) <= front && !th.Any(g => Flat(g, c.at) < 700f)).ToList();
    }
    // where a unit goes to repair or re-arm: the nearest dump with 300 kg or more, else the nearest one; none: the depot, where the next truck drops
    // need: kg of ammunition the unit is short of (the LLM's team, 0 = repair). Osama 23 Dec 2026, match g29: "AA is not getting rearmed": all three Patriots went to the nearest dump, it had 313 kg, a full load is 1,000-2,000
    static Vector3 RepairSpot(Bot b, Vector3 from, out string what, out Il2CppDefaultEcs.Entity dump, float need = 0f, int gun = 0)
    {
        dump = default; var l = Dumps(b); var big = l.Where(c => c.kg >= 300f).ToList(); if (big.Count > 0) l = big; if (gun != 0 && FreeDumps(b, gun) is { Count: > 0 } free) l = free;   // gun: one gun at a dump (gun_dump)
        if (need > 0f && l.Count > 0) { var full = l.Where(c => c.kg >= Math.Min(need, 2000f)).ToList(); l = full.Count > 0 ? full : new() { l.OrderByDescending(c => c.kg).First() }; }
        if (l.Count == 0) { what = "the depot (no supply dump yet: waits for the next truck)"; return b.Depot; }
        var best = l.OrderBy(c => Flat(c.at, from == Vector3.zero ? b.Depot : from)).First(); if (OwnLane(b) && Tune.LaneRepair.For(b.Uid) >= 0.5f && from != Vector3.zero) best = LaneDump(b, l, best, from); dump = best.e; what = $"a supply dump {Flat(best.at, from):0} away ({best.kg:0} kg)"; return best.at;
    }
    static Il2CppDefaultEcs.EntitySet weaponSet; static bool aimBroken; static readonly Dictionary<int, string> aimedAt = new();   // loaded transport UID -> the enemy unit aiming at it
    static void ReadState(bool force = false)
    {
        float now = Time.unscaledTime; if (stateBroken || (!force && now - stateAt < 1f)) return; stateAt = now;
        aboard.Clear(); entByUid.Clear(); radars.Clear(); cargoKg.Clear(); aimedAt.Clear(); aimFrom.Clear(); dangers.Clear(); fuelRatio.Clear(); fuelRed.Clear(); tankOf.Clear(); cruisers.Clear(); seatsOf.Clear(); unitIdOf.Clear();
        try
        {
            var world = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext; if (world == null || world._isDisposed) return;
            if (unitSetWorld != world.Pointer)
            {
                if (!NativeEcs.Compiled<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>() || !NativeEcs.Compiled<Il2CppBrokenArrow.Client.Ecs.Transports.Components.LoadedComponent>()
                    || !NativeEcs.Compiled<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent>())
                { stateBroken = true; Log("unit state off: EditorObjectData / Loaded / RadarAbility component reader not compiled; riders and radars use CountUnits as before"); return; }
                try { unitSet?.Dispose(); } catch { }
                unitSet = world.GetEntities().With<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>().AsSet(); unitSetWorld = world.Pointer;
                try { cargoSet?.Dispose(); } catch { }
                cargoSet = null;
                try { cacheSet?.Dispose(); } catch { }
                cacheSet = null; caches.Clear(); seen.Clear(); pictures.Clear(); unitInfo.Clear(); uidByEnt.Clear();
                try { if (!cacheBroken) cacheSet = world.GetEntities().With<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent>().AsSet(); }
                catch (Exception e) { cacheBroken = true; Log("supply cache reader off (the depot stock is what the trucks dropped): " + e.Message); }
                try { weaponSet?.Dispose(); } catch { }
                weaponSet = null;
                try { if (!aimBroken) weaponSet = world.GetEntities().With<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.WeaponComponent>().AsSet(); }
                catch (Exception e) { aimBroken = true; Log("aim reader off (transports unload by distance and damage only): " + e.Message); }
                try { if (!cargoBroken && NativeEcs.Compiled<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyCargoComponent>()) cargoSet = world.GetEntities().With<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyCargoComponent>().AsSet(); }
                catch (Exception e) { cargoBroken = true; Log("supply cargo reader off (trucks' supply unknown; the player's total is used): " + e.Message); }
                Log("unit state on: riders from LoadedComponent, radars from RadarAbilityComponent (Active, RequestedActive, IsStatic)");
            }
            var list = unitSet._entities; int n = Math.Min(unitSet.Count, list?.Length ?? 0);
            var planeUids = new HashSet<int>(); foreach (var bb in bots) foreach (var f in bb.Forces) if (f.Kind == Role.Air) foreach (var u in f.Units) planeUids.Add(u);
            var botUids = new HashSet<int>(); foreach (var bb in bots) foreach (var u in bb.Units.Keys) botUids.Add(u);
            var uidOf = new Dictionary<long, int>(); var entOf = new Dictionary<long, Il2CppDefaultEcs.Entity>(); var riders = new List<(int uid, long box)>();
            for (int i = 0; i < n; i++)
            {
                var e = list[i]; if (!e.IsAlive || !e.Has<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent>()) continue;
                int uid = NativeEcs.Field<Il2CppBrokenArrow.MissionEditor.Components.EditorObjectDataComponent, int>(e, "UID");
                long ek = System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e); uidOf[ek] = uid; entOf[ek] = e; entByUid[uid] = e; uidByEnt[ek] = uid;
                if (e.Has<Il2CppBrokenArrow.Client.Ecs.Transports.Components.LoadedComponent>())
                    riders.Add((uid, NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.LoadedComponent, long>(e, "ContainerEntity")));
                if (botUids.Contains(uid))
                {
                    var ud = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.UnitData;
                    if (ud != null) { if (!armourOf.ContainsKey(uid) && ud.Armor != null) { var ar = ud.Armor; armourOf[uid] = (ar.KinArmorFront, ar.HeatArmorFront, ar.HeatArmorTop, ar.KinArmorTop, ar.MaxHealthPoints); } unitIdOf[uid] = ud.Id; if (ud.InfantrySlots > 0) seatsOf[uid] = ud.InfantrySlots; }
                }
                if (!fuelBroken && planeUids.Contains(uid) && e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.FuelComponent>())
                {
                    try
                    {
                        var fc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.FuelComponent>(e);
                        float max = fc.MaxFuel, cur = fc.CurrentFuel; bool inf = fc.InfiniteFuel.Value;
                        if (!inf && max > 0f) { fuelRatio[uid] = Mathf.Clamp01(cur / max); fuelRed[uid] = fc.RatioRed; tankOf[uid] = max; lastFuel[uid] = fuelRatio[uid]; }
                        if (fuelLogs++ < 6) Log($"fuel reader: plane {uid} {cur:0.##} of {max:0.##} (ratio field {fc.RatioCurrent:0.##}){(inf ? ", infinite" : "")}");
                    }
                    catch (Exception fe) { fuelBroken = true; Log("fuel reader off (planes return on ammo only): " + (fe.InnerException ?? fe).Message); }
                }
                if (e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent>())
                    radars[uid] = (NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "<Active>k__BackingField"),
                        NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "RequestedActive"),
                        NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "IsStatic"));
            }
            // LoadedComponent is on squads in a building as well (its container is then the building, no unit). Until 22 Dec 2026 they counted as aboard, and
            // nothing here orders a squad that is aboard: every squad that went into a building stayed there for the rest of the match (tracked match 2)
            garrisoned.Clear(); foreach (var (uid, box) in riders) if (uidOf.TryGetValue(box, out var c) && c != 0) { aboard[uid] = c; lastRide[uid] = now; } else garrisoned.Add(uid);
            // Who is aiming at a loaded transport (Lateralus 19 Dec: "The ideal safeguard would be if the bot can detect when a weapon is being
            // aimed, but only if the tank/atgm is in range"): an enemy weapon whose TargetComponent.Target is the transport, that can aim at it
            // now (CanAim) and is aiming or has aimed (AimingComponent / AimedComponent), and whose unit is within the round's range (measured). Any weapon (Lateralus 19 Dec:
            // "it shouldn't just be tank guns/atgm, it should be for any weapon").
            var footInf = new HashSet<int>(); foreach (var bb in bots) foreach (var u in bb.Infantry) if (!aboard.ContainsKey(u)) footInf.Add(u);   // smoke: squads on foot too
            Contacts(entOf, now); Picture(now);
            if (weaponSet != null && !aimBroken && (aboard.Count > 0 || footInf.Count > 0 || botUids.Count > 0))
            {
                try
                {
                    var carrierKey = new Dictionary<long, int>(); var loaded = new HashSet<int>(aboard.Values); var cars = new HashSet<int>(); foreach (var bb in bots) foreach (var (u, r) in bb.Units) if (!bb.Infantry.Contains(u) && r is not (Role.Air or Role.Heli or Role.AirAssault or Role.Other)) cars.Add(u);
                    var plusPlanes = new HashSet<int>(); foreach (var bb in bots) if (AiRules.PlaneRuns.On(bb.Group.Plus)) foreach (var (u, r) in bb.Units) if (r == Role.Air) plusPlanes.Add(u);
                    foreach (var kv in uidOf) if (loaded.Contains(kv.Value) || footInf.Contains(kv.Value) || cars.Contains(kv.Value) || plusPlanes.Contains(kv.Value)) carrierKey[kv.Key] = kv.Value;
                    var wl = weaponSet._entities; int wn = Math.Min(weaponSet.Count, wl?.Length ?? 0);
                    for (int i = 0; i < wn && carrierKey.Count > 0; i++)
                    {
                        var we = wl[i]; if (!we.IsAlive || !we.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent>()) continue;
                        long tk = NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent, long>(we, "Target");
                        if (!carrierKey.TryGetValue(tk, out int tu)) continue;
                        if (!NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.TargetComponent, bool>(we, "CanAim")) continue;
                        if (!we.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AimingComponent>() && !we.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.AimedComponent>()) continue;
                        var wc = NativeEcs.Read<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.WeaponComponent>(we);
                        var am = wc?.SelectedAmmunition;   // any weapon counts (Lateralus 19 Dec)
                        // in range, measured (Lateralus 19 Dec, dev.19 test: "the pilots only have sub machine guns and there is no way those sub machine
                        // guns were in range to fire. So the range check is not working"): CanAim and the aiming components alone do not prove range,
                        // so the shooter unit must be within its selected round's ground range (table units = world units) of the target
                        if (am == null || wc == null) continue;
                        var su = wc.GetUnitEntity(); if (!su.IsAlive || !su.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>() || !entOf.TryGetValue(tk, out var te)) continue;
                        float range = plusPlanes.Contains(tu) ? Math.Max(am.LowAltRange, am.HighAltRange) * (Tune.AimReach > 1f && (int)(NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData?.Role ?? 0) == AiUnit.LRSAM ? Tune.AimReach : 1f) : am.GroundRange > 0f ? am.GroundRange : Math.Max(am.LowAltRange, am.HighAltRange);
                        var from = NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(su, "Position");
                        float dist = Vector3.Distance(from,
                            NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(te, "Position"));
                        if (range <= 0f || dist > range) { if (outOfRangeLogs++ < 6) Log($"aim ignored: {am.Name} aiming at {tu} from {dist:0}, its range is {range:0}"); continue; }
                        if (plusPlanes.Contains(tu)) { var sud = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData; if ((int)(sud?.Type ?? 0) == 16) AimedByPlane(tu, System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref su), from, sud?.HUDName ?? "enemy plane", now); planeAimed[tu] = (now, (int)(NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData?.Role ?? 0), $"{am.Name} at {dist:0} of {range:0}"); continue; }
                        if (cars.Contains(tu)) { int by = (int)(NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData?.Type ?? 0); if (by is not (8 or 16)) { bool armour = Danger(tu, am, from, dist, range, by == 2); Aims(tu, su, am, from, dist, range, by == 2, armour); } if (!loaded.Contains(tu)) continue; }
                        else if (Keeping && footInf.Contains(tu)) Aims(tu, su, am, from, dist, range, false, false);
                        if (footInf.Contains(tu) && (!aimFrom.TryGetValue(tu, out var af) || dist < af.dist) && (int)(NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData?.Type ?? 0) is not (8 or 16)) aimFrom[tu] = (from, dist, range, $"{am.Name} at {dist:0} of {range:0}", (int)(NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(su)?.UnitData?.Type ?? 0) == 2);
                        if (!aimedAt.ContainsKey(tu)) aimedAt[tu] = $"{am.Name} at {dist:0} of {range:0}";
                    }
                }
                catch (Exception e) { aimBroken = true; aimedAt.Clear(); Log("aim reader off (transports unload by distance and damage only): " + (e.InnerException ?? e).Message); }
            }
            if (cargoSet != null && !cargoBroken)
            {
                try
                {
                    var cl = cargoSet._entities; int cn = Math.Min(cargoSet.Count, cl?.Length ?? 0);
                    for (int i = 0; i < cn; i++)
                    {
                        var e = cl[i]; if (!e.IsAlive) continue;
                        long t = NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyCargoComponent, long>(e, "_transportEntity");
                        if (uidOf.TryGetValue(t, out int tu)) cargoKg[tu] = cargoKg.GetValueOrDefault(tu) + NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyCargoComponent, float>(e, "_currentWeight");
                    }
                }
                catch (Exception e) { cargoBroken = true; cargoKg.Clear(); Log("supply cargo reader off (trucks' supply unknown; the player's total is used): " + (e.InnerException ?? e).Message); }
            }
            if (cacheSet != null && !cacheBroken)
            {
                try
                {
                    caches.Clear(); var sl = cacheSet._entities; int sn = Math.Min(cacheSet.Count, sl?.Length ?? 0);
                    for (int i = 0; i < sn; i++)
                    {
                        var e = sl[i]; if (!e.IsAlive || e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>() || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent>()) continue;
                        if (NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent, bool>(e, "InfinityPoints")) continue;
                        caches.Add((NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position"), NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent, float>(e, "_currentPoints"), e));
                    }
                }
                catch (Exception e) { cacheBroken = true; caches.Clear(); Log("supply cache reader off (the depot stock is what the trucks dropped): " + (e.InnerException ?? e).Message); }
            }
            if (stateLogs++ < 3) Log($"unit state: {n} units, {aboard.Count} aboard a vehicle, {radars.Count} with a radar ({radars.Count(r => r.Value.on)} on)");
        }
        catch (Exception e) { stateBroken = true; aboard.Clear(); radars.Clear(); Log("unit state off (riders and radars use CountUnits as before): " + (e.InnerException ?? e).Message); }
    }
    static bool Aboard(int uid) => aboard.ContainsKey(uid);
    static readonly HashSet<int> garrisoned = new();

    // Radar keeper: every order pass, each AA radar the game shows off (not Active, not RequestedActive) is switched on, a mobile one at once,
    // a static one only once its move is done (Home). dev.16 measured (aa-targeting log): DT-30AA, Shilka,
    // M-SHORAD and PAC-2 had the radar on 80-98 % of samples; IRIS-T SLM, NASAMS, Buk M2 and S-300V4 1 of ~2,900: their one switch-on came
    // at spawn, the drive out turned it off and nothing switched it on again.
    static int keepLogs;
    static void KeepRadars(EcsEventBus bus, Bot b)
    {
        if (stateBroken) return;
        var on = new List<int>(); var off = new List<int>(); var rearm = new List<int>();
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.AA))
            foreach (var u in tf.Units)
            {
                if (!radars.TryGetValue(u, out var r)) continue;
                if (r.stat) b.StaticRadar.Add(u);
                // out of ammo: radar off, so it is not a free SEAD target (Lateralus 19 Dec); back on once resupplied
                bool dry = false;   // under 60 %: a full one that is still loading its tubes reads "main weapon empty" too
                try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); dry = !a.InfiniteAmmo && (a.AmmoCostPercents <= 0 || (a.MainWeaponEmpty && a.AmmoCostPercents < 60)); } catch { }   // main weapon (the missiles): a machine gun left aboard kept the radar on (Lateralus 21 Dec 2026)
                if (dry)
                {   // out of missiles: radar off, then to a supply dump to re-arm (tracked match 3: four of eight long-range SAMs stood empty for the last 6 min)
                    b.RadarDry.Add(u); if (r.on || r.asked) off.Add(u);
                    if (Time.unscaledTime - b.RadarAsk.GetValueOrDefault(u, -99f) > 20f) { b.RadarAsk[u] = Time.unscaledTime; if (CachesKnown && Dumps(b).Sum(c => c.kg) >= 300f) rearm.Add(u); }
                    continue;
                }
                b.RadarDry.Remove(u);
                // on for 12 s = it works. Refused radars flash on for a moment and drop out again (tracked match 6), so one "on" proves nothing
                if (!r.on) b.RadarOnAt.Remove(u); else if (!b.RadarOnAt.TryGetValue(u, out float onAt)) b.RadarOnAt[u] = Time.unscaledTime; else if (Time.unscaledTime - onAt > 12f) b.RadarNo.Remove(u);
                if (r.on || r.asked) continue;
                if (r.stat && !tf.Home) continue;   // a static radar waits for its move to finish (every support force moves first)
                if (Time.unscaledTime - b.RadarAsk.GetValueOrDefault(u, -99f) < 20f) continue; b.RadarAsk[u] = Time.unscaledTime;   // one order every 20 s: ordered every second (217 times in the first tracked match) an HQ-9's radar never came on
                if (r.stat)
                {   // BaseMoveCommand.InitMovement switches a static radar off each time a move starts, and nothing else does (GameAssembly: callers of RadarAbilityComponent.
                    // SwitchRadarState). The group move (MoveComplex) of our parking order starts again and again while the vehicle is not within 60 of its point, so a
                    // SAM that could not quite get there never kept its radar (33-48 % of the time in tracked matches 1-8). First pass: that order is ended with one to
                    // the spot it stands on; next pass: radar on. Still refused after two rounds: it parks somewhere else.
                    int no = b.RadarNo[u] = b.RadarNo.GetValueOrDefault(u) + 1;
                    if (no > 4) { b.RadarNo[u] = 0; tf.Shift = new Vector3(rng.Next(-250, 250), 0f, rng.Next(-250, 250)); tf.Wiggle = 0f; tf.OrderedAt = -99f; tf.Home = false; S(b, "radar_moved"); continue; }
                    if (no % 2 == 1)
                    {
                        var here = PosOf(u); if (here != Vector3.zero) MoveC(bus, new MoveComplexData { TargetVector = here, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive,
                            TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 80f, LimitSpeed = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9131 });
                        b.RadarAsk[u] = Time.unscaledTime - 14f; S(b, "radar_settle"); continue;   // the radar order follows in 6 s
                    }
                }
                on.Add(u);
            }
        if (off.Count > 0) { Radar(bus, b, off, false); if (keepLogs++ < 8) Log($"bot {b.Uid}: radar keeper: {off.Count} AA out of ammo, radar off [{string.Join(",", off)}]"); }
        foreach (var u in rearm) { string to = SendToDepot(bus, b, u, Time.unscaledTime, true); S(b, "aa_rearm"); if (Few(keepLogs++, 60)) Log($"bot {b.Uid}: AA {u} out of missiles: re-arms at {to}"); }
        if (on.Count == 0) return;
        b.RadarOns += on.Count;
        if (keepLogs++ < 8) Log($"bot {b.Uid}: radar keeper: {on.Count} AA radar(s) were off, switched on [{string.Join(",", on)}]");
        Radar(bus, b, on, true);
    }
    static string RadarState(Bot b)
    {
        if (stateBroken) return "?";
        int all = 0, lit = 0; foreach (var kv in b.Units) if (kv.Value == Role.AA && radars.TryGetValue(kv.Key, out var r)) { all++; if (r.on) lit++; }
        return $"{lit}/{all} on";
    }

    // Transports with riders (dev.16: riders never got out). The riders' own ride order and their transport's capture order went out in the
    // same pass and cancelled each other (log: the ride "finished" 1.3 s later with 0 unloaded), and the transport then drove into the zone
    // with its squad aboard. Now a loaded transport gets one order, a drive to the drop point, and the unload is ordered the vanilla Skirmish
    // AI way (BrokenArrowAI: explicit unload 180-700 m from the target): when it is within the drop range or its drive finishes. Once out,
    // the riders get the capture order like the rest of the task force. An unload is re-ordered at most every 20 s while riders stay aboard.
    const float DropRange = 450f, AtDropRange = 650f;
    static int dropLogs;
    // Vanilla group order (Lateralus 19 Dec: "Lets take these"): the Kadaga Skirmish assault groups move transport and infantry as one group
    // with TransportBehavior LoadInTransport and DuringRide UnloadWhenEngaged, so the riders get out by themselves when the group is engaged
    // and get back in for the group's next move. The transports and their riders get that one order; the commander's own unload rules
    // (drop range, damage, an enemy weapon in range aiming) still order the unload as before.
    static void Ride(EcsEventBus bus, Bot b, List<int> carriers, Vector3 at, float range, List<int> riders = null)
    {
        if (carriers.Count == 0) return;
        foreach (var c in carriers) b.DropAt[c] = (at, range);
        var units = new List<int>(carriers); if (riders != null) units.AddRange(riders.Where(r => !units.Contains(r)));
        MoveC(bus, new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
            TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9107 });
    }
    static void Unloads(EcsEventBus bus, Bot b, float now, HashSet<int> arrived = null)
    {
        if (stateBroken || b.DropAt.Count == 0) return;
        var loaded = new HashSet<int>(aboard.Values);
        foreach (var c in b.DropAt.Keys.ToList())
        {
            if (!loaded.Contains(c))
            {   // empty: riders are out (or lost). A cargo truck used as a transport (Lateralus 19 Dec: "the bot never seems to want to sell empty
                // cargo trucks (should sell when it has no supply inside and no infantry)") joins the supply run: drops any supply it carries at
                // the depot and is sold, or is sold at once when it carries none
                b.DropAt.Remove(c); b.UnloadAt.Remove(c);
                if (b.CargoTrucks.Contains(c) && b.Units.ContainsKey(c))
                {
                    foreach (var f in b.Forces) f.Units.Remove(c);
                    b.Units[c] = Role.Supply; b.TruckLoaded.Add(c); var stf = new TaskForce { Kind = Role.Supply, Support = true, StageAt = now }; stf.Units.Add(c); b.Forces.Add(stf);
                    if (Few(supplyLogs++, 12)) Log($"bot {b.Uid}: cargo truck {c} unloaded its riders: to the depot to drop its supply, then sold");
                }
                continue;
            }
            if (b.UnloadAt.TryGetValue(c, out var last) && now - last < 20f) continue;
            var (at, range) = b.DropAt[c]; float d = -1f; const bool hit = false;
            // AI audit (Lateralus 19 Dec "go"): rides use the engine's DuringRide UnloadWhenEngaged, so contact unloads happen there; the
            // commander's own damage and aim triggers are off and only the drop range / finished drive remain
            const bool aimed = false; string aimRound = "";
            if (!hit && !aimed && (arrived == null || !arrived.Contains(c)))
            {
                var one = new List<int> { c }; Vector3 pos;
                try { pos = bus.Gameplay.GetUnitListPosition.Invoke(Ints(one), true); } catch (Exception e) { Err("transport position", e); continue; }
                if (pos == Vector3.zero) continue;
                d = Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(at.x, 0, at.z)); if (d > range) continue;
            }
            b.UnloadAt[c] = now; b.Unloads++;
            int riders = aboard.Count(kv => kv.Value == c);
            CmdUnload(bus, new UnloadCommandData { UnitsList = Ints(new List<int> { c }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });   // the game writes the unloaded units into this list: null threw (dev.17)
            S(b, d < 0 ? "unload_drive_finished" : "unload_in_drop_range");
            if (dropLogs++ < 10) Log($"bot {b.Uid}: transport {c} unload ordered, {riders} rider(s), {(aimed ? $"enemy {aimRound} aiming at it in range" : hit ? "under fire" : d < 0 ? "drive finished" : $"{d:0} m from the drop point")}");
        }
    }

    // The game's "move finished" event (EventsBus.MoveComplexCompleted(nodeID, allUnits, unloadedUnits), plain arguments: a C# listener,
    // no Harmony hook). Our support moves use node -9100: their static radars go on when the move is done. Infantry moves (-9106) log how
    // many got out. Subscribed once per match; first 8 events logged.
    static IntPtr movesBus; static Il2CppSystem.Delegate moveDone; static int moveLogs;
    static void ListenMoves(EcsEventBus bus)
    {
        if (bus.Pointer == movesBus) return; movesBus = bus.Pointer;
        try
        {
            moveDone = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<EcsEventBus.EventsBus.ComplexMoveCompletedDel>(
                new Action<int, Il2CppSystem.Collections.Generic.IReadOnlyList<int>, Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(OnMoveDone));
            bus.Events.MoveComplexCompleted = Il2CppSystem.Delegate.Combine(bus.Events.MoveComplexCompleted, moveDone).Cast<EcsEventBus.EventsBus.ComplexMoveCompletedDel>();
            Log("listening: EventsBus.MoveComplexCompleted (static AA radars back on after a move; transports unload when their drive finishes)");
        }
        catch (Exception e) { Log("move-finished listener not installed: " + e.Message); }
    }
    static void OnMoveDone(int node, Il2CppSystem.Collections.Generic.IReadOnlyList<int> all, Il2CppSystem.Collections.Generic.IReadOnlyList<int> unloaded)
    {
        try
        {
            if (!active || (node != -9100 && node != -9107) || all == null) return;
            var units = new List<int>(); var l = all.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l != null) foreach (var u in l) units.Add(u);
            int off = 0; var ul = unloaded?.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (ul != null) off = ul.Count;
            foreach (var b in bots)
            {
                var mine = units.Where(u => b.Units.ContainsKey(u)).ToList(); if (mine.Count == 0) continue;
                if (moveLogs++ < 8) Log($"bot {b.Uid}: move done (node {node}): {mine.Count} units, {off} unloaded");
                var statics = mine.Where(u => b.StaticRadar.Contains(u)).ToList();
                if (node == -9100 && statics.Count > 0 && sc?._eventBus is { } bus)
                { b.Forces.Where(f => f.Support && f.Units.Any(statics.Contains)).ToList().ForEach(f => f.Home = true); Radar(bus, b, statics, true); }
                if (node == -9107 && sc?._eventBus is { } bus2) { ReadState(true); Unloads(bus2, b, Time.unscaledTime, new HashSet<int>(mine)); }   // drive finished: unload there
            }
        }
        catch (Exception e) { Err("move done", e); }
    }
    // infantry on foot / aboard, for the minute report (shows whether riders get out)
    static string InfantryState(EcsEventBus bus, Bot b)
    {
        if (b.Infantry.Count == 0) return "-";
        ReadState(); if (!stateBroken) { int f = b.Infantry.Count(u => !Aboard(u)); return $"{f} on foot / {b.Infantry.Count - f} aboard, {b.Unloads} unload orders"; }
        var q = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = false, IncludeHidden = true };
        int foot = 0; var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) if (b.Infantry.Contains(x)) foot++;
        return $"{foot} on foot / {b.Infantry.Count - foot} aboard";
    }
    // artillery ammo left (percent of value), for the minute report: falling = vanilla's artillery AI is firing
    static string ArtyAmmo(EcsEventBus bus, Bot b)
    {
        var ids = b.Units.Where(kv => kv.Value == Role.Arty).Select(kv => kv.Key).ToList(); if (ids.Count == 0) return "-";
        try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(ids), new AmmoFilterData { Type = NodeAmmoType.AnyArtilleryAmmo, SpecificAmmoNameFilter = "" }); return $"{a.AmmoCostPercents}% of {ids.Count}"; }
        catch { return "?"; }
    }

    // Vanilla AI tuning (AiConfig in GameConfig), logged once per vs AI match. The values sit in the 6.7 GB data.unity3d, which we never load
    // whole on the deck; reading them in the game is free (Lateralus 17 Dec: "Reading vanilla's AI tuning values ... investigate this thoroughly").
    static bool aiConfigLogged;
    static void LogAiConfig()
    {
        if (aiConfigLogged) return; aiConfigLogged = true;
        try
        {
            var c = Il2CppBrokenArrow.Client.Ecs.Configs.GameConfig.Instance?.AiConfig; if (c == null) { Log("AiConfig: not found"); return; }
            string P(AiTargetingPreset p) { var bl = new List<string>(); try { if (p.TargetsBlacklist != null) foreach (var r in p.TargetsBlacklist) bl.Add(r.ToString()); } catch { } return $"cooldown {p.CooldownTime}, min group cost {p.MinGroupCost}, duration {p.PrefferedDuration}, ignore [{string.Join(",", bl)}]"; }
            Log($"AiConfig: groups: create cost {c.GroupCreationCost}, disband cost {c.GroupDisbandCost}, max distance {c.GroupingMaxDistance}; counter-battery target life {c.CBTargetsLifeTime}; artillery: escape chance {c.AfterFireEscapeChance}, escape radius {c.AfterFireEscapeRadius}, counter-battery chance {c.ChanceFireCounterBattery}");
            Log("AiConfig targeting default: " + P(c.TargetingDefaultPreset));
            try { foreach (var kv in c.TargetingPresetOverrides) Log($"AiConfig targeting {kv.Key}: {P(kv.Value)}"); } catch (Exception e) { Log("AiConfig targeting overrides not readable: " + e.Message); }
            // Lateralus 21 Dec 2026 ("they should never fire MLRS at enemy pilots"): pilots and crews cost 0, and the AI artillery's minimum group
            // cost was 0, so a group of only pilots was still a fire-mission target. Minimum 31 (three pilots at 10) for the default and every role preset: a group whose
            // targetable units cost nothing is ignored. AiConfig only steers AI-player artillery (AiArtillerySystem); players' guns are untouched.
            try
            {
                var d = c.TargetingDefaultPreset; if (d.MinGroupCost < 31) { d.MinGroupCost = 31; c.TargetingDefaultPreset = d; }
                var keys = new List<UnitRole>(); foreach (var kv in c.TargetingPresetOverrides) keys.Add(kv.Key);
                foreach (var k in keys) { var o = c.TargetingPresetOverrides[k]; if (o.MinGroupCost < 31) { o.MinGroupCost = 31; c.TargetingPresetOverrides[k] = o; } }
                Log($"AiConfig targeting: min group cost now {c.TargetingDefaultPreset.MinGroupCost} (default) and at least 31 for {keys.Count} role preset(s): AI artillery ignores pilot-only groups");
            }
            catch (Exception e) { Log("AiConfig min group cost not set (AI artillery may fire at pilots): " + e.Message); }
            try
            {
                var ps = new List<string>(); if (c.AiProfilePresets != null) foreach (var p in c.AiProfilePresets) if (p != null) ps.Add($"{p.TechName}={p.Country}:{p.Spec1Id}+{p.Spec2Id}");
                Log($"AiConfig bot profiles ({ps.Count}): {string.Join("; ", ps)}");
            }
            catch (Exception e) { Log("AiConfig profiles not readable: " + e.Message); }
        }
        catch (Exception e) { Log("AiConfig not readable: " + e.Message); }
    }

    // ---- buying ----
    static int swapLogs, sinkLogs;
    static void Buy(EcsEventBus bus, Bot b)
    {
        float now = Time.unscaledTime;
        // a purchase whose units never came back from the game (spawn point blocked or gone) must not stop all later buying
        if (b.Sink != null) { if (now - b.SinkAt < 20f) return; S(b, "spawn_lost"); if (b.Bought != null) Uses(b, b.Bought, -1); if (b.Bought?.Req != null && b.Plan != null) b.Plan.Answers.Add((now - b.BattleAt, $"{b.Bought.Card.U.Name.Trim()}: the game did not place it")); if (sinkLogs++ < 10) Log($"bot {b.Uid}: the game returned no unit for {b.Bought?.Card.U.Name} in 20 s; buying goes on"); b.Sink = null;
            if (b.Units.Count == 0 && b.Buys >= 3 && now - b.BattleAt < 180f) { active = false; MelonLoader.MelonLogger.Error($"FA_COMMANDER bot {b.Uid}: {b.Buys} purchases and the game gave this PC no unit: another PC plays these bots, commander off here"); return; } }
        if (b.Cards.Count == 0 || b.BattleAt < 0f) return;
        var i = new AiBuy.In { Money = bus.Gameplay.GetMoney.Invoke(b.Uid), Age = now - b.BattleAt, RearNeed = b.RearNeed > 0f ? b.RearNeed : MinStock, OnHand = b.OnHand, Value = new Dictionary<Role, float>(), LrSams = b.LrSam.Count, Spaags = b.Spaag.Count,
            Scouts = b.Scouts.Count, AaHelis = b.AaHelis.Count, FrontAas = b.Forces.Where(f => f.Front || f.FrontSlot).Count(f => f.Units.Count > 0), Strikes = b.StrikePlanes.Count, Seads = b.SeadPlanes.Count, Covers = b.CoverPlanes.Count, CoverHelis = b.CoverHelis.Count, EnemyArtillery = b.SawEnemyArty, LightIn = new int[4] };
        foreach (var (u, r) in b.Units)
        {
            i.Value[r] = i.Value.GetValueOrDefault(r) + b.Value.GetValueOrDefault(u, 50f);
            if (r == Role.Heli) i.Helis++; if (AiRules.LightTanksSupport.On(b.Group.Plus) && r == Role.Armor && AiClass.Light(gameDb?.Get(unitIdOf.GetValueOrDefault(u)))) { i.LightTanks++; i.LightValue += b.Value.GetValueOrDefault(u, 50f); i.LightIn[Math.Clamp(b.Army.Of(u), 0, 3)]++; }
            if (r == Role.Armor) i.Tanks++; else if (r is Role.Inf or Role.AT && b.Infantry.Contains(u)) i.Squads++; if (r is not (Role.Supply or Role.Transport or Role.Other)) i.Fighting++; if (r is Role.AA or Role.Arty && !b.Infantry.Contains(u)) i.Rear++;
        }
        // planes lost in the last 5 min: no new one for 100 s after the last loss per plane lost (100, 200, 300 s)
        b.PlanesLost.RemoveAll(t => now - t > 300f); i.NoPlanes = b.PlanesLost.Count > 0 && now - b.PlanesLost[^1] < Math.Min(300f, 100f * b.PlanesLost.Count); i.NoStrike = now - b.NoStrikeAt < PlaneRules.NoRebuy; i.PlanesAbout = now - planeSeenAt.GetValueOrDefault(b.Side, -999f) < 180f; i.SamsKnown = samsKnown.Count; i.PlanesUp = b.Units.Count(k => k.Value == Role.Air);
        var g = Groups(b); i.Enemies = g.Count; i.ArmourGroups = g.Count(x => x.armour); foreach (var x in g) i.BigTarget = Math.Max(i.BigTarget, x.cost);
        if (AiRules.BuyingPicture.On(b.Group.Plus)) foreach (var o in bots.Where(o => o.TeamUid == b.TeamUid))
        {
            int guns = o.Units.Count(k => k.Value == Role.Arty && !o.Mortars.Contains(k.Key) && AiFacts.GroundRange(unitIdOf.GetValueOrDefault(k.Key)) is not (> 0f and < 900f)), ships = o.Units.Count(k => k.Value == Role.Heli && !o.Scouts.ContainsKey(k.Key) && !o.AaHelis.Contains(k.Key));
            if (o == b) { bool Lynx(int u) => gameDb?.Get(unitIdOf.GetValueOrDefault(u)) is { } q && AiCard.IsLynx(q.Name); i.Mortars = o.Units.Keys.Count(o.Mortars.Contains); i.LynxMortars = o.Units.Keys.Count(u => o.Mortars.Contains(u) && Lynx(u)); i.LynxGuns = o.Units.Count(k => k.Value == Role.Arty && !o.Mortars.Contains(k.Key) && Lynx(k.Key)); i.LynxAas = o.Forces.Count(f => (f.Front || f.FrontSlot) && f.Units.Count > 0 && f.Units.All(Lynx)); }   // staff_lynx_stopgap (AiBuy.Stopgap)
            i.TeamGuns += guns; i.TeamGunships += ships; i.TeamStrikes += o.StrikePlanes.Count; i.TeamScoutHelis += o.Plan?.ScoutHelis ?? 0; if (o == b) { i.BigGuns = guns; i.Gunships = ships; }
        }
        if (AiRules.BuyingPicture.On(b.Group.Plus)) { i.NeedAt = NeedsTeam(b); i.PlanePaid = PlaneSale.PaidTo.GetValueOrDefault(b.Uid);
            i.BigTarget = Math.Max(i.BigTarget, BigMass(b, now)); i.DropTarget = BestDrop(b, now); i.MissileTarget = BestDrop(b, now, true); i.GuidedTarget = GuidedWorth(b, now); if (i.Age >= 180f) { S(b, "strike_looks"); if (i.DropTarget >= 180) S(b, "strike_bomb_target"); if (i.MissileTarget >= 120) S(b, "strike_missile_target"); } i.EnemyPlanes = Jets(b, now).Count;
            var others = bots.Where(o => o != b && o.TeamUid == b.TeamUid && o.Plan != null).ToList(); bool Fresh(Bot o) => o.SeadPlanes.Any(q => fuelRatio.GetValueOrDefault(q, 1f) > 0.8f && !o.Forces.Any(f => f.Home && f.Units.Contains(q))); if (!Fresh(b)) i.Seads = 0; i.MateSead = others.Any(o => Fresh(o) || o.Plan.CanSead); i.MateSeads = others.Sum(o => o.SeadPlanes.Count(q => !o.Forces.Any(f => f.Home && f.Units.Contains(q))) + (o.Sink != null && o.Bought?.Card.Sead == true ? 1 : 0)); i.MateFresh = others.Sum(o => o.SeadPlanes.Count(q => fuelRatio.GetValueOrDefault(q, 1f) > 0.8f && !o.Forces.Any(f => f.Home && f.Units.Contains(q))) + (o.Sink != null && o.Bought?.Card.Sead == true ? 1 : 0)); i.SeadWanted = others.Any(o => o.Plan.SeadAsk) && !Fresh(b);   // match g71: an A-10 was bought behind a SEAD plane with half a tank, which went home before it
            // after the opening one fighter for the team: a plane seen in the last minute, none of ours up, none bought in the last 4 min, and this bot has the most money
            var team = bots.Where(o => o.TeamUid == b.TeamUid).ToList(); i.FighterNow = now - planeSeenAt.GetValueOrDefault(b.Side, -999f) < 60f && team.All(o => now - o.FighterAt > Tune.FighterEvery.For(b.Uid) && o.CoverPlanes.Count == 0) && team.All(o => o == b || Money(bus, o) <= Money(bus, b)); }
        // the zone the group is at: ours = defends, the enemy's or a push deeper = attacks; a zone nobody holds counts as an attack after the opening
        if (AiRules.BuyingLean.On(b.Group.Plus)) { var bg = b.Group; b.Plan.Leans(bg.Zone < 0 || i.Age < 0f ? 0 : bg.Owner == 1 ? -1 : bg.Owner == -1 || bg.PushesDeeper || i.Age > 180f ? 1 : 0, i.Age); }
        foreach (string none in b.Plan.RolesOut()) { S(b, "role_used_up"); Log($"bot {b.Uid} t={i.Age:0}: NOTHING LEFT to buy in the role {none}. Every unit of it is used up; the money goes to other roles"); }
        b.Plan.Aside = (rule, would) => AsideBot(rule, b, would); var buy = b.Plan.Decide(i); if (b.Plan.BehindMate > 0) { S(b, "strike_behind_mate", b.Plan.BehindMate); b.Plan.BehindMate = 0; } if (b.Plan.LynxOff > 0) { S(b, "lynx_not_counted", b.Plan.LynxOff); b.Plan.LynxOff = 0; } if (b.Plan.HisBuys > 0) { S(b, "his_buys_always", b.Plan.HisBuys); b.Plan.HisBuys = 0; } if (buy != null) { if (AiRules.BuyingLean.On(b.Group.Plus)) S(b, b.Plan.Stance >= 0.5f ? "bought_attacking" : b.Plan.Stance <= -0.5f ? "bought_defending" : "bought_between"); Spawn(bus, b, buy, i.Age); if (buy.Card.Sead) foreach (var o in bots) if (o.TeamUid == b.TeamUid && o.Plan != null) o.Plan.SeadAsk = false; if (buy.Card.R == Role.Air && AiRules.PlaneBudget.On(b.Group.Plus)) Log($"bot {b.Uid} t={i.Age:0}: plane budget {b.Plan.PlaneFund:0} left after {buy.Card.U.Name} ({buy.Cost})"); }
        else if (i.Money > 700f && now - b.IdleLog > 60f) { b.IdleLog = now; Log($"bot {b.Uid}: {i.Money:0} points, saving for {(b.Plan.Saving is { } line && line.StartsWith("your list") ? line : b.Plan.Next == null ? "nothing (no card it may buy)" : $"{b.Plan.Next.Card.U.Name} ({b.Plan.Next.Cost})")}"); }
    }
    static void Spawn(EcsEventBus bus, Bot b, AiBuy.Buy buy, float age)
    {
        var card = buy.Card;
        UnitModData Of(Card c) { var m = Make(c.U.Id, (UnitCategoryType)c.U.Category); if (c.Items != null) foreach (var (mod, opt) in c.Items) m.Items.Add(new ModDataItem { ModID = mod, OptionID = opt }); return m; }
        var unit = Of(card);
        // the script spawn takes a truck's supply from UnitModData.Cargo.Supply (dev.22: it was 0, every bot truck was empty)
        if (card.R == Role.Supply) unit.Cargo.Supply = Mathf.RoundToInt(buy.SupplyKg);
        if (buy.Ride != null)
        {
            var t = Make(buy.Ride.Id, (UnitCategoryType)buy.Ride.Category); if (buy.RideItem.mod > 0) t.Items.Add(new ModDataItem { ModID = buy.RideItem.mod, OptionID = buy.RideItem.opt }); if (buy.RideItems != null) foreach (var (mod, opt) in buy.RideItems) t.Items.Add(new ModDataItem { ModID = mod, OptionID = opt }); t.Cargo.Slots.Add(unit); foreach (var e in buy.Extra) t.Cargo.Slots.Add(Of(e)); unit = t;
        }
        var list = new Il2CppSystem.Collections.Generic.List<UnitModData>(); list.Add(unit); if (buy.Ride == null) foreach (var e in buy.Extra) list.Add(Of(e));   // a flight starts together
        b.Sink = new NodeSpawnMultiUnits(); b.Sink.Units = new Il2CppBrokenArrow.ScriptEngine.Editor.Properties.UnitObject(0); b.Sink.Assign = false; b.SinkAt = Time.unscaledTime; b.PendingRole = card.R; b.Bought = buy;
        b.SpawnPoint = PickSpawn(b, card.R, buy.For);
        var data = new SpawnMultipleUnitsData { UnitsToSpawn = list, OwnerPlayerUID = b.Uid, SpawnPointUID = b.SpawnPoint, UnitGroup = "FACMD" + b.Uid, CargoUnitGroup = "FACMDC" + b.Uid, IsPartOfDeck = false, Spawned = Sink(b.Sink) };
        bus.Gameplay.SpawnMultiUnits.Invoke(data);
        bus.Gameplay.SetMoney.Invoke(b.Uid, Math.Max(0f, bus.Gameplay.GetMoney.Invoke(b.Uid) - buy.Cost));   // the whole load, extra squads included   // dev.9: AddMoney(-cost) played the refund sound
        Uses(b, buy, 1); b.Buys++; b.Spent += buy.Cost; EconomyAudit.Spend(b.P, buy.Cost); b.SpentBy[card.R.ToString()] = b.SpentBy.GetValueOrDefault(card.R.ToString()) + buy.Cost;
        if (card.Fighter) { b.FighterAt = Time.unscaledTime; S(b, "fighter_bought"); }
        if (buy.Ride?.Role == AiUnit.IFV || card.R == Role.Ifv) S(b, "ifv_bought"); if (buy.RideArmed) S(b, "ride_with_cannon");
        // every purchase, no log budget: bin/ba-ai-rules checks Lateralus's buying rules on these lines (until dev.34 only the first 5 per bot were logged)
        string kind = card.LrSam ? "LRSAM" : card.Spaag ? "SPAAG" : card.Mortar ? "MORTAR" : card.R == Role.Arty ? "ARTILLERY" : card.Sead ? (card.Strike ? "SEAD+BOMBS" : "SEAD") : card.Strike ? "BOMBER" : card.Cover && card.R == Role.Air ? "FIGHTER" : "-";
        Log($"buy t={age:0} bot={b.Uid} role={card.R} kind={kind} cost={buy.Cost} kg={buy.SupplyKg:0} men={(buy.Ride == null ? 0 : AiDeck.Men(card) + buy.Extra.Sum(e => AiDeck.Men(e)))} seats={buy.Ride?.Seats ?? 0} | {card.U.Name}{(card.Loadout == "" ? "" : $" [{card.Loadout}]")}{(buy.Ride != null ? $" in {buy.Ride.Name}{(buy.RideArmed ? " (cannon)" : "")}" : "")}{string.Concat(buy.Extra.Select(e => " + " + e.U.Name))} | {buy.Why}");
    }
    static UnitModData Make(int id, UnitCategoryType cat) => new UnitModData { UnitID = id, Category = cat, SkinId = 0, Items = new Il2CppSystem.Collections.Generic.List<ModDataItem>(), Cargo = new CargoData { Slots = new Il2CppSystem.Collections.Generic.List<UnitModData>() } };
    // The spawn service calls data.Spawned with no null check; the callback is the game's own NodeSpawnMultiUnits.OnSpawned on a spare node
    // (Units set, Assign off: it only adds the new UID to Units). Phase 0 run 3.
    static System.Reflection.FieldInfo fOnSpawned;
    static UnitModDataSpawnedDel Sink(NodeSpawnMultiUnits node)
    {
        fOnSpawned ??= typeof(NodeSpawnMultiUnits).GetField("NativeMethodInfoPtr_OnSpawned_Private_Void_byref_Entity_Int32_0", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            ?? throw new MissingFieldException("NodeSpawnMultiUnits.OnSpawned method info");
        return new UnitModDataSpawnedDel(node, (IntPtr)fOnSpawned.GetValue(null));
    }

    // ---- orders ----
    static void Orders(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones)
    {
        lastZones = zones;
        if (zones == null || zones.Length == 0) return;
        var groups = Groups(b); float now = Time.unscaledTime;
        // Rear zones (Lateralus 21 Dec 2026: "at the start of the game, they shouldn't unload infantry at the rear zones... they should try to
        // contest the zones in the middle of the map and just have one unit stop at the rear zones to cap them on the way"): one unit of the team
        // caps them (Cappers). Which zone the battle group goes for: AiOps.Choose.
        var rear = zones.Where(z => RearZone(b, z, groups)).ToList();
        var line = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).ToList();
        ReadState(); Unloads(bus, b, now); KeepRadars(bus, b);
        Cappers(bus, b, zones, rear, line, now);
        Ground(bus, b, zones, rear, line, now);
        // Until 22 Dec 2026 the pass ended here when the bot had no ground force, or when its first one was attacking armour: fuel, supply, repairs,
        // radars, artillery and AA parks were skipped. They now always run; with no ground force the bot's best zone is the reference.
        var fz = line.Count > 0 ? zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == line[0].Zone) : null; var frontZone = fz != null ? fz.transform.position : b.Goal;
        CounterBattery(bus, b, now);
        var defend = DefendSpot(b, zones, frontZone, out string defendWhy);
        if (defendWhy != b.DefendWhy) { b.DefendWhy = defendWhy; if (Few(defendLogs++, 12)) Log($"bot {b.Uid}: aircraft defend {defendWhy}"); }
        Air(bus, b, defend, now);
        AirAssault(bus, b, zones, frontZone, now);
        // Supply depot (Lateralus 19 Dec: "It should park LR-SAM on top of supply caches", "it should just drop the supply somewhere for the
        // artillery/anti-air and then be sold", then "bots should pro-actively buy supply and drop closed behind the front line, so they have
        // somewhere to repair units. Ideally they should drop it in forest cover or behind buildings"): one depot 500 (1 km on the card, which
        // shows world distances doubled) behind the front line (FrontLine), toward the spawn, at least 500 from every detected enemy group, put in
        // the nearest forest within 150, else 20 on the spawn side of the nearest building. It moves when that point shifts by more than 500 or an
        // enemy group comes within 400 of it. Trucks drop their supply there, damaged units go there to repair (Retreats). Artillery and AA do
        // not park on it (Support below).
        // dev.19 test (Lateralus: "I see supply driving right into the enemy"): the depot was 500 behind the zone the oldest ground group was
        // sent to, often an enemy-held zone; at 19:47 bots 3 and 4 both put theirs behind Foxtrot with no zone held.
        var fp = FrontLine(bus, b, zones, line, now, out float frontShare); var toSpawn = b.Spawn - fp; toSpawn.y = 0f;
        // dev.20 test ("it still doesn't seem to have proper awareness of when the enemy has broken through"): threats include every zone
        // the enemy is in or capturing (Threats); the depot keeps 1,000 (2 km on the card) from them and moves when one comes within 800
        var enemyAt = Threats(b);
        var depotWant = fp + toSpawn.normalized * Math.Min(500f, toSpawn.magnitude * 0.5f);
        // The LLM's team: the dump right behind its long-range SAM. Match g51 (Dam): all three SAMs were empty after 6 1/2 min, the dump was 880-1,590 away, they were gone for 5 min each
        var samAt = AiRules.DumpBehindSam.On(b.Group.Plus) ? b.Forces.FirstOrDefault(f => f.Followed && f.OrderedAt > 0f && f.Units.Any(b.LrSam.Contains)) : null; bool samSoon = AiRules.DumpBehindSam.On(b.Group.Plus) && samAt == null && !b.DepotSet && now - b.BattleAt < 95f && b.LrSam.Count > 0;
        if (samAt != null) { var hb = b.Spawn - samAt.Spot; hb.y = 0f; depotWant = samAt.Spot + hb.normalized * Math.Min(90f, hb.magnitude * 0.5f); }
        for (int k = 0; k < 10 && enemyAt.Any(g => Vector3.Distance(g, depotWant) < 1000f); k++) depotWant += toSpawn.normalized * Math.Min(250f, Vector3.Distance(depotWant, b.Spawn) * 0.5f);
        bool threatened = b.DepotSet && enemyAt.Any(g => Vector3.Distance(g, b.Depot) < 800f);
        // Offline test 20 Dec: the depots still moved 3-10 times in 6 min (bot 3 jumped 1,000 sideways and back as its front zone changed),
        // which cut drops short and left full caches behind. A depot that holds supply, or that a truck is unloading at, stays until the
        // wanted point is more than 1,500 away (3 km on the card) or an enemy comes within 800.
        // (test 4, plain 3v3 map: still 6-11 moves in 9 min while trucks were on the way, so a loaded truck on the road also holds it)
        // 22 Dec 2026: the depot is where the next truck drops, nothing more; every supply dump on the bot's side of the front is stock and a repair spot
        // (Dumps), so moving on wastes nothing (dev.34: bot 5's 15,000 kg were written off 12 s after the drop because the depot had moved)
        bool inUse = b.DepotSet && b.Forces.Any(f => f.Kind == Role.Supply && f.Units.Any(u => b.DroppedAt.ContainsKey(u) || cargoKg.GetValueOrDefault(u) >= MinCargo));
        if (!samSoon && (!b.DepotSet || threatened || (!inUse && Vector3.Distance(depotWant, b.DepotAim) > (samAt != null ? 500f : 1000f))))
        {
            b.DepotAim = depotWant; b.Depot = DepotSpot(depotWant, b.Spawn, out string where); b.DepotSet = true; b.DepotKg = 0f;
            S(b, threatened ? "depot_moved_threat" : "depot_set"); if (Few(supplyLogs++, 16)) Log($"bot {b.Uid}: supply depot at {b.Depot:F0} ({where}), {Vector3.Distance(b.Depot, fp):0} behind the front line ({frontShare:P0} of the way to the enemy spawn){(threatened ? "; moved: enemy near the old one" : "")}");
        }
        if (b.DepotSet && !AsideBot("supply_run", b, "sent its trucks to the dump")) SupplyRun(bus, b, b.Depot, now);
        Pickups(bus, b, zones, now);
        // Artillery and AA parks (Lateralus 19 Dec: "They should not park on supply dumps that are close to the front. The distance from the
        // front they should favor should be their base range against high altitude, with some wiggle room. They should also try to sit at
        // least 300m away from tall buildings so their LoS isn't blocked"): each AA group parks 75-90 % of its longest range against
        // high-altitude aircraft behind the front task force's zone, toward the spawn (default loadouts, table units, which the card shows doubled), never past the spawn, 0-200 sideways; then on the nearest spot within 300 that has no
        // building 8+ tall within 150 (the card's 300 m). A static radar is switched off before each move and back on when it arrives.
        Artillery(bus, b, now, fp);
        bool llm0 = b.Group.Plus; if (AiRules.ScoutsAhead.On(llm0)) Scouts(bus, b, zones, now); if (AiRules.AaHelis.On(llm0)) AaHelis(bus, b, frontZone, now); if (AiRules.CreepForward.On(llm0)) PushUp(b, zones, now);
        if (AiRules.RideBack.On(llm0)) { Fetch(bus, b, zones, now); SpareRides(bus, b, now); } if (AiRules.Press.On(llm0)) foreach (var g in b.Army.Groups().ToList()) { b.Group = g; try { Press(bus, b, zones, now); } finally { b.Group = b.Army.G[0]; } }
        foreach (var tf in b.Forces.Where(f => f.Support && f.Kind is not (Role.Supply or Role.Arty)).ToList())   // a copy: FrontAa adds the freed ride as a new force (match 23 Dec 02:35: "Collection was modified", the rest of the pass was lost)
        {
            if (tf.AirSince > 0f) continue;   // set up against a plane (CommanderAirAlert.cs)
            if (tf.Front) { if (!tf.Units.All(u => Aside("aa_escort", b, u, "moved it with its group"))) FrontAa(bus, b, tf, frontZone, now); continue; }
            if (tf.Units.Count > 0 && tf.Kind == Role.AA && tf.Units.All(u => Aside("aa_place", b, u, "moved it to its place behind the army"))) continue;
            float range = 0f; foreach (var u in tf.Units) range = Math.Max(range, b.Range.GetValueOrDefault(u));
            if (range <= 0f) range = 1500f;   // unknown: 3 km on the card
            // Osama 22 Dec 2026, third LLM test match: "the heavy AA is way too far back, it's not defending the front line against air attacks": 35-45 % of its range behind
            // the front instead of 75-90 % (Lateralus's number of 19 Dec), so it reaches 55-65 % of its range past the front. Test branch only until both agree.
            if (tf.Wiggle == 0f) { tf.Wiggle = AiRules.SamBehindArmy.On(b.Group.Plus) ? 0.35f + (float)rng.NextDouble() * 0.10f : 0.75f + (float)rng.NextDouble() * 0.15f; tf.Side = rng.Next(-200, 200); }
            var dir = toSpawn.normalized; var side = new Vector3(-dir.z, 0f, dir.x);
            var want = fp + dir * Math.Min(range * tf.Wiggle, toSpawn.magnitude) + side * tf.Side + tf.Shift;
            // The LLM's team: behind the army, not behind the front line (Osama 23 Dec 2026: "the AA is too far back again"). The line starts a quarter of the way to the enemy and moves 3 % every 6 s: in match g39 the HQ-16s
            // (range 1,075) stood 1,600 from Juliett and Hotel while both were fought over. It covers the sky from there for the first 75 s, then it stands 35-45 % of its range behind the place where the bot's strongest group gathers or attacks; at most two of a team drive at a time
            bool follows = false, covers = false; var army = Vector3.zero;
            if (AiRules.SamBehindArmy.On(b.Group.Plus) && tf.Units.Any(b.LrSam.Contains))
            {
                // It stays while any group of the team is within 85 % of its range. Match g49: each kept to one group, which crossed the map every 3 min, so the SAMs drove 70 % of the time, 1,500 and more a trip. When none is,
                // it goes behind the nearest group that no other long-range SAM of the team covers. From the start straight to its place, without a stop at a quarter of the way
                Vector3 Of(BattleGroup g) => g.WaveValue > 0f ? new Vector3(g.WaveX, fp.y, g.WaveZ) : g.MusterX != 0f ? new Vector3(g.MusterX, fp.y, g.MusterZ) : Vector3.zero;
                var team = bots.Where(o => o.TeamUid == b.TeamUid).ToList(); var armies = team.SelectMany(o => o.Army.Groups()).Where(g => g.Value >= 200f && Of(g) != Vector3.zero).ToList(); var stands = Vector3.zero; try { stands = bus.Gameplay.GetUnitListPosition.Invoke(Ints(tf.Units), true); } catch { }
                covers = tf.Followed && stands != Vector3.zero && armies.Any(g => Flat(Of(g), stands) < 0.85f * range) || tf.Followed && !tf.Home && now - tf.OrderedAt < 150f;   // on the road it finishes its way
                if (!covers && armies.Count > 0)
                {
                    var others = team.SelectMany(o => o.Forces.Where(f => f != tf && f.OrderedAt > 0f && f.Units.Any(o.LrSam.Contains)).Select(f => f.Spot)).ToList(); var from = stands != Vector3.zero ? stands : b.Spawn;
                    tf.Ward = armies.OrderBy(g => others.Any(q => Flat(q, Of(g)) < 0.7f * range) ? 1 : 0).ThenBy(g => Flat(Of(g), from)).First();
                }
                if (tf.Ward != null && Of(tf.Ward) != Vector3.zero) { var c = Of(tf.Ward); var home = b.Spawn - c; home.y = 0f; if (home.magnitude > 300f) { want = c + home.normalized * Math.Min(range * tf.Wiggle, home.magnitude) + tf.Shift; follows = true; army = c; } }
                if (!follows && tf.OrderedAt <= 0f && now - b.BattleAt < 15f) continue;   // the groups get their zones in the first seconds
                // It does not lead the army (Osama 24 Dec 2026, match g60: "how did the patriots make it to the zones before the wheeled infantry?"): it waits at the spawn, where its radar already covers the column, until two ground
                // units of the team are half way to its place, 90 s at most
                if (follows && tf.OrderedAt <= 0f && now - b.BattleAt < 90f && stands != Vector3.zero
                    && team.Sum(o => o.Units.Count(k => k.Value is Role.Armor or Role.Ifv or Role.Transport or Role.Inf or Role.AT && !o.Scouts.ContainsKey(k.Key) && PosOf(k.Key) is var at && at != Vector3.zero && Flat(at, want) < 0.5f * Flat(stands, want))) < 2) continue;
            }
            // not next to a known enemy: at least 900 away
            float near = follows ? Math.Min(900f, 0.5f * range) : 900f;
            for (int k = 0; AiRules.SamBehindArmy.On(b.Group.Plus) && k < 12 && enemyAt.Any(g => Vector3.Distance(g, want) < near); k++) want += dir * Math.Min(150f, Vector3.Distance(want, b.Spawn) * 0.5f);
            float space = AiRules.SamSpace.On(b.Group.Plus) && tf.Units.Any(b.LrSam.Contains) ? Tune.SamSpace.For(b.Uid) : 0f; var apartFrom = space > 0f ? SamsBefore(b, tf) : null; if (apartFrom is { Count: > 0 }) { string place = SamApart(b, zones, apartFrom, space, near, enemyAt, side, ref want); if (place != "") { follows = false; tf.Placed = place; } }
            // LR SAM escort (Lateralus 21 Dec 2026: "defend it from SEAD with intercept-capable SPAAGs"): an intercept-capable SPAAG group takes
            // an LR SAM group that has no escort yet and parks 60 from it, between it and the front, so it can shoot down anti-radar missiles
            if (tf.Kind == Role.AA && tf.Units.Any(b.Spaag.Contains) && !tf.Units.Any(b.LrSam.Contains))
            {
                if (tf.EscortOf == null || !b.Forces.Contains(tf.EscortOf) || tf.EscortOf.Units.Count == 0)
                {
                    tf.EscortOf = b.Forces.FirstOrDefault(f => f.Kind == Role.AA && f.Units.Any(b.LrSam.Contains) && !b.Forces.Any(o => o != tf && o.EscortOf == f));
                    if (tf.EscortOf != null && Few(escortLogs++, 12)) Log($"bot {b.Uid}: SPAAG group ({string.Join(",", tf.Units)}) escorts LR SAM group ({string.Join(",", tf.EscortOf.Units)}) against SEAD");
                }
                if (tf.EscortOf != null && tf.EscortOf.OrderedAt > 0) { if (AiRules.EscortInFront.On(b.Group.Plus)) { EscortPark(bus, b, tf, fp, dir, now); continue; } want = tf.EscortOf.Spot - dir * 60f + side * 30f; }   // where the SAM really stands, not the planned spot
            }
            // move only when the spot has shifted by more than 400 (dev.11: "Some units can't have their radar on when they're moving"); a group with a long-range
            // SAM or a static radar only for 1,200 and at most every 4 min, unless a threat comes within 900 (19 Dec: "it moves LR-SAM around too much"; dev.34:
            // the S-300V4's radar was off in 7 of 8 minute reports because it kept being sent to a new spot). 22 Dec, test branch: 600 and 2.5 min, because 1,200 is most
            // of a long-range SAM's range (1,500), so it fell out of reach of the front it defends
            bool heavy = tf.Units.Any(u => b.LrSam.Contains(u) || b.StaticRadar.Contains(u)); Vector3 here = Vector3.zero; try { here = bus.Gameplay.GetUnitListPosition.Invoke(Ints(tf.Units), true); } catch { }
            bool danger = heavy && here != Vector3.zero && Groups(b).Any(g => g.cost >= 60 && Flat(g.at, here) < near);
            bool samStays = false, samTurns = AiRules.SamBehindArmy.On(b.Group.Plus) && tf.Units.Any(b.LrSam.Contains) && SamTurn(b, tf, here, ref want, Tune.SamTurn.For(b.Uid), now, out samStays);   // sam_turn, 0 = today
            // It follows only when the army has left its cover. Match g41, the first with "behind the army": moved for every 400 the group went, forward or back, the SAMs drove 48 % of the time and were ready to fire 24 % (g39: 29 and 58).
            // So once it stands behind the army it stays while that group is within 80 % of its range, 3 min at least, and gives way to an enemy within half its range once a minute
            // One group for good (Ward): match g42 followed the strongest, which was 4B, 4A, 4C, 4B in turn, and drove 68 % of the time
            if (tf.OrderedAt > 0 && !samTurns && !(danger && now - tf.OrderedAt > (follows ? 60f : 30f)) && (covers || now - tf.OrderedAt < (!heavy ? 60f : follows ? 75f : AiRules.SamBehindArmy.On(b.Group.Plus) ? 150f : 240f) || Vector3.Distance(tf.Aim, want) < (!heavy ? 400f : follows ? 400f : AiRules.SamBehindArmy.On(b.Group.Plus) ? 600f : 1200f) || follows && bots.Where(o => o.TeamUid == b.TeamUid).SelectMany(o => o.Forces.Where(f => f != tf && f.Units.Any(o.LrSam.Contains))).Count(f => !f.Home && f.OrderedAt > 0f && now - f.OrderedAt < 60f) >= 2))
            {   // arrived = the group has stood still for 10 s (the game's move-finished event does not come when several groups use the same order number)
                if (here != Vector3.zero && Flat(here, tf.StillPos) > 8f) { tf.StillPos = here; tf.StillAt = now; }
                else if (!tf.Home && now - tf.OrderedAt > 12f && now - tf.StillAt >= 10f) { tf.Home = true; Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), true); }
                continue;
            }
            if (samStays && !danger) { SamStays(b, tf, now); continue; }
            if (danger) S(b, "lrsam_moved_threat");
            tf.Followed = follows; tf.Aim = want; int tries = 0; string sky = ""; bool apart = AiRules.AaClearOfBuildings.On(b.Group.Plus) && tf.Units.Any(u => !b.Infantry.Contains(u)); tf.Spot = heavy ? ClearSky(want, b.EnemySpawn - want, enemyAt, out sky, apart) : apart ? OpenSpot(want, out sky) : ClearOfTall(want, out tries); if (Tune.SamTurn.For(b.Uid) > 0f && AiRules.SamBehindArmy.On(b.Group.Plus) && heavy && here != Vector3.zero && Flats(GroundFoes(b, now)) is var foes && PlaneRules.WayBad(here.x, here.z, tf.Spot.x, tf.Spot.z, foes, Tune.SamTurn.For(b.Uid)) && !PlaneRules.WayBad(here.x, here.z, want.x, want.z, foes, Tune.SamTurn.For(b.Uid))) tf.Spot = want;   // the clear sky may lie nearer to the enemy
            if (apartFrom is { Count: > 0 } && apartFrom.Any(q => Flat(q, tf.Spot) < space) && !apartFrom.Any(q => Flat(q, want) < space)) tf.Spot = want;   // the clear sky may lie next to the other SAM
            if (tf.Placed != "") { S(b, "sam_apart"); if (Few(samLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: long-range SAM {string.Join(",", tf.Units)} {tf.Placed}, nearest other {apartFrom?.Select(q => Flat(q, tf.Spot)).DefaultIfEmpty(-1f).Min():0} away (sam_space {space:0})"); tf.Placed = ""; }
            tf.OrderedAt = now; tf.Home = false; tf.Stocked = false;   // Home: static radars switched on after this move
            if (Few(parkLogs++, 30)) Log($"bot {b.Uid}: {tf.Kind} group ({tf.Units.Count}) parks {(follows ? $"{Flat(tf.Spot, army):0} behind group {tf.Ward.Id}" : $"{Vector3.Distance(fp, tf.Spot):0} behind the front line")} (range {range:0}, {tf.Wiggle:P0}){(tries < 0 ? ", no spot clear of tall buildings" : tries > 0 ? ", moved clear of tall buildings" : "")}{sky}");
            Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), false);
            var mv = new MoveComplexData { TargetVector = heavy || apart ? tf.Spot : tf.Spot + new Vector3(rng.Next(-40, 40), 0, rng.Next(-40, 40)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = heavy || apart ? 12f : 60f, LimitSpeed = false, UnitList = Ints(tf.Units.Where(u => !OnFoot(b, u)).ToList()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9100 };
            foreach (var u in tf.Units) if (OnFoot(b, u)) SetIntent(b, u, mv.TargetVector, SquadPurpose.Hold, false, "Park"); if (tf.Units.Any(u => !OnFoot(b, u))) MoveC(bus, mv);
        }
    }
    static int parkLogs, escortLogs, escortParks;
    // Lateralus 28 Dec 2026, the ordinary bots: "The bots are putting defensive SPAAGs next to their LR SAMs but they should put them slightly in front of the LR SAM". The order was already 60 in front, but then the spot was moved up to 300
    // clear of tall buildings and 40 at random, and was corrected only from 400 off: in match 10346180 the escort stood in front in 63 % of the samples, 104 away. Now 80 (160 m on the card) in front of where the SAM stands,
    // on open ground 75 or more from every building (AiPark.cs), and it goes back there when it is more than 60 off
    static void EscortPark(EcsEventBus bus, Bot b, TaskForce tf, Vector3 front, Vector3 toSpawn, float now)
    {
        Vector3 At(TaskForce f) { try { return bus.Gameplay.GetUnitListPosition.Invoke(Ints(f.Units), true); } catch { return Vector3.zero; } }
        if (tf.Units.Any(saving.ContainsKey)) return;   // backs away from fire right now
        var here = At(tf); if (here == Vector3.zero) return; var sam = tf.EscortOf.Home ? At(tf.EscortOf) : tf.EscortOf.Spot; if (sam == Vector3.zero) sam = tf.EscortOf.Spot;
        var face = front - sam; face.y = 0f; face = face.magnitude > 200f && Vector3.Dot(face.normalized, -toSpawn) > 0.5f ? face.normalized : -toSpawn; float clear = -1f;
        // looked for again only when the SAM has moved or the front is on another side of it
        var spot = tf.Spot; if (tf.OrderedAt <= 0f || Flat(tf.Aim, sam) > 25f || Vector3.Dot(tf.Spot - sam, face) <= 0f)
        {
            var houses = Houses(sam, 320f, out _); var spots = new List<(float, float)>(); var costs = new Dictionary<(float, float), float>();
            for (float r = 60f; r <= 220f; r += 20f) for (float deg = -60f; deg <= 60f; deg += 15f) { var q = sam + Quaternion.Euler(0f, deg, 0f) * face * r; int t = Terrain(q); if (t is 3 or 5) continue; spots.Add((q.x, q.z)); costs[(q.x, q.z)] = Math.Abs(r - 80f) + Math.Abs(deg) * 0.5f + (t == 2 ? 200f : 0f); }
            spot = AiPark.Pick(houses, spots, (x, z) => costs[(x, z)], out float bx, out float bz, out clear) ? new Vector3(bx, sam.y, bz) : sam + face * 80f;
        }
        S(b, Vector3.Dot(here - sam, face) > 0f && Flat(here, sam) < 200f ? "escort_in_front" : "escort_not_in_front");
        bool off = Flat(here, spot) > 60f;
        if (tf.OrderedAt > 0f && (!off || now - tf.OrderedAt < 20f && Flat(tf.Spot, spot) < 60f))
        {
            if (!off && !tf.Home && now - tf.OrderedAt > 12f) { tf.Home = true; Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), true); }
            return;
        }
        tf.Spot = spot; tf.Aim = sam; tf.OrderedAt = now; tf.Home = false; tf.Stocked = false; S(b, "escort_parked"); Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), false);
        if (Few(escortParks++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: escort ({string.Join(",", tf.Units)}) parks {Flat(spot, sam):0} in front of its long-range SAM, {Flat(here, spot):0} to drive{(clear < 0f ? "" : clear > 320f ? ", no building near" : $", nearest building {clear:0}")}");
        MoveC(bus, new MoveComplexData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive, TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded,
            ErrorRadius = 12f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9100 });
    }
    // The front line (Lateralus 19 Dec: "Can you tell me how the 'frontline' is being defined by the game?" The game has none: no front-line
    // type, field or system exists in its code; zones only have an owner). The commander's own: on the line from the bot's spawn to the enemy
    // spawn, as far forward as the furthest zone its team holds (25 % of the way while it holds none), but never closer than 300 to the
    // nearest detected enemy group; kept between 10 % and 60 % of the way. Sideways it follows the zone of the bot's front task force.
    // 22 Dec 2026: the line moves at most 3 % of the way forward and 6 % back per pass (6 s), its side follows the middle of the bot's ground units
    // (it was the zone of one force, so depots and AA parks jumped a kilometre sideways), and only enemy groups worth 100 or more push it back.
    static Vector3 FrontLine(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, List<TaskForce> line, float now, out float share)
    {
        share = 0f; var axis = b.EnemySpawn - b.Spawn; axis.y = 0f; float len = axis.magnitude; if (len < 100f) return b.Goal;
        var dir = axis / len; var side = new Vector3(-dir.z, 0f, dir.x); float T(Vector3 v) => Vector3.Dot(v - b.Spawn, dir);
        float t = 0.25f * len; bool held = false;
        foreach (var z in zones) if (z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) { float zt = T(z.transform.position); t = held ? Math.Max(t, zt) : zt; held = true; }
        foreach (var g in Groups(b)) if (g.cost >= 100) t = Math.Min(t, T(g.at) - 600f);
        foreach (var z in zones) if (EnemyIn(b, z)) t = Math.Min(t, T(z.transform.position) - 600f);
        t = Mathf.Clamp(t, 0.1f * len, 0.6f * len) / len;
        float s = Vector3.Dot(b.Goal - b.Spawn, side); var units = new List<int>(); foreach (var f in line) foreach (var u in f.Units) if (!Aboard(u)) units.Add(u);
        if (units.Count > 0) { try { var mid = bus.Gameplay.GetUnitListPosition.Invoke(Ints(units), true); if (mid != Vector3.zero) s = Vector3.Dot(mid - b.Spawn, side); } catch { } }
        if (b.FrontShare < 0f) { b.FrontShare = t; b.FrontSide = s; }
        else if (now - b.FrontAt >= OrderEvery * 0.8f) { b.FrontShare += Mathf.Clamp(t - b.FrontShare, -0.06f, 0.03f); b.FrontSide += (s - b.FrontSide) * 0.15f; b.FrontAt = now; }
        share = b.FrontShare; return b.Spawn + dir * (share * len) + side * b.FrontSide;
    }
    // an enemy unit is in the zone or capturing it (the zone's own state)
    static bool EnemyIn(Bot b, ObjectiveZoneScript z)
    {
        if (z == null || z.Data == null) return false;
        try
        {
            if (z.TeamTryingToCapture != null && z.TeamTryingToCapture.UID != b.TeamUid) return true;
            if (z.TeamsInside != null) foreach (var kv in z.TeamsInside) if (kv.Key != null && kv.Key.UID != b.TeamUid && kv.Value > 0) return true;
        }
        catch { }
        return false;
    }
    // Artillery (Lateralus 19 Dec: "of course artillery should be on a completely different rule, just make it follow the vanilla rules for
    // artillery"). The vanilla Skirmish scripts run each bot's artillery as one group (A#ARTY, the same block on every vanilla Skirmish map; read
    // from Kadaga_Skirmish): it drives to a random first-line lane point on its own side (L1/R1 tags, 21-38 % of the way from its spawn to the
    // enemy spawn, about 1,400 apart left to right) without engaging (aggressive radius 0); then every 30 s it attack-moves to a random lane
    // point of the first or second line (L1/L2/R1/R2, 21-47 %) with a ground aggressive radius of 3,000 (6 km on the card), error radius 200,
    // speed limit on; every 10 s it reads the group's ammo and at 50 % or less it is sent back to base and sold. Our maps have no lane tags,
    // so the points are made the same way: that share of the spawn-to-spawn line, 6-15 % of its length to the left or right. Firing stays
    // with the vanilla artillery AI (auto-fire, Autofire above).
    static int artyMoveLogs;
    static void Artillery(EcsEventBus bus, Bot b, float now, Vector3 front)
    {
        var line = b.EnemySpawn - b.Spawn; line.y = 0f; float len = line.magnitude; if (len < 100f) return;
        var dir = line / len; var side = new Vector3(-dir.z, 0f, dir.x);
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Arty && f.Units.Count > 0).ToList())
        {
            // 50 % ammo or less: re-arm at the depot (Lateralus 21 Dec 2026: "bots are still selling artillery instead of refilling at supply
            // dumps, making all the supply go to waste"). It goes to the depot when the depot holds 300 kg or more (Retreats brings it back at
            // 90 % ammo); with no supply there it keeps firing, and SupplyRun counts its missing ammo, so trucks come. Sold (the vanilla rule)
            // only after 4 min at 50 % or less with no supply at the depot.
            if (now >= tf.ArtyAmmoAt)
            {
                tf.ArtyAmmoAt = now + 10f;
                foreach (var u in tf.Units.ToList())
                {
                    NodeGetAmmoData a;
                    try { a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); } catch { continue; }
                    float ammo = a.AmmoCostPercents; bool one = !a.InfiniteAmmo && OneGunADump(b, u); if (one) ammo = AiGuns.Lower(ammo, GunAmmo(bus, u));
                    if (a.InfiniteAmmo || a.AmmoCostPercents > 50 && !(one && ammo <= AiGuns.DryAt)) { b.ArtyDry.Remove(u); gunWaits.Remove(u); continue; }
                    float kg = CachesKnown ? Dumps(b).Sum(c => c.kg) : 0f; if (kg < 300f && a.AmmoCostPercents > 50) { b.ArtyDry.Remove(u); continue; }   // out of shells, but it is not sold for that
                    if (kg >= 300f)
                    {
                        if (one && GunWaits(b, u, ammo, now)) { S(b, "gun_waits_for_dump"); continue; }   // every dump has a gun: it fires on here, 90 s at most
                        tf.Units.Remove(u); b.ArtyDry.Remove(u); SendToDepot(bus, b, u, now, true);
                        S(b, "arty_rearm"); if (Few(artyMoveLogs++, 24)) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo: re-arms at a supply dump ({kg:0} kg on hand)");
                        continue;
                    }
                    if (!b.ArtyDry.ContainsKey(u)) { b.ArtyDry[u] = now; if (Few(artyMoveLogs++, 24)) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo, no supply dump: waits for a supply drop"); }
                    if (now - b.ArtyDry[u] < 240f) continue;
                    tf.Units.Remove(u); b.Units[u] = Role.Other; b.ArtyDry.Remove(u);
                    CmdRefund(bus, new NodeRefundData { UnitList = Ints(new List<int> { u }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                    S(b, "arty_sold_no_supply"); if (Few(artyMoveLogs++, 24)) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo and no supply at the depot for 4 min: back to base and sold");
                }
            }
            if (tf.Units.Count == 0 || (AiRules.Artillery.On(b.Group.Plus) && Guns(bus, b, tf, now)) || now < tf.ArtyNext) continue;
            bool first = tf.ArtyMoves++ == 0;
            float share = first ? 0.21f + (float)rng.NextDouble() * 0.17f : 0.21f + (float)rng.NextDouble() * 0.26f;
            // Lateralus 21 Dec 2026 ("I sometimes see them driving artillery right into the front line and dying suicidally"): the lane point
            // stays at least max(1,000, 40 % of the group's ground range, at most 2,500) behind the front line and 1,500 from every threat, and
            // the move never engages (aggressive radius 0; vanilla's later moves had 3,000, so the guns drove at what they saw). Firing stays
            // with the vanilla artillery AI.
            float range = 0f; foreach (var u in tf.Units) if (unitIdOf.TryGetValue(u, out int uid0)) range = Math.Max(range, AiFacts.GroundRange(uid0));
            float back = Math.Min(2500f, Math.Max(1000f, 0.4f * range));
            var fpd = front - b.Spawn; fpd.y = 0f; float frontShare = Vector3.Dot(fpd, dir) / len;
            share = Math.Max(0.05f, Math.Min(share, frontShare - back / len));
            float off = (0.06f + (float)rng.NextDouble() * 0.09f) * len * (rng.Next(2) == 0 ? -1f : 1f);
            var at = b.Spawn + dir * (share * len) + side * off;
            var th = Threats(b);
            for (int k = 0; k < 8 && th.Any(g => Vector3.Distance(new Vector3(g.x, 0, g.z), new Vector3(at.x, 0, at.z)) < 1500f); k++) at -= dir * Math.Min(250f, Vector3.Distance(at, b.Spawn) * 0.5f);
            MoveC(bus, new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 200f, LimitSpeed = true, UnitList = Ints(tf.Units),
                AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9101 });
            tf.ArtyNext = now + (first ? 60f : 30f);   // the first move is a drive to the line; vanilla waits for it to finish
            if (Few(artyMoveLogs++, 24)) Log($"bot {b.Uid}: artillery group ({tf.Units.Count}) -> lane point {share:P0} of the way to the enemy spawn, {off:0} {(off < 0 ? "left" : "right")}, at least {back:0} behind the front line ({frontShare:P0}), no engaging");
        }
    }
    // Long-range SAMs and standing radars: the spot within 400 of `at` with the freest view (Lateralus 23 Dec 2026: "we need the AI to try to avoid parking LR SAM near buildings because buildings block line of sight... especially
    // tall buildings"). For 16 directions the steepest building within 300 (its roof over the spot, divided by the distance) says how much sky it hides; the half towards the enemy counts double, 100 of way as much as
    // 1.5 % of it. Not in a building, forest or water, and not nearer than 900 to a known enemy unless `at` is. Until then: no building of 8 or more within 150, else `at` itself (match g30: 3 of 12), and up to 100 beside it
    static Vector3 ClearSky(Vector3 at, Vector3 enemy, List<Vector3> enemies, out string log, bool apart = false)
    {
        log = ""; if (coverBroken) return at;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return at; var roofs = new List<(float x, float z, float h)>(); enemy.y = 0f; enemy = enemy.normalized;
            for (float dx = -700f; dx <= 700f; dx += 20f) for (float dz = -700f; dz <= 700f; dz += 20f) { var px = Pixel(map, new Vector3(at.x + dx, 0f, at.z + dz)); if ((int)px.TerrainData == 3) roofs.Add((at.x + dx, at.z + dz, px.Height)); }
            float Danger0(Vector3 q) => enemies.Count == 0 ? 9999f : enemies.Min(g => Flat(g, q)); float near = Math.Min(900f, Danger0(at)); var bins = new float[16]; float steep = 0f, house = 9999f;
            float Hidden(Vector3 q)
            {
                float ground = Pixel(map, q).Height + 3f; Array.Clear(bins, 0, 16); steep = 0f; house = 9999f;
                foreach (var r in roofs) { float x = r.x - q.x, z = r.z - q.z, d = Mathf.Sqrt(x * x + z * z); if (d < house) house = d; if (d > 300f || r.h <= ground) continue; int k = (int)((Mathf.Atan2(z, x) + Mathf.PI) / (2f * Mathf.PI) * 16f) & 15; float a = (r.h - ground) / Math.Max(d, 10f); if (a > bins[k]) bins[k] = a; if (a > steep) steep = a; }
                float s = 0f, w = 0f; for (int k = 0; k < 16; k++) { float g = (k + 0.5f) / 16f * 2f * Mathf.PI - Mathf.PI, m = Mathf.Cos(g) * enemy.x + Mathf.Sin(g) * enemy.z > 0f ? 2f : 1f; s += m * Math.Min(1f, bins[k]); w += m; } return s / w;
            }
            // apart, the ordinary bots: 75 from every building before anything else (AiPark.cs)
            float Apart() => apart ? AiPark.TooNear(house) : 0f;
            float first = Hidden(at), firstSteep = steep, bestHouse = house, best = Terrain(at) is 2 or 3 or 5 ? float.MaxValue : first + Apart(), bestHidden = first, bestSteep = steep; var spot = at;
            for (float dx = -400f; dx <= 400f; dx += 40f) for (float dz = -400f; dz <= 400f; dz += 40f)
            {
                float d = Mathf.Sqrt(dx * dx + dz * dz); if (d > 400f || d < 1f || d * 0.00015f >= best) continue; var q = new Vector3(at.x + dx, at.y, at.z + dz); if (Terrain(q) is 2 or 3 or 5 || Danger0(q) < near) continue;
                float h = Hidden(q), s = h + d * 0.00015f + Apart(); if (s < best) { best = s; bestHouse = house; bestHidden = h; bestSteep = steep; spot = q; }
            }
            log = $"; sky hidden by buildings {bestHidden:P1}, steepest {Mathf.Atan(bestSteep) * Mathf.Rad2Deg:0}° ({(spot == at ? "the planned spot" : $"{Flat(spot, at):0} beside the planned spot, there {first:P1} and {Mathf.Atan(firstSteep) * Mathf.Rad2Deg:0}°")}){(apart ? $", nearest building {(bestHouse > 700f ? "over 700" : $"{bestHouse:0}")}" : "")}"; return spot;
        }
        catch (Exception e) { Err("clear sky", e); return at; }
    }
    // every building within `reach` of a point, read every 20; tall: only those of 8 and more
    static List<(float x, float z)> Houses(Vector3 at, float reach, out List<(float x, float z)> tall)
    {
        var l = new List<(float x, float z)>(); tall = new(); if (coverBroken) return l;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return l;
            for (float dx = -reach; dx <= reach; dx += 20f) for (float dz = -reach; dz <= reach; dz += 20f) { var q = new Vector3(at.x + dx, 0f, at.z + dz); var px = Pixel(map, q); if ((int)px.TerrainData != 3) continue; l.Add((q.x, q.z)); if (px.Height - Ground(map, q, px.Height) >= 8f) tall.Add((q.x, q.z)); }
        }
        catch (Exception e) { Err("houses", e); }
        return l;
    }
    // the ordinary bots' short-range AA: the nearest spot within 300 that is 75 from every building; then, if there is one, 150 from the tall ones (Lateralus 19 Dec 2026), and not in a forest
    static Vector3 OpenSpot(Vector3 at, out string log)
    {
        var houses = Houses(at, 460f, out var tall); var spots = new List<(float, float)> { (at.x, at.z) }; for (float dx = -300f; dx <= 300f; dx += 30f) for (float dz = -300f; dz <= 300f; dz += 30f) if (dx * dx + dz * dz is > 1f and <= 90000f) spots.Add((at.x + dx, at.z + dz));
        float Cost(float x, float z) { int t = Terrain(new Vector3(x, at.y, z)); return t is 3 or 5 ? float.MaxValue : Mathf.Sqrt((x - at.x) * (x - at.x) + (z - at.z) * (z - at.z)) + (t == 2 ? 400f : 0f) + (AiPark.Nearest(tall, x, z) < 150f ? 1000f : 0f); }
        if (!AiPark.Pick(houses, spots, Cost, out float bx, out float bz, out float clear)) { log = "; no open ground there"; return at; }
        var spot = new Vector3(bx, at.y, bz); log = $"; {Flat(spot, at):0} beside the planned spot, nearest building {(clear > 460f ? "over 460" : $"{clear:0}")}"; return spot;
    }
    // the nearest spot to `at` (itself, then rings of 100, 200, 300 in 8 directions) with no building 8+ tall within 150; -1 if none
    static Vector3 ClearOfTall(Vector3 at, out int tries)
    {
        tries = 0; if (!TallNear(at, 150f)) return at;
        for (int ring = 1; ring <= 3; ring++)
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f; var q = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (100f * ring); tries++;
                if (!TallNear(q, 150f)) return q;
            }
        tries = -1; return at;
    }
    static bool TallNear(Vector3 at, float radius)
    {
        if (coverBroken) return false;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false;
            for (float dx = -radius; dx <= radius; dx += 20f)
                for (float dz = -radius; dz <= radius; dz += 20f)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    var q = new Vector3(at.x + dx, 0f, at.z + dz); var px = Pixel(map, q);
                    if ((int)px.TerrainData == 3 && px.Height - Ground(map, q, px.Height) >= 8f) return true;
                }
            return false;
        }
        catch { return false; }
    }
    // Supply run (Lateralus 19 Dec). A cargo truck resupplies within 50 m (ResupplyRadius of the game's supply abilities), so each truck is
    // given one rear unit and parks beside it until that unit is back above 95 % of its ammo value or the truck is empty, then takes the next
    // unit missing the most. An empty truck goes back to base and is sold (the bot buys a fresh one by demand). With nothing to do a truck
    // waits behind the front. Orders at most every 20 s per truck; first lines logged.
    // a transport is sold only once its supply is under 0.1 kg (Lateralus 19 Dec: "AI does not sell transports that have IFV supply, until that
    // supply is less than 0.1kg left"); IFVs and APCs are never sold, so this covers cargo trucks and transport helicopters
    static int supplyLogs; const float Refills = 3f, MinStock = 2500f, MinCargo = 0.1f;
    static void SupplyRun(EcsEventBus bus, Bot b, Vector3 behind, float now)
    {
        // rear demand: ammo value missing per artillery / AA vehicle (full = the highest value seen, so an empty unit still has a size)
        var missing = new Dictionary<int, (float kg, int pct)>(); float need = 0f;
        foreach (var kv in b.Units)
        {
            if (kv.Value is not (Role.AA or Role.Arty) || b.Infantry.Contains(kv.Key)) continue;   // artillery re-arms at the depot (Lateralus 21 Dec 2026), so its ammo counts too
            NodeGetAmmoData a;
            try { a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { kv.Key }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); }
            catch (Exception e) { Err("supply ammo", e); return; }
            if (a.InfiniteAmmo) continue;
            float full = a.AmmoCostPercents > 0 ? a.AmmoCost * 100f / a.AmmoCostPercents : 0f;
            if (full > b.AmmoFull.GetValueOrDefault(kv.Key)) b.AmmoFull[kv.Key] = full;
            float gap = Math.Max(0f, b.AmmoFull.GetValueOrDefault(kv.Key) - a.AmmoCost);
            missing[kv.Key] = (gap, a.AmmoCostPercents);
        }
        // stock to hold (Lateralus 19 Dec: "It should buy enough supply to cover multiple refills of the unit it is re-arming"): Refills full
        // loads of every unit that needs re-arming (under 80 %), and at least Refills full loads of the biggest rear unit as a standby
        float biggest = 0f;
        foreach (var kv in missing) { float full = b.AmmoFull.GetValueOrDefault(kv.Key); biggest = Math.Max(biggest, full); if (kv.Value.pct < 80) need += Refills * full; }
        need = Math.Max(need, Math.Max(Refills * biggest, MinStock));   // never under 2,500 kg (Lateralus 19 Dec: "an absolute minimum supply of 2500kg")
        var trucks = new List<int>(); foreach (var f in b.Forces) if (f.Kind == Role.Supply) foreach (var u in f.Units) if (!trucks.Contains(u)) trucks.Add(u);
        float onTrucks = 0f, total = 0f; bool known = !cargoBroken && cargoSet != null;
        if (known) foreach (var t in trucks) onTrucks += cargoKg.GetValueOrDefault(t);
        try { total = bus.Gameplay.GetSuppliesCount.Invoke(0, b.Uid, 0); } catch { }   // only used when the cargo cannot be read
        // stock = supply on trucks + what is left in the caches within 300 of this depot (read from the caches; if they cannot be read: what
        // the trucks dropped here); caches left at an old depot do not count
        bool cachesKnown = CachesKnown; float atDepot = 0f; int nCaches = 0;
        if (cachesKnown && b.DepotSet) atDepot = CacheKg(b.Depot, 300f, out nCaches);
        string stockKey = $"{nCaches}|{Mathf.RoundToInt(atDepot / 1000f)}|{trucks.Count}";   // one line when the stock changes by 1,000 kg or a cache or truck comes or goes
        if (cachesKnown && b.DepotKg > 0f && stockKey != b.StockLogged && Few(cacheLogs++, 60) && (b.StockLogged = stockKey) != null) Log($"bot {b.Uid}: depot stock {atDepot:0} kg in {nCaches} cache(s) within 300 of the depot ({caches.Count} cache(s) on the map), {onTrucks:0} kg on {trucks.Count} truck(s); its trucks were ordered to drop {b.DepotKg:0} kg here");
        // an AA park whose units are under 80 % ammo and has had no drop since it moved gets the next drop; else the depot
        var rearTf = b.Forces.FirstOrDefault(f => f.Support && f.Kind == Role.AA && !f.Stocked && f.OrderedAt > 0 && f.Units.Any(u => missing.TryGetValue(u, out var m) && m.pct < 80));
        if (rearTf != null) behind = rearTf.Spot;
        // stock: its trucks + its share of the team's dumps (all bots of a side use the same ones)
        // only dumps near the current depot, which follows the front: the first ones near the spawn counted as stock for the whole match, so nothing was dropped
        // forward and damaged units had 2,000-2,700 to go (tracked match 4: 71 of 96 did not come back)
        float dumps = cachesKnown ? Dumps(b).Where(c => !b.DepotSet || Flat(c.at, b.Depot) < 1000f).Sum(c => c.kg) / Math.Max(1, bots.Count(o => o.TeamUid == b.TeamUid)) : b.DepotKg;
        var depot0 = behind; HealTrucks(b, trucks, known, now);
        b.RearNeed = need; b.OnHand = known ? onTrucks + dumps : Math.Max(total, onTrucks);
        foreach (var t in trucks)
        {
            float kg = known ? cargoKg.GetValueOrDefault(t) : -1f; behind = b.HealTruck.TryGetValue(t, out var heal) ? heal.at : depot0;
            if (known && kg >= MinCargo) b.TruckLoaded.Add(t);
            // one line per truck: what it carries once the game has loaded it, or that it is empty 10 s after it joined
            var ctf = b.Forces.FirstOrDefault(f => f.Kind == Role.Supply && f.Units.Contains(t));
            if (known && ctf != null && (kg >= MinCargo || now - ctf.StageAt > 10f) && b.CargoLogged.Add(t))
            {
                if (kg < MinCargo) S(b, "truck_spawned_empty");
                if (Few(supDropLogs++, 40)) Log($"bot {b.Uid}: cargo truck {t} carries {kg:0} kg of supply{(kg < MinCargo ? " (EMPTY: it has nothing to drop)" : "")}");
            }
            bool dropped = b.DroppedAt.TryGetValue(t, out float dropT);
            // empty: no supply left and no riders (seen loaded before, or dropped 45 s ago when the cargo cannot be read): back to base and sold
            if ((known && kg < MinCargo && (b.TruckLoaded.Contains(t) || dropped)) || (!known && dropped && now - dropT > 45f))
            {
                b.Units[t] = Role.Other; foreach (var f in b.Forces) f.Units.Remove(t);
                CmdRefund(bus, new NodeRefundData { UnitList = Ints(new List<int> { t }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                if (known && dropped && b.TruckLoaded.Contains(t)) S(b, "supply_drop_done");   // it held supply, a drop was ordered, now it is empty
                if (Few(supDropLogs++, 40)) Log($"bot {b.Uid}: cargo truck {t} empty{(known && dropped && b.TruckLoaded.Contains(t) ? $" {now - dropT:0} s after its drop order" : "")} (no supply, no riders), back to base and sold");
                continue;
            }
            var tf = b.Forces.FirstOrDefault(f => f.Kind == Role.Supply && f.Units.Contains(t)); if (tf == null) continue;
            if (dropped)
            {   // still loaded 90 s after the drop order (60 until 20 Dec: slow trucks needed longer for the last 400): try again
                if (known && kg >= MinCargo && now - dropT > 90f) { b.DroppedAt.Remove(t); S(b, "supply_drop_retry"); if (Few(supDropLogs++, 40)) Log($"bot {b.Uid}: cargo truck {t} still holds {kg:0} kg 90 s after its drop order; trying again"); }
                continue;   // unloading at the depot
            }
            float d = float.MaxValue; Vector3 tp = Vector3.zero;
            try { var p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { t }), true); if (p != Vector3.zero) { tp = p; b.LastPos[t] = p; d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(behind.x, 0, behind.z)); } } catch (Exception e) { Err("supply position", e); }
            // a threat (detected enemy group, or a zone the enemy is in or capturing) within 800 of the truck, of its destination or of the
            // straight way there: the truck pulls back 500 toward the spawn and waits 30 s before trying again (dev.20 test)
            if (tp != Vector3.zero)
            {
                var th = Threats(b); bool near(Vector3 g) { var ab = behind - tp; ab.y = 0; var ag = g - tp; ag.y = 0; float k = ab.sqrMagnitude > 1f ? Mathf.Clamp01(Vector3.Dot(ag, ab) / ab.sqrMagnitude) : 0f; return Vector3.Distance(new Vector3(g.x, 0, g.z), new Vector3(tp.x, 0, tp.z) + ab * k) < 800f; }
                if (b.TruckHold.TryGetValue(t, out float held) && now - held < 30f) continue;
                if (th.Any(near))
                {
                    int holds = b.TruckHolds[t] = b.TruckHolds.GetValueOrDefault(t) + 1; b.TruckHold[t] = now; var back = tp + (b.Spawn - tp).normalized * 500f;
                    // held three times: the supply is dropped where the truck stands (any dump is a repair spot), at least 500 from the spawn and clear of enemies
                    if (holds >= 3 && Flat(tp, b.Spawn) > 500f && !th.Any(g => Flat(g, tp) < 800f) && DropSupply(t, tp, 40))
                    { b.DroppedAt[t] = now; S(b, "supply_drop_ordered"); S(b, "supply_drop_on_the_way"); if (Few(supDropLogs++, 40)) Log($"bot {b.Uid}: cargo truck {t} held {holds} times by enemies near its way: drops its {kg:0} kg where it stands"); continue; }
                    MoveC(bus, new MoveComplexData { TargetVector = back, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(new List<int> { t }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9113 });
                    S(b, "truck_held_threat"); if (Few(supplyLogs++, 24)) Log($"bot {b.Uid}: truck {t}: enemy near its way to {(rearTf != null ? "the AA park" : "the depot")}; pulls back 500 and waits 30 s");
                    continue;
                }
            }
            if (d < 400f)
            {   // near the depot: the game's supply-only unload (DropSupply) drives the last stretch and drops the cargo there
                bool ok = DropSupply(t, behind, 40);
                if (!ok) CmdUnload(bus, new UnloadCommandData { UnitsList = Ints(new List<int> { t }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                b.DroppedAt[t] = now; if (b.HealTruck.Remove(t)) { S(b, "hold_heal_truck_arrived"); if (Few(supDropLogs++, 40)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: supply truck {t} is at the zone of the hurt squads"); } else { if (kg > 0f) b.DepotKg += kg; if (rearTf != null) rearTf.Stocked = true; } S(b, ok ? "supply_drop_ordered" : "supply_drop_fallback");
                if (Few(supDropLogs++, 40)) Log($"bot {b.Uid}: cargo truck {t} {(ok ? "ordered to drop" : "unload ordered (fallback) for")} {(kg < 0 ? "its" : kg.ToString("0") + " kg of")} supply at {(rearTf != null ? "the " + rearTf.Kind + " park" : "the depot")}");
                continue;
            }
            if (now - tf.OrderedAt < 20f) continue;
            tf.OrderedAt = now;
            MoveC(bus, new MoveComplexData { TargetVector = behind, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 20f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9108 });
        }
    }

    // Pickups (Lateralus 19 Dec: "infantry that is very far from their destination can be ordered to enter the nearest transport and that
    // transport drives in their direction to meet them, and then that transport will go drop them at their destination"). A squad on foot more
    // than 1,500 from the zone of its route (3 km on the card), with no detected enemy group within 800, gets the nearest own ground transport
    // within 2,000 that is not delivering riders, retreating or on a supply run and has enough free seats (InfantrySlots less the men aboard).
    // The transport leaves its task force and drives to the squad; within 300 of each other both get one move to the zone with the game's
    // "load into transport" option (MoveComplexSystem: FindNearFreeTransport -> LoadInfantryInTransport, as the vanilla Skirmish assault
    // groups move). Once the squad is aboard that transport, the transport rejoins the squad's task force and the normal ride / unload rules
    // take over. Given up after 180 s without meeting or 90 s without boarding; the transport then rejoins the squad's task force.
    static int pickupLogs;
    static void Pickups(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, float now)
    {
        if (stateBroken || zones == null) return;
        ReadState();
        Vector3 Pos(int u) { try { return bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return Vector3.zero; } }
        TaskForce ForceOf(int u) => b.Forces.FirstOrDefault(f => !f.Support && f.Units.Contains(u));
        void Back(int t, int u) { var f = ForceOf(u); if (f != null && b.Units.ContainsKey(t) && !f.Units.Contains(t)) f.Units.Add(t); }
        // running pickups
        foreach (var kv in b.Pickup.ToList())
        {
            int u = kv.Key; var (t, at, stage, goal) = kv.Value;
            if (!b.Units.ContainsKey(u) || !b.Units.ContainsKey(t)) { b.Pickup.Remove(u); if (b.Units.ContainsKey(t)) Back(t, u); continue; }
            if (aboard.TryGetValue(u, out int box) && box == t)
            {
                b.Pickup.Remove(u); Back(t, u); if (b.Cover.TryGetValue(u, out var cv)) b.Cover[u] = (-1, cv.at);
                S(b, "pickup_aboard"); if (Few(pickupLogs++, 12)) Log($"bot {b.Uid}: pickup: squad {u} aboard transport {t}, on to its zone");
                continue;
            }
            if ((stage == 0 && now - at > 180f) || (stage == 1 && now - at > 90f))
            {
                b.Pickup.Remove(u); Back(t, u); if (b.Cover.TryGetValue(u, out var cv)) b.Cover[u] = (-1, cv.at);
                S(b, "pickup_gave_up"); if (Few(pickupLogs++, 12)) Log($"bot {b.Uid}: pickup: squad {u} and transport {t} gave up ({(stage == 0 ? "did not meet in 180 s" : "not aboard 90 s after the load order")})");
                continue;
            }
            if (stage == 0)
            {
                var pu = Pos(u); var pt = Pos(t); if (pu == Vector3.zero || pt == Vector3.zero) continue;
                if (Vector3.Distance(pu, pt) < 300f)
                {
                    b.Pickup[u] = (t, now, 1, goal);
                    MoveC(bus, new MoveComplexData { TargetVector = goal, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 100f, LimitSpeed = false, UnitList = Ints(new List<int> { u, t }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9110 });
                    if (Few(pickupLogs++, 12)) Log($"bot {b.Uid}: pickup: squad {u} and transport {t} met ({Vector3.Distance(pu, pt):0} apart): load order");
                }
                else if (!b.PickupFollow.TryGetValue(u, out float fl) || now - fl >= 20f)   // follow the squad as it walks, every 20 s
                {
                    b.PickupFollow[u] = now;
                    MoveC(bus, new MoveComplexData { TargetVector = pu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 50f, LimitSpeed = false, UnitList = Ints(new List<int> { t }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9111 });
                }
            }
        }
        // new pickups
        var groups = Threats(b); var busy = new HashSet<int>(b.Pickup.Values.Select(v => v.t));
        foreach (var u in b.Infantry.ToList())
        {
            if (b.Pickup.ContainsKey(u) || Aboard(u) || b.Retreating.ContainsKey(u) || !b.Cover.TryGetValue(u, out var cv) || cv.zone <= 0) continue;
            var zone = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == cv.zone); if (zone == null) continue;
            var pu = Pos(u); if (pu == Vector3.zero || aimedAt.ContainsKey(u) || Vector3.Distance(pu, zone.transform.position) <= 1500f || groups.Any(g => Vector3.Distance(g, pu) < 1200f)) continue;
            int men = unitIdOf.TryGetValue(u, out int uid) ? Math.Max(1, AiFacts.SquadSize(uid)) : 1;
            int best = 0; float bestD = 2000f;
            foreach (var kv in b.Units)
            {
                int t = kv.Key;
                if (busy.Contains(t) || b.Infantry.Contains(t) || !seatsOf.TryGetValue(t, out int seats) || kv.Value is Role.Supply or Role.Air or Role.Heli or Role.AirAssault or Role.Arty or Role.AA) continue;
                if (b.DropAt.ContainsKey(t) || b.Retreating.ContainsKey(t)) continue;
                int used = 0; foreach (var a in aboard) if (a.Value == t) used += unitIdOf.TryGetValue(a.Key, out int rid) ? Math.Max(1, AiFacts.SquadSize(rid)) : 1;
                if (seats - used < men) continue;
                var pt = Pos(t); if (pt == Vector3.zero) continue; float d = Vector3.Distance(pt, pu); if (d < bestD) { bestD = d; best = t; }
            }
            if (best == 0) continue;
            foreach (var f in b.Forces) f.Units.Remove(best);
            busy.Add(best); b.PickupFollow[u] = now; b.Pickup[u] = (best, now, 0, zone.transform.position + new Vector3(rng.Next(-60, 60), 0, rng.Next(-60, 60)));
            MoveC(bus, new MoveComplexData { TargetVector = pu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 50f, LimitSpeed = false, UnitList = Ints(new List<int> { best }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9111 });
            S(b, "pickup_started"); if (Few(pickupLogs++, 12)) Log($"bot {b.Uid}: pickup: squad {u} ({men} men) {Vector3.Distance(pu, zone.transform.position):0} from zone {zone.Data.HUDText} -> transport {best}, {bestD:0} away");
        }
    }

    // Infantry movement (Lateralus 19 Dec: "it never seems to sprint/smoke infantry", then "They should only sprint if they are far away from
    // enemies and moving", "They should only pop smoke if they are trying to run away/disengage", "they just need to favor cover in general, that
    // means moving from building to building, running along hedgerows", "if they are engaged and there is cover nearby, they should sprint
    // into the cover"):
    // - CoverRoute: a squad on foot sent to a zone walks a chain of queued waypoints, one every ~150 m along the way, each moved onto the best
    //   cover within 70 m of the straight line (building, else forest, else hedgerow/vegetation cells of the map; open ground if none), and
    //   ends on the best cover within 200 m of the zone. Sprint only when it has more than 300 m to go and no enemy group within 800 m.
    // - Engaged: a squad on foot that an enemy weapon in range is aiming at sprints into the best cover within 120 m (not more than every 15 s).
    // - Smoke only when a squad disengages (Retreats).
    static int abilityLogs, coverLogs;
    static void CoverRoute(EcsEventBus bus, Bot b, int u, int zone, Vector3 goal, float now, SquadPurpose want = SquadPurpose.Hold)
    {
        if (Aboard(u) || (b.Cover.TryGetValue(u, out var cv) && cv.zone == zone)) return;   // already routed to this zone
        Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return; }
        if (p == Vector3.zero) return; MenOf(u);
        var taken = new HashSet<long>(); foreach (var bb in bots) foreach (var c in bb.Cover.Values) taken.Add(Cell(c.at));
        var points = new List<Vector3>(); float dist = Vector3.Distance(p, goal); int n = Math.Max(0, (int)(dist / 150f) - 1);
        // dev.19 test (Lateralus: squads "ran around that area and seemed to get confused by the river"): the waypoints sit on the straight
        // line, so across a river each one was on a bank the squad had to walk round to. If the line crosses water, no waypoints: the
        // game's pathfinding takes the squad to the end point by its own route (bridges).
        bool wet = CrossesWater(p, goal); if (wet) n = 0;
        for (int i = 1; i <= n; i++) { var q = Vector3.Lerp(p, goal, i / (float)(n + 1)); points.Add(FindCover(q, 70f, taken, out var c1, out _, true) ? c1 : q); }
        bool tall = b.Units.TryGetValue(u, out var role) && role is Role.AT or Role.Recon;   // infantry ATGM / recon: tall buildings
        var end = FindCover(goal, AiRules.SquadMinds.On(b.Group.Plus) ? 320f : 200f, taken, out var c2, out string kind, !AiRules.SquadMinds.On(b.Group.Plus), tall: tall) ? c2 : goal; points.Add(end);
        // into the building (Lateralus 19 Dec: "I don't think the AI is able to put infantry in buildings"): the vanilla Skirmish infantry move
        // ends with AtDestination UnloadAndEnterRandomBuildings; the game's move system then runs its enter-building stage
        // (MoveComplexSystem.EnterBuildingStage -> BuildingService.TryAddEnterBuildingCommand). A route that ends on a building cell asks for
        // UnloadAndEnterSingleBuilding on its last point, so the squad goes into the building it was sent to.
        // never to a place without cover: a wider search, else it stays where it is covered
        if (AiRules.SquadMinds.On(b.Group.Plus) && kind == "") { if (FindCover(goal, 600f, taken, out var far, out kind)) end = far; else if (garrisoned.Contains(u) || Terrain(p) == 2) { S(b, "stays_no_cover_there"); return; } }
        bool intoBuilding = kind.Contains("building"); if (AiRules.SquadMinds.On(b.Group.Plus)) { if (SetIntent(b, u, end, want, intoBuilding, notes.GetValueOrDefault(u) ?? "")) b.Cover[u] = (zone, end); return; }
        // Lateralus 21 Dec 2026 ("they are always standing out in the open and trying to fight in the open"): on the way the squad only returns
        // fire and does not chase (aggressive radius 0; under fire Engaged sends it into cover); it engages freely (150) from its last point
        for (int i = 0; i < points.Count; i++)
            MoveS(bus, new MoveSimpleData { TargetVector = points[i], PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = i == points.Count - 1 ? RulesOfEngagementEnum.Aggressive : RulesOfEngagementEnum.Retaliate, Queue = i > 0,
                UnitList = Ints(new List<int> { u }), AggressiveRadius = i == points.Count - 1 ? new AggressiveRadiusData(150, 150, 0) : new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = intoBuilding && i == points.Count - 1 ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        b.Cover[u] = (zone, end);
        if (coverLogs++ < 10) Log($"bot {b.Uid}: squad {u} -> zone through {points.Count} cover point(s){(wet ? " (water on the way: no waypoints)" : "")}, ends in {(kind == "" ? "the open" : kind)}");
        if (dist > 300f && !Groups(b).Any(g => Vector3.Distance(g.at, p) < 800f) && !(b.SprintAt.TryGetValue(u, out var st) && now - st < 40f))
        {
            b.SprintAt[u] = now;
            try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); if (abilityLogs++ < 10) Log($"bot {b.Uid}: squad {u} sprints ({dist:0} m to go, no enemy within 800 m)"); } catch (Exception e) { Err("sprint", e); }
        }
    }
    // an anti-tank squad on foot: the best cover at ~80 % of its anti-tank range from the armour, on its own side
    static void AtCover(EcsEventBus bus, Bot b, int u, Vector3 armour)
    {
        Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return; }
        if (p == Vector3.zero) return;
        MenOf(u); float range = unitIdOf.TryGetValue(u, out int id) ? AiFacts.GroundRange(id) : 0f; float stand = Mathf.Clamp(range * 0.8f, 150f, 600f);
        var away = p - armour; away.y = 0f; if (away.sqrMagnitude < 1f) away = b.Spawn - armour; away.y = 0f;
        var want = armour + away.normalized * Math.Min(stand, away.magnitude);
        bool tall = b.Units.TryGetValue(u, out var role) && role is Role.AT;
        var spot = FindCover(want, 200f, new HashSet<long>(), out var c, out string kind, true, tall: tall) ? c : want;
        if (AiRules.SquadMinds.On(b.Group.Plus) && garrisoned.Contains(u) && Flat(p, armour) < range && Flat(p, armour) > 120f) { S(b, "stays_and_fights"); return; }   // it can fire from the building it is in
        if (AiRules.SquadMinds.On(b.Group.Plus)) { if (SetIntent(b, u, spot, SquadPurpose.Hold, kind.Contains("building"), "AtCover")) b.Cover[u] = (-1, spot); S(b, "at_squad_cover"); return; }
        MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, Queue = true,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "" });
        b.Cover[u] = (-1, spot);
        S(b, "at_squad_cover"); if (Few(atCoverLogs++, 12)) Log($"bot {b.Uid}: anti-tank squad {u} -> {(kind == "" ? "open ground" : kind)} {Vector3.Distance(spot, armour):0} from the armour group (range {range:0})");
    }
    static int atCoverLogs, capLogs;
    const float CapSeconds = 240f; static readonly Dictionary<int, (Vector3 p, float at)> capCheck = new();
    static bool RearZone(Bot b, ObjectiveZoneScript z, List<(Vector3 at, int cost, bool armour, int best)> groups)
    {
        if (z == null || z.Data == null || z.CapturedBy != null) return false;
        if (ShareOf(b, z) >= AiOps.HomeEnd) return false;   // until 22 Dec: the first 35 % of the way between the spawns; Foxtrot on Daugavpils (37 %) was a battle group's target
        if (groups.Any(g => Vector3.Distance(g.at, z.transform.position) < 900f)) return false;
        try
        {
            if (z.TeamTryingToCapture != null && z.TeamTryingToCapture.UID != b.TeamUid) return false;
            if (z.TeamsInside != null) foreach (var kv in z.TeamsInside) if (kv.Key != null && kv.Key.UID != b.TeamUid && kv.Value > 0) return false;
        }
        catch { }
        return true;
    }
    // one unit per rear zone and team caps it (CaptureObjective): a free ground vehicle of a line task force without riders, nearest the zone
    // (else a squad on foot); it rejoins as a new task force when the zone is no longer a rear zone (taken) or after 3 min
    static void Cappers(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, List<ObjectiveZoneScript> rear, List<TaskForce> line, float now)
    {
        foreach (var kv in b.Cappers.ToList())
        {
            // match g33: two IFVs told to cap a rear zone as they came in stood at the spawn for 90 and 250 s; still there after 12 s: told again
            if (AiRules.RearZoneCaps.On(b.Group.Plus) && b.Units.ContainsKey(kv.Value.u) && now - capCheck.GetValueOrDefault(kv.Value.u).at > 12f)
            {
                var at = PosOf(kv.Value.u); var was = capCheck.GetValueOrDefault(kv.Value.u); capCheck[kv.Value.u] = (at, now); var to = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == kv.Key);
                if (was.at > 0f && to != null && Flat(at, was.p) < 15f && Flat(at, to.transform.position) > 400f) { S(b, "capper_told_again"); Drive(bus, new List<int> { kv.Value.u }, new(), to.transform.position, 40f, -9170); }
            }
            int zu = kv.Key, u = kv.Value.u; var z = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == zu);
            bool alive = b.Units.ContainsKey(u), all = CapsHome(b), stuck = all && alive && z != null && CapStuck(b, zu, u, z, now); bool done = z == null || !rear.Contains(z) || (all ? stuck : now - kv.Value.at > CapSeconds);
            if (alive && !done) continue;
            b.Cappers.Remove(zu);
            if (alive && b.Units[u] is not Role.Other && !b.Retreating.ContainsKey(u)) { var tf = new TaskForce { Kind = b.Units[u], StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf); }
            if (Few(capLogs++, 16)) Log($"bot {b.Uid}: rear-zone capper {u} {(alive ? "rejoins" : "lost")} ({(z == null ? "zone gone" : z.CapturedBy != null ? "zone " + z.Data.HUDText + " taken" : stuck ? "gets no nearer" : now - kv.Value.at > CapSeconds ? "4 min" : "zone " + z.Data.HUDText + " no longer a rear zone")})");
        }
        // in the first 2 minutes a ride with its squad does not stop for a zone at home, a tank behind it does (match g61, 24 Dec 2026: the four squads on fast wheels led the column and all four were given such a zone)
        bool race = AiRules.OpeningRace.On(b.Group.Plus) && now - b.BattleAt < 120f;
        foreach (var z in CapsHome(b) ? rear.OrderByDescending(ZoneValue).ThenBy(z => Flat(z.transform.position, b.Spawn)).ToList() : rear)
        {
            int zu = z.Data.UID;
            if (bots.Any(o => o.TeamUid == b.TeamUid && o.Cappers.ContainsKey(zu))) continue;
            int pick = 0; float best = float.MaxValue; bool home = CapsHome(b);
            if (home) { (pick, best) = CapPick(b, z, now); if (pick != 0 && bots.Any(o => o != b && o.TeamUid == b.TeamUid && CapsHome(o) && CapPick(o, z, now) is { u: not 0 } other && other.d < best)) continue; }   // the bot whose unit is there first; it gets its turn within 6 s
            else foreach (var pass in new[] { false, true })
            {
                foreach (var tf in line)
                    foreach (var u in tf.Units)
                    {
                        bool inf = b.Infantry.Contains(u);
                        // the LLM's team: a squad whose ride is beside it is in it or about to be, it goes where the ride goes (match g23: "he forgot to get his own +4": Golf was given to such a squad, then to a
                        // tank 3,900 away); a ride with its squad may cap
                        if (AiRules.RearZoneCaps.On(b.Group.Plus) && inf && b.HomeT.TryGetValue(u, out int own) && b.Units.ContainsKey(own) && Flat(PosOf(own), PosOf(u)) < 60f) continue;
                        if (inf != pass || Aboard(u) || (aboard.ContainsValue(u) && (!AiRules.RearZoneCaps.On(b.Group.Plus) || race)) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.DropAt.ContainsKey(u) || !b.Units.TryGetValue(u, out var r) || r is Role.Supply or Role.Other) continue;
                        if (b.Cappers.Values.Any(c => c.u == u) || b.Watch.ContainsKey(u) || b.Garrison.ContainsKey(u) || Posted(b, u) || b.Raid?.Car == u || Kept(b, u, now) || Aside("cappers", b, u, $"looked at it for {z.Data.HUDText}, which is empty")) continue;
                        Vector3 p = b.LastPos.TryGetValue(u, out var lp) ? lp : Vector3.zero;
                        if (p == Vector3.zero) { try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; } }
                        if (p == Vector3.zero) continue;
                        float d = Vector3.Distance(p, z.transform.position); if (d < best) { best = d; pick = u; }
                    }
                if (pick != 0) break;
            }
            if (pick == 0) continue;
            // the LLM's team: the bot with the nearest vehicle does it (it gets its turn within 6 s)
            if (!home && AiRules.RearZoneCaps.On(b.Group.Plus) && bots.Any(o => o != b && o.TeamUid == b.TeamUid && o.Forces.Any(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault) && f.Units.Any(u => !o.Infantry.Contains(u) && !(race && aboard.ContainsValue(u)) && o.Units.TryGetValue(u, out var ro) && ro is Role.Armor or Role.Ifv or Role.Transport or Role.AT or Role.Recon
                && !o.Retreating.ContainsKey(u) && !o.DropAt.ContainsKey(u) && !o.Pickup.ContainsKey(u) && !Posted(o, u) && o.Raid?.Car != u && o.LastPos.TryGetValue(u, out var op) && Vector3.Distance(op, z.transform.position) < best - 300f)))) continue;
            foreach (var f in b.Forces) f.Units.Remove(pick);
            b.Cappers[zu] = (pick, now);
            Capture(bus, b, new CaptureZoneData { ObjectiveZoneUID = zu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                UnitList = Ints(new List<int> { pick }), AggressiveRadius = new AggressiveRadiusData(300, 300, 0) });
            if (AiRules.GeneralFirst.On(b.Group.Plus) && Tune.GeneralFirst.For(b.Uid) > 0f) llm?.Tell($"your staff sends one {b.Units[pick]} of {b.Army.G[b.Army.Of(pick)].Id} to take {z.Data.HUDText} on its way");
            S(b, "rear_zone_capper"); if (Few(capLogs++, 16)) Log($"bot {b.Uid}: unit {pick} ({b.Units[pick]}) caps rear zone {z.Data.HUDText} on the way ({(home ? $"{ZoneValue(z)} points, there in about {best:0} s" : $"{best:0} away")}); the rest go to the zones further forward");
        }
    }
    static void Engaged(EcsEventBus bus, Bot b, float now)
    {
        // Lateralus 21 Dec 2026: also a squad in the open with an enemy armour group within 900 (not more than every 45 s), into cover within 150
        var armour = Groups(b).Where(g => g.armour).Select(g => g.at).ToList();
        if (!stateBroken) foreach (var u in b.Infantry) { if (Aboard(u)) b.WasAboard.Add(u); else if (b.WasAboard.Remove(u)) { b.OutAt[u] = now; S(b, "squad_got_out"); } }
        if (AiRules.SquadMinds.On(b.Group.Plus)) { Squads(bus, b, now); return; }   // CommanderSquad.cs
        foreach (var u in b.Infantry)
        {
            if (Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.Watch.ContainsKey(u)) continue;
            bool fired = aimedAt.ContainsKey(u); float last = b.SmokeAt.TryGetValue(u, out var t) ? t : -999f;
            if (fired ? now - last < 15f : armour.Count == 0 || now - last < 45f) continue;
            Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; }
            if (p == Vector3.zero || (!fired && !armour.Any(g => Vector3.Distance(g, p) < 900f))) continue;
            MenOf(u); b.SmokeAt[u] = now;   // (re-used as the "moved to cover under fire" timer)
            if (!FindCover(p, AiRules.SquadMinds.On(b.Group.Plus) ? 200f : fired ? 120f : 150f, new HashSet<long>(), out var spot, out string kind, !AiRules.SquadMinds.On(b.Group.Plus)) || Vector3.Distance(p, spot) < 15f) continue;
            MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = AiRules.SquadMinds.On(b.Group.Plus) && kind.Contains("building") ? RulesOfEngagementEnum.Retaliate : RulesOfEngagementEnum.Aggressive, Queue = false,
                UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
            try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); } catch { }
            b.Cover[u] = (-1, spot);   // the dash replaces the route; the next order pass (within 90 s) routes the squad on to its zone again
            if (Few(abilityLogs++, 16)) Log($"bot {b.Uid}: squad {u} {(fired ? $"under fire ({aimedAt[u]})" : "in the open, enemy armour within 900")}: sprints into {kind} {Vector3.Distance(p, spot):0} m away");
        }
    }
    // depot spot: nearest forest cell within 150, else 20 on the spawn side of the nearest building cell (when that is not a building
    // too); else the point itself
    static Vector3 DepotSpot(Vector3 at, Vector3 spawn, out string where)
    {
        where = "open ground";
        if (FindCover(at, 150f, new HashSet<long>(), out var f, out string kind, false, forestFirst: true))
        {
            if (kind == "forest") { where = "forest"; return f; }
            var away = spawn - f; away.y = 0f; var behind = f + away.normalized * 20f;
            if (Terrain(behind) != 3) { where = "behind a building"; return behind; }
        }
        return at;
    }
    static int Terrain(Vector3 q)
    {
        try { var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return -1;
              return (int)Pixel(map, q).TerrainData; } catch { return -1; }
    }
    static Il2CppBrokenArrow.Client.Ecs.Navigation.MapPixel Pixel(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 q)
    {
        int x = Math.Clamp(map.WorldToPixelX(q.x), 0, map._maxX), z = Math.Clamp(map.WorldToPixelY(q.z), 0, map._maxY);
        return map._pixels[checked(x * map._stride + z)];
    }
    static float Ground(Il2CppBrokenArrow.Client.Ecs.Navigation.MapMetaData map, Vector3 q, float roof)
    {
        float g = roof;
        for (float dx = -20f; dx <= 20f; dx += 10f)
            for (float dz = -20f; dz <= 20f; dz += 10f)
            { var px = Pixel(map, new Vector3(q.x + dx, 0f, q.z + dz)); if ((int)px.TerrainData != 3 && px.Height < g) g = px.Height; }
        return g;
    }
    static bool CrossesWater(Vector3 a, Vector3 b)
    {
        if (coverBroken) return false;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false;
            float d = Vector3.Distance(a, b); int n = Math.Max(1, (int)(d / 20f));
            for (int i = 1; i < n; i++) if ((int)Pixel(map, Vector3.Lerp(a, b, i / (float)n)).TerrainData == 5) return true;   // TerrainType.Water
            return false;
        }
        catch { return false; }
    }
    static long Cell(Vector3 v) => ((long)Mathf.RoundToInt(v.x / 20f) << 32) ^ (uint)Mathf.RoundToInt(v.z / 20f);
    static bool coverBroken;
    // best cover near a point: building cells first, then forest, then (when asked) vegetation / hedgerows; nearest of the best kind.
    // forestFirst (supply depots): forest before buildings. tall (infantry ATGM and recon squads, Lateralus 19 Dec: "bots should favor putting
    // ATGMs and Recon in tall buildings"): the tallest building at least 8 m high wins, less 1 m per 20 m of distance; else as usual. Height
    // = the map cell's height (roof height on building cells) less the lowest non-building cell within 20 m.
    static bool FindCover(Vector3 at, float radius, HashSet<long> taken, out Vector3 spot, out string kind, bool hedges = false, bool forestFirst = false, bool tall = false)
    {
        spot = at; kind = "";
        if (coverBroken) return false;
        try
        {
            var map = Il2CppBrokenArrow.Client.Ecs.Controllers.GameController.Instance?.MapMetaData; if (map == null) return false;
            var best = new float[] { float.MaxValue, float.MaxValue, float.MaxValue }; var at3 = new Vector3[] { at, at, at };   // building, forest, vegetation
            float tallScore = float.MinValue, tallH = 0f; var tallAt = at;
            for (float dx = -radius; dx <= radius; dx += 10f)
                for (float dz = -radius; dz <= radius; dz += 10f)
                {
                    float d2 = dx * dx + dz * dz; if (d2 > radius * radius) continue;
                    var q = new Vector3(at.x + dx, at.y, at.z + dz); if (taken.Contains(Cell(q))) continue;
                    var px = Pixel(map, q); int t = (int)px.TerrainData;
                    int k = t == 3 ? 0 : t == 2 ? 1 : t == 1 && hedges ? 2 : -1; if (k == 0 && RealHouses && (HouseAt(q) is not { } real || taken.Contains(Cell(real.At)))) continue;
                    // squads go into the trees, not to their edge: the nearest forest cell is always the outermost one, so half of the men stood in the field (match g48, squad 230 for 40 s). Each side without trees counts as 6 further
                    if (k == 1 && AiRules.RealCover.On(plusNow) && !hedges && d2 < best[1]) { int bare = 0; for (int a = -10; a <= 10; a += 10) for (int c = -10; c <= 10; c += 10) if ((a != 0 || c != 0) && (int)Pixel(map, new Vector3(q.x + a, q.y, q.z + c)).TerrainData != 2) bare++; if (bare > 3) continue; float far = Mathf.Sqrt(d2) + 6f * bare; d2 = far * far; }
                    if (k >= 0 && d2 < best[k]) { best[k] = d2; at3[k] = q; }
                    if (tall && k == 0)
                    {
                        float h = px.Height - Ground(map, q, px.Height), score = h - Mathf.Sqrt(d2) / 20f;
                        if (h >= 8f && score > tallScore) { tallScore = score; tallH = h; tallAt = q; }
                    }
                }
            if (tallScore > float.MinValue) { spot = RealHouses && HouseAt(tallAt) is { } th ? new Vector3(th.At.x, at.y, th.At.z) : tallAt; kind = $"a tall building ({tallH:0} m)"; return true; }
            foreach (int k in forestFirst ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 })
                if (best[k] < float.MaxValue) { spot = k == 0 && RealHouses && HouseAt(at3[k]) is { } hh ? new Vector3(hh.At.x, at.y, hh.At.z) : at3[k]; kind = k == 0 ? "a building" : k == 1 ? "forest" : "hedgerow cover"; return true; }
            return false;
        }
        catch (Exception e) { coverBroken = true; Log("cover search off (map cells unreadable): " + (e.InnerException ?? e).Message); return false; }
    }

    // Retreat (Lateralus 19 Dec: "it never seems to want to repair its units or retreat them when they are low HP"): a ground vehicle or
    // helicopter under 35 % of the highest health it has had leaves its task force and drives to the supply depot (resupply and repair
    // happen there); it rejoins as a new task force at 90 % health or after 4 min. First lines logged.
    static int retreatLogs, backLogs;
    // a unit's ammo left, 0..100 by supply cost; -1 = unknown or unlimited
    static float AmmoPct(EcsEventBus bus, int u)
    {
        try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); return a.InfiniteAmmo ? -1f : a.AmmoCostPercents; }
        catch { return -1f; }
    }
    // kg of ammunition missing (AmmoFull: the most it was ever seen with); 300 when its full load is not known
    static float AmmoGap(EcsEventBus bus, Bot b, int u)
    {
        try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); if (a.InfiniteAmmo) return 0f; float full = Math.Max(b.AmmoFull.GetValueOrDefault(u), a.AmmoCostPercents > 0 ? a.AmmoCost * 100f / a.AmmoCostPercents : 0f); return full > 0f ? Math.Max(1f, full - a.AmmoCost) : 300f; }
        catch { return 300f; }
    }
    static void Retreats(EcsEventBus bus, Bot b, float now, ObjectiveZoneScript[] zones)
    {
        SmokeFired(b, now);
        foreach (var kv in b.Units.ToList())
        {
            int u = kv.Key; var role = kv.Value;
            if (role is Role.Air or Role.Supply or Role.AirAssault or Role.Other || Aboard(u) || Locked(u)) continue;
            bool inf = b.Infantry.Contains(u);
            float hp;
            try { hp = bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch (Exception e) { Err("retreat hp", e); return; }
            if (hp <= 0f) continue;
            if (hp > b.MaxHp.GetValueOrDefault(u)) b.MaxHp[u] = hp; float max = b.MaxHp[u]; if (hp / max < b.Hp.GetValueOrDefault(u, 1f) - 0.01f) hitAt[u] = now; b.Hp[u] = hp / max; if (b.LrSam.Contains(u)) SamLook(b, u, hp / max, now);
            // The general's team (Osama 27 Dec 2026, his first match on 0.9.16c: "all vehicles and infantyry should smoke when theyre 60% hp", "they need to smoke and run to reapir"): every ground vehicle and every squad goes back at 60 % health or less, with smoke.
            // The ordinary bots too since 28 Dec 2026 (Osama: "Yes just change it"). Helicopters as before, under 50 %
            bool sixty = AiRules.SmokeAndRepair.On(b.Group.Plus) && role != Role.Heli, hurt = sixty ? hp <= b.Group.Num(Tune.RetreatHealth) * max : hp < (inf ? 0.4f : role == Role.Heli ? b.Group.Num(Tune.HeliRetreat) : 0.5f) * max; bool stays = hurt && Aside("repair", b, u, $"sent it to the repair at {hp / max:P0} health"); if (stays) hurt = false;
            // A unit that was hit for all it had stays 5 to 10 s at a health just above 0 before it is gone (fight 10337446: 12 -> 0.0, UnitPotentialDeathResetSystem waits 5 s for the other PC). It is lost: no order, no smoke count
            if (sixty && hp < 0.005f * max) { if (b.Dying.Add(u)) S(b, "retreat_too_late"); continue; }
            if (b.Retreating.TryGetValue(u, out float since))
            {
                if (sixty && hurt && b.Rearming.Contains(u) && !(b.RetreatSmoke.TryGetValue(u, out var had) && had.at >= since)) RetreatSmoke(bus, b, u, role, now);   // it left for ammunition and was hit on the way
                // Lateralus 21 Dec 2026 ("when sending units back to repair, they don't let it repair fully, they immediately give the unit another
                // order once it starts repairing"; his dev.32 log: squads left "after 120 s at the depot" at 23 % three times, never having got
                // there): the time counts from arrival (within 150 of the repair spot), not from the order. A unit sent to the depot comes back at
                // 95 % health (and 90 % ammo when re-arming), or when health and ammo have not risen for 90 s since it arrived, or 7 min after it
                // arrived, or when it has not arrived 5 min after the order. A squad that only fell back into cover (no depot) keeps the old 120 s.
                bool rearm = b.Rearming.Contains(u); float ap = rearm ? AmmoPct(bus, u) : 100f;
                string why = null;
                if (stays && !rearm) why = "the general wants it to fight on";
                else if (b.RepairAt.TryGetValue(u, out var rat))
                {
                    Vector3 pos = Vector3.zero; try { pos = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
                    bool stands = WatchStands(b); float moved = TripMoved(u, pos, now);
                    if (!b.RepairArrive.ContainsKey(u) && pos != Vector3.zero && AiGuns.Arrived(stands, Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(rat.x, 0, rat.z)), moved)) { b.RepairArrive[u] = now; b.RepairProgressAt[u] = now; b.RepairBestHp[u] = -1f; }
                    if (!inf && !b.RepairArrive.ContainsKey(u) && WrongWay(bus, b, u, role, pos, rat, since, rearm, hp / max, now)) continue;
                    float progress = hp / max * 100f + (rearm && ap >= 0f ? ap : 0f);
                    if (b.RepairArrive.TryGetValue(u, out float arrived))
                    {
                        if (progress > b.RepairBestHp.GetValueOrDefault(u) + 0.5f) { b.RepairBestHp[u] = progress; b.RepairProgressAt[u] = now; }
                        else if (stands && (moved < 0f || moved >= AiGuns.Still)) { b.RepairProgressAt[u] = now; S(b, "watch_waited"); }   // it drives or walks, or the look before is too long ago to know (TARS #923): the 60 s do not run; 7 min at the dump still end it
                        if (hp >= b.Group.Num(Tune.RepairedAt) * max && (!rearm || ap >= 90f || (ap < 0f && now - arrived > 60f))) why = "repaired";
                        else if (AiRules.DepotTrips.On(b.Group.Plus) && rearm && now - b.RepairProgressAt.GetValueOrDefault(u) > 25f && Dumps(b).Where(c => Flat(c.at, rat) < 120f).Sum(c => c.kg) < 200f && Dumps(b).Any(c => c.kg >= 500f && Flat(c.at, rat) >= 120f))
                        { SendToDepot(bus, b, u, since, true); S(b, "rearm_next_dump"); continue; }   // this dump is used up and there is a full one
                        else if (now - b.RepairProgressAt.GetValueOrDefault(u) > 60f)
                        {   // nothing repaired for a minute: the dump is empty or gone; go to the next one, or wait up to 5 min for a truck
                            bool here = Dumps(b).Any(c => Flat(c.at, rat) < 120f); var next = RepairSpot(b, pos, out _, out var nd);
                            if (!here && nd.IsAlive && Flat(next, rat) > 120f) { SendToDepot(bus, b, u, since, rearm); S(b, "repair_next_dump"); continue; }
                            if (here || now - arrived > 300f) { why = here ? "no more repair for 60 s" : "no supply for 5 min"; NothingLoaded(b, u, role, pos, rat, moved, ap, hp / max, now); }
                        }
                        else if (now - arrived > 420f) why = "7 min at the dump";
                    }
                    // Osama 24 Dec 2026, match g54: "an S-350 just sat with no ammo for the longest time", "never rearmed". Sent to a dump 1,911 away it reversed its 350 from the enemy, then the resupply order behind that never began: it stood there
                    // for the last 7 min, empty. A vehicle that stands 20 s on its way is sent again, at once and without the reverse; every second time as a plain drive to the nearest dump that has enough
                    else if (AiRules.DepotTrips.On(b.Group.Plus) && !inf && pos != Vector3.zero && now - since < 540f)
                    {
                        if (!depotStill.TryGetValue(u, out var ds) || Flat(ds.at, pos) > 12f) depotStill[u] = (pos, now, ds.tries);
                        else if (now - ds.since > 20f)
                        {
                            depotStill[u] = (pos, now, ds.tries + 1); depotGo.Add(u); if (ds.tries % 2 == 1) depotPlain.Add(u); string to; try { to = SendToDepot(bus, b, u, since, rearm); } finally { depotGo.Remove(u); depotPlain.Remove(u); }
                            S(b, "depot_sent_again"); if (Few(depotLogs++, 60)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: {role} {u} stood 20 s on its way{(rearm ? $" to re-arm ({ap:0} % ammunition)" : " to the repair")}: sent again to {to}{(ds.tries % 2 == 1 ? ", plain drive" : "")}"); continue;
                        }
                    }
                    else if (now - since > 540f) why = "did not reach the depot in 9 min";   // 5 until 22 Dec: squads on foot need about 4-5 min for 1,400, and turned round just before they got there
                }
                else if (hp >= 0.9f * max) why = "repaired";
                else if (now - since > (inf ? 120f : 240f)) why = "timeout";
                if (why != null)
                {
                    float at0 = b.RepairArrive.TryGetValue(u, out float ar0) ? ar0 : -1f;
                    b.Retreating.Remove(u); b.Rearming.Remove(u); depotStill.Remove(u); TripOver(u); b.Cover.Remove(u); b.RepairAt.Remove(u); b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u);
                    var tf = new TaskForce { Kind = role, Support = role is Role.Arty or Role.AA, StageAt = now, Front = AiRules.FrontAa.On(b.Group.Plus) && role == Role.AA && !b.LrSam.Contains(u) && !b.StaticRadar.Contains(u) && !b.Spaag.Contains(u) }; tf.Units.Add(u); b.Forces.Add(tf);   // Front: MANPADS and SHORAD go back to their group, not to the rear park
                    S(b, why == "repaired" ? "back_in_action_repaired" : "back_in_action_timeout"); JoinLane(b, u, "repaired");
                    if (Few(backLogs++, 40)) Log($"bot {b.Uid}: unit {u} ({role}) back in action ({why}) {now - since:0} s after the order{(at0 >= 0f ? $", {now - at0:0} s at the depot" : "")} ({hp / max:P0} health{(rearm ? $", {ap:0} % ammo" : "")})");
                }
                continue;
            }
            // transport pull-back (Lateralus 19 Dec: "Lets take these"; vanilla Kadaga A#Assault: group health <= a random 40-70 % -> smoke,
            // aggressive radius 0 for 20 s and a plain move to the nearest zone its team holds, then back to the attack): a transport (a vehicle
            // with seats) between 35 % and that roll pops smoke and pulls back, at most once a minute; below 35 % it goes to the depot as below
            // The general's team: from 60 % down the retreat rule has it, also in the middle of a pull-back; the 20 s pull-back is for a roll of 60 to 70 % only, without smoke, so the charge is there for the retreat
            if (hurt && sixty) b.PullBack.Remove(u);
            else if (!inf && seatsOf.ContainsKey(u) && role is not (Role.Arty or Role.AA))
            {
                if (b.PullBack.TryGetValue(u, out float pb))
                {
                    if (now - pb >= 20f && pb > 0f)
                    {
                        b.PullBack[u] = -now; var tf = new TaskForce { Kind = role, StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf);   // negative = rejoined at that time
                        if (Few(retreatLogs++, 12)) Log($"bot {b.Uid}: transport {u} back to the attack after its 20 s pull-back");
                    }
                    if (pb > 0f || now + pb < 60f) { if (pb > 0f) continue; }
                    else b.PullBack.Remove(u);
                }
                if (hp >= 0.5f * max && hp <= (sixty ? b.Group.Num(Tune.RetreatHealth) + (float)rng.NextDouble() * 0.10f : 0.50f + (float)rng.NextDouble() * 0.20f) * max && !b.PullBack.ContainsKey(u) && aboard.ContainsValue(u) && !Aside("repair", b, u, null))   // with riders only: an empty IFV fights on in its group
                {
                    b.PullBack[u] = now; foreach (var f in b.Forces) f.Units.Remove(u);
                    Vector3 p = Vector3.zero; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
                    var own = zones?.Where(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid).OrderBy(z => Vector3.Distance(z.transform.position, p)).FirstOrDefault();
                    var to = own != null ? own.transform.position : b.Depot;
                    MoveC(bus, new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged, ErrorRadius = 500f, LimitSpeed = true, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9112 });
                    S(b, "transport_pullback"); if (Few(retreatLogs++, 12)) Log($"bot {b.Uid}: transport {u} ({role}) at {hp / max:P0} health: pulls back 20 s to {(own != null ? "zone " + own.Data.HUDText : "the depot")}");
                    continue;
                }
            }
            // Re-arm (Lateralus 20 Dec: "make sure units are refilling/repairing at the supply drops as well"): a ground vehicle (not AA or
            // artillery, which have their own supply rules) at 30 % ammo or less goes to the depot when it holds at least 500 kg, and comes back
            // at 90 % ammo or after 4 min. Checked every 18 s per vehicle.
            bool lowAmmo = false;
            // the LLM's team: MANPADS squads and AA without a radar of its own too (KeepRadars sees to the others); the missiles are nearly all of their ammunition's worth
            if (AiRules.AaRearm.On(b.Group.Plus) && role == Role.AA && !radars.ContainsKey(u) && now >= b.AmmoCheck.GetValueOrDefault(u))
            {
                b.AmmoCheck[u] = now + 18f; if (CachesKnown && Dumps(b).Sum(c => c.kg) >= 300f) { float ap = AmmoPct(bus, u); if (ap >= 0f && ap <= b.Group.Num(Tune.AaRearmAt) && !aimedAt.ContainsKey(u) && !Aside("rearm", b, u, "sent it back for ammunition")) { string to = SendToDepot(bus, b, u, now, true); S(b, "manpads_rearm"); if (Few(keepLogs++, 90)) Log($"bot {b.Uid}: AA {u} at {ap:0} % ammunition: re-arms at {to}"); continue; } }
            }
            if (!inf && hp >= 0.35f * max && role is not (Role.AA or Role.Arty or Role.Heli) && now >= b.AmmoCheck.GetValueOrDefault(u))
            {
                b.AmmoCheck[u] = now + 18f;
                if (CachesKnown && Dumps(b).Sum(c => c.kg) >= 300f) { float ap = AmmoPct(bus, u); lowAmmo = ap >= 0f && ap <= b.Group.Num(Tune.RearmAt) && !Aside("rearm", b, u, "sent it back for ammunition"); }
            }
            if (inf && hurt && Supplied(b, u)) { S(b, "squad_heals_at_ride"); continue; }   // CommanderSupply.cs
            if (inf && (hurt || lowAmmo) && HealsInZone(b, u, now)) continue;   // CommanderHeal.cs
            if (!hurt && !lowAmmo) continue;   // vehicles at 50 % (35 until 22 Dec: a third of the losses were damaged vehicles that left too late)
            if (AiRules.SmokeAndRepair.On(b.Group.Plus) && !inf && aboard.ContainsValue(u)) { float asked = now - b.UnloadAt.GetValueOrDefault(u, -99f); if (asked > 20f) { b.UnloadAt[u] = now; if (hurt) RetreatSmoke(bus, b, u, role, now); DropRiders(bus, b, u); continue; } if (asked < 6f) continue; }   // squads out first, then it leaves
            b.Retreating[u] = now; foreach (var f in b.Forces) f.Units.Remove(u);
            if (lowAmmo) b.Rearming.Add(u);
            string cover = inf && sixty ? RetreatSmoke(bus, b, u, role, now) : "";   // squads of the general's team: smoke first, then they run
            if (inf && CachesKnown && Dumps(b).Count > 0)
            {   // squads heal at supply dumps too (Lateralus 21 Dec 2026): sprint, then walk (or ride a transport) to the depot
                try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); } catch { }
                b.Retreating.Remove(u); SendToDepot(bus, b, u, now, false);
                S(b, "squad_to_depot"); if (Few(retreatLogs++, sixty ? 120 : 24)) Log($"bot {b.Uid}: squad {u} at {hp / max:P0} health: goes to heal at the depot{cover}");
                continue;
            }
            if (inf)
            {   // a squad disengages (Lateralus 19 Dec: smoke only when running away): smoke, sprint, 300 m back toward its spawn into the best cover there
                Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; }
                var back = p + (b.Spawn - p).normalized * 300f; if (FindCover(back, 100f, new HashSet<long>(), out var spot, out _, true)) back = spot;
                if (AiRules.SquadMinds.On(b.Group.Plus)) { SetIntent(b, u, back, SquadPurpose.FallBack, false, "Disengage"); S(b, "squad_disengage"); if (Few(retreatLogs++, 120)) Log($"bot {b.Uid}: squad {u} at {hp / max:P0} health: falls back 300 m into cover, no supply dump known{cover}"); continue; }
                // the ordinary bots: no smoke order here (AI audit, Lateralus 19 Dec "go"): the engine's SmokeAbilitySystem deploys smoke for bot units by itself
                // (GLOBAL_BOT_AUTO_SMOKE_DISABLED is its switch); a second smoke order only spent charges
                try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Sprint, true, true); } catch (Exception e) { Err("disengage", e); }
                MoveS(bus, new MoveSimpleData { TargetVector = back, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false,
                    UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "" });
                S(b, "squad_disengage"); if (Few(retreatLogs++, 12)) Log($"bot {b.Uid}: squad {u} at {hp / max:P0} health: sprints back 300 m into cover");
                continue;
            }
            b.Retreating.Remove(u);
            string smoke = hurt ? RetreatSmoke(bus, b, u, role, now) : "";   // before the order that moves it
            string where = SendToDepot(bus, b, u, now, lowAmmo);
            S(b, lowAmmo ? "rearm_at_depot" : "retreat_to_depot"); if (Few(retreatLogs++, sixty ? 120 : 24)) Log($"bot {b.Uid}: unit {u} ({role}) {(lowAmmo ? "at 30 % ammo or less: goes to re-arm at" : $"at {hp / max:P0} health: retreats to")} {where}{smoke}");
        }
    }
    // Osama 27 Dec 2026, after fight 10326369: "we need the AI to use smoke and retreat to repair once he's a certain health. Tanks and ifvs", "Let's say half health". One smoke order for each trip of a tank or IFV that goes back for health; an IFV with
    // squads aboard gives it when they get out. 637694f9 (19 Dec) had taken our smoke orders out because the engine smokes for bots. It does (SmokeAbilitySystem.Update, build 27569374), but not at a health: when the missiles in flight and the weapons
    // aiming at the unit, as far as its side sees them, add up to a likely kill (IsTargetOverkilled) for a random delay. An order is refused without a charge or while the launcher cools down (GroupSystem.OnUnitAbility), so one on top of the
    // engine's own smoke costs nothing.
    // 27 Dec 21:49, fight 10337446: "IFGV's aren't smoking when they're low health", "all vehicles and infantyry should smoke when theyre 60% hp" (the DeepSeek AI): on the general's team every role but helicopters, squads too; the ordinary bots keep tanks
    // and IFVs. "No charge" now says which: the launcher is empty (most have one charge, and the engine's own smoke takes it when a missile comes in) or the unit has none.
    static bool smokeUnread;
    static string RetreatSmoke(EcsEventBus bus, Bot b, int u, Role role, float now)
    {
        if (AiRules.SmokeAndRepair.On(b.Group.Plus) ? role == Role.Heli : role is not (Role.Armor or Role.Ifv)) return ""; if (b.RetreatSmoke.TryGetValue(u, out var last) && now - last.at < 60f) return last.how;   // once a trip: an IFV had it when its squads got out
        int charges = -1; string how = ", smoke";
        try
        {
            if (!smokeUnread && entByUid.TryGetValue(u, out var e) && e.IsAlive)
            {
                bool launcher = e.Has<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>(); charges = launcher ? NativeEcs.EncodedInt<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>(e, "CurrentAmmoQuantity") : 0;
                if (charges <= 0) { S(b, "retreat_smoke_none"); S(b, launcher ? "retreat_smoke_spent" : "retreat_smoke_nolauncher"); S(b, "retreat_smoke_none_" + role); how = launcher ? ", no charge (spent)" : ", no charge (no launcher)"; b.RetreatSmoke[u] = (now, how); return how; }
                if (NativeEcs.EncodedField<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>(e, "TimeUntilCooldown") > 0f) { S(b, "retreat_smoke_cooling"); how = ", smoke (launcher cooling down)"; }   // ordered all the same: the engine refuses it by itself
            }
        }
        catch (Exception x) { smokeUnread = true; Log("smoke charges not readable, the order is given anyway: " + (x.InnerException ?? x).Message); }
        try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Smoke, true, true); b.RetreatSmoke[u] = (now, how); if (charges > 0) b.SmokeOrdered[u] = (now, charges); S(b, "retreat_smoke"); S(b, "retreat_smoke_" + role); return how; }
        catch (Exception x) { Err("retreat smoke", x); return ""; }
    }
    // Did it come out? The match log has no smoke launchers, so the charges are read again 2 s or more after the order: fewer = fired. One read an order; a unit lost before that is in neither count
    static void SmokeFired(Bot b, float now)
    {
        if (smokeUnread || b.SmokeOrdered.Count == 0) return;
        foreach (var (u, o) in b.SmokeOrdered.ToList())
        {
            if (now - o.at < 2f) continue; b.SmokeOrdered.Remove(u); if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue;
            try { S(b, NativeEcs.EncodedInt<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>(e, "CurrentAmmoQuantity") < o.charges ? "retreat_smoke_fired" : "retreat_smoke_refused"); }
            catch (Exception x) { smokeUnread = true; Log("smoke charges not readable after the order: " + (x.InnerException ?? x).Message); return; }
        }
    }
    // once a match: what the engine's own smoke for bots is set to
    static void SmokeSettings()
    {
        try
        {
            var c = GameConfig.Instance.BattleSystemSettings;
            Log(FormattableString.Invariant($"engine smoke for bots: {(Il2CppBrokenArrow.Client.Ecs.FogOfWar.Systems.SmokeAbilitySystem.GLOBAL_BOT_AUTO_SMOKE_DISABLED ? "OFF" : "on")}, by guns {c.AUTOSMOKE_AI_TRIGGER_BY_GUNS}, by missiles {c.AUTOSMOKE_AI_TRIGGER_BY_MISSILES}, after {c.AUTOSMOKE_AI_DELAY_MIN} to {c.AUTOSMOKE_AI_DELAY_MAX} s, chance by campaign difficulty {c.AUTOSMOKE_AI_DIFFICULTY_CHANCE_EASY} / {c.AUTOSMOKE_AI_DIFFICULTY_CHANCE_MEDIUM} / {c.AUTOSMOKE_AI_DIFFICULTY_CHANCE_HARD}"));
        }
        catch (Exception x) { Log("engine smoke settings not readable: " + (x.InnerException ?? x).Message); }
    }
    // to the fullest cache at the depot, within 25 of it (it was the depot point +-60: a unit could stop outside the cache's reach); Retreats
    // brings it back (repair spot kept for the arrival check). Squads may ride a transport there.
    // 22 Dec 2026: the unit gets the game's own resupply order on that dump (ResupplyCommand, what a player's right click on a dump gives, queued as
    // LuaUnit.ResupplyAtDepot does it): it drives into reach and stays until its health, ammunition and cargo are full. A vehicle with an enemy within
    // 1,200 first reverses 350 away from it, so its front armour stays towards the enemy (Lateralus 19 Dec: "If its a ground vehicle they should
    // reverse away"). Squads walk or ride there and heal beside it; anything the order cannot be given to gets the move order as before.
    static bool resupplyBroken;
    static readonly Dictionary<int, (Vector3 at, float since, int tries)> depotStill = new(); static readonly HashSet<int> depotGo = new(), depotPlain = new(); static int depotLogs;
    static EcsEventBus theBus;
    static string SendToDepot(EcsEventBus bus, Bot b, int u, float now, bool rearm)
    {
        b.Retreating[u] = now; GunGoes(u, Vector3.zero, now, trip: true); foreach (var f in b.Forces) f.Units.Remove(u); if (rearm) b.Rearming.Add(u);
        b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u); b.Cover.Remove(u); tripFrom.Remove(u);
        Vector3 at = Vector3.zero; try { at = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
        var repairAt = RepairSpot(b, at, out string where, out var dump, rearm && AiRules.DepotTrips.On(b.Group.Plus) ? AmmoGap(bus, b, u) : 0f, OneGunADump(b, u) ? u : 0); b.RepairAt[u] = repairAt; if (AiRules.WatchStands.On(b.Group.Plus)) { if (dump.IsAlive) tripDump[u] = dump; else tripDump.Remove(u); }
        bool inf = b.Infantry.Contains(u), heli = b.Units.TryGetValue(u, out var r) && r == Role.Heli; float within = GunBack(b, u); var near = Threats(b).Where(g => Flat(g, at) < within).OrderBy(g => Flat(g, at)).ToList(); if (within != 1200f && near.Count == 0 && !depotGo.Contains(u) && Threats(b).Any(g => Flat(g, at) < 1200f)) S(b, "gun_reverse_left_out"); Vector3 back = Vector3.zero;
        if (!inf && !heli && at != Vector3.zero && near.Count > 0 && !depotGo.Contains(u)) { var away = at - near[0]; away.y = 0f; if (away.sqrMagnitude > 1f) back = BackOut(b, at, away.normalized * BackLeg(b, u)); }
        Vector3 cover = Vector3.zero; bool hides = ThreatBack(b, u) && !depotGo.Contains(u) && dangers.TryGetValue(u, out var aims) && Hide(at, aims, out cover); if (hides) { back = cover; S(b, "tank_repair_through_cover"); }   // out of sight of the one that shoots, then to the dump
        if (!inf && !depotPlain.Contains(u) && dump.IsAlive && Resupply(u, dump, back)) { S(b, "resupply_order"); if (back != Vector3.zero) { S(b, "reversed_away"); if (!hides) LegTaken(b, u, now); } return where + (hides ? $", reversing {Flat(at, back):0} into cover first" : back != Vector3.zero ? $", reversing {Flat(at, back):0} away from the enemy first" : near.Count > 0 && !inf && !heli && !depotGo.Contains(u) ? ", no way back but through water" : "") + ", resupply order"; }
        if (inf && AiRules.SquadMinds.On(b.Group.Plus)) { SetIntent(b, u, repairAt, SquadPurpose.Heal, false, "Heal"); return where; }
        MoveC(bus, new MoveComplexData { TargetVector = repairAt + new Vector3(rng.Next(-12, 12), 0, rng.Next(-12, 12)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
            TransportBehavior = inf ? TransportBehaviorEnum.LoadInTransport : TransportBehaviorEnum.Nothing, DuringRide = inf ? DuringRideEnum.UnloadWhenEngaged : DuringRideEnum.StayLoaded, ErrorRadius = 15f, LimitSpeed = false,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9109 });
        return where;
    }
    static bool Resupply(int u, Il2CppDefaultEcs.Entity dump, Vector3 back)
    {
        if (HeldOne(u)) return false;
        if (resupplyBroken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false;
        try
        {
            if (AiRules.LeaveGroupDrive.On(plusNow)) LeaveWay(theBus, u);
            var cc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e); if (cc == null) return false;
            var cur = cc._currentCommand; if (cur != null) cur.Cancel(ref e, false, true); cc.Commands.Clear(); cc._currentCommand = null;
            if (back != Vector3.zero) cc.Commands.Enqueue(new Il2CppBrokenArrow.Client.Ecs.Commands.ReverseMoveCommand(back, new Il2CppSystem.Nullable<float>()).Cast<Il2CppBrokenArrow.Shared.Ecs.Commands.ICommand>());
            cc.Commands.Enqueue(new Il2CppBrokenArrow.Client.Ecs.Commands.ResupplyCommand(dump, true, false).Cast<Il2CppBrokenArrow.Shared.Ecs.Commands.ICommand>());
            return true;
        }
        catch (Exception x) { resupplyBroken = true; Log("resupply order not possible, units drive to the dump instead: " + (x.InnerException ?? x).Message); return false; }
    }

    // Helicopters: to the front zone every 60 s, low, free to engage (the engine's own target choice). Planes: vanilla patrol (below). First
    // air orders logged.
    static int airLogs, saleLogs;
    // rounds that are not direct fire (guns, rockets): bombs, guided / laser-guided, cruise and ballistic missiles, smoke excluded
    const NodeAmmoType OrdnanceTypes = NodeAmmoType.CruiseMissile | NodeAmmoType.BallisticMissile | NodeAmmoType.Bomb | NodeAmmoType.GuidedMissile | NodeAmmoType.LaserGuided;
    // Aircraft defend, they do not attack (Lateralus 19 Dec: "make ai only use helicopters and planes to defend zones, not to attack enemy
    // zones"; dev.17: "AI seems to be very clumsy with helicopters and too aggressive"): helicopters and plane patrols go to the bot's own zone
    // with the most enemy value within 1.5 km, else to its own zone nearest the front, else a point behind the front; never into enemy zones.
    static int defendLogs;
    static Vector3 DefendSpot(Bot b, ObjectiveZoneScript[] zones, Vector3 front, out string why)
    {
        var groups = Groups(b);
        var own = zones.Where(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid).ToList();
        var hot = own.Select(z => (z, threat: groups.Where(g => Vector3.Distance(g.at, z.transform.position) < 1500f).Sum(g => g.cost))).Where(x => x.threat > 0).OrderByDescending(x => x.threat).FirstOrDefault();
        if (hot.z != null) { why = $"zone {hot.z.Data.HUDText} (enemy worth {hot.threat} near)"; return hot.z.transform.position; }
        var near = own.OrderBy(z => Vector3.Distance(z.transform.position, front)).FirstOrDefault();
        if (near != null) { why = $"zone {near.Data.HUDText} (own zone nearest the front)"; return near.transform.position; }
        why = "behind the front (no zone held)"; return Vector3.Lerp(b.Spawn, front, 0.4f);
    }
    static void Air(EcsEventBus bus, Bot b, Vector3 front, float now)
    {
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Heli))
        {
            if (now - tf.OrderedAt < 60f || tf.Units.Count > 0 && tf.Units.All(u => Aside("heli_post", b, u, "kept it behind the zone"))) continue; tf.OrderedAt = now;
            // behind the zone, not over it (tracked match 3: 26 of 26 helicopters were lost, most over the zone to autocannons and machine guns at 300-500): 450 towards
            // our spawn, 700 when an enemy anti-air vehicle is known within 1,200 of the zone; chases at most 400 from there
            bool aa = Known2(b).Any(s => s.Role is AiUnit.SRSAM or AiUnit.LRSAM && Flat(s.At, front) < 1200f); var hb = b.Spawn - front; hb.y = 0f;
            var post = front + hb.normalized * Math.Min(aa ? 700f : 450f, hb.magnitude * 0.5f);
            var mv = new MoveComplexData { TargetVector = post + new Vector3(rng.Next(-150, 150), 0, rng.Next(-150, 150)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 100f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(400, 400, 0), NodeID = -9101 };   // 'front' = the defended zone
            MoveC(bus, mv);
            // low to fight at the front (vanilla scripts switch helicopter altitude: changeAltAirCom)
            try { CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = Ints(tf.Units), Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = false, PlanesToHigh = true }); } catch (Exception e) { Err("altitude", e); }
            if (airLogs++ < 4) Log($"bot {b.Uid}: {tf.Units.Count} helicopter(s) -> defended zone");
        }
        // vanilla Skirmish habit (Kadaga_Skirmish: nGetFuel / nGetAmmo -> compare 30 -> refund2 "back to base"): a plane low on fuel or with its
        // main weapon empty is sold, so the bot gets the plane-sale points back as a player does (our PlaneSale rules apply)
        // dev.16 test (Lateralus 19 Dec: "I saw a MiG-31K (S) fire its nuke and then continue to run around trying to shoot things with its gun"):
        // - "Main weapon empty" was the game's AmmunitionBoxComponent.MainWeaponAmmoIsEmpty. AmmunitionBoxComponent.IsMainAmmo (0x8F6D20,
        //   build 27471703) counts EVERY round of a plane as main ammo (only artillery, SAMs, AA infantry and ATGM infantry have a narrower
        //   main round), so the flag stayed false while the gun had a single shell. A plane is now done when its rounds other than direct
        //   fire (guns and rockets) are gone: bombs, guided and laser-guided missiles, cruise and ballistic missiles. Planes with an anti-tank
        //   gun (AiFacts: A-10, Su-25, Harrier, AC-130) keep the whole-ammo rule, since their gun is meant for ground targets.
        // - Fuel: GetUnitsFuel reads an amount (2.6 on a full tank in dev.16), not a percent, so "< 30" was true for every plane. A plane is now
        //   low on fuel under 30 % of its own first reading.
        // - Every sale is logged (first 20), and a plane still alive 120 s after its return order gets the order once more, with a log line.
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air))
        {
            var ids = Ints(tf.Units);
            if (tf.Home)
            {
                if (tf.Hurt && Hunted(tf, now) && tf.Units.Any(u => PlaneAir.TryGetValue(u, out var am) && am))
                {   // on its way home damaged, and an enemy plane has it in its sights: turn and fight
                    tf.Hurt = false; tf.Home = false; tf.OrderedAt = -99f; foreach (var u in tf.Units) { Quiet(bus, b, u, false); homeTrips.Remove(u); } S(b, "plane_turns_to_fight"); if (Few(saleLogs++, 40)) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] damaged, but an enemy plane is on them: return cancelled, fights"); continue;
                }
                HomeCheck(bus, b, tf, now); continue;   // until 25 Dec 2026 one look after 120 s: a tank with 47 % lasts about 85
            }
            bool spent = false; string why = "";
            // Lateralus 21 Dec 2026 ("bots are still not paying attention to the fuel on their planes and letting them die from running out of fuel"):
            // the engine's red-zone return (PlaneAutoEvacSystem) came too late, so the commander's own fuel rule (PlaneFuel) sends the group home again
            bool lowFuel = PlaneFuel(bus, b, tf, now, out float fuel, out string fuelWhy);
            try
            {
                if (tf.Units.Any(b.GunPlanes.Contains))
                    spent = bus.Gameplay.GetUnitsAmmo.Invoke(ids, new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }).MainWeaponEmpty;
                else
                {
                    var a = bus.Gameplay.GetUnitsAmmo.Invoke(ids, new AmmoFilterData { Type = OrdnanceTypes, SpecificAmmoNameFilter = "" });
                    spent = !a.InfiniteAmmo && a.AmmoCount <= 0;
                }
            }
            catch (Exception e) { Err("plane ammo", e); }
            // Lateralus 22 Dec: "sell their planes when they are below 70% health remaining and don't have any active attack orders", but "smart enough to realize when
            // they're better off committing" when an enemy plane is on them
            float php = 0f; try { php = bus.Gameplay.GetAverageUnitsHP.Invoke(ids); } catch { }
            int pu0 = tf.Units[0]; if (php > b.MaxHp.GetValueOrDefault(pu0)) b.MaxHp[pu0] = php;
            // Lateralus 28 Dec: an active attack order is read from the plane (BombRunOn), not guessed by 40 s: a damaged bomber on a long way drops first. The game ends the order when the bombs are gone or the pass is flown (AirstrikeCommand.IsCompleted)
            bool hurt = php > 0f && php < 0.7f * b.MaxHp.GetValueOrDefault(pu0) && !Hunted(tf, now) && !tf.Units.Any(x => InFight(b, x, now)); if (hurt && AiRules.HurtBomberDrops.On(b.Group.Plus))
            {
                if (now - tf.BombAt <= PlaneRules.OrderStarts) hurt = false; else if (tf.Units.Any(u => BombRunOn(u) || Finishes(u, PosOf(u)))) { hurt = false; if (now - tf.BombAt > 40f) { S(b, "plane_hurt_drops_first"); if (Few(saleLogs++, 40)) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] at {php / b.MaxHp.GetValueOrDefault(pu0):P0} health on its run: finishes it first"); } }
            }
            else if (now - tf.BombAt <= 40f) hurt = false;
            if (hurt && tf.Units.All(x => Aside("plane_hit_home", b, x, "sent it home, hit"))) hurt = false; if (spent && !hurt && !lowFuel && tf.Units.All(x => Aside("plane_empty_home", b, x, "sent it home, its weapons are used up"))) spent = false;
            if (hurt) S(b, "plane_sold_hurt");
            if (!lowFuel && !spent && !hurt) continue; tf.Hurt = hurt && !lowFuel && !spent;
            why = tf.Hurt ? $"{php / b.MaxHp.GetValueOrDefault(pu0):P0} health and no attack order" : lowFuel ? fuelWhy : tf.Units.Any(b.GunPlanes.Contains) ? "all ammo used" : "bombs and missiles used";
            tf.Home = true; tf.Stage = 0; tf.OrderedAt = now;
            if (!AiRules.PlaneRuns.On(b.Group.Plus)) Afterburner(bus, tf, false);   // home on normal thrust (Lateralus 19 Dec: "they doesn't turn afterburner off when its low on fuel")
            if (AiRules.PlaneRuns.On(b.Group.Plus) && !CleanHome(b)) CmdRefund(bus, new NodeRefundData { UnitList = ids, GroupName = "", BackToBase = true, Blocking = false, Queue = false }); else HomeOrder(bus, b, tf.Units, now); foreach (var u in tf.Units) HomeBurner(bus, b, u, now);
            S(b, "plane_sold_spent"); if (Few(saleLogs++, 20)) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] back to base and sold ({why})");
        }
        if (AiRules.PlaneRuns.On(b.Group.Plus)) return;   // the LLM's team: CommanderPlanes.cs
        Bombing(bus, b, front, now); NoTargetHome(bus, b, front, now);
        // planes: the vanilla Skirmish patrol (Kadaga_Skirmish A5AirBigBomb) over the defended zone (DefendSpot), 3,000 m aggressive radius
        // (was the front, 8,000 m) and afterburner; the engine's AirCombatSystem picks and attacks targets. Re-issued every 90 s.
        // dev.20 test (Lateralus: "I still see planes with no ground attack weapons (other than their gun) being given attack orders against
        // ground units ... an F-15EX did it"): the patrol order's aggressive radius is (ground, helicopters, planes), and it was (3000, 0, 0) for
        // every plane: an attack-move on ground units within 6 km (card), for fighters too, and none on aircraft. Now the vanilla Skirmish
        // radii (Kadaga: A#AirFighterPatrol 0:0:8000, A#AirFighteReact 0:8000:8000, A#AirBomb / AirBigBomb / AirAT 8000:0:0, A#AirSEAD 0:0:0;
        // table units, 16 km on the card, so longer than any air-to-air missile, Lateralus: "air to air weapons can go up to 11,000m"): ground
        // 8000 only for a group whose loadout has ground ordnance (the loadout card, else the unit's default loadout) not used up; helicopters
        // and planes 8000 when it carries air-to-air weapons; SEAD groups 0 (their anti-radar missiles fire on their own, as vanilla).
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home && now - f.OrderedAt >= 90f))
        {
            if (!tf.Units.Any(InFuelRed) && tf.Units.Any(BombRunOn)) continue;   // the patrol order would end a bombing run that is still on
            // the engine's PlaneAutoEvacSystem sends a plane home (BackToBaseCommand) once its fuel is in the red zone; a new patrol order would
            // cancel that (dev.19: 14 bot planes ran dry while the patrol was re-issued every 90 s), so planes in the red zone get no orders
            if (tf.Units.Any(InFuelRed)) { S(b, "plane_fuel_red_home"); tf.Home = true; tf.Stage = 0; tf.OrderedAt = now; HomeOrder(bus, b, tf.Units, now); if (Few(fuelRuleLogs++, 12)) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] in the fuel red zone: ordered home"); continue; }
            tf.OrderedAt = now; var ids = Ints(tf.Units);
            // ground radius per plane (20 Dec): only the planes of the group that may attack ground targets (Striker: anti-tank gun, rockets, bombs or a
            // guided air-to-ground missile aboard now) get it; the others patrol with ground radius 0. Before, one plane's "ground round" (an
            // anti-radar missile counted, and the ammo query counted air-to-air missiles) gave the whole group 8000.
            var strikers = tf.Units.Any(b.SeadPlanes.Contains) ? new List<int>() : tf.Units.Where(Striker).ToList(); bool ground = strikers.Count > 0;
            bool air = tf.Units.Any(u => unitIdOf.TryGetValue(u, out int id) ? AiFacts.AirWeapons(id) || (PlaneAir.TryGetValue(u, out var a) && a) : true);
            foreach (var part in new[] { strikers, tf.Units.Where(u => !strikers.Contains(u)).ToList() })
            {
                if (part.Count == 0) continue; var radius = PlaneRules.Patrol(part == strikers, air, part.All(u => entByUid.TryGetValue(u, out var pe) && pe.IsAlive && BotPlaneGuns.HitsHelis(pe)));
                // waits well behind the zone; the engage radius (8,000) sends it forward. Over the zone it circled inside the range of every enemy SAM (match 6: 24 planes lost)
                MoveC(bus, new MoveComplexData { TargetVector = Vector3.Lerp(b.Spawn, front, 0.4f), PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                    TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 200f, LimitSpeed = false, UnitList = Ints(part),
                    // SEAD groups: no ground radius (their anti-radar missiles fire by themselves, as vanilla A#AirSEAD 0:0:0), but the air radius when they carry
                    // air-to-air missiles (dev.21 test: a HARM + AMRAAM F-15 circled over Bravo while enemy fighters circled it, with radius 0 it never engaged)
                    AggressiveRadius = new AggressiveRadiusData(radius.ground, radius.helis, radius.air), NodeID = -9103 });   // air 8,000 until 22 Dec: fighters chased across the map into the enemy's SAMs
            }
            Afterburner(bus, tf, !tf.AbOff);   // afterburner only while the tank is over half full
            if (airLogs++ < 10) Log($"bot {b.Uid}: {tf.Units.Count} plane(s) -> patrol over the defended zone (engage radius: ground {(ground ? $"8000 for {strikers.Count} striker(s)" : "0")}, air {(air ? "8000" : "0")}{(tf.Units.Any(b.SeadPlanes.Contains) ? ", SEAD" : "")}{(tf.AbOff ? "" : ", afterburner")})");
        }
    }
    // Bombing runs (Lateralus 19 Dec, dev.19 test: a bot Su-34 with 30 FAB-250 and 4 ODAB-500 "never dropped the bombs and just kept flying
    // around shooting its gun at ground targets"; the shot log has 2 R-73 and 15 gun rounds from it, no bomb). Traced in GameAssembly
    // (27387233 dump, matched to 27471703 at +0x90): the bombing and strafe flight paths (WaypointBombing / WaypointStrafe) are only built by
    // AirstrikeCommand.OnActivate (and AirdropCommand); a patrolling plane's own ground attacks (AirCombatSystem.VersusGroundTarget) only steer
    // it at the target, so dumb bombs are never dropped without an airstrike order. Vanilla Skirmish bombers patrol the same way.
    // So: a bot plane group with bombs aboard (GetUnitsAmmo, Bomb type) gets the game's airstrike order (the script AirstrikeCommand, type
    // Bombing) on the most valuable detected enemy group within 2,500 of the spot it defends, at most every 60 s while bombs remain; the
    // afterburner follows the fuel rule. No hook.
    static int bombLogs;
    // May this bot plane be sent at ground targets (Lateralus 20 Dec: "The only planes that should be diving ground targets are those with
    // dumb rockets, or those with anti-tank guns. SEAD and other kinds of air-to-ground missiles can be fired just by flying over the
    // target")? Read from what is aboard now (BotPlaneGuns.Striker): an anti-tank gun, or unguided rockets, bombs or a guided air-to-ground
    // missile that is not anti-radar. Until 20 Dec the loadout card's "any ground round" was used, so an anti-radar missile made a plane a
    // striker: the dev.22 Su-24MP (one Kh-31P) and SEAD escorts were sent on counter-battery and strafed with their guns.
    static bool Striker(int u)
    {
        if (entByUid.TryGetValue(u, out var e) && e.IsAlive) { try { return BotPlaneGuns.Striker(e, unitIdOf.GetValueOrDefault(u)); } catch { } }
        return PlaneGround.TryGetValue(u, out var g) ? g : unitIdOf.TryGetValue(u, out int id) && AiFacts.GroundOrdnance(id);
    }
    static readonly Dictionary<long, int> uidByEnt = new();   // entity key -> UID (ReadState), for the engine's detected-group entities
    static bool HasBombs(int u) { if (entByUid.TryGetValue(u, out var e) && e.IsAlive) { try { return BotPlaneGuns.HasBombs(e); } catch { } } return true; }
    static void Bombing(EcsEventBus bus, Bot b, Vector3 defend, float now)
    {
        var groups = Groups(b); if (groups.Count == 0) return;
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home && f.Units.Count > 0 && now - f.BombAt >= 60f && !f.Units.Any(InFuelRed) && !f.Units.Any(BombRunOn)))   // a run that is still on is flown to its end, not replaced after 60 s
        {
            // only the planes of the group that carry bombs get the order (20 Dec: the SEAD escort of a bomber was in the order too and,
            // having no bombs, flew the run as a gun strafe)
            var bombers = tf.Units.Where(HasBombs).ToList(); if (bombers.Count == 0) continue;
            // precision bombers (Lateralus 21 Dec 2026: "bots seem to fly around aimlessly with precision bombers and waste them, and never drop
            // their bombs"; "keep our logic for dumb bombs"): their laser-guided bombs were not counted by the Bomb ammo query, so they never got
            // a run. A plane with guided bombs gets the order a player gives with a click on an enemy unit: an airstrike on that unit
            // (TargetUnitList), and the game flies the guided-bomb attack. Target: the most valuable unit of the most valuable enemy group within
            // 5,000 of the defended spot, else of the nearest group within 8,000 of it. Dumb bombs keep the point run below.
            var guided = bombers.Where(u => entByUid.TryGetValue(u, out var pe) && pe.IsAlive && BotPlaneGuns.Bombs(pe).guidedBombs).ToList();
            if (guided.Count > 0)
            {
                bombers = bombers.Except(guided).ToList();
                if (GuidedRun(bus, b, tf, guided, defend, now) && bombers.Count == 0) continue;
            }
            if (bombers.Count == 0) continue;
            var ids = Ints(bombers); int bombs = 0;
            try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(ids, new AmmoFilterData { Type = NodeAmmoType.Bomb, SpecificAmmoNameFilter = "" }); if (!a.InfiniteAmmo) bombs = a.AmmoCount; }
            catch (Exception e) { Err("bomb ammo", e); continue; }
            if (bombs <= 0) continue;
            var target = groups.Where(g => Vector3.Distance(g.at, defend) < 2500f).OrderByDescending(g => g.cost).FirstOrDefault();
            if (target.cost <= 0) continue;
            tf.BombAt = now; tf.OrderedAt = now;   // the patrol order waits 90 s, so it does not replace the run
            try
            {
                CmdAir(bus, new NodeAirstrikeData { UnitList = ids, UnitUID = 0, GroupName = "", Blocking = false, TargetVector = target.at, StartTargetTagUID = 0, EndTargetTagUID = 0,
                    AttackType = Il2CppBrokenArrow.Shared.Ecs.Enums.AirAttackType.Bombing, GroupPositionType = Il2CppBrokenArrow.Shared.Ecs.Enums.GroupPositionType.Nearest, IgnoreFOW = false,
                    Afterburner = !tf.AbOff, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(new List<int>()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                S(b, "bombing_run"); if (Few(bombLogs++, 12)) Log($"bot {b.Uid}: bombing run: plane(s) [{string.Join(",", bombers)}] with {bombs} bomb(s) -> enemy group worth {target.cost} at {target.at:F0}{(target.armour ? " (armour)" : "")}");
            }
            catch (Exception e) { Err("bombing run", e); }
        }
    }
    // A strike plane without a target goes home and is sold (Lateralus 28 Dec 2026; AiRules.StrikeNoTargetHome): until then it flew its patrol until the fuel was low, and paid back later because of the fuel it had used. Only planes bought to
    // attack ground units; fighters, also those with bombs, and SEAD planes stay. Not with an enemy plane behind it, and never
    // during an attack: a bombing run goes to its place also when the target is no longer spotted (read in the game, build 27569374: AirstrikeCommand flies to a fixed point, its IsValid asks for bombs and the map's bounds only)
    static readonly Dictionary<int, float> strikeIdle = new();   // since when it has no target
    // does this plane fly an attack now: a bombing or strafing run, a precision strike, an attack on a unit
    static bool Attacking(Il2CppDefaultEcs.Entity e)
    {
        if (!e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false; var c = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e)?._currentCommand; if (c == null) return false;
        return c.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.AirstrikeCommand>() != null || c.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.PrecisionStrikeCommand>() != null || c.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.AttackCommand>() != null;
    }
    // a bombing run or precision strike only: attacks on units and strafing runs the game also starts by itself on patrol, they are no order of ours
    static bool BombRunOn(int u)
    {
        if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive || !e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>()) return false; var c = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.CommandsComponent>(e)?._currentCommand; if (c == null) return false;
        return c.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.AirstrikeCommand>()?.AttackType == Il2CppBrokenArrow.Shared.Ecs.Enums.AirAttackType.Bombing || c.TryCast<Il2CppBrokenArrow.Client.Ecs.Commands.PrecisionStrikeCommand>() != null;
    }
    static void NoTargetHome(EcsEventBus bus, Bot b, Vector3 defend, float now)
    {
        if (!AiRules.StrikeNoTargetHome.On(b.Group.Plus)) return;
        try
        {
            var groups = Groups(b); var post = Vector3.Lerp(b.Spawn, defend, 0.4f); float Near(Vector3 v, bool aimed) { float d = -1f; foreach (var g in groups) if (g.cost > 0 && (!aimed || g.best > 0) && (d < 0f || Flat(g.at, v) < d)) d = Flat(g.at, v); return d; }
            foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home).ToList())
                foreach (var u in tf.Units.ToList())
                {
                    if (!b.StrikePlanes.Contains(u) || b.SeadPlanes.Contains(u) || b.CoverPlanes.Contains(u) || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) continue;
                    var p = PosOf(u); var load = BotPlaneGuns.Read(e); if (p == Vector3.zero || !load.known) continue;
                    float patrol = Near(post, false), here = Near(p, false); if (patrol < 0f || here >= 0f && here < patrol) patrol = here;
                    bool target = PlaneRules.HasTarget(load.guidedBombs, load.bombs && !load.guidedBombs, load.missile || load.rockets || AiFacts.StrongGun(unitIdOf.GetValueOrDefault(u)), Near(defend, load.guidedBombs), patrol);
                    if (target || PlaneRules.Busy(Attacking(e), now - tf.BombAt, now - b.LastCounterBattery) || Hunted(tf, now)) { strikeIdle.Remove(u); continue; }
                    if (!strikeIdle.TryGetValue(u, out float since)) { strikeIdle[u] = now; continue; } if (now - since < PlaneRules.NoTarget) continue;
                    strikeIdle.Remove(u); b.NoStrikeAt = now; S(b, "strike_no_target_home"); try { CmdAbility(bus, Ints(new List<int> { u }), NodeAbilityEnum.Afterburner, false, true); } catch (Exception x) { Err("afterburner", x); }
                    GoHome(bus, b, tf, u, $"no target for {now - since:0} s, {groups.Count} enemy group(s) known", now);
                }
        }
        catch (Exception e) { Err("no target home", e); }
    }
    static int guidedLogs;
    static bool GuidedRun(EcsEventBus bus, Bot b, TaskForce tf, List<int> planes, Vector3 defend, float now)
    {
        var gs = Groups(b).Where(g => g.best > 0).ToList();
        var pick = gs.Where(g => Vector3.Distance(g.at, defend) < 5000f).OrderByDescending(g => g.cost).FirstOrDefault();
        if (pick.best == 0) pick = gs.Where(g => Vector3.Distance(g.at, defend) < 8000f).OrderBy(g => Vector3.Distance(g.at, defend)).FirstOrDefault();
        if (pick.best == 0) return false; int target = pick.best, groupCost = pick.cost; var at = pick.at;
        tf.BombAt = now; tf.OrderedAt = now;
        try
        {
            try { var tp = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { target }), true); if (tp != Vector3.zero) at = tp; } catch { }
            void Order(params int[] on) => CmdAir(bus, new NodeAirstrikeData { UnitList = Ints(planes), UnitUID = 0, GroupName = "", Blocking = false, TargetVector = at, StartTargetTagUID = 0, EndTargetTagUID = 0,
                AttackType = Il2CppBrokenArrow.Shared.Ecs.Enums.AirAttackType.Bombing, GroupPositionType = Il2CppBrokenArrow.Shared.Ecs.Enums.GroupPositionType.Nearest, IgnoreFOW = false,
                Afterburner = !tf.AbOff, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(on.ToList()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
            // the game refuses a unit that is gone or out of sight ("Sequence contains no elements", match 10348626) and the plane waited 60 s: then its last known place (Lateralus 28 Dec 2026), as CommanderBomb.cs does
            string on = $"enemy unit {target}"; try { Order(target); } catch (Exception e) { on = $"the last known place of enemy unit {target} ({(e.InnerException ?? e).Message.Split('\n')[0]})"; Order(); S(b, "guided_bomb_place"); }
            S(b, "guided_bomb_run"); if (Few(guidedLogs++, 16)) Log($"bot {b.Uid}: guided-bomb attack: plane(s) [{string.Join(",", planes)}] -> {on} in a group worth {groupCost} at {at:F0}");
            return true;
        }
        catch (Exception e) { Err("guided bomb run", e); return false; }
    }
    // Plane fuel (Lateralus 19 Dec, dev.19 test: "bots are losing planes because they doesn't turn afterburner off when its low on fuel", "bots
    // don't seem to take into account fuel at all, and just let their planes run out of fuel and die"). Fuel = the lowest tank of the group
    // (FuelComponent, ReadState). The burn rate (share of the tank per second) and the speed are measured between passes. The group goes home
    // when what is left would last less than 1.5 x the flight to its nearest plane spawn + 20 s, or under 15 % in any case (35 % until a burn
    // rate is known). The afterburner is switched off once the tank is half empty and stays off.
    static int fuelRuleLogs;
    // the share of the tank a plane needs for this way without afterburner: 180 a second, half of what it burns with it (measured in tracked match 4: 0.37-0.84 % a second against 1.6-1.8). fuelTime: seconds with it on, from its card
    static readonly Dictionary<int, float> fuelTime = new(), airReach = new();   // airReach: how far the longest air-to-air missile of a fighter goes (open_fighter)
    static float FuelHome(int u, float way) => cruisers.Contains(u) && tankOf.TryGetValue(u, out float tank) ? PlaneRules.Home(way, tank) : way / 180f * 0.5f / fuelTime.GetValueOrDefault(u, 60f);   // cruisers: fighter_cruise
    static bool PlaneFuel(EcsEventBus bus, Bot b, TaskForce tf, float now, out float fuel, out string why)
    {
        fuel = -1f; why = "";
        foreach (var u in tf.Units) if (fuelRatio.TryGetValue(u, out var r) && (fuel < 0f || r < fuel)) fuel = r;
        if (fuel < 0f) return false;
        Vector3 p = Vector3.zero; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(tf.Units), true); } catch { }
        if (tf.LastFuel >= 0f && now - tf.LastFuelAt >= 3f)
        {
            float rate = (tf.LastFuel - fuel) / (now - tf.LastFuelAt);
            if (rate > 0f) tf.Burn = tf.Burn > 0f ? tf.Burn * 0.6f + rate * 0.4f : rate;
            if (p != Vector3.zero && tf.LastPos != Vector3.zero) { float v = Vector3.Distance(p, tf.LastPos) / (now - tf.LastPosAt); if (v > 5f) tf.Speed = tf.Speed > 0f ? tf.Speed * 0.6f + v * 0.4f : v; }
            tf.LastFuel = fuel; tf.LastFuelAt = now; tf.LastPos = p; tf.LastPosAt = now;
        }
        else if (tf.LastFuel < 0f) { tf.LastFuel = fuel; tf.LastFuelAt = now; tf.LastPos = p; tf.LastPosAt = now; }
        if (AiRules.PlaneRuns.On(b.Group.Plus))
        {   // the LLM's team: home when the tank is in the red (the game's own limit, FuelComponent.RatioRed), or when what is left just covers the way home without afterburner. Osama 24 Dec 2026: "the AI is evaccing ASF's even though
            // they're not red on fuel yet": it kept 1.07 % of the tank for every 180 of way whatever the tank held, so all three of an opening went home at 34 to 45 %, 34 to 76 s after the start, the ones with drop tanks too
            float way = p == Vector3.zero || b.PlaneSpawns.Count == 0 ? 0f : b.PlaneSpawns.Min(s => Flat(s.pos, p)), red = tf.Units.Max(u => cruisers.Contains(u) ? 0f : fuelRed.GetValueOrDefault(u)), least = tf.Units.Max(u => FuelHome(u, way)) + 0.05f; bool run = tf.Units.All(u => sorties.TryGetValue(u, out var s) && s.Strike && s.Go && s.FiredAt < 0f); if (fuel > (run ? least - 0.05f : Math.Max(red + 0.01f, least))) return false;   // run: a bomber on its way in drops first, as long as the rest covers the way home
            why = $"fuel {fuel:P0}, red at {red:P0}, {least:P0} needed for the {way:0} to its plane spawn"; return true;
        }
        if (fuel <= 0.6f && !tf.AbOff) { tf.AbOff = true; Afterburner(bus, tf, false); if (Few(fuelRuleLogs++, 12)) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] fuel {fuel:P0}: afterburner off"); }
        var home = b.PlaneSpawns.Count > 0 ? b.PlaneSpawns.OrderBy(s => Vector3.Distance(s.pos, p)).First().pos : b.Spawn;
        float dist = p == Vector3.zero ? 0f : Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(home.x, 0, home.z));
        // the way home is flown without afterburner (about a quarter of its fuel use: 0.37-0.84 %/s against 1.6-1.8 in tracked match 4). Counted at the afterburner's
        // rate, bombers with 80 % fuel were sent home seconds before they dropped (2 bombs from 13 bombers)
        float speed = Math.Max(120f, tf.Speed), flight = dist / speed, burn = tf.Burn > 0.009f ? tf.Burn * 0.5f : tf.Burn;
        float need = burn > 0f ? burn * (1.5f * flight + 15f) : 0.35f;
        if (fuel > Math.Max(0.15f, need)) return false;
        why = $"fuel {fuel:P0}, {dist:0} from its plane spawn (~{flight:0} s at {speed:0}/s), burn {tf.Burn * 100f:0.##} %/s";
        return true;
    }
    static bool InFuelRed(int u) => fuelRatio.TryGetValue(u, out var f) && fuelRed.TryGetValue(u, out var r) && r > 0f && f <= r;
    static void Afterburner(EcsEventBus bus, TaskForce tf, bool on)
    {
        try { CmdAbility(bus, Ints(tf.Units), NodeAbilityEnum.Afterburner, on, true); } catch (Exception e) { Err("afterburner", e); }
    }
    // Counter-battery, vanilla Skirmish style (onDetectAAS -> PrecisionStrike by the slot's counter-battery air group, afterburner, one at a
    // time; 440 of each over the 22 Skirmish maps). The engine's counter-battery spots (AiTargetDetectionSystem.CBTargets*, the shooters'
    // positions) are read here; a fresh spot sends one of the bot's planes there, attack-move 800 m with afterburner, at most once a minute.
    // The precision-strike order itself needs a map tag, so the plane attack-moves instead (VANILLA-AI.md section 3).
    static int cbLogs;
    static void CounterBattery(EcsEventBus bus, Bot b, float now)
    {
        try
        {
            var src = b.Side == "Bravo" ? AiTargetDetectionSystem.CBTargetsAlpha : AiTargetDetectionSystem.CBTargetsBravo;
            var l = src?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedFireSpot>>(); if (l == null || l.Count == 0) return;
            DetectedFireSpot fresh = null; foreach (var s in l) if (s != null && s.TimeSinceLastShot < 15f && (fresh == null || s.TimeSinceLastShot < fresh.TimeSinceLastShot)) fresh = s;
            if (fresh == null) return;
            if (!b.SawEnemyArty) { b.SawEnemyArty = true; Log($"bot {b.Uid} ({b.Side}): enemy artillery spotted at {fresh.Position} ({fresh.ShotType})"); }
            if (now - b.LastCounterBattery < 60f || AiRules.PlaneRuns.On(b.Group.Plus)) return;
            // only planes that may attack ground targets (Striker), and only those planes of the group: a fighter or a SEAD escort stays on patrol
            var tf = b.Forces.FirstOrDefault(f => f.Kind == Role.Air && !f.Home && f.Units.Any(Striker)); if (tf == null) return;
            var who = tf.Units.Where(Striker).ToList();
            b.LastCounterBattery = now; if (who.Count == tf.Units.Count) tf.OrderedAt = now; var ids = Ints(who);
            MoveC(bus, new MoveComplexData { TargetVector = fresh.Position, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 25f, LimitSpeed = false, UnitList = ids, AggressiveRadius = new AggressiveRadiusData(800, 0, 0), NodeID = -9104 });
            Afterburner(bus, tf, !tf.AbOff);
            if (cbLogs++ < 6) Log($"bot {b.Uid}: counter-battery: {who.Count} of {tf.Units.Count} plane(s) of the group -> enemy artillery at {fresh.Position} (last shot {fresh.TimeSinceLastShot:0.0} s ago)");
        }
        catch (Exception e) { Err("counter-battery", e); }
    }

    // Air assault, the vanilla Skirmish loop (Kadaga A5AirAssault: transport helicopter + infantry -> nearest zone not held -> drop within
    // 100 m -> infantry capture, 400 m attack-move -> helicopter refunded back to base). The riders get a move with LoadInTransport, so they
    // ride their helicopter and get off at the zone; if they are still aboard after 120 s, the helicopter is told to unload. Then the riders
    // become a line task force on that zone and the helicopter is sold. The air-drop order itself needs a map tag (VANILLA-AI.md section 3).
    static int aaLogs;
    static void AirAssault(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones, Vector3 front, float now)
    {
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.AirAssault).ToList())
        {
            try
            {
                tf.Riders.RemoveAll(u => !b.Units.ContainsKey(u));
                var heli = Ints(tf.Units);
                if (tf.Riders.Count == 0) { SellOrSupply(bus, b, tf, "riders lost", now); continue; }
                if (tf.Stage == 0)
                {
                    // reinforce, never assault (Lateralus 19 Dec: helicopters defend zones, not attack enemy zones): an own zone with enemies
                    // near, else an unheld zone nearest the front; enemy-held zones are never a drop zone
                    var gz = Groups(b);
                    var z = zones.Where(x => x != null && x.Data != null && x.CapturedBy != null && x.CapturedBy.UID == b.TeamUid && gz.Any(g => Vector3.Distance(g.at, x.transform.position) < 1500f)).OrderBy(x => Vector3.Distance(x.transform.position, front)).FirstOrDefault()
                         ?? zones.Where(x => x != null && x.Data != null && x.CapturedBy == null && !EnemyIn(b, x) && !gz.Any(g => Vector3.Distance(g.at, x.transform.position) < 1000f)).OrderBy(x => Vector3.Distance(x.transform.position, front)).FirstOrDefault();
                    if (z == null) continue;
                    tf.Zone = z.Data.UID; tf.Stage = 1; tf.StageAt = now;
                    var at = z.transform.position + new Vector3(rng.Next(-100, 100), 0, rng.Next(-100, 100)); if (gz.Any(g => Flat(g.at, at) < 1500f)) at += (b.Spawn - at).normalized * 450f;   // enemies near: land behind the zone and walk in
                    tf.Spot = at;
                    FlyAssault(bus, tf, at);
                    if (aaLogs++ < 6) Log($"bot {b.Uid}: air assault: {tf.Riders.Count} infantry in {tf.Units.Count} helicopter(s) -> zone {z.Data.HUDText}");
                    continue;
                }
                var off = 0; ReadState();
                if (!stateBroken) off = tf.Riders.Count(u => !Aboard(u));   // dev.16: CountUnits counted riders as landed 6 s after the order
                else { var q = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = false, IncludeHidden = true };
                    var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) if (tf.Riders.Contains(x)) off++; }
                if (off > 0)
                {   // landed: riders take the zone (vanilla captureObj 400 m), helicopter sold
                    var line = new TaskForce { Kind = Role.Inf, Zone = tf.Zone, OrderedAt = now }; line.Units.AddRange(tf.Riders); b.Forces.Add(line);
                    Capture(bus, b, new CaptureZoneData { ObjectiveZoneUID = tf.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = Ints(tf.Riders), AggressiveRadius = new AggressiveRadiusData(400, 400, 0) });
                    tf.Riders.Clear(); SellOrSupply(bus, b, tf, "riders landed", now);
                }
                else if (tf.Stage >= 1)
                {
                    // dev.21 test (Lateralus: "a bot bought an Osprey full of infantry and it was just sitting at spawn forever"; squads "without
                    // transports" at the spawn): the fly order went to the riders only, never to the helicopter, so it stayed at the spawn and the
                    // 120 s fallback unloaded the squads there. Now the helicopter flies with them (FlyAssault) and the unload is ordered only within
                    // 300 of the drop point; a helicopter not there after 90 s gets the fly order again
                    Vector3 hp = Vector3.zero; try { hp = bus.Gameplay.GetUnitListPosition.Invoke(heli, true); } catch { }
                    float dist = hp == Vector3.zero ? float.MaxValue : Vector3.Distance(new Vector3(hp.x, 0, hp.z), new Vector3(tf.Spot.x, 0, tf.Spot.z));
                    if (dist < 300f && (tf.Stage == 1 || now - tf.StageAt > 30f))
                    {
                        tf.Stage = 2; tf.StageAt = now;
                        CmdUnload(bus, new UnloadCommandData { UnitsList = heli, Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });   // the game writes the unloaded units into this list: null threw (dev.17)
                        if (aaLogs++ < 8) Log($"bot {b.Uid}: air assault: at the drop point ({dist:0} away), unload ordered");
                    }
                    else if (dist >= 300f && now - tf.StageAt > 90f)
                    {
                        tf.Stage = 1; tf.StageAt = now; FlyAssault(bus, tf, tf.Spot);
                        if (aaLogs++ < 8) Log($"bot {b.Uid}: air assault: helicopter still {dist:0} from the drop point after 90 s, fly order again");
                    }
                }
            }
            catch (Exception e) { Err("air assault", e); }
        }
    }
    // helicopter and riders in one move (vanilla A#AirAssault moves the helicopter group with its cargo group), riders stay aboard
    static void FlyAssault(EcsEventBus bus, TaskForce tf, Vector3 at)
    {
        var units = new List<int>(tf.Units); units.AddRange(tf.Riders.Where(r => !units.Contains(r)));
        MoveC(bus, new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
            TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9105 });
    }
    // an air-assault helicopter that still carries supply (0.1 kg or more) is not sold yet: it joins the supply run (depot, drop, then sold)
    static void SellOrSupply(EcsEventBus bus, Bot b, TaskForce tf, string why, float now)
    {
        ReadState();
        var keep = tf.Units.Where(h => cargoKg.TryGetValue(h, out var kg) && kg >= MinCargo).ToList();
        foreach (var h in keep)
        {
            tf.Units.Remove(h); b.Units[h] = Role.Supply; b.TruckLoaded.Add(h);
            var stf = new TaskForce { Kind = Role.Supply, Support = true, StageAt = now }; stf.Units.Add(h); b.Forces.Add(stf);
            if (Few(supplyLogs++, 16)) Log($"bot {b.Uid}: air assault helicopter {h} ({why}) still carries {cargoKg[h]:0.##} kg of supply: to the depot to drop it, then sold");
        }
        Sell(bus, b, tf, why);
    }
    static void Sell(EcsEventBus bus, Bot b, TaskForce tf, string why)
    {
        b.Forces.Remove(tf); if (tf.Units.Count == 0) return;
        CmdRefund(bus, new NodeRefundData { UnitList = Ints(tf.Units), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
        if (aaLogs++ < 10) Log($"bot {b.Uid}: air assault helicopter(s) back to base and sold ({why})");
    }

    // centres of the enemy unit groups the engine detected (GroupsAlpha / GroupsBravo hold that team's units; Phase 0 run 5)
    static List<Vector3> EnemyGroups(Bot b) => Groups(b).Select(g => g.at).ToList();
    // enemy groups the engine detected plus the places the bot lost a truck in the last 3 min
    // AI audit (Lateralus 19 Dec: "Does vanilla really not have any way of determining which areas of the map are contested?"): threats =
    // the engine's detected enemy groups plus every zone the enemy is in or capturing, from the zone's own state (ObjectiveZoneScript
    // TeamsInside / TeamTryingToCapture, the state that drives capture and the zone colours). In dev.20 the engine groups were empty in 36 of
    // 45 minute reports; the zone state does not depend on them. Replaces the truck "danger marks".
    static ObjectiveZoneScript[] lastZones;
    static List<Vector3> Threats(Bot b)
    {
        var l = EnemyGroups(b);
        float tnow = Time.unscaledTime;
        if (contacts.TryGetValue(b.Side, out var cd)) foreach (var c in cd.Values) if (tnow - c.t <= 60f) l.Add(c.at);
        if (lastZones != null)
            foreach (var z in lastZones)
            {
                if (z == null || z.Data == null) continue;
                if (EnemyIn(b, z)) l.Add(z.transform.position);
            }
        return l;
    }
    // the enemy ground groups the bot's side knows (Picture): place, value, armour (Tank / IFV roles), the UID of the most valuable unit
    static List<(Vector3 at, int cost, bool armour, int best)> Groups(Bot b)
    {
        if (!pictureBroken && unitSet != null) return pictures.GetValueOrDefault(b.Side) ?? new();
        var r = new List<(Vector3, int, bool, int)>();
        try
        {
            var src = b.Side == "Bravo" ? AiTargetDetectionSystem.GroupsAlpha : AiTargetDetectionSystem.GroupsBravo;
            var l = src?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedUnitsGroup>>();
            if (l != null) foreach (var g in l)
            {
                if (g == null) continue; bool armour = false; int best = 0, bestCost = -1;
                try { foreach (var kv in g.Entities) { var role = kv.Value.Item2; if (role == UnitRole.Tank || role == UnitRole.IFV) armour = true; var e = kv.Key; if (kv.Value.Item1 > bestCost && uidByEnt.TryGetValue(System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e), out int id)) { bestCost = kv.Value.Item1; best = id; } } } catch { }
                r.Add((g.Center, g.GroupCost, armour, best));
            }
        }
        catch (Exception e) { Err("groups", e); }
        return r;
    }
    static Il2CppSystem.Collections.Generic.IReadOnlyList<int> Ints(List<int> xs)
    { var l = new Il2CppSystem.Collections.Generic.List<int>(); foreach (var x in xs) l.Add(x); return l.TryCast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(); }

    // All the ground spawn points of the bot's team (the ones its players call units in at): a spawn point of the team whose limiter allows
    // ground units (an empty limiter allows all). Lateralus 17 Dec: "use all the same spawns that players use".
    static void SpawnPoints(Bot b)
    {
        foreach (var o in sc.ScenarioData._allObjects.Values)
        {
            if (o == null || o.OwnType != MEObjectTypeEnum.SpawnPoint) continue;
            var sp = o.TryCast<SpawnPointData>(); if (sp == null || sp.Team == null) continue; bool theirs = sp.Team.DataUID == b.EnemyTeamUid; if (!theirs && sp.Team.DataUID != b.TeamUid) continue;
            bool ground = true, heli = false, plane = false;
            try { var lim = sp.SpawnerLimiter; if (lim != null && lim.Count > 0) { ground = lim.Contains(SpawnerTypeEnum.Ground); heli = lim.Contains(SpawnerTypeEnum.Helicopter); plane = lim.Contains(SpawnerTypeEnum.Planes); } } catch { }
            var at = (o.UID, new Vector3(sp.Pos.X, sp.Pos.Y, sp.Pos.Z)); if (theirs) { if (ground) b.EnemySpawns.Add(at.Item2); continue; }
            if (ground) b.Spawns.Add(at);
            if (heli) b.HeliSpawns.Add(at);
            if (plane) b.PlaneSpawns.Add(at);
        }
        if (b.Spawns.Count == 0) b.Spawns.Add((b.SpawnPoint, b.Spawn));
        if (b.HeliSpawns.Count == 0) b.HeliSpawns.AddRange(b.Spawns);   // no helicopter point: helicopters start at the ground points
        if (b.PlaneSpawns.Count == 0) { int n = b.Cards.RemoveAll(c => c.R == Role.Air); if (n > 0) Log($"bot {b.Uid}: no plane spawn point for its team; {n} plane cards left out"); }
    }
    // group: the LLM's team, the group it was bought for spawns nearest that group's zone
    static int PickSpawn(Bot b, Role r, int group = 0)
    {
        var goal = b.Goal; if (AiRules.SpawnNearGroup.On(b.Group.Plus)) { var q = b.Army.G[group];   // group A too: until match g33 its units came in at the spawn nearest an old goal, the ones for Alpha at the far one, 1,700 further to drive
            int id = q.Command?.Zone ?? q.Zone; var z = zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == id); if (z != null) goal = z.transform.position; }
        var list = r == Role.Air ? b.PlaneSpawns : r is Role.Heli or Role.AirAssault ? b.HeliSpawns : b.Spawns;
        if (r is Role.Air or Role.Heli or Role.AirAssault) return list.OrderBy(s => Vector3.Distance(s.pos, b.Goal)).First().uid;   // nearest the front
        // ground: the team spawn nearest the area this unit will reinforce, as a player calls units in near where they are needed
        // (dev.10 test: "they don't seem to use all ground spawns evenly"; Lateralus: spawn "from the closest spawn point just like players")
        return b.Spawns.OrderBy(s => Vector3.Distance(s.pos, goal)).First().uid;   // Goal: the battle group's objective
    }
    static int SpawnPointFor(int teamUid, out Vector3 pos)
    {
        int first = 0; pos = Vector3.zero;
        foreach (var o in sc.ScenarioData._allObjects.Values)
        {
            if (o == null || o.OwnType != MEObjectTypeEnum.SpawnPoint) continue;
            var sp = o.TryCast<SpawnPointData>(); if (sp == null) continue;
            if (first == 0) { first = o.UID; pos = new Vector3(sp.Pos.X, sp.Pos.Y, sp.Pos.Z); }
            if (sp.Team != null && sp.Team.DataUID == teamUid) { pos = new Vector3(sp.Pos.X, sp.Pos.Y, sp.Pos.Z); return o.UID; }
        }
        return first;
    }

    // What the bots really do, measured every 5 s from the game's state, not from what they were ordered (Lateralus 22 Dec 2026: "90% of the things I told
    // you to improve never seem to actually take any effect in game"). Counters in FA_AI_MATCH_REPORT "stats"; bin/ba-ai-rules turns the counters and
    // the "buy" lines of any match log into pass / fail per request. seen_*: unit samples, *_ok: samples that do what was asked.
    static void Observe(EcsEventBus bus, Bot b, float now)
    {
        if (stateBroken || now - b.ObservedAt < 5f) return; b.ObservedAt = now;
        try
        {
            Vector3 P(int u) { try { return bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return Vector3.zero; } }
            var groups = Groups(b); float money = bus.Gameplay.GetMoney.Invoke(b.Uid);
            S(b, "obs"); if (money > 700f) S(b, "obs_rich"); if (b.LrSam.Count > 0) S(b, "obs_lrsam"); if (b.LrSam.Count > 0 && b.Spaag.Count > 0) S(b, "obs_lrsam_escorted"); if (groups.Count > 0) S(b, "obs_enemy_known");
            foreach (var (u, r) in b.Units.ToList())
            {
                if (b.Infantry.Contains(u))
                {
                    if (Aboard(u)) { S(b, "inf_aboard"); continue; } S(b, "inf_foot");
                    var p = P(u); if (p == Vector3.zero) continue; bool moved = !b.LastPos.TryGetValue(u, out var lp) || Flat(lp, p) > 6f; b.LastPos[u] = p;
                    if (!moved) { S(b, "inf_still"); if (Terrain(p) is 2 or 3 or 15) S(b, "inf_still_cover_ok"); }
                    continue;
                }
                if (r == Role.AA && radars.TryGetValue(u, out var rd))
                {
                    if (b.RadarDry.Contains(u)) { S(b, "radar_dry"); if (!rd.on) S(b, "radar_dry_ok"); }
                    else if (b.LrSam.Contains(u) && b.Forces.Any(f => f.Kind == Role.AA && f.Home && f.Units.Contains(u))) { S(b, "lrsam_radar"); if (rd.on) S(b, "lrsam_radar_ok"); }
                    else if (b.LrSam.Contains(u)) { }   // still driving to its spot
                    else { S(b, "aa_radar"); if (rd.on) S(b, "aa_radar_ok"); }
                }
                if (r == Role.Arty) { var p = P(u); if (p != Vector3.zero) { S(b, "arty"); if (!groups.Any(g => g.cost >= 60 && Flat(g.at, p) < 800f)) S(b, "arty_safe_ok"); } }
                if (r == Role.Air && entByUid.TryGetValue(u, out var e) && e.IsAlive)
                {
                    int n = BotPlaneGuns.Bombs(e).bombCount; if (b.Bombs.TryGetValue(u, out int before) && n < before) S(b, "bombs_dropped", before - n); b.Bombs[u] = n;
                    if (fuelRatio.TryGetValue(u, out var f) && f < 0.03f) S(b, "plane_nearly_dry");
                }
            }
        }
        catch (Exception e) { if (reportFails++ < 3) Log("observe failed: " + (e.InnerException ?? e).Message); }
    }

    // AI match report (Lateralus 19 Dec: "develop a way for you to monitor the performance of AI in real games every patch" / "go"): every minute,
    // one line per bot with its cumulative numbers. It rides the normal log upload (LogUpload), so live vs AI matches reach the R2 log store
    // and bin/ba-ai-report can score each patch. The last line of a match is its final state; a crash keeps the line of the minute before.
    static int reportFails;
    // players of a team, bots not counted; an offline bot match has one player who only watches
    static int HumansOf(int teamUid) { int n = 0; try { foreach (var kv in sc._gameSession._players) if (kv.Value != null && !kv.Value.IsBot && kv.Value.TeamUid == teamUid) n++; } catch { } return offlineTest && !marksTest ? 0 : n; }
    static void MatchReport(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones)
    {
        try
        {
            float now = Time.unscaledTime; FaTally.Stats(b.Uid, out var killed, out var lost); var (planes, planeValue) = FaTally.PlaneLosses(b.Uid);   // planes: those valueLost leaves out ("vs AI ChatGPT" maps only)
            int own = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) ?? 0, enemy = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.EnemyTeamUid) ?? 0;
            var alive = new SortedDictionary<string, int>(); foreach (var r in b.Units.Values) alive[r.ToString()] = alive.GetValueOrDefault(r.ToString()) + 1;
            var o = new Dictionary<string, object>
            {
                ["v"] = 3, ["fight"] = MatchLog.FightId, ["offline"] = offlineTest, ["humans"] = HumansOf(b.TeamUid), ["enemyHumans"] = HumansOf(b.EnemyTeamUid), ["bots"] = bots.Count(x => x.TeamUid == b.TeamUid), ["marked"] = marked.TryGetValue(b.Uid, out int mz) ? zones?.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == mz)?.Data.HUDText ?? "" : "", ["map"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, ["t"] = b.BattleAt >= 0f ? (int)(now - b.BattleAt) : 0,
                ["bot"] = b.Uid, ["side"] = b.Side, ["name"] = b.P?.PlayerName ?? "", ["country"] = b.Country, ["deck"] = b.Deck,
                ["money"] = (int)bus.Gameplay.GetMoney.Invoke(b.Uid), ["spent"] = b.Spent, ["buys"] = b.Buys, ["valueKilled"] = (int)killed, ["valueLost"] = (int)lost, ["planesLost"] = planes, ["planeValueLost"] = (int)planeValue,
                ["zonesOwn"] = own, ["zonesEnemy"] = enemy, ["zonesTotal"] = zones?.Length ?? 0, ["enemyGroups"] = Groups(b).Count, ["threats"] = Threats(b).Count,
                ["spentBy"] = b.SpentBy, ["lostBy"] = b.LostBy, ["aliveBy"] = alive, ["stats"] = b.Stat,
            };
            if (b.Plan?.Firsts.Count > 0) o["firsts"] = b.Plan.Firsts.ToDictionary(f => f.Key, f => (object)new { at = f.Value.at, by = f.Value.his ? "general" : "staff" });
            if (keepSide != "") { o["keepTanks"] = Keeps(b) ? keepFoot ? "foot" : "all" : "off"; o["armourLostExposed"] = b.Stat.GetValueOrDefault("armour_lost_exposed"); o["keepMs"] = (int)(keepTicks * 1000 / System.Diagnostics.Stopwatch.Frequency); }   // keepMs: all bots together
            MelonLogger.Msg("FA_AI_MATCH_REPORT " + System.Text.Json.JsonSerializer.Serialize(o));
        }
        catch (Exception e) { if (reportFails++ < 3) Log("match report failed: " + (e.InnerException ?? e).Message); }
    }
    static void Report(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones)
    {
        MatchReport(bus, b, zones);
        int ownZones = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) ?? 0;
        var roles = string.Join(" ", b.Units.Values.GroupBy(r => r).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
        Log($"bot {b.Uid} ({b.Side}): {b.Units.Count} units [{roles}], {b.Forces.Count} task forces, money {bus.Gameplay.GetMoney.Invoke(b.Uid):0}, spent {b.Spent} in {b.Buys} buys, losses {(FaTally.Losses(b.Uid, out var lost, out var lu) ? $"{lost:0} ({lu} units)" : "-")}, zones held {ownZones}/{zones?.Length ?? 0}, enemy groups seen {EnemyGroups(b).Count}, artillery ammo {ArtyAmmo(bus, b)}, infantry {InfantryState(bus, b)}, AA radars {RadarState(b)} (keeper switched on {b.RadarOns})");
    }
}

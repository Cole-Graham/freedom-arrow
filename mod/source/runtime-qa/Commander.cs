// FA Commander v1: the C# AI for Player vs. AI lobbies (Lateralus 17 Dec 2026, thread Lateralus2: "implement the brain in C#", "I want our A.I.
// to be able to play any deck", then "Start working on giving the bots decks, and start working on the rest of the C# brain").
// Plan: work/ai-brain-1217/PROPOSAL.md; the game calls it uses were checked offline in Phase 0 (work/ai-brain-1217/PHASE0.md).
// Runs only on the PC that hosted the Player vs. AI lobby, only in a match on a "vs AI" twin map, and only for the bots the host kept in the
// lobby (VsAiLobby.LaunchBots). No Harmony patches: it reads the game state and calls the game's own event-bus delegates.
// v1 (ground war):
// - Deck: each bot gets a deck of its faction: two random specializations of that country, every card of both (DataBaseService), the cards
//   the game's own shop would show. Alpha bots take the host's country, Bravo bots the opposing one (US <-> Russia, China -> US).
// - Buying (every 3 s): a target mix by role (armour, IFV/APC, infantry, anti-tank, anti-air, artillery, recon) and the next buy fills the role
//   furthest under its share; infantry rides a transport of the same deck. Money: the bot's own (GetMoney / AddMoney), as a player's.
// - Orders (every 6 s): units are grouped into task forces as they are bought; each task force takes the best zone it does not own
//   (CaptureObjective, fast pathing, aggressive radius), weighted by zone value and distance from its spawn, with a guard left on owned zones
//   that enemies come near (the engine's detected-enemy groups). Artillery and AA move behind the front task force.
// - Logs: install state, the first buys / orders of each bot, the first error of each kind, one summary line per bot per minute.
// Not yet in v1: aircraft and helicopters, withdrawal and refunds, smoke, counter-battery, adapting the mix to what the enemy fields.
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
namespace FreedomArrow;

internal static class Commander
{
    static void Log(string s) => MelonLogger.Msg("FA_COMMANDER " + s);
    static int errs; static void Err(string what, Exception e) { if (errs++ < 8) MelonLogger.Warning($"FA_COMMANDER {what}: {(e.InnerException ?? e).Message}"); }

    enum Role { Armor, Ifv, Inf, AT, AA, Arty, Recon, Transport, Heli, Air, AirAssault, Supply, Other }
    // share of spending per role (combined arms; helicopters and planes added at Lateralus's request, 17 Dec: "add aircraft helicopters to bots
    // arsenals")
    static readonly Dictionary<Role, float> Mix = new() { [Role.Armor] = .21f, [Role.Ifv] = .16f, [Role.Inf] = .14f, [Role.AT] = .11f, [Role.AA] = .09f, [Role.Arty] = .08f, [Role.Recon] = .06f, [Role.Heli] = .06f, [Role.Air] = .05f, [Role.AirAssault] = .04f };
    // No unit limit: a bot is limited only by its points, as a player is (Lateralus 17 Dec: "the only limit should be the points each bot gets
    // (same as players, 1500 starting, 200 minute, k/d teamwide bonus, and income from recouping sale of planes)"). The economy mods pay bots
    // like players (dev.9 log: each bot spent ~2,350 in its first ~4.5 min = 1,500 + 200/min).
    const float BuyEvery = 3f, OrderEvery = 6f;

    sealed class Card { public Units U; public Role R; public int Cost; public Units T; public bool StaticRadar, Sead, Strike, Cover, Ground; public string Profile = ""; public List<(int mod, int opt)> Items; public string Loadout = ""; public int Swap; public bool AirMix; public int Spec, SeadCount; }
    sealed class TaskForce { public readonly List<int> Units = new(); public int Zone; public float OrderedAt = -99f; public bool Support; public Role Kind; public bool Home, Stocked; public Vector3 Spot, Aim; public float Wiggle, ArtyNext, ArtyAmmoAt; public int Side, ArtyMoves; public readonly List<int> Riders = new(); public int Stage; public float StageAt; public int Riding; public float FuelFull, LastFuel = -1f, LastFuelAt, Burn, Speed; public Vector3 LastPos; public float LastPosAt; public bool AbOff; public float BombAt = -999f; public TaskForce EscortOf; }
    sealed class Bot
    {
        public PlayerInfo P; public int Uid, TeamUid; public string Side = ""; public int Country; public string Deck = "";
        public readonly List<Card> Cards = new(); public Vector3 Spawn; public int SpawnPoint;
        public readonly List<(int uid, Vector3 pos)> Spawns = new(), HeliSpawns = new(), PlaneSpawns = new(); public int Index; public Vector3 Goal; public int EnemyTeamUid;
        public readonly Dictionary<int, Role> Units = new(); public readonly List<TaskForce> Forces = new();
        public float NextBuy, NextOrder, NextReport; public int Buys, Orders, Spent; public NodeSpawnMultiUnits Sink; public Role PendingRole;
        public bool SawEnemyArty; public float LastCounterBattery = -999f;
        public Card Next; public readonly Dictionary<int, float> Value = new(); public int SpawnTurn; public int PendingCost;
        public readonly List<(int uid, Vector3 pos, int weight)> Targets = new(); public int PendingZone = -1;
        public readonly HashSet<int> Infantry = new(), StaticRadar = new(); public bool PendingInfantry, PendingCarried, PendingStaticRadar;
        public readonly HashSet<int> SeadPlanes = new(), StrikePlanes = new(), RadarDry = new(), GunPlanes = new(); public bool PendingSead, PendingStrike, PendingGun, PendingCover; public bool? PendingGround, PendingAir; public readonly HashSet<int> CoverPlanes = new(), CoverHelis = new(); public int PendingSwap; public string PendingCardName = ""; public float LastSupplyBuy = -999f;
        public readonly Dictionary<int, int> SupplyTo = new(); public readonly Dictionary<int, float> AmmoFull = new(); public float RearNeed, OnHand; public string DefendWhy = ""; public float BattleAt = -1f; public int SeadBought; public List<Card> NextExtra; public Card NextExtraFor; public readonly Dictionary<int, float> CarrierHp = new(); public readonly HashSet<int> TruckLoaded = new(); public float NextUnloadCheck;
        public Vector3 Depot, DepotAim, EnemySpawn; public bool DepotSet; public float DepotKg, PendingRange; public string StockLogged = ""; public readonly HashSet<int> CargoLogged = new(), Rearming = new(); public readonly Dictionary<int, float> AmmoCheck = new(); public readonly Dictionary<int, (int t, float at, int stage, Vector3 goal)> Pickup = new(); public readonly Dictionary<int, float> PickupFollow = new(); public readonly Dictionary<int, int> HomeT = new(); public readonly SortedDictionary<string, int> Stat = new(), SpentBy = new(), LostBy = new(); public readonly Dictionary<int, Vector3> LastPos = new(); public readonly Dictionary<int, float> TruckHold = new(); public readonly Dictionary<int, float> PullBack = new(); public readonly Dictionary<int, float> Range = new(); public readonly Dictionary<int, float> DroppedAt = new(), MaxHp = new(), Retreating = new(), SmokeAt = new(), SprintAt = new();
        public readonly HashSet<int> CargoTrucks = new(); public bool PendingCargoT; public readonly Dictionary<int, (int zone, Vector3 at)> Cover = new();
        // transports carrying this bot's riders: where they drop them (zone point or armour group), how near, and when unload was last ordered
        public readonly Dictionary<int, (Vector3 at, float range)> DropAt = new(); public readonly Dictionary<int, float> UnloadAt = new(); public int Unloads, RadarOns;
        // Lateralus 21 Dec 2026 (thread Lateralus4, 15 AI fixes): early supply kg, mortars bought early, LR SAM / SPAAG units, rear-zone cappers,
        // repair arrival and progress
        public float SupplyKgEarly; public int MortarsEarly; public bool PendingLr, PendingSpaag, PendingMortar; public readonly HashSet<int> LrSam = new(), Spaag = new(), Mortars = new();
        public readonly Dictionary<int, (int u, float at)> Cappers = new(); public readonly Dictionary<int, float> ArtyDry = new(); public readonly Dictionary<int, Vector3> RepairAt = new(); public readonly Dictionary<int, float> RepairArrive = new(), RepairBestHp = new(), RepairProgressAt = new();
    }

    static ScenarioController sc; static IntPtr scPtr; static float loadedAt; static bool active;
    static readonly List<Bot> bots = new();
    static readonly System.Random rng = new();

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
    static bool offlineTest;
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
                sc = s; scPtr = s.Pointer; loadedAt = Time.unscaledTime; active = false; bots.Clear(); zones = null; PlaneGround.Clear(); PlaneAir.Clear();
                string map = sc.ScenarioData?.FileName ?? "";
                offlineTest = false;
                try { offlineTest = System.IO.File.Exists(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FACommander-offline-test.flag")) && Il2CppBrokenArrow.Client.Ecs.Transports.Systems.SupplySystem._netSupplyService == null; } catch { }
                if (offlineTest) Log($"'{map}': OFFLINE TEST (flag file, no network): commander plays every bot of this local match");
                else {
                if (!VsAiLobby.IsTwin(map)) return;
                if (VsAiLobby.LaunchAt < 0 || Time.unscaledTime - VsAiLobby.LaunchAt > 900f || VsAiLobby.LaunchBots.Count == 0)
                { Log($"'{map}': this PC did not host the Player vs. AI lobby (or it kept no bots); the host's commander plays the bots"); return; }
                }
                active = true; AiConfig.IsBotAIEnabledInScenario = true;   // the engine groups detected enemies only with this on (Phase 0, run 5)
                LogAiConfig();
                Log($"'{map}': commander on for lobby bots [{string.Join(", ", VsAiLobby.LaunchBots)}]");
            }
            if (!active) return;
            var bus = sc._eventBus; var session = sc._gameSession; if (bus == null || session == null) return;
            ListenMoves(bus);
            float now = Time.unscaledTime;
            if (bots.Count == 0) { if (now - loadedAt > 10f) Setup(bus, session); return; }
            bool paused = true; try { paused = bus.Gameplay.GetGameOnPause.Invoke(); } catch { paused = session.IsPaused; }
            if (paused) return;   // deployment pause: nothing is bought or ordered until the battle runs
            foreach (var bb in bots) if (bb.BattleAt < 0f) bb.BattleAt = now;   // first unpaused tick = end of deployment
            // dev.9 test: this was a scene-wide FindObjectsOfType every frame (125-256k objects); the zones are fixed for the match
            if (!bots.Any(b => now >= b.NextBuy || now >= b.NextOrder || now >= b.NextReport || now >= b.NextUnloadCheck)) return;
            if (zones == null || zones.Length == 0 || zones.Any(z => z == null)) zones = UnityEngine.Object.FindObjectsOfType<ObjectiveZoneScript>();
            foreach (var b in bots)
            {
                try
                {
                    if (now >= b.NextBuy) { b.NextBuy = now + BuyEvery; Census(bus, b); Buy(bus, b); }
                    if (now >= b.NextOrder) { b.NextOrder = now + OrderEvery; Census(bus, b); Orders(bus, b, zones); }
                    if (now >= b.NextReport) { b.NextReport = now + 60f; Report(bus, b, zones); }
                    if (now >= b.NextUnloadCheck) { b.NextUnloadCheck = now + 1f; ReadState(); if (b.DropAt.Count > 0) Unloads(bus, b, now); Engaged(bus, b, now); KeepRadars(bus, b); }   // every second: unload, squads under fire to cover, radar keeper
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
        int hostCountry = 2; var me = session.CurrentPlayer;
        try { if (me != null && SharedPlayerDeck.TryGetDeck(me.UID, out var hd) && hd != null) hostCountry = hd.CountryID; } catch { }
        foreach (var kv in session._players)
        {
            var p = kv.Value; if (p == null || !p.IsBot) continue;
            string side = p.TeamSide.ToString(); string slot = BotSlot(p.PlayerName, side);
            if (slot == null || (!offlineTest && !VsAiLobby.LaunchBots.Contains(slot))) continue;   // a phantom bot (empty slot of the twin map): left alone
            var b = new Bot { P = p, Uid = p.UID, TeamUid = p.TeamUid, Side = side };
            foreach (var o in session._players) if (o.Value != null && o.Value.TeamSide != p.TeamSide) { b.EnemyTeamUid = o.Value.TeamUid; break; }
            b.Country = side == (me?.TeamSide.ToString() ?? "Alpha") ? hostCountry : Opponent(hostCountry);
            BuildDeck(db, b);
            b.SpawnPoint = SpawnPointFor(b.TeamUid, out b.Spawn); SpawnPointFor(b.EnemyTeamUid, out b.EnemySpawn); SpawnPoints(b); b.Index = bots.Count(x => x.Side == side); b.Goal = b.Spawn;
            float t = Time.unscaledTime; b.NextBuy = t + 1f + bots.Count; b.NextOrder = t + 4f + bots.Count; b.NextReport = t + 60f;
            bots.Add(b);
            Log($"bot {VsAiLobby.BotName(side, int.Parse(slot.Split('|')[1]), p.PlayerName)} ({p.PlayerName}) uid {p.UID} {side}: country {b.Country}, deck '{b.Deck}' {b.Cards.Count} cards, {b.Spawns.Count} ground / {b.HeliSpawns.Count} helicopter / {b.PlaneSpawns.Count} plane spawn points of its team");
        }
        if (bots.Count == 0) { Log("none of the host's lobby bots is a bot player in this match; commander off"); active = false; }
    }
    static string BotSlot(string name, string side)
    {   // scenario players are "Alpha Player 1".."Bravo Player 5"; lobby slot index = number - 1
        if (string.IsNullOrEmpty(name) || !name.StartsWith(side + " Player ")) return null;
        return int.TryParse(name[(side.Length + 8)..], out int n) ? $"{side}|{n - 1}" : null;
    }
    static int Opponent(int c) => c == 2 ? 1 : 2;   // CountryId 1 Russia, 2 USA, 4 China (FallbackTrucks, LocalSkirmish.cs)

    static Role RoleOf(Units u)
    {
        string r = u.Role.ToString();
        if (u.Type == UnitType.Infantry) return r switch { "ATGMInfantry" => Role.AT, "AAInfantry" => Role.AA, "ReconInfantry" or "Snipers" => Role.Recon, _ => Role.Inf };
        string ar = u.Role.ToString();   // armed air only: no heavy-transport helicopters, transport planes or strategic bombers
        if (u.Type == UnitType.Helicopter) return ar is "AttackHelicopter" or "MultiRoleHelicopter" or "ReconHelicopter" ? Role.Heli : Role.Other;
        if (u.Type == UnitType.Aircraft) return ar is "AssaultPlane" or "Bomber" or "MultiRolePlane" ? Role.Air : Role.Other;
        if (u.Type != UnitType.Vehicle) return Role.Other;
        return r switch
        {
            "Tank" => Role.Armor, "IFV" => u.InfantrySlots > 0 ? Role.Ifv : Role.Ifv, "APC" => Role.Transport, "LSV" => u.InfantrySlots >= 4 ? Role.Transport : Role.AT,
            "LRSAM" or "SRSAM" => Role.AA, "MLRS" or "Mortar" or "Artillery" or "LAM" => Role.Arty, "CargoTruck" => Role.Other, _ => Role.Other
        };
    }
    // Specs still in development never go into a bot deck (Lateralus 17 Dec: "make sure that when specs are randomly chosen they are not
    // choosing ROC or other specs still in development"): ROC (60, dev builds only), the test specs (22, 26, 27, 28) and the preview specs
    // (Blue Dragon 23, France 24, Germany 25, United Kingdom 80), and any spec named ROC / Test / Preview.
    static readonly HashSet<int> DevSpecs = new() { 22, 23, 24, 25, 26, 27, 28, 60, 80 };
    static bool InDevelopment(Specializations s)
    {
        string n = (s.Name ?? "") + " " + (s.UIName ?? "");
        return DevSpecs.Contains(s.Id) || n.Contains("ROC") || n.Contains("Test") || n.Contains("Preview");
    }
    // FA China bot profiles: pairs of live PLA specs (17 Air Force, 18 Heavy CAB, 19 Rocket/Reservist, 20 PLAN Naval/Special Forces,
    // 21 Medium CAB, 70 Light CAB), themed like vanilla's US/RU profiles.
    static readonly List<(string name, int a, int b)> ChinaProfiles = new()
    {
        ("CN Heavy CAB", 18, 19), ("CN Medium CAB", 21, 18), ("CN Light CAB", 70, 20), ("CN Air Assault", 17, 21),
        ("CN Armored Air", 18, 17), ("CN Marines", 20, 21), ("CN Rocket Force", 19, 21), ("CN Light Air", 70, 17),
    };
    static void BuildDeck(DataBaseService db, Bot b)
    {
        var specs = new List<Specializations>();
        foreach (var s in Each(db.GetSpecializationsByCountryId(b.Country))) if (s != null && s.ShowInHangar && !InDevelopment(s)) specs.Add(s);
        var pick = specs.OrderBy(_ => rng.Next()).Take(2).ToList();
        // Bot profiles. Vanilla's (AiConfig.AiProfilePresets, Russia and USA only) are spec 11 "Editor" (hidden) + one real spec, so their real
        // spec is Spec2Id; the bot pairs it with one more live spec of its country, as a player deck has two. China has no vanilla profile, so
        // FA profiles below (Lateralus 17 Dec: "Make china bot profiles"). A profile with a spec that is not live here is skipped.
        try
        {
            var options = new List<(string name, int a, int b)>();
            var all = Il2CppBrokenArrow.Client.Ecs.Configs.GameConfig.Instance?.AiConfig?.AiProfilePresets;
            if (all != null) foreach (var p in all) if (p != null && (int)p.Country == b.Country && specs.Any(s => s.Id == p.Spec2Id)) options.Add((p.TechName, p.Spec2Id, 0));
            if (b.Country == 4) options.AddRange(ChinaProfiles.Where(c => specs.Any(s => s.Id == c.a) && specs.Any(s => s.Id == c.b)));
            if (options.Count > 0)
            {
                var o = options[rng.Next(options.Count)];
                var first = specs.First(s => s.Id == o.a);
                var second = o.b != 0 ? specs.First(s => s.Id == o.b) : specs.Where(s => s.Id != o.a).OrderBy(_ => rng.Next()).FirstOrDefault();
                pick = new List<Specializations> { first }; if (second != null) pick.Add(second);
                Log($"bot {b.Uid}: bot profile '{o.name}' ({string.Join(" + ", pick.Select(s => s.Id))}) of {options.Count} for country {b.Country}");
            }
            else Log($"bot {b.Uid}: no bot profile for country {b.Country}; two random live specs");
        }
        catch (Exception e) { Err("profile", e); }
        b.Deck = string.Join(" + ", pick.Select(s => s.Name));
        var seen = new HashSet<int>();
        foreach (var s in pick)
            foreach (var u in Each(db.GetUnitsBySpecializationId(s.Id)))
            {
                if (u == null || !u.DisplayInArmory || u.IsUnitModification || u.Cost <= 0 || !seen.Add(u.Id)) continue;
                var r = RoleOf(u);
                // supply = cargo vehicles only (Lateralus 19 Dec: "they should be using cargo vehicles and multi-purpose cargo vehicles", not IFV-style
                // supply): role CargoTruck with supply cargo (HeavyLiftWeight), with or without seats
                if (r == Role.Other && u.Type == UnitType.Vehicle && u.Role == UnitRole.CargoTruck && AiFacts.Lift(u.Id) > 0f) r = Role.Supply;
                if (r == Role.Other) continue;
                if (AiFacts.Ready) { var vs = Variants(u, r); if (vs.Count > 0) { foreach (var v in vs) { v.StaticRadar = HasStaticRadar(u); v.Spec = s.Id; } b.Cards.AddRange(vs); continue; } }
                b.Cards.Add(new Card { Spec = s.Id, U = u, R = r, Cost = Price(u), StaticRadar = HasStaticRadar(u), Sead = r == Role.Air && AiFacts.Sead(u.Id), Strike = r == Role.Air && !AiFacts.Sead(u.Id) && AiFacts.GroundOrdnance(u.Id) });
            }
        // Transports (Lateralus 19 Dec: "it should be that decks are made to always have transports with enough seats"): a squad gets the
        // cheapest transport the game offers it in its spec (TransportAvailabilities, the Arsenal's own list) that seats all its men; else the
        // cheapest vehicle of the deck that seats them; else the cheapest vehicle of its country that does. Squads never go on foot.
        var carriers = b.Cards.Where(c => c.U.Type == UnitType.Vehicle && c.U.InfantrySlots > 0).OrderBy(c => c.Cost).ToList();
        List<Units> countryCarriers = null; int fromSpec = 0, fromDeck = 0, fromCountry = 0, none = 0;
        foreach (var c in b.Cards.Where(c => c.U.Type == UnitType.Infantry))
        {
            int need = Men(c.U);
            Units t = null;
            foreach (var id in AiFacts.Transports(c.Spec, c.U.Id))
            {
                var tu = db.GetUnitById(id, false); if (tu == null || tu.InfantrySlots < need) continue;
                if (t == null || Price(tu) < Price(t)) t = tu;
            }
            if (t != null) fromSpec++;
            else if ((t = carriers.FirstOrDefault(x => x.U.InfantrySlots >= need)?.U) != null) fromDeck++;
            else
            {
                countryCarriers ??= Each(db.GetAllUnits()).Where(x => x != null && x.CountryId == b.Country && x.Type == UnitType.Vehicle && x.DisplayInArmory && !x.IsUnitModification && x.InfantrySlots > 0 && x.Cost > 0).OrderBy(Price).ToList();
                t = countryCarriers.FirstOrDefault(x => x.InfantrySlots >= need);
                if (t != null) fromCountry++; else none++;
            }
            if (t != null) { c.T = t; c.Cost += Price(t); }
        }
        b.Cards.RemoveAll(c => c.U.Type == UnitType.Infantry && c.T == null && c.R != Role.AirAssault);   // only if no vehicle of the country seats them
        int walking = none;
        if (transportLogs++ < 12) Log($"bot {b.Uid}: squad transports: {fromSpec} from the spec's transport list, {fromDeck} from the deck, {fromCountry} from the country, {none} with none (dropped)");
        // air assault (vanilla Skirmish loop): line infantry in the cheapest helicopter of the deck with enough seats
        var helis = new List<Units>();
        foreach (var s in pick) foreach (var u in Each(db.GetUnitsBySpecializationId(s.Id)))
            if (u != null && u.DisplayInArmory && !u.IsUnitModification && u.Cost > 0 && u.Type == UnitType.Helicopter && u.InfantrySlots > 0) helis.Add(u);
        helis = helis.OrderBy(h => h.Cost).ToList();
        foreach (var c in b.Cards.Where(c => c.R == Role.Inf).GroupBy(c => c.U.Id).Select(g => g.First()).ToList())   // one air assault per squad, not per loadout
        {
            int need = Men(c.U);
            var h = helis.FirstOrDefault(x => x.InfantrySlots >= need); if (h == null) continue;
            b.Cards.Add(new Card { U = c.U, R = Role.AirAssault, T = h, Cost = Price(c.U) + Price(h) });
        }
        Log($"bot {b.Uid}: deck roles: plane loadouts {b.Cards.Count(c => c.Sead)} SEAD ({b.Cards.Count(c => c.SeadCount >= 4)} with 4+ missiles) / {b.Cards.Count(c => c.Profile == "anti-armour")} anti-armour / {b.Cards.Count(c => c.Profile == "area")} area / {b.Cards.Count(c => c.Cover)} air cover / {b.Cards.Count(c => c.R == Role.Air && c.Profile == "")} default; helicopter loadouts {b.Cards.Count(c => c.R == Role.Heli && c.Items != null)}; ground loadouts {b.Cards.Count(c => c.Items != null && c.R is not (Role.Air or Role.Heli))} ({b.Cards.Count(c => c.Swap > 0)} unit-swap), {b.Cards.Count(c => c.R == Role.Supply)} supply, {walking} squad card(s) dropped: no vehicle seats them{(AiFacts.Ready ? "" : "; unit facts off: card fields used")}");
    }
    // Bot loadouts (Lateralus 19 Dec: phase 1 planes "go for phase 1", no price cap, unit-swap variants allowed; then "queue up both phase 2
    // and 3 for the next dev build"). Each deck unit becomes one card per profile it can field:
    // - planes: SEAD (anti-radar rounds), anti-armour (rounds that hit vehicles, >= 15 ground penetration; scored rounds x penetration),
    //   area (blast >= 10 m; rounds x blast^2), air cover (rounds that hit aircraft or helicopters; multirole planes only)
    // - helicopters (phase 2): anti-armour, area, air cover (anti-helicopter missiles)
    // - ground (phase 3): AA vehicles and AA infantry air cover; artillery area; armour, IFVs, anti-tank, recon and infantry anti-armour and area
    // Per weapon slot the option with the most of that kind is taken, every mount counted (the F-16CJ's 4x HARM beats 2x HARM; cheaper on a
    // tie). A weapon slot with none of it: planes and helicopters take their best air-to-air option (self-defence; air cover takes the cheapest
    // option with no ground load), ground units their default. Ground units also take their heaviest armour option and an APS option when
    // the unit has one; other slots (mobility, sensors, general) stay on their default. Unit-swap options (ReplaceUnitId) give their own
    // cards, priced unit cost + swap option + the other chosen options; the game is asked for the swap with the other slots of the base unit,
    // and each swapped spawn is logged with the unit the game actually made (first 10). Price = the Arsenal total. Identical loadouts merge.
    static readonly Dictionary<Role, string[]> Profiles = new()
    {
        [Role.Air] = new[] { "SEAD", "anti-armour", "area", "air cover" }, [Role.Heli] = new[] { "anti-armour", "area", "air cover" },
        [Role.AA] = new[] { "air cover" }, [Role.Arty] = new[] { "area" }, [Role.Armor] = new[] { "anti-armour", "area" }, [Role.Ifv] = new[] { "anti-armour", "area" },
        [Role.AT] = new[] { "anti-armour", "area" }, [Role.Recon] = new[] { "anti-armour", "area" }, [Role.Inf] = new[] { "anti-armour", "area" },
    };
    static List<Card> Variants(Units u, Role role)
    {
        var list = new List<Card>(); var seen = new HashSet<string>(); var slots = AiFacts.Slots(u.Id);
        if (slots.Count == 0 || !Profiles.TryGetValue(role, out var profiles)) return list;
        if (AiFacts.SquadSize(u.Id) > 0) return SquadVariants(u, role, profiles, slots);
        bool air = role is Role.Air or Role.Heli;
        // swap choices: stay (null) or each unit-swap option
        var swaps = new List<(AiFacts.Slot slot, AiFacts.Opt opt)> { (null, null) };
        foreach (var sl in slots) foreach (var o in sl.Options) if (o.Replace > 0 && o.Replace != u.Id) swaps.Add((sl, o));   // a swap to itself = staying
        foreach (var (swapSlot, swap) in swaps)
            foreach (var profile in profiles.Concat(air ? Array.Empty<string>() : new[] { "protected" }))   // "protected": armour/APS or a unit swap with no weapon-slot match (squads arm through their members, not slots)
            {
                if (profile == "air cover" && role == Role.Air && u.Role != UnitRole.MultiRolePlane) continue;   // no A-10 or Su-25 on air cover
                // air cover on planes (Lateralus 20 Dec, dev.22: a bot bought a Su-24MP with 4 R-60 as a fighter; "R-60, AIM-9, R-73, etc. are all
                // short range infrared missiles... good for shooting at helicopters but terrible for fighting other planes"): long-range
                // air-to-air missiles (5 km+ on the card) count first, and a plane loadout with none of them is not an air cover card
                float Score(AiFacts.Opt o) => profile switch { "SEAD" => o.Sead, "anti-armour" => o.AntiArmour, "area" => o.Area, "air cover" => role == Role.Air ? o.AirLong * 100f + o.Air : o.Air, _ => 0f };
                var items = new List<(int, int)>(); int cost = u.OriginalCost > 0 ? u.OriginalCost : u.Cost; var names = new List<string>();
                bool sead = false, ground = AiFacts.FixedGround(u.Id), any = false, changed = swap != null, airMix = false; int seadCount = 0;
                if (swap != null) { items.Add((swapSlot.Mod, swap.Id)); cost += swap.Cost; names.Add(swap.Name); }
                foreach (var sl in slots)
                {
                    if (sl == swapSlot) continue;
                    var opts = sl.Options.Where(o => o.Replace == 0).ToList(); if (opts.Count == 0) continue;
                    var def = opts.FirstOrDefault(o => o.Default) ?? opts[0]; var pick = def;
                    if (sl.Type == 3)
                    {
                        var best = profile == "protected" ? null : opts.Where(o => Score(o) > 0).OrderByDescending(Score).ThenByDescending(o => o.AirLong > 0).ThenBy(o => o.Cost).FirstOrDefault();   // a tie goes to the option that also carries 5 km+ air-to-air missiles
                        if (best != null) { pick = best; any = true; }
                        else if (air && profile == "air cover") pick = opts.Where(o => o.Ground == 0).OrderBy(o => o.Cost).FirstOrDefault() ?? opts.OrderBy(o => o.Cost).First();
                        else if (air) pick = opts.Where(o => o.AirLong > 0).OrderByDescending(o => o.AirLong).ThenBy(o => o.Cost).FirstOrDefault() ?? opts.Where(o => o.Air > 0).OrderByDescending(o => o.Air).ThenBy(o => o.Cost).FirstOrDefault() ?? def;   // self-defence: long-range missiles first
                    }
                    else if (!air && sl.Type == 5) pick = opts.OrderByDescending(o => o.Cost).First();                                   // heaviest armour
                    else if (!air && sl.Type == 6) pick = opts.Where(o => o.Aps).OrderBy(o => o.Cost).FirstOrDefault() ?? def;            // APS when offered
                    if (pick != def) { changed = true; names.Add(pick.Name); } else if (sl.Type == 3) names.Add(pick.Name);
                    items.Add((sl.Mod, pick.Id)); cost += pick.Cost; sead |= pick.Sead > 0; seadCount += pick.Sead; ground |= pick.Ground > 0; airMix |= pick.AirLong > 0;   // SEAD mix: only 5 km+ air-to-air missiles count (Lateralus 19 Dec)
                }
                if (profile == "protected" ? !changed : !any) continue;   // cannot field that profile / nothing to upgrade
                if (profile == "air cover" && role == Role.Air && !airMix) continue;   // no long-range air-to-air missile: not a fighter loadout
                string key = string.Join(",", items.Select(i => i.Item2)); if (!seen.Add(key)) continue;
                list.Add(new Card { U = u, R = role, Cost = cost, Items = items, Profile = profile, Loadout = string.Join(" + ", names), Sead = role == Role.Air && profile == "SEAD" && sead, SeadCount = profile == "SEAD" ? seadCount : 0,
                    Strike = role == Role.Air && profile is "anti-armour" or "area" && role == Role.Air, Cover = air && profile == "air cover", Ground = ground, Swap = swap?.Replace ?? 0, AirMix = airMix });
            }
        return list;
    }
    // Squads (Lateralus 19 Dec: "Read the soldiers weapons"): a squad's variants are its unit swaps (Squad Assaultmen SMAW / SRAW and the like).
    // For each profile the variant whose soldiers' weapons score highest is taken (AiFacts.Squad: anti-armour = rounds x penetration,
    // area = anti-infantry rounds x damage, air cover = rounds that hit aircraft); cheaper on a tie. Price = the squad's card price + the swap
    // option's cost over the slot's default.
    static List<Card> SquadVariants(Units u, Role role, string[] profiles, List<AiFacts.Slot> slots)
    {
        var list = new List<Card>(); var seen = new HashSet<int>();
        var choices = new List<(AiFacts.Slot slot, AiFacts.Opt opt, int unit)> { (null, null, u.Id) };
        foreach (var sl in slots) foreach (var o in sl.Options) if (o.Replace > 0 && o.Replace != u.Id) choices.Add((sl, o, o.Replace));
        if (choices.Count == 1) return list;   // no variants: the plain card
        int basePrice = Price(u);
        foreach (var profile in profiles)
        {
            float Score(int unit) { var a = AiFacts.Squad(unit); return profile switch { "anti-armour" => a.AntiArmour, "area" => a.AntiInfantry, _ => a.Air }; }
            int Cost((AiFacts.Slot slot, AiFacts.Opt opt, int unit) c) => c.opt == null ? basePrice : basePrice + c.opt.Cost - (c.slot.Options.FirstOrDefault(o => o.Default)?.Cost ?? 0);
            var best = choices.Where(c => Score(c.unit) > 0).OrderByDescending(c => Score(c.unit)).ThenBy(Cost).FirstOrDefault();
            if (best.unit == 0 || !seen.Add(best.unit)) continue;
            list.Add(new Card { U = u, R = role, Cost = Cost(best), Items = best.opt == null ? new List<(int, int)>() : new List<(int, int)> { (best.slot.Mod, best.opt.Id) },
                Profile = profile, Loadout = best.opt?.Name ?? "standard squad", Swap = best.opt == null ? 0 : best.unit });
        }
        return list;
    }
    // Men in a squad (seat rule, Lateralus 19 Dec: "they should not be able to spawn vehicles with infantry inside that have more men than seats"):
    // the game's squad table (AiFacts), else the card's own list. dev.16: the card list read empty, so every squad counted as 1 man.
    // Card price of what the bot spawns (dev.16 log: an A-10C was charged 95, its chassis cost; its default loadout adds 250): the unit's own
    // cost (OriginalCost when set, as on FA China rows) plus its default options, the loadout a spawn with no option items gets.
    static int Price(Units u) => (u.OriginalCost > 0 ? u.OriginalCost : u.Cost) + AiFacts.DefaultOptionCost(u.Id);
    // Lateralus 21 Dec 2026: card kinds for the buying rules (LR SAM: unit role LRSAM; intercept-capable SPAAG: a gun of the SPAAG list in its
    // default loadout, AiFacts.Spaag; mortar: unit role Mortar)
    static bool IsLr(Card c) => c.R == Role.AA && c.U.Role.ToString() == "LRSAM";
    static bool IsSpaag(Card c) => c.R == Role.AA && AiFacts.Spaag(c.Swap > 0 ? c.Swap : c.U.Id);
    static bool IsMortar(Card c) => c.R == Role.Arty && c.U.Role.ToString() == "Mortar";
    const float EarlySeconds = 300f, EarlySupplyKg = 3000f;
    static bool Early(Bot b) => b.BattleAt < 0f || Time.unscaledTime - b.BattleAt < EarlySeconds;
    static int Men(Units u) { int n = AiFacts.SquadSize(u.Id); if (n <= 0) n = u.SquadMembers?.Count ?? 0; return Math.Max(1, n); }
    internal static IEnumerable<T> Each<T>(Il2CppSystem.Collections.Generic.IEnumerable<T> src)
    {
        if (src == null) yield break;
        var en = src.GetEnumerator(); var ie = en.TryCast<Il2CppSystem.Collections.IEnumerator>();
        while (ie != null && ie.MoveNext()) yield return en.Current;
    }

    // ---- census: the bot's living units (CountUnits by player) ----
    static void Census(EcsEventBus bus, Bot b)
    {
        var live = new HashSet<int>(); var q = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };   // dev.9: riders were counted as lost
        var r = bus.Gameplay.CountUnits.Invoke(ref q); if (r != null) foreach (var x in r) live.Add(x);
        // units from the last buy: the spawn callback put their UIDs in the sink node
        if (b.Sink != null && b.Sink.Units != null)
        {
            var got = b.Sink.Units.GetList?.TryCast<Il2CppSystem.Collections.Generic.List<int>>();
            if (got != null && got.Count > 0)
            {
                var tf = new TaskForce { Support = b.PendingRole is Role.Arty or Role.AA or Role.Supply, Kind = b.PendingRole, StageAt = Time.unscaledTime };
                foreach (var u in got) { if (b.PendingRange > 0f) b.Range[u] = b.PendingRange; if (b.PendingSead) b.SeadPlanes.Add(u); if (b.PendingStrike) b.StrikePlanes.Add(u); if (b.PendingGun) b.GunPlanes.Add(u); if (b.PendingCover) (b.PendingRole == Role.Heli ? b.CoverHelis : b.CoverPlanes).Add(u); if (b.PendingGround is bool pg) PlaneGround[u] = pg; if (b.PendingAir is bool pa) PlaneAir[u] = pa; if (b.PendingLr) b.LrSam.Add(u); if (b.PendingSpaag) b.Spaag.Add(u); if (b.PendingMortar) b.Mortars.Add(u); }
                if (!tf.Support && b.PendingRole is not (Role.Heli or Role.Air or Role.AirAssault)) tf.Zone = b.PendingZone;   // sent to the area it spawned for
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
                    foreach (var u in got) { bool st = radars.TryGetValue(u, out var rs) ? rs.stat : b.PendingStaticRadar; if (st) b.StaticRadar.Add(u); else mobile.Add(u); }
                    if (mobile.Count > 0) Radar(bus, b, mobile, true);
                }
                // infantry of this buy: all of it when it came on foot, else the new units in the bot's cargo group (its transport is the rest)
                if (b.PendingInfantry)
                {
                    if (!b.PendingCarried) foreach (var u in got) b.Infantry.Add(u);
                    else
                    {
                        var iq = new CountUnitsData { WithPlayerUID = b.Uid, WithGroup = "FACMDC" + b.Uid, CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true, IncludeHidden = true };
                        var ir = bus.Gameplay.CountUnits.Invoke(ref iq); var cargo = new HashSet<int>(); if (ir != null) foreach (var x in ir) cargo.Add(x);
                        foreach (var u in got) if (cargo.Contains(u)) b.Infantry.Add(u);
                    }
                }
                if (b.PendingCargoT) foreach (var u in got) if (!b.Infantry.Contains(u)) b.CargoTrucks.Add(u);   // a cargo truck used as a transport
                if (b.PendingCarried) { int ht = 0; foreach (var u in got) if (!b.Infantry.Contains(u)) { ht = u; break; } if (ht != 0) foreach (var u in got) if (b.Infantry.Contains(u)) b.HomeT[u] = ht; }   // each squad's own transport (re-board)
                foreach (var u in got) { b.Value[u] = b.PendingCost / (float)got.Count; if (tf.Riders.Contains(u)) { b.Units[u] = Role.Inf; continue; } b.Units[u] = b.PendingRole; tf.Units.Add(u); }
                if (b.PendingSwap > 0 && swapLogs < 10)
                    foreach (var u in got) { try { if (bus.Gameplay.GetUnitInfo.Invoke(u, out string made, out _)) { swapLogs++; Log($"bot {b.Uid}: unit-swap {b.PendingCardName} -> unit {b.PendingSwap} requested; the game made '{made}'"); } } catch (Exception e) { Err("swap check", e); } }
                b.Forces.Add(tf); b.Sink = null;
            }
        }
        foreach (var u in b.Units.Keys.ToList()) if (!live.Contains(u))
            {   // lost or sold (FaTally counts the loss)
                {   // AI match report: losses by role and cause (units sold or sent home are Role.Other or a plane group marked Home first)
                    var lr = b.Units[u]; bool homePlane = lr == Role.Air && b.Forces.Any(f => f.Home && f.Units.Contains(u));
                    if (lr != Role.Other && !homePlane)
                    {
                        b.LostBy[lr.ToString()] = b.LostBy.GetValueOrDefault(lr.ToString()) + 1;
                        float tnow = Time.unscaledTime;
                        if (lastRide.TryGetValue(u, out var rt) && tnow - rt < 3f) S(b, "squad_lost_aboard");
                        if (lr == Role.Air) S(b, lastFuel.TryGetValue(u, out var lf) && lf < 0.03f ? "plane_lost_out_of_fuel" : "plane_lost");
                        if (lr == Role.Supply) S(b, b.DroppedAt.ContainsKey(u) ? "truck_lost_after_drop" : "truck_lost_before_drop");
                        if (b.Retreating.ContainsKey(u)) S(b, "lost_while_retreating");
                    }
                    lastRide.Remove(u); lastFuel.Remove(u);
                }
                b.LastPos.Remove(u); b.TruckHold.Remove(u);
                b.Units.Remove(u); b.Value.Remove(u); b.Infantry.Remove(u); b.StaticRadar.Remove(u); b.DropAt.Remove(u); b.UnloadAt.Remove(u); b.SeadPlanes.Remove(u); b.StrikePlanes.Remove(u); b.GunPlanes.Remove(u); b.CoverPlanes.Remove(u); b.CoverHelis.Remove(u); PlaneGround.Remove(u); PlaneAir.Remove(u); b.SupplyTo.Remove(u); b.AmmoFull.Remove(u); b.CarrierHp.Remove(u); b.TruckLoaded.Remove(u); b.DroppedAt.Remove(u); b.MaxHp.Remove(u); b.Retreating.Remove(u); b.Range.Remove(u); b.SmokeAt.Remove(u); b.SprintAt.Remove(u); b.CargoTrucks.Remove(u); b.Cover.Remove(u); b.RadarDry.Remove(u); b.PickupFollow.Remove(u); b.HomeT.Remove(u); b.PullBack.Remove(u); b.LrSam.Remove(u); b.Spaag.Remove(u); b.Mortars.Remove(u); b.RepairAt.Remove(u); b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u); b.ArtyDry.Remove(u);
            }
        foreach (var tf in b.Forces) tf.Units.RemoveAll(u => !b.Units.ContainsKey(u));
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.AirAssault && f.Units.Count == 0).ToList())
        {   // helicopter lost: the surviving riders become a normal infantry task force
            tf.Riders.RemoveAll(u => !b.Units.ContainsKey(u));
            if (tf.Riders.Count > 0) { var inf = new TaskForce { Kind = Role.Inf }; inf.Units.AddRange(tf.Riders); b.Forces.Add(inf); }
        }
        b.Forces.RemoveAll(tf => tf.Units.Count == 0);
        // small forces of the same kind merge, so orders go to groups, not single units
        // dev.9: 9 bots kept 20-30 task forces each (one per purchase) and re-ordered them all; small forces now join one with room (up to 10 units)
        var line = b.Forces.Where(f => !f.Support).ToList();
        line.RemoveAll(f => f.Kind == Role.AirAssault);   // an air assault keeps its helicopter and riders together
        foreach (var small in line.Where(f => f.Units.Count < 4).ToList())
        {
            bool air(TaskForce f) => f.Kind is Role.Heli or Role.Air or Role.AirAssault;
            var into = line.FirstOrDefault(f => f != small && b.Forces.Contains(f) && f.Units.Count + small.Units.Count <= 10 && (air(f) || f.Kind == Role.AT || small.Kind == Role.AT ? f.Kind == small.Kind : !air(small)));
            if (into == null) continue;
            into.Units.AddRange(small.Units); b.Forces.Remove(small); into.OrderedAt = -99f;   // re-ordered on the next pass, with the new units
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
            bus.Gameplay.UnitAbility.Invoke(Ints(ids), 0, "", NodeAbilityEnum.ArtilleryAutofire, true, true);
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
            bus.Gameplay.UnitAbility.Invoke(Ints(ids), 0, "", NodeAbilityEnum.Radar, on, true);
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
    static readonly Dictionary<int, float> fuelRatio = new(), fuelRed = new(); static bool fuelBroken; static int fuelLogs;
    static readonly Dictionary<int, float> cargoKg = new();
    static readonly Dictionary<int, int> seatsOf = new(), unitIdOf = new();   // bot units: infantry seats (UnitData.InfantrySlots), unit id   // cargo truck UID -> supply aboard (SupplyCargoComponent.CurrentWeight)
    static Il2CppDefaultEcs.EntitySet cargoSet; static bool cargoBroken;
    // Supply caches on the ground (SupplyDataComponent on an entity that is not a unit; the pools FREEDOM_ARROW_SUPPLY_WATCH logs): place and kg
    // left. Offline test 20 Dec: after a 15,000 kg drop the bot bought the next truck 12 s later, because the stock came from the script
    // query GetSuppliesCount, which did not return the kg in the caches. The stock is now read from the caches themselves.
    static Il2CppDefaultEcs.EntitySet cacheSet; static bool cacheBroken; static readonly List<(Vector3 at, float kg)> caches = new(); static int cacheLogs;
    static bool CachesKnown => !cacheBroken && cacheSet != null;
    static float CacheKg(Vector3 at, float within, out int n)
    {
        float kg = 0f; n = 0;
        foreach (var c in caches) if (Vector3.Distance(new Vector3(c.at.x, 0, c.at.z), new Vector3(at.x, 0, at.z)) < within) { kg += c.kg; n++; }
        return kg;
    }
    // where a unit goes to repair or re-arm: the fullest cache within 300 of the depot (units are served only close to a cache). Offline
    // test 2, 20 Dec: 7 of 11 retreats went to a depot with no supply yet. With none at the depot: the nearest cache with 500 kg or more
    // within 3,000 of the unit that is on our side of the depot (not further from our spawn than the depot + 600) and has no threat within
    // 800; else the depot point.
    static Vector3 RepairSpot(Bot b, Vector3 from, out string what)
    {
        Vector3 best = b.Depot; float most = 0f; what = "the supply depot (no supply there yet)";
        foreach (var c in caches) if (c.kg > most && Vector3.Distance(new Vector3(c.at.x, 0, c.at.z), new Vector3(b.Depot.x, 0, b.Depot.z)) < 300f) { most = c.kg; best = c.at; }
        if (most > 0f) { what = $"the supply depot ({most:0} kg in its fullest cache)"; return best; }
        if (from == Vector3.zero) return best;
        float reach = Vector3.Distance(b.Depot, b.Spawn) + 600f, near = 3000f; var th = Threats(b);
        foreach (var c in caches)
        {
            float d = Vector3.Distance(new Vector3(c.at.x, 0, c.at.z), new Vector3(from.x, 0, from.z));
            if (c.kg < 500f || d >= near || Vector3.Distance(c.at, b.Spawn) > reach || th.Any(g => Vector3.Distance(g, c.at) < 800f)) continue;
            near = d; best = c.at; what = $"a supply cache {d:0} away ({c.kg:0} kg; none at its depot)";
        }
        return best;
    }
    static Il2CppDefaultEcs.EntitySet weaponSet; static bool aimBroken; static readonly Dictionary<int, string> aimedAt = new();   // loaded transport UID -> the enemy unit aiming at it
    static void ReadState(bool force = false)
    {
        float now = Time.unscaledTime; if (stateBroken || (!force && now - stateAt < 1f)) return; stateAt = now;
        aboard.Clear(); entByUid.Clear(); radars.Clear(); cargoKg.Clear(); aimedAt.Clear(); fuelRatio.Clear(); fuelRed.Clear(); seatsOf.Clear(); unitIdOf.Clear();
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
                cacheSet = null; caches.Clear();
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
                    if (ud != null) { unitIdOf[uid] = ud.Id; if (ud.InfantrySlots > 0) seatsOf[uid] = ud.InfantrySlots; }
                }
                if (!fuelBroken && planeUids.Contains(uid) && e.Has<Il2CppBrokenArrow.Shared.Ecs.Components.FuelComponent>())
                {
                    try
                    {
                        var fc = NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.FuelComponent>(e);
                        float max = fc.MaxFuel, cur = fc.CurrentFuel; bool inf = fc.InfiniteFuel.Value;
                        if (!inf && max > 0f) { fuelRatio[uid] = Mathf.Clamp01(cur / max); fuelRed[uid] = fc.RatioRed; lastFuel[uid] = fuelRatio[uid]; }
                        if (fuelLogs++ < 6) Log($"fuel reader: plane {uid} {cur:0.##} of {max:0.##} (ratio field {fc.RatioCurrent:0.##}){(inf ? ", infinite" : "")}");
                    }
                    catch (Exception fe) { fuelBroken = true; Log("fuel reader off (planes return on ammo only): " + (fe.InnerException ?? fe).Message); }
                }
                if (e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent>())
                    radars[uid] = (NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "<Active>k__BackingField"),
                        NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "RequestedActive"),
                        NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Guidance.Components.RadarAbilityComponent, bool>(e, "IsStatic"));
            }
            foreach (var (uid, box) in riders) { aboard[uid] = uidOf.TryGetValue(box, out var c) ? c : 0; lastRide[uid] = now; }
            // Who is aiming at a loaded transport (Lateralus 19 Dec: "The ideal safeguard would be if the bot can detect when a weapon is being
            // aimed, but only if the tank/atgm is in range"): an enemy weapon whose TargetComponent.Target is the transport, that can aim at it
            // now (CanAim) and is aiming or has aimed (AimingComponent / AimedComponent), and whose unit is within the round's range (measured). Any weapon (Lateralus 19 Dec:
            // "it shouldn't just be tank guns/atgm, it should be for any weapon").
            var footInf = new HashSet<int>(); foreach (var bb in bots) foreach (var u in bb.Infantry) if (!aboard.ContainsKey(u)) footInf.Add(u);   // smoke: squads on foot too
            Contacts(entOf, now);
            if (weaponSet != null && !aimBroken && (aboard.Count > 0 || footInf.Count > 0))
            {
                try
                {
                    var carrierKey = new Dictionary<long, int>(); var loaded = new HashSet<int>(aboard.Values);
                    foreach (var kv in uidOf) if (loaded.Contains(kv.Value) || footInf.Contains(kv.Value)) carrierKey[kv.Key] = kv.Value;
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
                        float range = am.GroundRange > 0f ? am.GroundRange : Math.Max(am.LowAltRange, am.HighAltRange);
                        float dist = Vector3.Distance(NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(su, "Position"),
                            NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(te, "Position"));
                        if (range <= 0f || dist > range) { if (outOfRangeLogs++ < 6) Log($"aim ignored: {am.Name} aiming at {tu} from {dist:0}, its range is {range:0}"); continue; }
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
                        caches.Add((NativeEcs.Property<Il2CppBrokenArrow.Shared.Ecs.Components.TransformComponent, Vector3>(e, "Position"), NativeEcs.Field<Il2CppBrokenArrow.Client.Ecs.Transports.Components.SupplyDataComponent, float>(e, "_currentPoints")));
                    }
                }
                catch (Exception e) { cacheBroken = true; caches.Clear(); Log("supply cache reader off (the depot stock is what the trucks dropped): " + (e.InnerException ?? e).Message); }
            }
            if (stateLogs++ < 3) Log($"unit state: {n} units, {aboard.Count} aboard a vehicle, {radars.Count} with a radar ({radars.Count(r => r.Value.on)} on)");
        }
        catch (Exception e) { stateBroken = true; aboard.Clear(); radars.Clear(); Log("unit state off (riders and radars use CountUnits as before): " + (e.InnerException ?? e).Message); }
    }
    static bool Aboard(int uid) => aboard.ContainsKey(uid);

    // Radar keeper: every order pass, each AA radar the game shows off (not Active, not RequestedActive) is switched on, a mobile one at once,
    // a static one only once its move is done (Home). dev.16 measured (aa-targeting log): DT-30AA, Shilka,
    // M-SHORAD and PAC-2 had the radar on 80-98 % of samples; IRIS-T SLM, NASAMS, Buk M2 and S-300V4 1 of ~2,900: their one switch-on came
    // at spawn, the drive out turned it off and nothing switched it on again.
    static int keepLogs;
    static void KeepRadars(EcsEventBus bus, Bot b)
    {
        if (stateBroken) return;
        var on = new List<int>(); var off = new List<int>();
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.AA))
            foreach (var u in tf.Units)
            {
                if (!radars.TryGetValue(u, out var r)) continue;
                if (r.stat) b.StaticRadar.Add(u);
                // out of ammo: radar off, so it is not a free SEAD target (Lateralus 19 Dec); back on once resupplied
                bool dry = false;
                try { var a = bus.Gameplay.GetUnitsAmmo.Invoke(Ints(new List<int> { u }), new AmmoFilterData { Type = NodeAmmoType.Any, SpecificAmmoNameFilter = "" }); dry = !a.InfiniteAmmo && (a.MainWeaponEmpty || a.AmmoCostPercents <= 0); } catch { }   // main weapon (the missiles): a machine gun left aboard kept the radar on (Lateralus 21 Dec 2026)
                if (dry) { b.RadarDry.Add(u); if (r.on || r.asked) off.Add(u); continue; }
                b.RadarDry.Remove(u);
                if (r.on || r.asked) continue;
                if (r.stat && !tf.Home) continue;   // a static radar waits for its move to finish (every support force moves first)
                on.Add(u);
            }
        if (off.Count > 0) { Radar(bus, b, off, false); if (keepLogs++ < 8) Log($"bot {b.Uid}: radar keeper: {off.Count} AA out of ammo, radar off [{string.Join(",", off)}]"); }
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
    static int dropLogs, reboardLogs;
    // Vanilla group order (Lateralus 19 Dec: "Lets take these"): the Kadaga Skirmish assault groups move transport and infantry as one group
    // with TransportBehavior LoadInTransport and DuringRide UnloadWhenEngaged, so the riders get out by themselves when the group is engaged
    // and get back in for the group's next move. The transports and their riders get that one order; the commander's own unload rules
    // (drop range, damage, an enemy weapon in range aiming) still order the unload as before.
    static void Ride(EcsEventBus bus, Bot b, List<int> carriers, Vector3 at, float range, List<int> riders = null)
    {
        if (carriers.Count == 0) return;
        foreach (var c in carriers) b.DropAt[c] = (at, range);
        var units = new List<int>(carriers); if (riders != null) units.AddRange(riders.Where(r => !units.Contains(r)));
        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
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
                    if (supplyLogs++ < 12) Log($"bot {b.Uid}: cargo truck {c} unloaded its riders: to the depot to drop its supply, then sold");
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
            bus.Commands.UnloadCommand.Invoke(new UnloadCommandData { UnitsList = Ints(new List<int> { c }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });   // the game writes the unloaded units into this list: null threw (dev.17)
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
            // cost was 0, so a group of only pilots was still a fire-mission target. Minimum 1 for the default and every role preset: a group whose
            // targetable units cost nothing is ignored. AiConfig only steers AI-player artillery (AiArtillerySystem); players' guns are untouched.
            try
            {
                var d = c.TargetingDefaultPreset; if (d.MinGroupCost < 1) { d.MinGroupCost = 1; c.TargetingDefaultPreset = d; }
                var keys = new List<UnitRole>(); foreach (var kv in c.TargetingPresetOverrides) keys.Add(kv.Key);
                foreach (var k in keys) { var o = c.TargetingPresetOverrides[k]; if (o.MinGroupCost < 1) { o.MinGroupCost = 1; c.TargetingPresetOverrides[k] = o; } }
                Log($"AiConfig targeting: min group cost now {c.TargetingDefaultPreset.MinGroupCost} (default) and at least 1 for {keys.Count} role preset(s): AI artillery ignores pilot-only groups");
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
    static int lrLogs;
    static int seadLogs, loadoutLogs, swapLogs, fillLogs, transportLogs, planeLoadoutLogs;
    static int SquadPrice(Card c) => c.T != null ? c.Cost - Price(c.T) : c.Cost;
    static List<Card> FillSeats(Bot b, Card c)
    {
        var extra = new List<Card>(); int seats = c.T.InfantrySlots - Men(c.U);
        var pool = b.Cards.Where(x => x.U.Type == UnitType.Infantry && x.R is Role.Inf or Role.AT or Role.Recon or Role.AA).GroupBy(x => x.U.Id).Select(g => g.First()).ToList();
        while (seats > 0)
        {
            var fit = pool.Where(x => Men(x.U) <= seats).ToList(); if (fit.Count == 0) break;
            int most = fit.Max(x => Men(x.U)); var top = fit.Where(x => Men(x.U) == most).ToList(); var pick = top[rng.Next(top.Count)];
            extra.Add(pick); seats -= Men(pick.U);
        }
        return extra;
    }
    static void Buy(EcsEventBus bus, Bot b)
    {
        if (b.Sink != null || b.Cards.Count == 0) return;
        float money = bus.Gameplay.GetMoney.Invoke(b.Uid);
        // SEAD (Lateralus 19 Dec, dev.17: "AI was buying a lot of SEAD at the start of the match"): at most one SEAD plane per bot in the first 3 min
        // after deployment, and SEAD loadouts that also carry air-to-air missiles first (cheapest of those)
        // Lateralus 20 Dec (dev.22): "Bots should really favor SEAD loadouts with 4-6 SEAD missiles, and long range air-to-air missiles over
        // short range": only the loadouts with 4 or more SEAD missiles are bought (a deck with none: its biggest SEAD loadouts), and of those
        // the ones that also carry long-range air-to-air missiles
        bool seadCapped = b.BattleAt >= 0f && Time.unscaledTime - b.BattleAt < 180f && b.SeadBought >= 1;
        var seadCards = b.Cards.Where(c => c.Sead).ToList();
        if (seadCards.Count > 0) { int most = Math.Min(4, seadCards.Max(c => c.SeadCount)); seadCards = seadCards.Where(c => c.SeadCount >= most).ToList(); }
        if (seadCards.Any(c => c.AirMix)) seadCards = seadCards.Where(c => c.AirMix).ToList();
        var sead = seadCapped ? null : seadCards.OrderBy(c => c.Cost).FirstOrDefault();
        if (seadCapped && b.Next != null && b.Next.Sead) b.Next = null;
        // a strike plane always goes out with SEAD cover (Lateralus 19 Dec: "only ever buy bombers when they also have enough points to buy SEAD
        // planes to cover it at the same time"): bought only when the money covers it and the cheapest SEAD plane, and that SEAD plane is the
        // next buy. A deck with no SEAD plane buys no strike planes.
        if (b.Next != null && b.Next.Strike && sead == null) b.Next = null;
        // Lateralus 21 Dec 2026 (thread Lateralus4): in the first 5 min of the battle (and the deployment before it) no artillery but at most one
        // mortar ("they should not buy artillery for the first 5 minutes (mortars are ok, but not more than 1 per bot)"), and no strike planes
        // ("Su-27SM with 6x KAB-500 and 4x R-73 ... there is nothing to bomb that early"); later a strike plane only once the bot sees an
        // enemy group to bomb
        bool early = Early(b);
        bool ArtyOk(Card c) => c.R != Role.Arty || !early || (IsMortar(c) && b.MortarsEarly == 0);
        bool StrikeOk(Card c) => !c.Strike || (!early && Groups(b).Count > 0);
        if (b.Next != null && (!ArtyOk(b.Next) || !StrikeOk(b.Next))) b.Next = null;
        if (b.SawEnemyArty && !b.Units.ContainsValue(Role.Air) && sead != null)
        {
            var cb = b.Cards.Where(c => c.Strike && c.Cost + sead.Cost <= money).OrderBy(c => c.Cost).FirstOrDefault();
            if (cb != null) { Log($"bot {b.Uid}: enemy artillery seen, buying a strike plane ({cb.U.Name}) for counter-battery, SEAD {sead.U.Name} next"); Spawn(bus, b, cb); b.Next = sead; return; }
        }
        // supply for the rear (Lateralus 19 Dec: "bots never seem to buy supply for their anti-air and artillery in the backline", "a single LR
        // SAM unit can eat up thousands of kg of supply on its own", "It should buy enough supply to cover multiple refills of the unit it is
        // re-arming"): by stock. RearNeed = 3 full loads of every artillery / AA vehicle under 80 % ammo, never less than 3 full loads of the
        // biggest one nor 2,500 kg (kg of supply, from the game's ammo cost; SupplyRun), OnHand = the supply on its cargo trucks. A truck is bought when
        // RearNeed is more than OnHand: the cheapest truck whose cargo covers the gap, else the biggest. At most one every 45 s, before the mix.
        // Lateralus 19 Dec: "bots should pro-actively buy supply and drop closed behind the front line, so they have somewhere to repair units":
        // the depot stock is kept once the bot has 6 combat units, with or without artillery / AA.
        if (b.Next == null)
        {
            int rear = b.Units.Count(kv => kv.Value == Role.AA && !b.Infantry.Contains(kv.Key)), trucks = b.Units.Count(kv => kv.Value == Role.Supply);
            int fighting = b.Units.Count(kv => kv.Value is not (Role.Supply or Role.Transport or Role.Other));
            var cargo = b.Cards.Where(c => c.R == Role.Supply).ToList(); float gap = b.RearNeed - b.OnHand;
            if (cargo.Count > 0 && (rear > 0 || fighting >= 6) && gap > 0f && Time.unscaledTime - b.LastSupplyBuy > 45f)
            {
                // Lateralus 21 Dec 2026: at most 3,000 kg of supply per bot in the first 5 min ("put a cap on the amount of supply they buy in the
                // first 5 minutes, at most 3000 per bot"): only trucks whose cargo still fits under the cap
                if (early) cargo = cargo.Where(c => b.SupplyKgEarly + AiFacts.Lift(c.U.Id) <= EarlySupplyKg).ToList();
                var pick = cargo.Count == 0 ? null : cargo.Where(c => AiFacts.Lift(c.U.Id) >= gap).OrderBy(c => c.Cost).FirstOrDefault() ?? cargo.OrderByDescending(c => AiFacts.Lift(c.U.Id)).First();
                if (pick != null) { b.Next = pick; b.LastSupplyBuy = Time.unscaledTime; }
                if (pick != null && supplyLogs++ < 12) Log($"bot {b.Uid}: buying supply {pick.U.Name} ({AiFacts.Lift(pick.U.Id):0} kg): stock wanted {b.RearNeed:0} kg (3 loads), {b.OnHand:0} kg on {trucks} truck(s)");
            }
        }
        // LR SAMs (Lateralus 21 Dec 2026: "they don't seem to buy enough LR SAM anti-air"; "when they do buy LR SAM anti-air, they should defend
        // it from SEAD with intercept-capable SPAAGs"): from 4 min after the deployment a bot keeps one LR SAM, one more every 10 min (at most 3),
        // bought before the role mix; each LR SAM gets one intercept-capable SPAAG as escort, bought right after it (Spawn) and parked with it
        if (b.Next == null && b.BattleAt >= 0f)
        {
            float age = Time.unscaledTime - b.BattleAt; int want = age < 240f ? 0 : Math.Min(3, 1 + (int)((age - 240f) / 600f));
            var lr = b.Cards.Where(IsLr).ToList(); var sp = b.Cards.Where(IsSpaag).ToList();
            if (lr.Count > 0 && b.LrSam.Count < want) { var g = lr.GroupBy(c => c.U.Id).ToList(); var gl = g[rng.Next(g.Count)].ToList(); b.Next = gl[rng.Next(gl.Count)]; if (lrLogs++ < 8) Log($"bot {b.Uid}: LR SAM wanted ({b.LrSam.Count} of {want}): {b.Next.U.Name} next"); }
            else if (sp.Count > 0 && b.Spaag.Count < b.LrSam.Count) { b.Next = sp[rng.Next(sp.Count)]; if (lrLogs++ < 8) Log($"bot {b.Uid}: LR SAM escort wanted ({b.Spaag.Count} SPAAG for {b.LrSam.Count} LR SAM): {b.Next.U.Name} next"); }
        }
        if (b.Next == null || !b.Cards.Contains(b.Next))
        {
            var have = new Dictionary<Role, float>(); float total = 1;
            foreach (var kv in b.Units) { float v = b.Value.GetValueOrDefault(kv.Key, 50f); have[kv.Value] = have.GetValueOrDefault(kv.Value) + v; total += v; }
            // only roles with a card the bot may buy now (the early rules above must not stop all buying while artillery is the largest gap)
            bool Usable(Card c) => (!c.Strike || sead != null) && (!c.Sead || !seadCapped) && ArtyOk(c) && StrikeOk(c);
            var role = Mix.Keys.Where(r => b.Cards.Any(c => c.R == r && Usable(c))).OrderByDescending(r => Mix[r] - have.GetValueOrDefault(r) / total).FirstOrDefault();
            var options = b.Cards.Where(c => c.R == role && Usable(c)).ToList(); if (options.Count == 0) return;
            // planes: a SEAD plane first while the bot has more strike planes than SEAD planes (Lateralus 19 Dec: "I want them to buy SEAD");
            // then air cover while it has under one cover plane per two strike planes; else a strike loadout, anti-armour when at least half of
            // the enemy groups it sees hold armour, area otherwise (either one if the deck has only that)
            if (role != Role.Air && options.Any(c => c.Items != null))
            {   // phases 2-3: helicopters keep one anti-helicopter loadout per three; AA flies air cover, artillery area; the rest anti-armour when
                // at least half of the enemy groups it sees hold armour, area otherwise; a unit with no matching loadout keeps its best card
                var g = Groups(b); string want = g.Count > 0 && g.Count(x => x.armour) * 2 >= g.Count ? "anti-armour" : "area";
                if (role == Role.Heli && b.CoverHelis.Count * 3 < b.Units.Count(kv => kv.Value == Role.Heli) && options.Any(c => c.Cover)) want = "air cover";
                if (role == Role.AA) want = "air cover"; if (role == Role.Arty) want = "area";
                var pref = options.Where(c => c.Profile == want || c.Profile == "protected" || c.Items == null).ToList(); if (pref.Count > 0) options = pref;
            }
            if (role == Role.Air)
            {
                if (sead != null && b.StrikePlanes.Count >= b.SeadPlanes.Count && b.StrikePlanes.Count > 0) options = seadCards;
                else if (b.CoverPlanes.Count * 2 < b.StrikePlanes.Count && b.Cards.Any(c => c.Cover)) options = b.Cards.Where(c => c.Cover).ToList();
                else
                {
                    var g = Groups(b); string want = g.Count > 0 && g.Count(x => x.armour) * 2 >= g.Count ? "anti-armour" : "area";
                    var strike = options.Where(c => c.Profile == want).ToList(); if (strike.Count == 0) strike = options.Where(c => c.Strike).ToList();
                    if (strike.Count > 0) options = strike;
                }
            }
            // a unit first, then one of its loadouts, so a unit with many loadout cards is not picked more often
            var units = options.GroupBy(c => c.U.Id).ToList(); var unitCards = units[rng.Next(units.Count)].ToList();
            b.Next = unitCards[rng.Next(unitCards.Count)];
        }
        // full transports (Lateralus 19 Dec, dev.17: "AI will buy transports with a lot of seats but not fill them up. AI should wait for enough
        // points to fill up transports with multiple units if there are enough spare seats left for a unit that is available to them"): the
        // spare seats of a squad's transport are filled with more squads of the deck, largest that fits first (random on a tie), and the bot
        // saves up for the whole load
        if (b.Next.T != null && b.NextExtraFor != b.Next) { b.NextExtraFor = b.Next; b.NextExtra = FillSeats(b, b.Next); }
        if (b.Next.T == null) { b.NextExtra = null; b.NextExtraFor = null; }
        int extraCost = b.NextExtra?.Sum(SquadPrice) ?? 0;
        if (b.Next.Cost + extraCost + (b.Next.Strike && sead != null ? sead.Cost : 0) > money) return;   // saving up (a strike plane: for its SEAD cover too)
        var card = b.Next; var extras = b.NextExtra; b.Next = null; b.NextExtra = null; b.NextExtraFor = null; Spawn(bus, b, card, extras);
        if (extras != null && extras.Count > 0 && fillLogs++ < 10) Log($"bot {b.Uid}: {card.T.Name} carries {card.U.Name} + {string.Join(" + ", extras.Select(e => e.U.Name))} ({Men(card.U) + extras.Sum(e => Men(e.U))}/{card.T.InfantrySlots} seats), {card.Cost + extraCost}");
        // plane loadouts have their own log budget (dev.22: the shared 12 lines were used up by ground units before the first plane)
        if (card.Items != null && (card.R == Role.Air ? planeLoadoutLogs++ < 40 : loadoutLogs++ < 12)) Log($"bot {b.Uid}: {card.U.Name} {card.Profile} loadout: {card.Loadout}, {card.Cost}{(card.Sead ? $" ({card.SeadCount} SEAD missiles)" : "")}");
        if (card.Strike && sead != null) { b.Next = sead; if (seadLogs++ < 6) Log($"bot {b.Uid}: strike plane {card.U.Name} bought, SEAD cover {sead.U.Name} next"); }
    }
    static void Spawn(EcsEventBus bus, Bot b, Card card, List<Card> extras = null)
    {
        if (card.Sead) b.SeadBought++;
        if (IsMortar(card) && Early(b)) b.MortarsEarly++;
        if (card.R == Role.Supply && Early(b)) b.SupplyKgEarly += AiFacts.Lift(card.U.Id);
        var unit = Make(card.U.Id, card.U.CategoryType);
        if (card.Items != null) foreach (var (mod, opt) in card.Items) unit.Items.Add(new ModDataItem { ModID = mod, OptionID = opt });
        // dev.22 test (Lateralus 20 Dec: "bots are still never unloading supplies"): every bot cargo truck spawned EMPTY. The script spawn
        // takes a unit's supply load from UnitModData.Cargo.Supply (ScenarioSpawnService.SpawnMultipleUnits, 27387233 RVA 0x3936DD: new
        // CargoData(cargo.Supply) -> SpawnData.SupplyWeight), and Make() left it 0. In the dev.22 log the trucks' cargo read 0 kg from the
        // first second ("ordered to drop 0 kg"), and no supply pool of a bot truck ever appeared. The truck now gets its full load.
        if (card.R == Role.Supply) unit.Cargo.Supply = Mathf.RoundToInt(AiFacts.Lift(card.U.Id, card.Items?.Select(i => i.opt)));
        if (card.T != null)
        {
            var t = Make(card.T.Id, card.T.CategoryType); t.Cargo.Slots.Add(unit);
            if (extras != null) foreach (var e in extras)
                { var eu = Make(e.U.Id, e.U.CategoryType); if (e.Items != null) foreach (var (mod, opt) in e.Items) eu.Items.Add(new ModDataItem { ModID = mod, OptionID = opt }); t.Cargo.Slots.Add(eu); }
            unit = t;
        }
        var list = new Il2CppSystem.Collections.Generic.List<UnitModData>(); list.Add(unit);
        b.Sink = new NodeSpawnMultiUnits(); b.Sink.Units = new Il2CppBrokenArrow.ScriptEngine.Editor.Properties.UnitObject(0); b.Sink.Assign = false; b.PendingRole = card.R; b.PendingCost = card.Cost + (extras?.Sum(SquadPrice) ?? 0); b.PendingInfantry = card.U.Type == UnitType.Infantry; b.PendingCarried = card.T != null; b.PendingStaticRadar = card.StaticRadar; b.PendingSead = card.Sead; b.PendingStrike = card.Strike; b.PendingGun = card.R == Role.Air && AiFacts.StrongGun(card.U.Id); b.PendingCover = card.Cover; b.PendingSwap = card.Swap; { int rid = card.Swap > 0 ? card.Swap : card.U.Id; b.PendingRange = card.R == Role.AA ? AiFacts.HighRange(rid) : card.R == Role.Arty ? AiFacts.GroundRange(rid) : 0f; } b.PendingCargoT = card.T != null && card.T.Role == UnitRole.CargoTruck; b.PendingCardName = card.U.Name; b.PendingGround = card.Items != null ? card.Ground : (bool?)null; b.PendingAir = card.Items != null && card.R == Role.Air ? card.AirMix : (bool?)null; b.PendingLr = IsLr(card); b.PendingSpaag = IsSpaag(card); b.PendingMortar = IsMortar(card);
        b.SpawnPoint = PickSpawn(b, card.R);
        var data = new SpawnMultipleUnitsData { UnitsToSpawn = list, OwnerPlayerUID = b.Uid, SpawnPointUID = b.SpawnPoint, UnitGroup = "FACMD" + b.Uid, CargoUnitGroup = "FACMDC" + b.Uid, IsPartOfDeck = false, Spawned = Sink(b.Sink) };
        bus.Gameplay.SpawnMultiUnits.Invoke(data);
        bus.Gameplay.SetMoney.Invoke(b.Uid, Math.Max(0f, bus.Gameplay.GetMoney.Invoke(b.Uid) - b.PendingCost));   // the whole load, extra squads included   // dev.9: AddMoney(-cost) played the refund sound
        b.Buys++; b.Spent += b.PendingCost; EconomyAudit.Spend(b.P, b.PendingCost); b.SpentBy[card.R.ToString()] = b.SpentBy.GetValueOrDefault(card.R.ToString()) + b.PendingCost;
        if (b.Buys <= 5) Log($"bot {b.Uid} bought {card.U.Name} ({card.R}, {card.Cost}){(card.T != null ? " in " + card.T.Name : "")} at spawn point {b.SpawnPoint}");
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
        var groups = Groups(b);
        // zone score: value (capture weight from the map), not ours, near our spawn first; a zone of ours with enemies near it is defended
        float Score(ObjectiveZoneScript z)
        {
            bool ours = z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid;
            float d = Vector3.Distance(z.transform.position, b.Spawn) / 1000f;
            float threat = groups.Where(g => Vector3.Distance(g.at, z.transform.position) < 900f).Sum(g => g.cost) / 300f;   // by value (vanilla group cost), not count
            // FA zone points (Lateralus 17 Dec: value the higher point zones "a little more" but don't ignore the lower ones; the high ones are
            // usually deeper in enemy lines and harder to take): the value below, against -1.2 per km from our spawn and -1 per 300 points of
            // enemy groups near the zone.
            // log scale, so 1-point zones (on some maps) are worth less (first version: 1 -> 0, 2 -> +1.5, 3 -> +2.4,
            // 4 -> +3, 8 -> +4.5) (Lateralus 17 Dec: "some maps will have 1 point zones, account for this")
            // dev.21 test (Lateralus: "bots still value the deeper +8 zones too much, they will drive right past a +4 zone to get to the +8
            // zone"): the value weight is halved (8 -> +2.25, 4 -> +1.5, 2 -> +0.75), and a zone that lies behind another zone not held by the
            // bot's team, on roughly the same line from the spawn (within 35 degrees and closer to the spawn), loses 3: take the near one first
            // dev.22 (Lateralus: "a +1 should not be worth 0"): log2(points + 1), so 1 -> +0.75, 2 -> +1.19, 3 -> +1.5, 4 -> +1.74,
            // 6 -> +2.11, 8 -> +2.38; a 0-point zone stays 0
            float value = 0.75f * Mathf.Log(Math.Max(0, ZoneValue(z)) + 1, 2f);
            if (!ours)
            {
                var dz = z.transform.position - b.Spawn; dz.y = 0f;
                foreach (var y in zones)
                {
                    if (y == null || y == z || y.Data == null || (y.CapturedBy != null && y.CapturedBy.UID == b.TeamUid)) continue;
                    var dy = y.transform.position - b.Spawn; dy.y = 0f;
                    if (dy.magnitude + 200f < dz.magnitude && Vector3.Angle(dy, dz) < 35f) { value -= 3f; break; }
                }
            }
            return ours ? (threat > 0 ? 6f - d * 0.5f + value : -10f) : 10f - d * 1.2f + value - threat + (z.CapturedBy == null ? 1f : 0f);
        }
        var ranked = zones.Where(z => z.Data != null).OrderByDescending(Score).ToList();
        if (ranked.Count == 0) return;
        float now = Time.unscaledTime;
        // The bot picks areas, not spawns (Lateralus 17 Dec: "Bots should not really choose spawns, but choose areas of the map to attack/defend,
        // and thus naturally spawn from the closest spawn point just like players"). Its areas are its 3 best zones (bot n of a team starts n
        // zones down, so the team spreads), weighted 3/2/1. A force keeps its area while it stays one of the three; otherwise, and for new
        // units, the area with the fewest forces for its weight. New units spawn at the team spawn nearest their area (PickSpawn).
        // dev.16 test (Lateralus 19 Dec: "bots seem to put a lot of units on high value backline zones, like the +8 zones on daugavpils, even
        // when the zones are not threatened"): the team offset below wrapped round the whole ranking, so a bot could get its own quiet rear
        // zones (score -10) as areas. Areas now come only from zones worth going to: not ours, or ours with enemies near (score > 0).
        var worth = ranked.Where(z => Score(z) > 0f).ToList(); if (worth.Count == 0) worth = ranked;
        // Rear zones (Lateralus 21 Dec 2026: "at the start of the game, they shouldn't unload infantry at the rear zones... they should try to
        // contest the zones in the middle of the map and just have one unit stop at the rear zones to cap them on the way"): a zone nobody holds,
        // under 35 % of the way from the bot's spawn to the enemy spawn, with no enemy group within 900 and the enemy not in it, is not an area
        // while a zone further forward is worth going to; one unit of the team caps it instead (Cappers).
        var rear = ranked.Where(z => RearZone(b, z, groups)).ToList();
        var forward = worth.Where(z => !rear.Contains(z)).ToList(); if (forward.Count > 0) worth = forward;
        b.Targets.Clear();
        for (int i = 0; i < Math.Min(3, worth.Count); i++) { var z = worth[(i + b.Index) % worth.Count]; b.Targets.Add((z.Data.UID, z.transform.position, 3 - i)); }
        b.Goal = b.Targets[0].pos;
        var line = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).ToList();
        ReadState(); Unloads(bus, b, now); KeepRadars(bus, b);
        Cappers(bus, b, zones, rear, line, now);
        foreach (var tf in line)
        {
            // riders still in a vehicle, and the vehicles carrying them (empty when the unit state is off: then all infantry counts as on foot)
            var riding = tf.Units.Where(u => b.Infantry.Contains(u) && Aboard(u)).ToList();
            var carriers = riding.Select(u => aboard[u]).Where(c => c != 0 && b.Units.ContainsKey(c)).Distinct().ToList();
            var free = tf.Units.Where(u => !riding.Contains(u) && !carriers.Contains(u)).ToList();
            int area = b.Targets.Any(t => t.uid == tf.Zone) ? tf.Zone : NeediestArea(b, line);
            var target = ranked.First(z => z.Data.UID == area);
            bool owned = target.CapturedBy != null && target.CapturedBy.UID == b.TeamUid;
            if (tf.Kind == Role.AT && now - tf.OrderedAt >= 30f)
            {   // anti-tank goes at the nearest armour group within 1.5 km of its zone, attack-move (vanilla moveComplex: 500 m)
                var tanks = groups.Where(g => g.armour && Vector3.Distance(g.at, target.transform.position) < 1500f).OrderBy(g => Vector3.Distance(g.at, target.transform.position)).ToList();
                if (tanks.Count > 0)
                {
                    tf.Zone = -1; tf.OrderedAt = now;
                    // Lateralus 21 Dec 2026 ("trying to attack move over large amounts of open ground into enemy tanks/vehicles"): squads on foot
                    // go to the best cover at about 80 % of their anti-tank range from the armour (150 to 600), on their own side, and fire from
                    // there; only vehicles attack-move
                    var atFeet = free.Where(u => b.Infantry.Contains(u) && !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u)).ToList(); var atRest = free.Where(u => !b.Infantry.Contains(u)).ToList();
                    foreach (var u in atFeet) AtCover(bus, b, u, tanks[0].at);
                    if (atRest.Count > 0)
                        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = tanks[0].at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                            TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 80f, LimitSpeed = false, UnitList = Ints(atRest), AggressiveRadius = new AggressiveRadiusData(500, 500, 0), NodeID = -9102 });
                    Ride(bus, b, carriers, tanks[0].at, AtDropRange);   // anti-tank riders get out ~650 m from the armour
                    if (b.Orders++ < 8) Log($"bot {b.Uid}: {tf.Units.Count} anti-tank -> armour group worth {tanks[0].cost}");
                    continue;
                }
            }
            bool gotOut = tf.Riding > 0 && riding.Count < tf.Riding; tf.Riding = riding.Count;
            if (tf.Zone == target.Data.UID && now - tf.OrderedAt < 90f && !gotOut) continue;   // riders just got out: their capture order now
            tf.Zone = target.Data.UID; tf.OrderedAt = now;
            // dev.11 test: "Bots never seem to want to unload their infantry from their transports". dev.16 test: still not (see Ride above).
            // Everything not riding (vehicles, empty transports, infantry on foot) gets the capture order (vanilla captureObj: 600 m); loaded
            // transports drive to a point in the zone and unload within 450 m of it.
            // infantry on foot moves through cover (CoverRoute); vehicles and empty transports get the capture order
            var feet = free.Where(u => b.Infantry.Contains(u) && !b.Retreating.ContainsKey(u) && !b.Pickup.ContainsKey(u)).ToList(); var rest = free.Where(u => !b.Infantry.Contains(u)).ToList();
            // re-board (vanilla LoadInTransport): squads on foot more than 1,500 from the new zone whose own transport (the one they were bought
            // with) is alive, empty and within 800 of them ride it there; the rest walk through cover
            var reboard = new Dictionary<int, List<int>>(); var threats = Threats(b);
            foreach (var u in feet.ToList())
            {
                if (!b.HomeT.TryGetValue(u, out int ht) || !b.Units.ContainsKey(ht) || b.DropAt.ContainsKey(ht) || b.Retreating.ContainsKey(ht) || aboard.ContainsValue(ht) || b.Pickup.Values.Any(v => v.t == ht)) continue;
                Vector3 pu, pt; try { pu = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); pt = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { ht }), true); } catch { continue; }
                // dev.20 test ("the bots now seem to be way too biased to getting infantry back in transports, even in combat situations"):
                // only out of contact (no threat within 1,200 of the squad, no enemy weapon aiming at it) and for zones more than 1,500 away
                if (pu == Vector3.zero || pt == Vector3.zero || Vector3.Distance(pu, pt) > 800f || Vector3.Distance(pu, target.transform.position) <= 1500f) continue;
                if (aimedAt.ContainsKey(u) || aimedAt.ContainsKey(ht) || threats.Any(g => Vector3.Distance(g, pu) < 1200f)) continue;
                if (!reboard.TryGetValue(ht, out var l)) reboard[ht] = l = new List<int>(); l.Add(u); feet.Remove(u);
            }
            foreach (var kv in reboard)
            {
                rest.Remove(kv.Key); if (!tf.Units.Contains(kv.Key)) tf.Units.Add(kv.Key);
                bool ez = target.CapturedBy != null && target.CapturedBy.UID != b.TeamUid;
                Ride(bus, b, new List<int> { kv.Key }, target.transform.position + new Vector3(rng.Next(-60, 60), 0, rng.Next(-60, 60)), ez ? AtDropRange : DropRange, kv.Value);
                foreach (var u in kv.Value) b.Cover.Remove(u);
                S(b, "reboard"); if (reboardLogs++ < 10) Log($"bot {b.Uid}: {kv.Value.Count} squad(s) re-board transport {kv.Key} for zone {target.Data.HUDText}");
            }
            if (rest.Count > 0)
                bus.Commands.CaptureObjective.Invoke(new CaptureZoneData { ObjectiveZoneUID = tf.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                    UnitList = Ints(rest), AggressiveRadius = new AggressiveRadiusData(600, 600, 0) });
            foreach (var u in feet) CoverRoute(bus, b, u, tf.Zone, target.transform.position, now);
            bool enemyZone = target.CapturedBy != null && target.CapturedBy.UID != b.TeamUid;   // held by the enemy: get out earlier (dev.17: riders died aboard)
            Ride(bus, b, carriers, target.transform.position + new Vector3(rng.Next(-60, 60), 0, rng.Next(-60, 60)), enemyZone ? AtDropRange : DropRange, riding);
            if (b.Orders++ < 6) Log($"bot {b.Uid}: {tf.Units.Count} units -> zone {target.Data.HUDText} ({(owned ? "defend" : "take")})");
        }
        var front = line.Count > 0 ? zones.FirstOrDefault(z => z.Data != null && z.Data.UID == line[0].Zone) : null;
        if (front == null) return;
        CounterBattery(bus, b, now);
        var defend = DefendSpot(b, zones, front.transform.position, out string defendWhy);
        if (defendWhy != b.DefendWhy) { b.DefendWhy = defendWhy; if (defendLogs++ < 12) Log($"bot {b.Uid}: aircraft defend {defendWhy}"); }
        Air(bus, b, defend, now);
        AirAssault(bus, b, zones, front.transform.position, now);
        // Supply depot (Lateralus 19 Dec: "It should park LR-SAM on top of supply caches", "it should just drop the supply somewhere for the
        // artillery/anti-air and then be sold", then "bots should pro-actively buy supply and drop closed behind the front line, so they have
        // somewhere to repair units. Ideally they should drop it in forest cover or behind buildings"): one depot 500 (1 km on the card, which
        // shows world distances doubled) behind the front line (FrontLine), toward the spawn, at least 500 from every detected enemy group, put in
        // the nearest forest within 150, else 20 on the spawn side of the nearest building. It moves when that point shifts by more than 500 or an
        // enemy group comes within 400 of it. Trucks drop their supply there, damaged units go there to repair (Retreats). Artillery and AA do
        // not park on it (Support below).
        // dev.19 test (Lateralus: "I see supply driving right into the enemy"): the depot was 500 behind the zone the oldest ground group was
        // sent to, often an enemy-held zone; at 19:47 bots 3 and 4 both put theirs behind Foxtrot with no zone held.
        var fp = FrontLine(b, zones, front.transform.position, out float frontShare); var toSpawn = b.Spawn - fp; toSpawn.y = 0f;
        // dev.20 test ("it still doesn't seem to have proper awareness of when the enemy has broken through"): threats include every zone
        // the enemy is in or capturing (Threats); the depot keeps 1,000 (2 km on the card) from them and moves when one comes within 800
        var enemyAt = Threats(b);
        var depotWant = fp + toSpawn.normalized * Math.Min(500f, toSpawn.magnitude * 0.5f);
        for (int k = 0; k < 10 && enemyAt.Any(g => Vector3.Distance(g, depotWant) < 1000f); k++) depotWant += toSpawn.normalized * Math.Min(250f, Vector3.Distance(depotWant, b.Spawn) * 0.5f);
        bool threatened = b.DepotSet && enemyAt.Any(g => Vector3.Distance(g, b.Depot) < 800f);
        // Offline test 20 Dec: the depots still moved 3-10 times in 6 min (bot 3 jumped 1,000 sideways and back as its front zone changed),
        // which cut drops short and left full caches behind. A depot that holds supply, or that a truck is unloading at, stays until the
        // wanted point is more than 1,500 away (3 km on the card) or an enemy comes within 800.
        // (test 4, plain 3v3 map: still 6-11 moves in 9 min while trucks were on the way, so a loaded truck on the road also holds it)
        bool inUse = b.DepotSet && ((CachesKnown && CacheKg(b.Depot, 300f, out _) >= 100f) || b.Forces.Any(f => f.Kind == Role.Supply && f.Units.Any(u => b.DroppedAt.ContainsKey(u) || cargoKg.GetValueOrDefault(u) >= MinCargo)));
        if (!b.DepotSet || threatened || Vector3.Distance(depotWant, b.DepotAim) > (inUse ? 1500f : 800f))   // dev.21 reports: re-placed 8-18 times in 11 min at 500; trucks never arrived
        {
            b.DepotAim = depotWant; b.Depot = DepotSpot(depotWant, b.Spawn, out string where); b.DepotSet = true; b.DepotKg = 0f;
            S(b, threatened ? "depot_moved_threat" : "depot_set"); if (supplyLogs++ < 16) Log($"bot {b.Uid}: supply depot at {b.Depot:F0} ({where}), {Vector3.Distance(b.Depot, fp):0} behind the front line ({frontShare:P0} of the way to the enemy spawn){(threatened ? "; moved: enemy near the old one" : "")}");
        }
        SupplyRun(bus, b, b.Depot, now);
        Pickups(bus, b, zones, now);
        Retreats(bus, b, now, zones);
        // Artillery and AA parks (Lateralus 19 Dec: "They should not park on supply dumps that are close to the front. The distance from the
        // front they should favor should be their base range against high altitude, with some wiggle room. They should also try to sit at
        // least 300m away from tall buildings so their LoS isn't blocked"): each AA group parks 75-90 % of its longest range against
        // high-altitude aircraft behind the front task force's zone, toward the spawn (default loadouts, table units, which the card shows doubled), never past the spawn, 0-200 sideways; then on the nearest spot within 300 that has no
        // building 8+ tall within 150 (the card's 300 m). A static radar is switched off before each move and back on when it arrives.
        Artillery(bus, b, now, fp);
        foreach (var tf in b.Forces.Where(f => f.Support && f.Kind is not (Role.Supply or Role.Arty)))
        {
            float range = 0f; foreach (var u in tf.Units) range = Math.Max(range, b.Range.GetValueOrDefault(u));
            if (range <= 0f) range = 1500f;   // unknown: 3 km on the card
            if (tf.Wiggle == 0f) { tf.Wiggle = 0.75f + (float)rng.NextDouble() * 0.15f; tf.Side = rng.Next(-200, 200); }
            var dir = toSpawn.normalized; var side = new Vector3(-dir.z, 0f, dir.x);
            var want = fp + dir * Math.Min(range * tf.Wiggle, toSpawn.magnitude) + side * tf.Side;
            // LR SAM escort (Lateralus 21 Dec 2026: "defend it from SEAD with intercept-capable SPAAGs"): an intercept-capable SPAAG group takes
            // an LR SAM group that has no escort yet and parks 60 from it, between it and the front, so it can shoot down anti-radar missiles
            if (tf.Kind == Role.AA && tf.Units.Any(b.Spaag.Contains) && !tf.Units.Any(b.LrSam.Contains))
            {
                if (tf.EscortOf == null || !b.Forces.Contains(tf.EscortOf) || tf.EscortOf.Units.Count == 0)
                {
                    tf.EscortOf = b.Forces.FirstOrDefault(f => f.Kind == Role.AA && f.Units.Any(b.LrSam.Contains) && !b.Forces.Any(o => o != tf && o.EscortOf == f));
                    if (tf.EscortOf != null && escortLogs++ < 12) Log($"bot {b.Uid}: SPAAG group ({string.Join(",", tf.Units)}) escorts LR SAM group ({string.Join(",", tf.EscortOf.Units)}) against SEAD");
                }
                if (tf.EscortOf != null && tf.EscortOf.OrderedAt > 0) want = tf.EscortOf.Aim - dir * 60f + side * 30f;
            }
            // move only when the spot has shifted by more than 400 (dev.11: "Some units can't have their radar on when they're moving")
            if (now - tf.OrderedAt < 60f || (tf.OrderedAt > 0 && Vector3.Distance(tf.Aim, want) < 400f))
            {   // fallback if the move-finished event never comes: static radars on 120 s after the move order
                if (!tf.Home && tf.OrderedAt > 0 && now - tf.OrderedAt > 120f)
                {
                    tf.Home = true; Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), true);
                }
                continue;
            }
            tf.Aim = want; tf.Spot = ClearOfTall(want, out int tries); tf.OrderedAt = now; tf.Home = false; tf.Stocked = false;   // Home: static radars switched on after this move
            if (parkLogs++ < 12) Log($"bot {b.Uid}: {tf.Kind} group ({tf.Units.Count}) parks {Vector3.Distance(fp, tf.Spot):0} behind the front line (range {range:0}, {tf.Wiggle:P0}){(tries < 0 ? ", no spot clear of tall buildings" : tries > 0 ? ", moved clear of tall buildings" : "")}");
            Radar(bus, b, tf.Units.Where(u => b.StaticRadar.Contains(u)).ToList(), false);
            var mv = new MoveComplexData { TargetVector = tf.Spot + new Vector3(rng.Next(-40, 40), 0, rng.Next(-40, 40)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9100 };
            bus.Commands.MoveComplex.Invoke(mv);
        }
    }
    static int parkLogs, escortLogs;
    // The front line (Lateralus 19 Dec: "Can you tell me how the 'frontline' is being defined by the game?" The game has none: no front-line
    // type, field or system exists in its code; zones only have an owner). The commander's own: on the line from the bot's spawn to the enemy
    // spawn, as far forward as the furthest zone its team holds (25 % of the way while it holds none), but never closer than 300 to the
    // nearest detected enemy group; kept between 10 % and 60 % of the way. Sideways it follows the zone of the bot's front task force.
    static Vector3 FrontLine(Bot b, ObjectiveZoneScript[] zones, Vector3 sideRef, out float share)
    {
        share = 0f; var axis = b.EnemySpawn - b.Spawn; axis.y = 0f; float len = axis.magnitude;
        if (len < 100f) return sideRef;
        var dir = axis / len; var side = new Vector3(-dir.z, 0f, dir.x);
        float T(Vector3 v) => Vector3.Dot(v - b.Spawn, dir);
        float t = 0.25f * len; bool held = false;
        foreach (var z in zones) if (z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) { float zt = T(z.transform.position); t = held ? Math.Max(t, zt) : zt; held = true; }
        foreach (var g in Threats(b)) t = Math.Min(t, T(g) - 600f);
        t = Mathf.Clamp(t, 0.1f * len, 0.6f * len); share = t / len;
        float s = Vector3.Dot(sideRef - b.Spawn, side);
        var at = b.Spawn + dir * t + side * s; at.y = sideRef.y; return at;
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
                    if (a.InfiniteAmmo || a.AmmoCostPercents > 50) { b.ArtyDry.Remove(u); continue; }
                    float kg = CachesKnown && b.DepotSet ? CacheKg(b.Depot, 300f, out _) : 0f;
                    if (kg >= 300f)
                    {
                        tf.Units.Remove(u); b.ArtyDry.Remove(u); SendToDepot(bus, b, u, now, true);
                        S(b, "arty_rearm"); if (artyMoveLogs++ < 24) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo: re-arms at the depot ({kg:0} kg there)");
                        continue;
                    }
                    if (!b.ArtyDry.ContainsKey(u)) { b.ArtyDry[u] = now; if (artyMoveLogs++ < 24) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo, no supply at the depot: waits for a supply drop"); }
                    if (now - b.ArtyDry[u] < 240f) continue;
                    tf.Units.Remove(u); b.Units[u] = Role.Other; b.ArtyDry.Remove(u);
                    bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = Ints(new List<int> { u }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                    S(b, "arty_sold_no_supply"); if (artyMoveLogs++ < 24) Log($"bot {b.Uid}: artillery {u} at {a.AmmoCostPercents} % ammo and no supply at the depot for 4 min: back to base and sold");
                }
            }
            if (tf.Units.Count == 0 || now < tf.ArtyNext) continue;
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
            bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 200f, LimitSpeed = true, UnitList = Ints(tf.Units),
                AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9101 });
            tf.ArtyNext = now + (first ? 60f : 30f);   // the first move is a drive to the line; vanilla waits for it to finish
            if (artyMoveLogs++ < 24) Log($"bot {b.Uid}: artillery group ({tf.Units.Count}) -> lane point {share:P0} of the way to the enemy spawn, {off:0} {(off < 0 ? "left" : "right")}, at least {back:0} behind the front line ({frontShare:P0}), no engaging");
        }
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
        if (cachesKnown && b.DepotKg > 0f && stockKey != b.StockLogged && cacheLogs++ < 60 && (b.StockLogged = stockKey) != null) Log($"bot {b.Uid}: depot stock {atDepot:0} kg in {nCaches} cache(s) within 300 of the depot ({caches.Count} cache(s) on the map), {onTrucks:0} kg on {trucks.Count} truck(s); its trucks were ordered to drop {b.DepotKg:0} kg here");
        // an AA park whose units are under 80 % ammo and has had no drop since it moved gets the next drop; else the depot
        var rearTf = b.Forces.FirstOrDefault(f => f.Support && f.Kind == Role.AA && !f.Stocked && f.OrderedAt > 0 && f.Units.Any(u => missing.TryGetValue(u, out var m) && m.pct < 80));
        if (rearTf != null) behind = rearTf.Spot;
        b.RearNeed = need; b.OnHand = known ? onTrucks + (cachesKnown ? atDepot : b.DepotKg) : Math.Max(total, onTrucks);
        foreach (var t in trucks)
        {
            float kg = known ? cargoKg.GetValueOrDefault(t) : -1f;
            if (known && kg >= MinCargo) b.TruckLoaded.Add(t);
            // one line per truck: what it carries once the game has loaded it, or that it is empty 10 s after it joined
            var ctf = b.Forces.FirstOrDefault(f => f.Kind == Role.Supply && f.Units.Contains(t));
            if (known && ctf != null && (kg >= MinCargo || now - ctf.StageAt > 10f) && b.CargoLogged.Add(t))
            {
                if (kg < MinCargo) S(b, "truck_spawned_empty");
                if (supDropLogs++ < 40) Log($"bot {b.Uid}: cargo truck {t} carries {kg:0} kg of supply{(kg < MinCargo ? " (EMPTY: it has nothing to drop)" : "")}");
            }
            bool dropped = b.DroppedAt.TryGetValue(t, out float dropT);
            // empty: no supply left and no riders (seen loaded before, or dropped 45 s ago when the cargo cannot be read): back to base and sold
            if ((known && kg < MinCargo && (b.TruckLoaded.Contains(t) || dropped)) || (!known && dropped && now - dropT > 45f))
            {
                b.Units[t] = Role.Other; foreach (var f in b.Forces) f.Units.Remove(t);
                bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = Ints(new List<int> { t }), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                if (known && dropped && b.TruckLoaded.Contains(t)) S(b, "supply_drop_done");   // it held supply, a drop was ordered, now it is empty
                if (supDropLogs++ < 40) Log($"bot {b.Uid}: cargo truck {t} empty{(known && dropped && b.TruckLoaded.Contains(t) ? $" {now - dropT:0} s after its drop order" : "")} (no supply, no riders), back to base and sold");
                continue;
            }
            var tf = b.Forces.FirstOrDefault(f => f.Kind == Role.Supply && f.Units.Contains(t)); if (tf == null) continue;
            if (dropped)
            {   // still loaded 90 s after the drop order (60 until 20 Dec: slow trucks needed longer for the last 400): try again
                if (known && kg >= MinCargo && now - dropT > 90f) { b.DroppedAt.Remove(t); S(b, "supply_drop_retry"); if (supDropLogs++ < 40) Log($"bot {b.Uid}: cargo truck {t} still holds {kg:0} kg 90 s after its drop order; trying again"); }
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
                    b.TruckHold[t] = now; var back = tp + (b.Spawn - tp).normalized * 500f;
                    bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = back, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(new List<int> { t }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9113 });
                    S(b, "truck_held_threat"); if (supplyLogs++ < 24) Log($"bot {b.Uid}: truck {t}: enemy near its way to {(rearTf != null ? "the AA park" : "the depot")}; pulls back 500 and waits 30 s");
                    continue;
                }
            }
            if (d < 400f)
            {   // near the depot: the game's supply-only unload (DropSupply) drives the last stretch and drops the cargo there
                bool ok = DropSupply(t, behind, 40);
                if (!ok) bus.Commands.UnloadCommand.Invoke(new UnloadCommandData { UnitsList = Ints(new List<int> { t }), Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                b.DroppedAt[t] = now; if (kg > 0f) b.DepotKg += kg; if (rearTf != null) rearTf.Stocked = true; S(b, ok ? "supply_drop_ordered" : "supply_drop_fallback");
                if (supDropLogs++ < 40) Log($"bot {b.Uid}: cargo truck {t} {(ok ? "ordered to drop" : "unload ordered (fallback) for")} {(kg < 0 ? "its" : kg.ToString("0") + " kg of")} supply at {(rearTf != null ? "the " + rearTf.Kind + " park" : "the depot")}");
                continue;
            }
            if (now - tf.OrderedAt < 20f) continue;
            tf.OrderedAt = now;
            bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = behind, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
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
                S(b, "pickup_aboard"); if (pickupLogs++ < 12) Log($"bot {b.Uid}: pickup: squad {u} aboard transport {t}, on to its zone");
                continue;
            }
            if ((stage == 0 && now - at > 180f) || (stage == 1 && now - at > 90f))
            {
                b.Pickup.Remove(u); Back(t, u); if (b.Cover.TryGetValue(u, out var cv)) b.Cover[u] = (-1, cv.at);
                S(b, "pickup_gave_up"); if (pickupLogs++ < 12) Log($"bot {b.Uid}: pickup: squad {u} and transport {t} gave up ({(stage == 0 ? "did not meet in 180 s" : "not aboard 90 s after the load order")})");
                continue;
            }
            if (stage == 0)
            {
                var pu = Pos(u); var pt = Pos(t); if (pu == Vector3.zero || pt == Vector3.zero) continue;
                if (Vector3.Distance(pu, pt) < 300f)
                {
                    b.Pickup[u] = (t, now, 1, goal);
                    bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = goal, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 100f, LimitSpeed = false, UnitList = Ints(new List<int> { u, t }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9110 });
                    if (pickupLogs++ < 12) Log($"bot {b.Uid}: pickup: squad {u} and transport {t} met ({Vector3.Distance(pu, pt):0} apart): load order");
                }
                else if (!b.PickupFollow.TryGetValue(u, out float fl) || now - fl >= 20f)   // follow the squad as it walks, every 20 s
                {
                    b.PickupFollow[u] = now;
                    bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = pu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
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
            bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = pu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 50f, LimitSpeed = false, UnitList = Ints(new List<int> { best }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9111 });
            S(b, "pickup_started"); if (pickupLogs++ < 12) Log($"bot {b.Uid}: pickup: squad {u} ({men} men) {Vector3.Distance(pu, zone.transform.position):0} from zone {zone.Data.HUDText} -> transport {best}, {bestD:0} away");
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
    static void CoverRoute(EcsEventBus bus, Bot b, int u, int zone, Vector3 goal, float now)
    {
        if (Aboard(u) || (b.Cover.TryGetValue(u, out var cv) && cv.zone == zone)) return;   // already routed to this zone
        Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return; }
        if (p == Vector3.zero) return;
        var taken = new HashSet<long>(); foreach (var bb in bots) foreach (var c in bb.Cover.Values) taken.Add(Cell(c.at));
        var points = new List<Vector3>(); float dist = Vector3.Distance(p, goal); int n = Math.Max(0, (int)(dist / 150f) - 1);
        // dev.19 test (Lateralus: squads "ran around that area and seemed to get confused by the river"): the waypoints sit on the straight
        // line, so across a river each one was on a bank the squad had to walk round to. If the line crosses water, no waypoints: the
        // game's pathfinding takes the squad to the end point by its own route (bridges).
        bool wet = CrossesWater(p, goal); if (wet) n = 0;
        for (int i = 1; i <= n; i++) { var q = Vector3.Lerp(p, goal, i / (float)(n + 1)); points.Add(FindCover(q, 70f, taken, out var c1, out _, true) ? c1 : q); }
        bool tall = b.Units.TryGetValue(u, out var role) && role is Role.AT or Role.Recon;   // infantry ATGM / recon: tall buildings
        var end = FindCover(goal, 200f, taken, out var c2, out string kind, true, tall: tall) ? c2 : goal; points.Add(end);
        // into the building (Lateralus 19 Dec: "I don't think the AI is able to put infantry in buildings"): the vanilla Skirmish infantry move
        // ends with AtDestination UnloadAndEnterRandomBuildings; the game's move system then runs its enter-building stage
        // (MoveComplexSystem.EnterBuildingStage -> BuildingService.TryAddEnterBuildingCommand). A route that ends on a building cell asks for
        // UnloadAndEnterSingleBuilding on its last point, so the squad goes into the building it was sent to.
        bool intoBuilding = kind.Contains("building");
        // Lateralus 21 Dec 2026 ("they are always standing out in the open and trying to fight in the open"): on the way the squad only returns
        // fire and does not chase (aggressive radius 0; under fire Engaged sends it into cover); it engages freely (150) from its last point
        for (int i = 0; i < points.Count; i++)
            bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = points[i], PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = i == points.Count - 1 ? RulesOfEngagementEnum.Aggressive : RulesOfEngagementEnum.Retaliate, Queue = i > 0,
                UnitList = Ints(new List<int> { u }), AggressiveRadius = i == points.Count - 1 ? new AggressiveRadiusData(150, 150, 0) : new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = intoBuilding && i == points.Count - 1 ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        b.Cover[u] = (zone, end);
        if (coverLogs++ < 10) Log($"bot {b.Uid}: squad {u} -> zone through {points.Count} cover point(s){(wet ? " (water on the way: no waypoints)" : "")}, ends in {(kind == "" ? "the open" : kind)}");
        if (dist > 300f && !Groups(b).Any(g => Vector3.Distance(g.at, p) < 800f) && !(b.SprintAt.TryGetValue(u, out var st) && now - st < 40f))
        {
            b.SprintAt[u] = now;
            try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); if (abilityLogs++ < 10) Log($"bot {b.Uid}: squad {u} sprints ({dist:0} m to go, no enemy within 800 m)"); } catch (Exception e) { Err("sprint", e); }
        }
    }
    // an anti-tank squad on foot: the best cover at ~80 % of its anti-tank range from the armour, on its own side
    static void AtCover(EcsEventBus bus, Bot b, int u, Vector3 armour)
    {
        Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { return; }
        if (p == Vector3.zero) return;
        float range = unitIdOf.TryGetValue(u, out int id) ? AiFacts.GroundRange(id) : 0f; float stand = Mathf.Clamp(range * 0.8f, 150f, 600f);
        var away = p - armour; away.y = 0f; if (away.sqrMagnitude < 1f) away = b.Spawn - armour; away.y = 0f;
        var want = armour + away.normalized * Math.Min(stand, away.magnitude);
        bool tall = b.Units.TryGetValue(u, out var role) && role is Role.AT;
        var spot = FindCover(want, 200f, new HashSet<long>(), out var c, out string kind, true, tall: tall) ? c : want;
        bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, Queue = true,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "" });
        b.Cover[u] = (-1, spot);
        S(b, "at_squad_cover"); if (atCoverLogs++ < 12) Log($"bot {b.Uid}: anti-tank squad {u} -> {(kind == "" ? "open ground" : kind)} {Vector3.Distance(spot, armour):0} from the armour group (range {range:0})");
    }
    static int atCoverLogs, capLogs;
    const float RearShare = 0.35f, CapSeconds = 180f;
    static bool RearZone(Bot b, ObjectiveZoneScript z, List<(Vector3 at, int cost, bool armour)> groups)
    {
        if (z == null || z.Data == null || z.CapturedBy != null) return false;
        var axis = b.EnemySpawn - b.Spawn; axis.y = 0f; float len = axis.magnitude; if (len < 100f) return false;
        var d = z.transform.position - b.Spawn; d.y = 0f; if (Vector3.Dot(d, axis) / (len * len) >= RearShare) return false;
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
            int zu = kv.Key, u = kv.Value.u; var z = zones.FirstOrDefault(q => q != null && q.Data != null && q.Data.UID == zu);
            bool alive = b.Units.ContainsKey(u); bool done = z == null || !rear.Contains(z) || now - kv.Value.at > CapSeconds;
            if (alive && !done) continue;
            b.Cappers.Remove(zu);
            if (alive && b.Units[u] is not Role.Other && !b.Retreating.ContainsKey(u)) { var tf = new TaskForce { Kind = b.Units[u], StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf); }
            if (capLogs++ < 16) Log($"bot {b.Uid}: rear-zone capper {u} {(alive ? "rejoins" : "lost")} ({(z == null ? "zone gone" : z.CapturedBy != null ? "zone " + z.Data.HUDText + " taken" : now - kv.Value.at > CapSeconds ? "3 min" : "zone " + z.Data.HUDText + " no longer a rear zone")})");
        }
        foreach (var z in rear)
        {
            int zu = z.Data.UID;
            if (bots.Any(o => o.TeamUid == b.TeamUid && o.Cappers.ContainsKey(zu))) continue;
            int pick = 0; float best = float.MaxValue;
            foreach (var pass in new[] { false, true })
            {
                foreach (var tf in line)
                    foreach (var u in tf.Units)
                    {
                        bool inf = b.Infantry.Contains(u);
                        if (inf != pass || Aboard(u) || aboard.ContainsValue(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u) || b.DropAt.ContainsKey(u) || !b.Units.TryGetValue(u, out var r) || r is Role.Supply or Role.Other) continue;
                        if (b.Cappers.Values.Any(c => c.u == u)) continue;
                        Vector3 p = b.LastPos.TryGetValue(u, out var lp) ? lp : Vector3.zero;
                        if (p == Vector3.zero) { try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; } }
                        if (p == Vector3.zero) continue;
                        float d = Vector3.Distance(p, z.transform.position); if (d < best) { best = d; pick = u; }
                    }
                if (pick != 0) break;
            }
            if (pick == 0) continue;
            foreach (var f in b.Forces) f.Units.Remove(pick);
            b.Cappers[zu] = (pick, now);
            bus.Commands.CaptureObjective.Invoke(new CaptureZoneData { ObjectiveZoneUID = zu, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                UnitList = Ints(new List<int> { pick }), AggressiveRadius = new AggressiveRadiusData(300, 300, 0) });
            S(b, "rear_zone_capper"); if (capLogs++ < 16) Log($"bot {b.Uid}: unit {pick} ({b.Units[pick]}) caps rear zone {z.Data.HUDText} on the way ({best:0} away); the rest go to the zones further forward");
        }
    }
    static void Engaged(EcsEventBus bus, Bot b, float now)
    {
        // Lateralus 21 Dec 2026: also a squad in the open with an enemy armour group within 900 (not more than every 45 s), into cover within 150
        var armour = Groups(b).Where(g => g.armour).Select(g => g.at).ToList();
        foreach (var u in b.Infantry)
        {
            if (Aboard(u) || b.Retreating.ContainsKey(u) || b.Pickup.ContainsKey(u)) continue;
            bool fired = aimedAt.ContainsKey(u); float last = b.SmokeAt.TryGetValue(u, out var t) ? t : -999f;
            if (fired ? now - last < 15f : armour.Count == 0 || now - last < 45f) continue;
            Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; }
            if (p == Vector3.zero || (!fired && !armour.Any(g => Vector3.Distance(g, p) < 900f))) continue;
            b.SmokeAt[u] = now;   // (re-used as the "moved to cover under fire" timer)
            if (!FindCover(p, fired ? 120f : 150f, new HashSet<long>(), out var spot, out string kind, true) || Vector3.Distance(p, spot) < 15f) continue;
            bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, Queue = false,
                UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
                AtDestination = kind.Contains("building") ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
            try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
            b.Cover[u] = (-1, spot);   // the dash replaces the route; the next order pass (within 90 s) routes the squad on to its zone again
            if (abilityLogs++ < 16) Log($"bot {b.Uid}: squad {u} {(fired ? $"under fire ({aimedAt[u]})" : "in the open, enemy armour within 900")}: sprints into {kind} {Vector3.Distance(p, spot):0} m away");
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
                    int k = t == 3 ? 0 : t == 2 ? 1 : t == 1 && hedges ? 2 : -1;
                    if (k >= 0 && d2 < best[k]) { best[k] = d2; at3[k] = q; }
                    if (tall && k == 0)
                    {
                        float h = px.Height - Ground(map, q, px.Height), score = h - Mathf.Sqrt(d2) / 20f;
                        if (h >= 8f && score > tallScore) { tallScore = score; tallH = h; tallAt = q; }
                    }
                }
            if (tallScore > float.MinValue) { spot = tallAt; kind = $"a tall building ({tallH:0} m)"; return true; }
            foreach (int k in forestFirst ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 })
                if (best[k] < float.MaxValue) { spot = at3[k]; kind = k == 0 ? "a building" : k == 1 ? "forest" : "hedgerow cover"; return true; }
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
    static void Retreats(EcsEventBus bus, Bot b, float now, ObjectiveZoneScript[] zones)
    {
        foreach (var kv in b.Units.ToList())
        {
            int u = kv.Key; var role = kv.Value;
            if (role is Role.Air or Role.Supply or Role.AirAssault or Role.Other || Aboard(u)) continue;
            bool inf = b.Infantry.Contains(u);
            float hp;
            try { hp = bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch (Exception e) { Err("retreat hp", e); return; }
            if (hp <= 0f) continue;
            if (hp > b.MaxHp.GetValueOrDefault(u)) b.MaxHp[u] = hp; float max = b.MaxHp[u];
            if (b.Retreating.TryGetValue(u, out float since))
            {
                // Lateralus 21 Dec 2026 ("when sending units back to repair, they don't let it repair fully, they immediately give the unit another
                // order once it starts repairing"; his dev.32 log: squads left "after 120 s at the depot" at 23 % three times, never having got
                // there): the time counts from arrival (within 150 of the repair spot), not from the order. A unit sent to the depot comes back at
                // 95 % health (and 90 % ammo when re-arming), or when health and ammo have not risen for 90 s since it arrived, or 7 min after it
                // arrived, or when it has not arrived 5 min after the order. A squad that only fell back into cover (no depot) keeps the old 120 s.
                bool rearm = b.Rearming.Contains(u); float ap = rearm ? AmmoPct(bus, u) : 100f;
                string why = null;
                if (b.RepairAt.TryGetValue(u, out var rat))
                {
                    Vector3 pos = Vector3.zero; try { pos = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
                    if (!b.RepairArrive.ContainsKey(u) && pos != Vector3.zero && Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(rat.x, 0, rat.z)) < 150f) { b.RepairArrive[u] = now; b.RepairProgressAt[u] = now; b.RepairBestHp[u] = -1f; }
                    float progress = hp / max * 100f + (rearm && ap >= 0f ? ap : 0f);
                    if (b.RepairArrive.TryGetValue(u, out float arrived))
                    {
                        if (progress > b.RepairBestHp.GetValueOrDefault(u) + 0.5f) { b.RepairBestHp[u] = progress; b.RepairProgressAt[u] = now; }
                        if (hp >= 0.95f * max && (!rearm || ap >= 90f || (ap < 0f && now - arrived > 60f))) why = "repaired";
                        else if (now - b.RepairProgressAt.GetValueOrDefault(u) > 90f) why = "no more repair for 90 s";
                        else if (now - arrived > 420f) why = "7 min at the depot";
                    }
                    else if (now - since > 300f) why = "did not reach the depot in 5 min";
                }
                else if (hp >= 0.9f * max) why = "repaired";
                else if (now - since > (inf ? 120f : 240f)) why = "timeout";
                if (why != null)
                {
                    float at0 = b.RepairArrive.TryGetValue(u, out float ar0) ? ar0 : -1f;
                    b.Retreating.Remove(u); b.Rearming.Remove(u); b.Cover.Remove(u); b.RepairAt.Remove(u); b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u);
                    var tf = new TaskForce { Kind = role, Support = role is Role.Arty or Role.AA, StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf);
                    S(b, why == "repaired" ? "back_in_action_repaired" : "back_in_action_timeout");
                    if (backLogs++ < 40) Log($"bot {b.Uid}: unit {u} ({role}) back in action ({why}) {now - since:0} s after the order{(at0 >= 0f ? $", {now - at0:0} s at the depot" : "")} ({hp / max:P0} health{(rearm ? $", {ap:0} % ammo" : "")})");
                }
                continue;
            }
            // transport pull-back (Lateralus 19 Dec: "Lets take these"; vanilla Kadaga A#Assault: group health <= a random 40-70 % -> smoke,
            // aggressive radius 0 for 20 s and a plain move to the nearest zone its team holds, then back to the attack): a transport (a vehicle
            // with seats) between 35 % and that roll pops smoke and pulls back, at most once a minute; below 35 % it goes to the depot as below
            if (!inf && seatsOf.ContainsKey(u) && role is not (Role.Arty or Role.AA))
            {
                if (b.PullBack.TryGetValue(u, out float pb))
                {
                    if (now - pb >= 20f && pb > 0f)
                    {
                        b.PullBack[u] = -now; var tf = new TaskForce { Kind = role, StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf);   // negative = rejoined at that time
                        if (retreatLogs++ < 12) Log($"bot {b.Uid}: transport {u} back to the attack after its 20 s pull-back");
                    }
                    if (pb > 0f || now + pb < 60f) { if (pb > 0f) continue; }
                    else b.PullBack.Remove(u);
                }
                if (hp >= 0.35f * max && hp <= (0.40f + (float)rng.NextDouble() * 0.30f) * max && !b.PullBack.ContainsKey(u))
                {
                    b.PullBack[u] = now; foreach (var f in b.Forces) f.Units.Remove(u);
                    Vector3 p = Vector3.zero; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
                    var own = zones?.Where(z => z != null && z.Data != null && z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid).OrderBy(z => Vector3.Distance(z.transform.position, p)).FirstOrDefault();
                    var to = own != null ? own.transform.position : b.Depot;
                    bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
                        TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged, ErrorRadius = 500f, LimitSpeed = true, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9112 });
                    S(b, "transport_pullback"); if (retreatLogs++ < 12) Log($"bot {b.Uid}: transport {u} ({role}) at {hp / max:P0} health: pulls back 20 s to {(own != null ? "zone " + own.Data.HUDText : "the depot")}");
                    continue;
                }
            }
            // Re-arm (Lateralus 20 Dec: "make sure units are refilling/repairing at the supply drops as well"): a ground vehicle (not AA or
            // artillery, which have their own supply rules) at 30 % ammo or less goes to the depot when it holds at least 500 kg, and comes back
            // at 90 % ammo or after 4 min. Checked every 18 s per vehicle.
            bool lowAmmo = false;
            if (!inf && hp >= 0.35f * max && role is not (Role.AA or Role.Arty or Role.Heli) && now >= b.AmmoCheck.GetValueOrDefault(u))
            {
                b.AmmoCheck[u] = now + 18f;
                if (CachesKnown && b.DepotSet && CacheKg(b.Depot, 300f, out _) >= 500f) { float ap = AmmoPct(bus, u); lowAmmo = ap >= 0f && ap <= 30f; }
            }
            if (hp >= (inf ? 0.4f : 0.35f) * max && !lowAmmo) continue;
            b.Retreating[u] = now; foreach (var f in b.Forces) f.Units.Remove(u);
            if (lowAmmo) b.Rearming.Add(u);
            if (inf && b.DepotSet && CachesKnown && CacheKg(b.Depot, 300f, out _) >= 100f)
            {   // squads heal at supply dumps too (Lateralus 21 Dec 2026): sprint, then walk (or ride a transport) to the depot
                try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
                b.Retreating.Remove(u); SendToDepot(bus, b, u, now, false);
                S(b, "squad_to_depot"); if (retreatLogs++ < 24) Log($"bot {b.Uid}: squad {u} at {hp / max:P0} health: goes to heal at the depot");
                continue;
            }
            if (inf)
            {   // a squad disengages (Lateralus 19 Dec: smoke only when running away): smoke, sprint, 300 m back toward its spawn into the best cover there
                Vector3 p; try { p = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { continue; }
                var back = p + (b.Spawn - p).normalized * 300f; if (FindCover(back, 100f, new HashSet<long>(), out var spot, out _, true)) back = spot;
                // no smoke order here (AI audit, Lateralus 19 Dec "go"): the engine's SmokeAbilitySystem deploys smoke for bot units by itself
                // (GLOBAL_BOT_AUTO_SMOKE_DISABLED is its switch); a second smoke order only spent charges
                try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch (Exception e) { Err("disengage", e); }
                bus.Commands.MoveSimple.Invoke(new MoveSimpleData { TargetVector = back, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false,
                    UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "" });
                S(b, "squad_disengage"); if (retreatLogs++ < 12) Log($"bot {b.Uid}: squad {u} at {hp / max:P0} health: sprints back 300 m into cover");
                continue;
            }
            b.Retreating.Remove(u);
            string where = SendToDepot(bus, b, u, now, lowAmmo);
            S(b, lowAmmo ? "rearm_at_depot" : "retreat_to_depot"); if (retreatLogs++ < 24) Log($"bot {b.Uid}: unit {u} ({role}) {(lowAmmo ? "at 30 % ammo or less: goes to re-arm at" : $"at {hp / max:P0} health: retreats to")} {where}");
        }
    }
    // to the fullest cache at the depot, within 25 of it (it was the depot point +-60: a unit could stop outside the cache's reach); Retreats
    // brings it back (repair spot kept for the arrival check). Squads may ride a transport there.
    static string SendToDepot(EcsEventBus bus, Bot b, int u, float now, bool rearm)
    {
        b.Retreating[u] = now; foreach (var f in b.Forces) f.Units.Remove(u); if (rearm) b.Rearming.Add(u);
        b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u); b.Cover.Remove(u);
        Vector3 at = Vector3.zero; try { at = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { u }), true); } catch { }
        var repairAt = RepairSpot(b, at, out string where); b.RepairAt[u] = repairAt;
        bool inf = b.Infantry.Contains(u);
        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = repairAt + new Vector3(rng.Next(-25, 25), 0, rng.Next(-25, 25)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
            TransportBehavior = inf ? TransportBehaviorEnum.LoadInTransport : TransportBehaviorEnum.Nothing, DuringRide = inf ? DuringRideEnum.UnloadWhenEngaged : DuringRideEnum.StayLoaded, ErrorRadius = 20f, LimitSpeed = false,
            UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9109 });
        return where;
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
            if (now - tf.OrderedAt < 60f) continue; tf.OrderedAt = now;
            var mv = new MoveComplexData { TargetVector = front + new Vector3(rng.Next(-250, 250), 0, rng.Next(-250, 250)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 100f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(1500, 1500, 0), NodeID = -9101 };   // 'front' = the defended zone
            bus.Commands.MoveComplex.Invoke(mv);
            // low to fight at the front (vanilla scripts switch helicopter altitude: changeAltAirCom)
            try { bus.Commands.ChangeAltitudeCommand.Invoke(new AltitudeChangeData { UnitsUIDs = Ints(tf.Units), Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = false, PlanesToHigh = true }); } catch (Exception e) { Err("altitude", e); }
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
                if (tf.Stage == 0 && now - tf.OrderedAt > 120f)
                {
                    tf.Stage = 1; tf.OrderedAt = now;
                    bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = ids, GroupName = "", BackToBase = true, Blocking = false, Queue = false });
                    if (saleLogs++ < 20) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] still here 120 s after the return order; ordered again");
                }
                continue;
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
            if (!lowFuel && !spent) continue;
            why = lowFuel ? fuelWhy : tf.Units.Any(b.GunPlanes.Contains) ? "all ammo used" : "bombs and missiles used";
            tf.Home = true; tf.Stage = 0; tf.OrderedAt = now;
            Afterburner(bus, tf, false);   // home on normal thrust (Lateralus 19 Dec: "they doesn't turn afterburner off when its low on fuel")
            bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = ids, GroupName = "", BackToBase = true, Blocking = false, Queue = false });
            S(b, "plane_sold_spent"); if (saleLogs++ < 20) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] back to base and sold ({why})");
        }
        Bombing(bus, b, front, now);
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
            // the engine's PlaneAutoEvacSystem sends a plane home (BackToBaseCommand) once its fuel is in the red zone; a new patrol order would
            // cancel that (dev.19: 14 bot planes ran dry while the patrol was re-issued every 90 s), so planes in the red zone get no orders
            if (tf.Units.Any(InFuelRed)) { S(b, "plane_fuel_red_home"); tf.Home = true; tf.Stage = 0; tf.OrderedAt = now; if (fuelRuleLogs++ < 12) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] in the fuel red zone: left to the game's own return home"); continue; }
            tf.OrderedAt = now; var ids = Ints(tf.Units);
            // ground radius per plane (20 Dec): only the planes of the group that may attack ground targets (Striker: anti-tank gun, rockets, bombs or a
            // guided air-to-ground missile aboard now) get it; the others patrol with ground radius 0. Before, one plane's "ground round" (an
            // anti-radar missile counted, and the ammo query counted air-to-air missiles) gave the whole group 8000.
            var strikers = tf.Units.Any(b.SeadPlanes.Contains) ? new List<int>() : tf.Units.Where(Striker).ToList(); bool ground = strikers.Count > 0;
            bool air = tf.Units.Any(u => unitIdOf.TryGetValue(u, out int id) ? AiFacts.AirWeapons(id) || (PlaneAir.TryGetValue(u, out var a) && a) : true);
            foreach (var part in new[] { strikers, tf.Units.Where(u => !strikers.Contains(u)).ToList() })
            {
                if (part.Count == 0) continue;
                bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = front, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                    TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 200f, LimitSpeed = false, UnitList = Ints(part),
                    // SEAD groups: no ground radius (their anti-radar missiles fire by themselves, as vanilla A#AirSEAD 0:0:0), but the air radius when they carry
                    // air-to-air missiles (dev.21 test: a HARM + AMRAAM F-15 circled over Bravo while enemy fighters circled it, with radius 0 it never engaged)
                    AggressiveRadius = new AggressiveRadiusData(part == strikers ? 8000 : 0, air ? 8000 : 0, air ? 8000 : 0), NodeID = -9103 });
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
        foreach (var tf in b.Forces.Where(f => f.Kind == Role.Air && !f.Home && f.Units.Count > 0 && now - f.BombAt >= 60f && !f.Units.Any(InFuelRed)))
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
                bus.Commands.AirstrikeCommand.Invoke(new NodeAirstrikeData { UnitList = ids, UnitUID = 0, GroupName = "", Blocking = false, TargetVector = target.at, StartTargetTagUID = 0, EndTargetTagUID = 0,
                    AttackType = Il2CppBrokenArrow.Shared.Ecs.Enums.AirAttackType.Bombing, GroupPositionType = Il2CppBrokenArrow.Shared.Ecs.Enums.GroupPositionType.Nearest, IgnoreFOW = false,
                    Afterburner = !tf.AbOff, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(new List<int>()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
                S(b, "bombing_run"); if (bombLogs++ < 12) Log($"bot {b.Uid}: bombing run: plane(s) [{string.Join(",", bombers)}] with {bombs} bomb(s) -> enemy group worth {target.cost} at {target.at:F0}{(target.armour ? " (armour)" : "")}");
            }
            catch (Exception e) { Err("bombing run", e); }
        }
    }
    static int guidedLogs;
    static bool GuidedRun(EcsEventBus bus, Bot b, TaskForce tf, List<int> planes, Vector3 defend, float now)
    {
        Il2CppDefaultEcs.Entity best = default; int bestCost = -1; Vector3 at = Vector3.zero; int groupCost = 0;
        try
        {
            var src = b.Side == "Bravo" ? AiTargetDetectionSystem.GroupsAlpha : AiTargetDetectionSystem.GroupsBravo;
            var l = src?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedUnitsGroup>>(); if (l == null) return false;
            var gs = new List<DetectedUnitsGroup>(); foreach (var g in l) if (g != null) gs.Add(g);
            var pick = gs.Where(g => Vector3.Distance(g.Center, defend) < 5000f).OrderByDescending(g => g.GroupCost).FirstOrDefault()
                ?? gs.Where(g => Vector3.Distance(g.Center, defend) < 8000f).OrderBy(g => Vector3.Distance(g.Center, defend)).FirstOrDefault();
            if (pick == null) return false;
            foreach (var kv in pick.Entities)
            {
                var e = kv.Key; if (!e.IsAlive) continue; int cost = kv.Value.Item1;
                if ((int)kv.Value.Item2 >= 30 && (int)kv.Value.Item2 < 40) cost /= 2;   // a vehicle before a squad of the same value
                if (cost > bestCost) { bestCost = cost; best = e; }
            }
            at = pick.Center; groupCost = pick.GroupCost;
        }
        catch (Exception e) { Err("guided bomb target", e); return false; }
        if (bestCost < 0) return false;
        long key = System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref best);
        if (!uidByEnt.TryGetValue(key, out int target)) return false;
        tf.BombAt = now; tf.OrderedAt = now;
        try
        {
            try { var tp = bus.Gameplay.GetUnitListPosition.Invoke(Ints(new List<int> { target }), true); if (tp != Vector3.zero) at = tp; } catch { }
            bus.Commands.AirstrikeCommand.Invoke(new NodeAirstrikeData { UnitList = Ints(planes), UnitUID = 0, GroupName = "", Blocking = false, TargetVector = at, StartTargetTagUID = 0, EndTargetTagUID = 0,
                AttackType = Il2CppBrokenArrow.Shared.Ecs.Enums.AirAttackType.Bombing, GroupPositionType = Il2CppBrokenArrow.Shared.Ecs.Enums.GroupPositionType.Nearest, IgnoreFOW = false,
                Afterburner = !tf.AbOff, Queue = false, IsSaveRestore = false, TargetUnitList = Ints(new List<int> { target }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });
            S(b, "guided_bomb_run"); if (guidedLogs++ < 16) Log($"bot {b.Uid}: guided-bomb attack: plane(s) [{string.Join(",", planes)}] -> enemy unit {target} (worth {bestCost}) in a group worth {groupCost} at {at:F0}");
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
        if (fuel <= 0.5f && !tf.AbOff) { tf.AbOff = true; Afterburner(bus, tf, false); if (fuelRuleLogs++ < 12) Log($"bot {b.Uid}: plane(s) [{string.Join(",", tf.Units)}] fuel {fuel:P0}: afterburner off"); }
        var home = b.PlaneSpawns.Count > 0 ? b.PlaneSpawns.OrderBy(s => Vector3.Distance(s.pos, p)).First().pos : b.Spawn;
        float dist = p == Vector3.zero ? 0f : Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(home.x, 0, home.z));
        float speed = tf.Speed > 0f ? tf.Speed : 150f, flight = dist / speed;
        float need = tf.Burn > 0f ? tf.Burn * (1.5f * flight + 20f) : 0.35f;
        if (fuel > Math.Max(0.15f, need)) return false;
        why = $"fuel {fuel:P0}, {dist:0} from its plane spawn (~{flight:0} s at {speed:0}/s), burn {tf.Burn * 100f:0.##} %/s";
        return true;
    }
    static bool InFuelRed(int u) => fuelRatio.TryGetValue(u, out var f) && fuelRed.TryGetValue(u, out var r) && r > 0f && f <= r;
    static void Afterburner(EcsEventBus bus, TaskForce tf, bool on)
    {
        try { bus.Gameplay.UnitAbility.Invoke(Ints(tf.Units), 0, "", NodeAbilityEnum.Afterburner, on, true); } catch (Exception e) { Err("afterburner", e); }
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
            if (now - b.LastCounterBattery < 60f) return;
            // only planes that may attack ground targets (Striker), and only those planes of the group: a fighter or a SEAD escort stays on patrol
            var tf = b.Forces.FirstOrDefault(f => f.Kind == Role.Air && !f.Home && f.Units.Any(Striker)); if (tf == null) return;
            var who = tf.Units.Where(Striker).ToList();
            b.LastCounterBattery = now; if (who.Count == tf.Units.Count) tf.OrderedAt = now; var ids = Ints(who);
            bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = fresh.Position, PathfindingMethod = PathfindingMethod.Normal, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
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
                         ?? zones.Where(x => x != null && x.Data != null && x.CapturedBy == null).OrderBy(x => Vector3.Distance(x.transform.position, front)).FirstOrDefault();
                    if (z == null) continue;
                    tf.Zone = z.Data.UID; tf.Stage = 1; tf.StageAt = now;
                    var at = z.transform.position + new Vector3(rng.Next(-100, 100), 0, rng.Next(-100, 100)); tf.Spot = at;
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
                    bus.Commands.CaptureObjective.Invoke(new CaptureZoneData { ObjectiveZoneUID = tf.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = Ints(tf.Riders), AggressiveRadius = new AggressiveRadiusData(400, 400, 0) });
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
                        bus.Commands.UnloadCommand.Invoke(new UnloadCommandData { UnitsList = heli, Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) });   // the game writes the unloaded units into this list: null threw (dev.17)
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
        bus.Commands.MoveComplex.Invoke(new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate,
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
            if (supplyLogs++ < 16) Log($"bot {b.Uid}: air assault helicopter {h} ({why}) still carries {cargoKg[h]:0.##} kg of supply: to the depot to drop it, then sold");
        }
        Sell(bus, b, tf, why);
    }
    static void Sell(EcsEventBus bus, Bot b, TaskForce tf, string why)
    {
        b.Forces.Remove(tf); if (tf.Units.Count == 0) return;
        bus.Commands.RefundCommand.Invoke(new NodeRefundData { UnitList = Ints(tf.Units), GroupName = "", BackToBase = true, Blocking = false, Queue = false });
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
                bool enemy = false;
                try
                {
                    if (z.TeamTryingToCapture != null && z.TeamTryingToCapture.UID != b.TeamUid) enemy = true;
                    if (!enemy && z.TeamsInside != null) foreach (var kv in z.TeamsInside) if (kv.Key != null && kv.Key.UID != b.TeamUid && kv.Value > 0) { enemy = true; break; }
                }
                catch { }
                if (enemy) l.Add(z.transform.position);
            }
        return l;
    }
    // the engine's enemy groups with their value and whether they hold armour (Tank/IFV roles): DetectedUnitsGroup.Entities = (cost, role)
    static List<(Vector3 at, int cost, bool armour)> Groups(Bot b)
    {
        var r = new List<(Vector3, int, bool)>();
        try
        {
            var src = b.Side == "Bravo" ? AiTargetDetectionSystem.GroupsAlpha : AiTargetDetectionSystem.GroupsBravo;
            var l = src?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedUnitsGroup>>();
            if (l != null) foreach (var g in l)
            {
                if (g == null) continue;
                bool armour = false;
                try { foreach (var kv in g.Entities) { var role = kv.Value.Item2; if (role == UnitRole.Tank || role == UnitRole.IFV) { armour = true; break; } } } catch { }
                r.Add((g.Center, g.GroupCost, armour));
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
            var sp = o.TryCast<SpawnPointData>(); if (sp == null || sp.Team == null || sp.Team.DataUID != b.TeamUid) continue;
            bool ground = true, heli = false, plane = false;
            try { var lim = sp.SpawnerLimiter; if (lim != null && lim.Count > 0) { ground = lim.Contains(SpawnerTypeEnum.Ground); heli = lim.Contains(SpawnerTypeEnum.Helicopter); plane = lim.Contains(SpawnerTypeEnum.Planes); } } catch { }
            var at = (o.UID, new Vector3(sp.Pos.X, sp.Pos.Y, sp.Pos.Z));
            if (ground) b.Spawns.Add(at);
            if (heli) b.HeliSpawns.Add(at);
            if (plane) b.PlaneSpawns.Add(at);
        }
        if (b.Spawns.Count == 0) b.Spawns.Add((b.SpawnPoint, b.Spawn));
        if (b.HeliSpawns.Count == 0) b.HeliSpawns.AddRange(b.Spawns);   // no helicopter point: helicopters start at the ground points
        if (b.PlaneSpawns.Count == 0) { int n = b.Cards.RemoveAll(c => c.R == Role.Air); if (n > 0) Log($"bot {b.Uid}: no plane spawn point for its team; {n} plane cards left out"); }
    }
    // the area (of the bot's 3) with the fewest line forces for its weight
    static int NeediestArea(Bot b, List<TaskForce> line)
    {
        if (b.Targets.Count == 0) return -1;
        return b.Targets.OrderBy(t => (line.Count(f => f.Zone == t.uid) + (b.PendingZone == t.uid && b.Sink != null ? 1 : 0)) / (float)t.weight).First().uid;
    }
    static int PickSpawn(Bot b, Role r)
    {
        var list = r == Role.Air ? b.PlaneSpawns : r is Role.Heli or Role.AirAssault ? b.HeliSpawns : b.Spawns;
        if (r is Role.Air or Role.Heli or Role.AirAssault) return list.OrderBy(s => Vector3.Distance(s.pos, b.Goal)).First().uid;   // nearest the front
        // ground: the team spawn nearest the area this unit will reinforce, as a player calls units in near where they are needed
        // (dev.10 test: "they don't seem to use all ground spawns evenly"; Lateralus: spawn "from the closest spawn point just like players")
        var line = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).ToList();
        Vector3 to = b.Goal;
        if (r is not (Role.Arty or Role.AA)) { b.PendingZone = NeediestArea(b, line); foreach (var t in b.Targets) if (t.uid == b.PendingZone) to = t.pos; }
        return b.Spawns.OrderBy(s => Vector3.Distance(s.pos, to)).First().uid;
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

    // AI match report (Lateralus 19 Dec: "develop a way for you to monitor the performance of AI in real games every patch" / "go"): every minute,
    // one line per bot with its cumulative numbers. It rides the normal log upload (LogUpload), so live vs AI matches reach the R2 log store
    // and bin/ba-ai-report can score each patch. The last line of a match is its final state; a crash keeps the line of the minute before.
    static int reportFails;
    static void MatchReport(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones)
    {
        try
        {
            float now = Time.unscaledTime; FaTally.Stats(b.Uid, out var killed, out var lost);
            int own = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) ?? 0, enemy = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.EnemyTeamUid) ?? 0;
            var alive = new SortedDictionary<string, int>(); foreach (var r in b.Units.Values) alive[r.ToString()] = alive.GetValueOrDefault(r.ToString()) + 1;
            var o = new Dictionary<string, object>
            {
                ["v"] = 1, ["fight"] = MatchLog.FightId, ["map"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, ["t"] = b.BattleAt >= 0f ? (int)(now - b.BattleAt) : 0,
                ["bot"] = b.Uid, ["side"] = b.Side, ["name"] = b.P?.PlayerName ?? "", ["country"] = b.Country, ["deck"] = b.Deck,
                ["money"] = (int)bus.Gameplay.GetMoney.Invoke(b.Uid), ["spent"] = b.Spent, ["buys"] = b.Buys, ["valueKilled"] = (int)killed, ["valueLost"] = (int)lost,
                ["zonesOwn"] = own, ["zonesEnemy"] = enemy, ["zonesTotal"] = zones?.Length ?? 0, ["enemyGroups"] = Groups(b).Count, ["threats"] = Threats(b).Count,
                ["spentBy"] = b.SpentBy, ["lostBy"] = b.LostBy, ["aliveBy"] = alive, ["stats"] = b.Stat,
            };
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

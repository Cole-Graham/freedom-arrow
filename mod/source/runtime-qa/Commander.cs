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
namespace FreedomArrow;

internal static class Commander
{
    static void Log(string s) => MelonLogger.Msg("FA_COMMANDER " + s);
    static int errs; static void Err(string what, Exception e) { if (errs++ < 8) MelonLogger.Warning($"FA_COMMANDER {what}: {(e.InnerException ?? e).Message}"); }

    enum Role { Armor, Ifv, Inf, AT, AA, Arty, Recon, Transport, Other }
    // share of spending per role (v1 doctrine: combined arms, ground only)
    static readonly Dictionary<Role, float> Mix = new() { [Role.Armor] = .26f, [Role.Ifv] = .18f, [Role.Inf] = .18f, [Role.AT] = .12f, [Role.AA] = .10f, [Role.Arty] = .09f, [Role.Recon] = .07f };
    // dev.9 test: 9 bots x 40 units took the match from 98 to 28 fps (the mod itself ~3 ms a frame; the cost is the units). Each team's bots now
    // share 100 units (4 bots: 25 each, 1 bot: 40), and buy every 5 s.
    const int TeamUnits = 100, MaxPerBot = 40, MinPerBot = 12; const float BuyEvery = 5f, OrderEvery = 6f;
    static int Cap(Bot b) => Math.Clamp(TeamUnits / Math.Max(1, bots.Count(x => x.Side == b.Side)), MinPerBot, MaxPerBot);

    sealed class Card { public Units U; public Role R; public int Cost; public Units T; }
    sealed class TaskForce { public readonly List<int> Units = new(); public int Zone; public float OrderedAt = -99f; public bool Support; }
    sealed class Bot
    {
        public PlayerInfo P; public int Uid, TeamUid; public string Side = ""; public int Country; public string Deck = "";
        public readonly List<Card> Cards = new(); public Vector3 Spawn; public int SpawnPoint;
        public readonly List<(int uid, Vector3 pos)> Spawns = new(); public int Index; public Vector3 Goal;
        public readonly Dictionary<int, int> UnitCost = new(); public int PendingCost; public float Kills, Losses; public int UnitsLost;
        public readonly Dictionary<int, Role> Units = new(); public readonly List<TaskForce> Forces = new();
        public float NextBuy, NextOrder, NextReport; public int Buys, Orders, Spent; public NodeSpawnMultiUnits Sink; public Role PendingRole;
    }

    static ScenarioController sc; static IntPtr scPtr; static float loadedAt; static bool active;
    static readonly List<Bot> bots = new();
    static readonly System.Random rng = new();

    internal static bool Plays(int uid) => active && bots.Any(b => b.Uid == uid);
    // Kills and losses by value, like a player's DestructionScore / LossesScore on the Tab list. Losses: the bot's units that are gone (census).
    // Kills: StatisticService.OnUnitDeath(killer, victim, cost), the call the game makes for every kill it scores on this PC (KdIncome.cs uses it
    // too); a kill whose killer is one of this PC's bots is credited to it. Logged: the first 5 kill calls seen, so the online case can be checked.
    internal static bool Stats(int uid, out float kills, out float losses)
    {
        kills = losses = 0; var b = active ? bots.FirstOrDefault(x => x.Uid == uid) : null; if (b == null) return false;
        kills = b.Kills; losses = b.Losses; return true;
    }
    internal static void Install(HarmonyLib.Harmony h)
    {
        try
        {
            var m = HarmonyLib.AccessTools.Method(typeof(Il2CppBrokenArrow.Client.Ecs.Statistic.StatisticService), "OnUnitDeath");
            if (m == null) { Log("StatisticService.OnUnitDeath not found: bot kills are not counted (losses still are)"); return; }
            h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(Commander), nameof(OnUnitDeath)));
            Log("installed: postfix on StatisticService.OnUnitDeath (bot kill credit; runs for every kill this PC scores, does nothing unless the commander plays bots)");
        }
        catch (Exception e) { Log("kill credit not installed: " + e.Message); }
    }
    static int killLogs;
    internal static void OnUnitDeath(int killerId, int victimId, int unitCost)
    {
        if (!active) return;
        try
        {
            var b = bots.FirstOrDefault(x => x.Uid == killerId || x.P.NetID == killerId);
            if (killLogs++ < 5) Log($"kill seen: killer {killerId} victim {victimId} cost {unitCost}{(b != null ? $" -> bot {b.Uid}" : "")}");
            if (b != null) b.Kills += unitCost;
        }
        catch (Exception e) { Err("kill", e); }
    }
    internal static void Tick()
    {
        try
        {
            if (sc == null || sc.Pointer == IntPtr.Zero || !sc.Loaded)
            {
                GameServices.TryGetService<ScenarioController>(out var s, false);
                if (s == null || !s.Loaded) { if (active) Log("battle over: commander off"); sc = null; active = false; return; }
                if (s.Pointer == scPtr) return;
                sc = s; scPtr = s.Pointer; loadedAt = Time.unscaledTime; active = false; bots.Clear();
                string map = sc.ScenarioData?.FileName ?? "";
                if (!VsAiLobby.IsTwin(map)) return;
                if (VsAiLobby.LaunchAt < 0 || Time.unscaledTime - VsAiLobby.LaunchAt > 900f || VsAiLobby.LaunchBots.Count == 0)
                { Log($"'{map}': this PC did not host the Player vs. AI lobby (or it kept no bots); the host's commander plays the bots"); return; }
                active = true; AiConfig.IsBotAIEnabledInScenario = true;   // the engine groups detected enemies only with this on (Phase 0, run 5)
                Log($"'{map}': commander on for lobby bots [{string.Join(", ", VsAiLobby.LaunchBots)}]");
            }
            if (!active) return;
            var bus = sc._eventBus; var session = sc._gameSession; if (bus == null || session == null) return;
            float now = Time.unscaledTime;
            if (bots.Count == 0) { if (now - loadedAt > 10f) Setup(bus, session); return; }
            bool paused = true; try { paused = bus.Gameplay.GetGameOnPause.Invoke(); } catch { paused = session.IsPaused; }
            if (paused) return;   // deployment pause: nothing is bought or ordered until the battle runs
            var zones = UnityEngine.Object.FindObjectsOfType<ObjectiveZoneScript>();
            foreach (var b in bots)
            {
                try
                {
                    if (now >= b.NextBuy) { b.NextBuy = now + BuyEvery; Census(bus, b); Buy(bus, b); }
                    if (now >= b.NextOrder) { b.NextOrder = now + OrderEvery; Census(bus, b); Orders(bus, b, zones); }
                    if (now >= b.NextReport) { b.NextReport = now + 60f; Report(bus, b, zones); }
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
            if (slot == null || !VsAiLobby.LaunchBots.Contains(slot)) continue;   // a phantom bot (empty slot of the twin map): left alone
            var b = new Bot { P = p, Uid = p.UID, TeamUid = p.TeamUid, Side = side };
            b.Country = side == (me?.TeamSide.ToString() ?? "Alpha") ? hostCountry : Opponent(hostCountry);
            BuildDeck(db, b);
            b.SpawnPoint = SpawnPointFor(b.TeamUid, out b.Spawn); SpawnPoints(b); b.Index = bots.Count(x => x.Side == side); b.Goal = b.Spawn;
            float t = Time.unscaledTime; b.NextBuy = t + 1f + bots.Count; b.NextOrder = t + 4f + bots.Count; b.NextReport = t + 60f;
            bots.Add(b);
            Log($"bot {VsAiLobby.BotName(side, int.Parse(slot.Split('|')[1]), p.PlayerName)} ({p.PlayerName}) uid {p.UID} {side}: country {b.Country}, deck '{b.Deck}' {b.Cards.Count} cards, {b.Spawns.Count} ground spawn points of its team");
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
        if (u.Type != UnitType.Vehicle) return Role.Other;   // v1: no aircraft or helicopters
        return r switch
        {
            "Tank" => Role.Armor, "IFV" => u.InfantrySlots > 0 ? Role.Ifv : Role.Ifv, "APC" => Role.Transport, "LSV" => u.InfantrySlots >= 4 ? Role.Transport : Role.AT,
            "LRSAM" or "SRSAM" => Role.AA, "MLRS" or "Mortar" or "Artillery" or "LAM" => Role.Arty, "CargoTruck" => Role.Other, _ => Role.Other
        };
    }
    static void BuildDeck(DataBaseService db, Bot b)
    {
        var specs = new List<Specializations>();
        foreach (var s in Each(db.GetSpecializationsByCountryId(b.Country))) if (s != null && s.ShowInHangar) specs.Add(s);
        var pick = specs.OrderBy(_ => rng.Next()).Take(2).ToList();
        b.Deck = string.Join(" + ", pick.Select(s => s.Name));
        var seen = new HashSet<int>();
        foreach (var s in pick)
            foreach (var u in Each(db.GetUnitsBySpecializationId(s.Id)))
            {
                if (u == null || !u.DisplayInArmory || u.IsUnitModification || u.Cost <= 0 || !seen.Add(u.Id)) continue;
                var r = RoleOf(u); if (r == Role.Other) continue;
                b.Cards.Add(new Card { U = u, R = r, Cost = u.Cost });
            }
        var carriers = b.Cards.Where(c => c.U.Type == UnitType.Vehicle && c.U.InfantrySlots > 0).OrderBy(c => c.Cost).ToList();
        foreach (var c in b.Cards.Where(c => c.U.Type == UnitType.Infantry))
        {
            int need = Math.Max(1, c.U.SquadMembers?.Count ?? 1);
            var t = carriers.FirstOrDefault(x => x.U.InfantrySlots >= need); if (t != null) { c.T = t.U; c.Cost += t.Cost; }
        }
    }
    static IEnumerable<T> Each<T>(Il2CppSystem.Collections.Generic.IEnumerable<T> src)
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
                var tf = new TaskForce { Support = b.PendingRole is Role.Arty or Role.AA };
                foreach (var u in got) { b.Units[u] = b.PendingRole; tf.Units.Add(u); b.UnitCost[u] = Math.Max(5, (int)Math.Round(b.PendingCost / (5.0 * Math.Max(1, got.Count))) * 5); }   // to 5, as prices are
                b.Forces.Add(tf); b.Sink = null;
            }
        }
        foreach (var u in b.Units.Keys.ToList()) if (!live.Contains(u))
            {   // lost (or sold): its value is the bot's loss, as the game counts a player's LossesScore (unit cost)
                b.Units.Remove(u); b.Losses += b.UnitCost.GetValueOrDefault(u); b.UnitsLost++; b.UnitCost.Remove(u);
            }
        foreach (var tf in b.Forces) tf.Units.RemoveAll(u => !b.Units.ContainsKey(u));
        b.Forces.RemoveAll(tf => tf.Units.Count == 0);
        // small forces of the same kind merge, so orders go to groups, not single units
        // dev.9: 9 bots kept 20-30 task forces each (one per purchase) and re-ordered them all; small forces now join one with room (up to 10 units)
        var line = b.Forces.Where(f => !f.Support).ToList();
        foreach (var small in line.Where(f => f.Units.Count < 4).ToList())
        {
            var into = line.FirstOrDefault(f => f != small && b.Forces.Contains(f) && f.Units.Count + small.Units.Count <= 10);
            if (into == null) continue;
            into.Units.AddRange(small.Units); b.Forces.Remove(small); into.OrderedAt = -99f;   // re-ordered on the next pass, with the new units
        }
    }

    // ---- buying ----
    static void Buy(EcsEventBus bus, Bot b)
    {
        if (b.Sink != null || b.Units.Count >= Cap(b) || b.Cards.Count == 0) return;
        float money = bus.Gameplay.GetMoney.Invoke(b.Uid);
        var have = new Dictionary<Role, float>(); float total = 1;
        foreach (var kv in b.Units) { var c = b.Cards.FirstOrDefault(x => x.R == kv.Value); float v = c?.Cost ?? 50; have[kv.Value] = have.GetValueOrDefault(kv.Value) + v; total += v; }
        foreach (var role in Mix.Keys.OrderByDescending(r => Mix[r] - have.GetValueOrDefault(r) / total))
        {
            var options = b.Cards.Where(c => c.R == role && c.Cost <= money).ToList();
            if (options.Count == 0) continue;
            var card = options[rng.Next(options.Count)];
            Spawn(bus, b, card); return;
        }
    }
    static void Spawn(EcsEventBus bus, Bot b, Card card)
    {
        var unit = Make(card.U.Id, card.U.CategoryType);
        if (card.T != null) { var t = Make(card.T.Id, card.T.CategoryType); t.Cargo.Slots.Add(unit); unit = t; }
        var list = new Il2CppSystem.Collections.Generic.List<UnitModData>(); list.Add(unit);
        b.Sink = new NodeSpawnMultiUnits(); b.Sink.Units = new Il2CppBrokenArrow.ScriptEngine.Editor.Properties.UnitObject(0); b.Sink.Assign = false; b.PendingRole = card.R; b.PendingCost = card.Cost;
        b.SpawnPoint = PickSpawn(b);
        var data = new SpawnMultipleUnitsData { UnitsToSpawn = list, OwnerPlayerUID = b.Uid, SpawnPointUID = b.SpawnPoint, UnitGroup = "FACMD" + b.Uid, CargoUnitGroup = "FACMDC" + b.Uid, IsPartOfDeck = false, Spawned = Sink(b.Sink) };
        bus.Gameplay.SpawnMultiUnits.Invoke(data);
        bus.Gameplay.SetMoney.Invoke(b.Uid, Math.Max(0f, bus.Gameplay.GetMoney.Invoke(b.Uid) - card.Cost));   // dev.9: AddMoney(-cost) played the refund sound
        b.Buys++; b.Spent += card.Cost;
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
        if (zones == null || zones.Length == 0) return;
        var enemy = EnemyGroups(b);
        // zone score: value (capture weight from the map), not ours, near our spawn first; a zone of ours with enemies near it is defended
        float Score(ObjectiveZoneScript z)
        {
            bool ours = z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid;
            float d = Vector3.Distance(z.transform.position, b.Spawn) / 1000f;
            float threat = enemy.Where(g => Vector3.Distance(g, z.transform.position) < 900f).Count();
            return ours ? (threat > 0 ? 6f - d * 0.5f : -10f) : 10f - d * 1.2f + (z.CapturedBy == null ? 1f : 0f);
        }
        var ranked = zones.Where(z => z.Data != null).OrderByDescending(Score).ToList();
        if (ranked.Count == 0) return;
        float now = Time.unscaledTime; int k = 0;
        var line = b.Forces.Where(f => !f.Support).ToList();
        foreach (var tf in line)
        {
            var target = ranked[(Math.Min(k++ / 2, ranked.Count - 1) + b.Index) % ranked.Count];   // two task forces per zone, then the next best; bot n of a team starts n zones down
            if (k == 1) b.Goal = target.transform.position;
            bool owned = target.CapturedBy != null && target.CapturedBy.UID == b.TeamUid;
            if (tf.Zone == target.Data.UID && now - tf.OrderedAt < 90f) continue;
            tf.Zone = target.Data.UID; tf.OrderedAt = now;
            var cap = new CaptureZoneData { ObjectiveZoneUID = tf.Zone, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
                UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(owned ? 700 : 600, 600, 0) };
            bus.Commands.CaptureObjective.Invoke(cap);
            if (b.Orders++ < 6) Log($"bot {b.Uid}: {tf.Units.Count} units -> zone {target.Data.HUDText} ({(owned ? "defend" : "take")})");
        }
        // artillery and AA: behind the front task force, a third of the way from the spawn
        var front = line.Count > 0 ? zones.FirstOrDefault(z => z.Data != null && z.Data.UID == line[0].Zone) : null;
        if (front == null) return;
        var behind = Vector3.Lerp(b.Spawn, front.transform.position, 0.45f);
        foreach (var tf in b.Forces.Where(f => f.Support))
        {
            if (now - tf.OrderedAt < 60f) continue; tf.OrderedAt = now;
            var mv = new MoveComplexData { TargetVector = behind + new Vector3(rng.Next(-150, 150), 0, rng.Next(-150, 150)), PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Defensive,
                TransportBehavior = TransportBehaviorEnum.Nothing, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 60f, LimitSpeed = false, UnitList = Ints(tf.Units), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9100 };
            bus.Commands.MoveComplex.Invoke(mv);
        }
    }
    // centres of the enemy unit groups the engine detected (GroupsAlpha / GroupsBravo hold that team's units; Phase 0 run 5)
    static List<Vector3> EnemyGroups(Bot b)
    {
        var r = new List<Vector3>();
        try
        {
            var src = b.Side == "Bravo" ? AiTargetDetectionSystem.GroupsAlpha : AiTargetDetectionSystem.GroupsBravo;
            var l = src?.TryCast<Il2CppSystem.Collections.Generic.List<DetectedUnitsGroup>>();
            if (l != null) foreach (var g in l) if (g != null) r.Add(g.Center);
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
            bool ground = true;
            try { var lim = sp.SpawnerLimiter; if (lim != null && lim.Count > 0) ground = lim.Contains(SpawnerTypeEnum.Ground); } catch { }
            if (ground) b.Spawns.Add((o.UID, new Vector3(sp.Pos.X, sp.Pos.Y, sp.Pos.Z)));
        }
        if (b.Spawns.Count == 0) b.Spawns.Add((b.SpawnPoint, b.Spawn));
    }
    static int PickSpawn(Bot b)
    {
        var near = b.Spawns.OrderBy(s => Vector3.Distance(s.pos, b.Goal)).Take(2).ToList();   // the nearest to the goal, sometimes the second
        return near[near.Count > 1 && rng.NextDouble() < 0.3 ? 1 : 0].uid;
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

    static void Report(EcsEventBus bus, Bot b, ObjectiveZoneScript[] zones)
    {
        int ownZones = zones?.Count(z => z.CapturedBy != null && z.CapturedBy.UID == b.TeamUid) ?? 0;
        var roles = string.Join(" ", b.Units.Values.GroupBy(r => r).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
        Log($"bot {b.Uid} ({b.Side}): {b.Units.Count} units [{roles}], {b.Forces.Count} task forces, money {bus.Gameplay.GetMoney.Invoke(b.Uid):0}, spent {b.Spent} in {b.Buys} buys, kills {b.Kills:0} / losses {b.Losses:0} ({b.UnitsLost} units), zones held {ownZones}/{zones?.Length ?? 0}, enemy groups seen {EnemyGroups(b).Count}");
    }
}

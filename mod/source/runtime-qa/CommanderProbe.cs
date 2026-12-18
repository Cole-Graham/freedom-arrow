// FA Commander Phase 0 probe (Lateralus 17 Dec 2026, thread Lateralus2: "go" on Phase 0, then "queue up the probe for the next dev build
// (dev.5), but don't build yet"). Offline results: work/ai-brain-1217/PHASE0.md. This copy is for the 2-PC online check on the test server.
// Off unless UserData/FAProbe.flag exists. No Harmony patches: it reads game state and calls the game's own event-bus delegates
// (EcsEventBus CommandsBus / GameplayBus) once per battle: spawn a few deck cards for a bot and for this PC's player (SpawnMultiUnits,
// AddMoney), send CaptureObjective / MoveComplex, and log unit counts, zone state and the engine's detected-enemy groups (FA_PROBE lines).
// Logs its install state once, every step, and its first error, after which it stops for that battle.
using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Utils;
using Il2CppBrokenArrow.Client.Ecs.AI;
using Il2CppBrokenArrow.Client.Ecs.AI.Systems;
using Il2CppBrokenArrow.Client.Ecs.Decks_v2;
using Il2CppBrokenArrow.Client.Ecs.Decks.Models;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.ScriptEngine.Nodes.Spawn;
using Il2CppBrokenArrow.MissionEditor.Inspector;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.SpawnPoint;

namespace FreedomArrow;

internal sealed class CommanderProbe
{
    static void Log(string s) => MelonLogger.Msg("FA_PROBE " + s);

    ScenarioController sc; float seenAt = -1f, nextPoll; int step; bool stopped; IntPtr scPtr;
    int botUid = -1, humanUid = -1, botTeamUid, humanTeamUid; float spawnTime; string botSide = ""; float liveAt = -1f;
    readonly List<int> orderedUnits = new(); Vector3 targetPos; int targetZoneUid; string targetZoneName = "";
    HashSet<int> unitsBeforeSpawn = new();

    // Off unless UserData/FAProbe.flag exists on this PC (checked once at start). Put the flag on ONE PC only (the lobby host online):
    // every PC with the flag spawns and orders units. UserData/FAProbe-botai.flag also sets AiConfig.IsBotAIEnabledInScenario at load.
    static CommanderProbe inst; static bool checkedFlag;
    internal static void Tick()
    {
        if (!checkedFlag)
        {
            checkedFlag = true;
            bool on = System.IO.File.Exists(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FAProbe.flag"));
            Log(on ? "installed and ON (UserData/FAProbe.flag): no hooks; reads game state and calls EcsEventBus delegates; runs once per battle"
                   : "installed, off (no UserData/FAProbe.flag)");
            if (on) inst = new CommanderProbe();
        }
        inst?.Update();
    }

    void Update()
    {
        if (stopped && sc == null) return;
        float now = Time.realtimeSinceStartup; if (now < nextPoll) return; nextPoll = now + 1f;
        try { Tick(now); }
        catch (Exception e) { Log($"ERROR step {step}: {e}"); stopped = true; }
    }

    void Tick(float now)
    {
        if (sc == null || sc.Pointer == IntPtr.Zero || !sc.Loaded)
        {
            GameServices.TryGetService<ScenarioController>(out var s, false);
            if (s == null || !s.Loaded) { if (sc != null) { Log("battle ended / scenario unloaded"); } sc = null; return; }
            if (s.Pointer == scPtr) return;               // same battle, already finished or stopped
            sc = s; scPtr = s.Pointer; seenAt = now; step = 0; stopped = false; orderedUnits.Clear(); botUid = humanUid = -1;
            Log($"scenario loaded: {sc.ScenarioData?.FileName}; IsBotAIEnabledInScenario={AiConfig.IsBotAIEnabledInScenario}");
            if (FreedomArrow.VsAiLobby.IsTwin(sc.ScenarioData?.FileName ?? "")) { Log("vs AI map: the FA Commander plays the bots; probe off for this battle"); stopped = true; return; }   // dev.9 test: a leftover flag ran it beside the Commander
            if (Environment.GetEnvironmentVariable("FA_PROBE_BOTAI") == "1" || System.IO.File.Exists(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FAProbe-botai.flag")))
            { AiConfig.IsBotAIEnabledInScenario = true; Log("P3 test: IsBotAIEnabledInScenario set to true at scenario load"); }
        }
        if (stopped) return;
        float t = now - seenAt;
        var bus = sc._eventBus; var session = sc._gameSession;
        if (bus == null || session == null) { Log("no event bus or session in ScenarioController; stop"); stopped = true; return; }

        if (step == 0 && t > 20f) { Inventory(bus, session); step = 1; }
        else if (step == 1)
        {
            bool paused = true; try { paused = bus.Gameplay.GetGameOnPause.Invoke(); } catch { paused = session.IsPaused; }
            if (paused) { liveAt = -1f; return; }
            if (liveAt < 0f) { liveAt = t; Log($"battle running at t+{t:0}s"); }
            if (t - liveAt > 20f) { Spawn(bus, session); step = 2; spawnTime = t; }
        }
        else if (step == 2 && t > spawnTime + 15f) { CheckSpawn(bus); step = 3; }
        else if (step == 3) { Order(bus); step = 4; spawnTime = t; }
        else if (step == 4)
        {
            if (((int)t) % 10 == 0) Watch(bus, t - spawnTime);
            if (t - spawnTime > 480f) { Groups("end"); Log("done: all steps ran"); step = 5; stopped = true; }
        }
    }

    // ---- P3/P4 + players and zones ----
    void Inventory(EcsEventBus bus, GameSessionContext session)
    {
        Log($"P3 AiConfig.IsBotAIEnabledInScenario={AiConfig.IsBotAIEnabledInScenario}");
        foreach (var kv in session._players)
        {
            var p = kv.Value; if (p == null) continue;
            float money = -1f; try { money = bus.Gameplay.GetMoney.Invoke(p.UID); } catch (Exception e) { Log("GetMoney failed: " + e.Message); }
            Log($"player uid={p.UID} name='{p.PlayerName}' bot={p.IsBot} side={p.TeamSide} teamUid={p.TeamUid} money={money:0}");
            if (p.IsBot && (botUid < 0 || (p.TeamSide.ToString() == "Bravo" && botSide != "Bravo"))) { botUid = p.UID; botTeamUid = p.TeamUid; botSide = p.TeamSide.ToString(); }
            if (!p.IsBot && humanUid < 0) { humanUid = p.UID; humanTeamUid = p.TeamUid; }
        }
        if (session.CurrentPlayer != null) { humanUid = session.CurrentPlayer.UID; humanTeamUid = session.CurrentPlayer.TeamUid; }
        if (botUid < 0) { Log("no bot in this battle; stop"); stopped = true; return; }
        GameServices.TryGetService<DataBaseService>(out var db, false);
        foreach (int uid in new[] { botUid, humanUid })
        {
            if (!SharedPlayerDeck.TryGetDeck(uid, out var deck) || deck == null) { Log($"P4 player {uid}: no deck"); continue; }
            int cards = 0, read = 0;
            foreach (var pair in deck.GetSlots)
                foreach (var slot in pair.Value ?? new Il2CppReferenceArray<DeckSlotModel>(0))
                {
                    if (slot == null || !slot.IsValid) continue; cards++;
                    var u = db?.GetUnitById(slot.UnitID, false); if (u == null) continue; read++;
                    if (read <= 60) Log($"P4 card player={uid} cat={pair.Key} unit={u.Id} '{u.Name}' cost={u.Cost} type={u.Type} role={u.Role} seats={u.InfantrySlots} count={slot.Count} mods={slot.ModList?.Count ?? 0} transport={(slot.IsValidTransport ? slot.TransportID : 0)}x{slot.TransportCount}");
                }
            Log($"P4 player {uid} deck '{deck.Name}' country={deck.CountryID} specs={deck.Spec1ID}/{deck.Spec2ID}: {read}/{cards} cards read from the database");
        }
        foreach (var z in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript>())
        {
            var d = z.Data; if (d == null) continue;
            Log($"zone uid={d.UID} '{d.HUDText}' pos={z.transform.position} status={z.CaptureStatus} by={(z.CapturedBy != null ? z.CapturedBy.UID : 0)}");
        }
        Groups("start");
    }

    static Il2CppSystem.Collections.Generic.List<T> L<T>(Il2CppSystem.Collections.Generic.IReadOnlyList<T> x) => x?.TryCast<Il2CppSystem.Collections.Generic.List<T>>();
    void Groups(string when)
    {
        var ga = L(AiTargetDetectionSystem.GroupsAlpha); var gb = L(AiTargetDetectionSystem.GroupsBravo);
        var ca = L(AiTargetDetectionSystem.CBTargetsAlpha); var cb = L(AiTargetDetectionSystem.CBTargetsBravo);
        string first = "";
        if (gb != null && gb.Count > 0) first = $" firstBravoGroup centre={gb[0].Center} cost={gb[0].GroupCost} units={gb[0].Entities.Count}";
        if (ga != null && ga.Count > 0) first += $" firstAlphaGroup centre={ga[0].Center} cost={ga[0].GroupCost} units={ga[0].Entities.Count}";
        Log($"P3 groups {when}: alpha={ga?.Count ?? -1} bravo={gb?.Count ?? -1} cbAlpha={ca?.Count ?? -1} cbBravo={cb?.Count ?? -1}{first}");
    }

    // ---- P2 ----
    void Spawn(EcsEventBus bus, GameSessionContext session)
    {
        unitsBeforeSpawn = Units(bus, botUid).ToHashSet();
        Log($"P2 bot {botUid} units before spawn: {unitsBeforeSpawn.Count}; money={bus.Gameplay.GetMoney.Invoke(botUid):0}");
        GameServices.TryGetService<DataBaseService>(out var db, false);
        foreach (var (uid, team, n) in new[] { (botUid, botTeamUid, 5), (humanUid, humanTeamUid, 2) })
        {
            if (uid < 0) continue;
            if (!SharedPlayerDeck.TryGetDeck(uid, out var deck) || deck == null)
            {
                if (!SharedPlayerDeck.TryGetDeck(humanUid, out deck) || deck == null) { Log($"P2 player {uid}: no deck, no spawn"); continue; }
                Log($"P2 player {uid} has no deck of its own; using the human's deck for the test spawn");
            }
            int spawn = SpawnPointFor(team); picked.Clear();
            var units = new Il2CppSystem.Collections.Generic.List<UnitModData>(); int cost = 0;
            foreach (var pair in deck.GetSlots)
            {
                if (pair.Key != UnitCategoryType.Vehicles && pair.Key != UnitCategoryType.Infantry && pair.Key != UnitCategoryType.Support) continue;
                foreach (var slot in pair.Value)
                {
                    if (slot == null || !slot.IsValid || units.Count >= n) continue;
                    var u = db?.GetUnitById(slot.UnitID, false); if (u == null) continue;
                    string want = Want(uid, u); if (want == null) continue;
                    picked.Add(want); roleOf[(uid, units.Count)] = want;
                    var m = Make(slot.UnitID, slot.Category, slot.UnitSkinId, slot.ModList); cost += u.Cost;
                    if (slot.IsValidTransport && slot.TransportCount > 0)
                    {
                        var t = db.GetUnitById(slot.TransportID, false);
                        if (t != null) { var tm = Make(slot.TransportID, t.CategoryType, slot.TransportSkinId, slot.TransportModList); tm.Cargo.Slots.Add(m); m = tm; cost += t.Cost; }
                    }
                    units.Add(m);
                }
            }
            UnitModDataSpawnedDel cb = null;
            try { cb = SpawnSink(uid); } catch (Exception e) { Log("Spawned callback not made: " + e.Message); }
            var data = new SpawnMultipleUnitsData { Spawned = cb, UnitsToSpawn = units, OwnerPlayerUID = uid, SpawnPointUID = spawn, UnitGroup = "FAPROBE" + uid, CargoUnitGroup = "FAPROBEC" + uid, IsPartOfDeck = false };
            float before = bus.Gameplay.GetMoney.Invoke(uid);
            bus.Gameplay.SpawnMultiUnits.Invoke(data);
            bus.Gameplay.AddMoney.Invoke(uid, -cost);
            Log($"P2 spawn requested player={uid} spawnPoint={spawn} units={units.Count} [{string.Join(",", Enumerable.Range(0, units.Count).Select(i => units[i].UnitID))}] baseCost={cost} money {before:0} -> {bus.Gameplay.GetMoney.Invoke(uid):0}");
        }
    }

    public delegate void SpawnedFn(IntPtr entity, int uid);
    static readonly List<int> spawnedUids = new();
    static void OnSpawned(IntPtr entity, int uid) { spawnedUids.Add(uid); if (spawnedUids.Count <= 5) Log($"P2 spawned callback uid={uid}"); }

    readonly List<string> picked = new(); readonly Dictionary<(int, int), string> roleOf = new();
    // bot: 2 tanks, 1 APC with seats, 1 infantry squad (to test LoadInTransport); human: 2 tanks (an enemy to detect)
    string Want(int uid, Units u)
    {
        string k = (u.Role.ToString() == "Mortar" || u.Role.ToString() == "MLRS") ? "arty" : u.Type == UnitType.Infantry ? "inf" : u.Role.ToString() == "Tank" ? "tank" : (u.Type == UnitType.Vehicle && u.InfantrySlots >= 6 && u.CategoryType == UnitCategoryType.Vehicles) ? "apc" : null;
        if (k == null) return null;
        int have = picked.Count(x => x == k);
        if (uid == humanUid) return k == "tank" && have < 2 ? k : null;
        return (k == "tank" && have < 2) || (k != "tank" && have < 1) ? k : null;
    }
    Vector3 spawnPos;

    // The spawn service calls data.Spawned for every unit without a null check (ScenarioSpawnService InternalSpawned, read from
    // GameAssembly 1.5.0). Il2CppInterop cannot wrap a managed method with an "in Entity" parameter, so the callback is the game's own
    // NodeSpawnMultiUnits.OnSpawned on a spare node object: with Units set and Assign false it only adds the new unit's UID to Units.
    readonly Dictionary<int, NodeSpawnMultiUnits> sinks = new();
    UnitModDataSpawnedDel SpawnSink(int player)
    {
        var node = new NodeSpawnMultiUnits(); node.Units = new Il2CppBrokenArrow.ScriptEngine.Editor.Properties.UnitObject(0); node.Assign = false;
        var f = typeof(NodeSpawnMultiUnits).GetField("NativeMethodInfoPtr_OnSpawned_Private_Void_byref_Entity_Int32_0", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                ?? throw new MissingFieldException("NodeSpawnMultiUnits.OnSpawned method info");
        sinks[player] = node;
        return new UnitModDataSpawnedDel(node, (IntPtr)f.GetValue(null));
    }
    List<int> Sunk(int player) { var r = new List<int>(); if (sinks.TryGetValue(player, out var n) && n.Units != null) { var l = L(n.Units.GetList); if (l != null) foreach (var x in l) r.Add(x); } return r; }

    void CheckSpawn(EcsEventBus bus)
    {
        var now = Units(bus, botUid);
        var fresh = now.Where(u => !unitsBeforeSpawn.Contains(u)).ToList();
        Log($"P2 result: bot units {unitsBeforeSpawn.Count} -> {now.Count} ({fresh.Count} new); group FAPROBE units={Units(bus, botUid, "FAPROBE" + botUid).Count}");
        var team = new CountUnitsData { WithTeamUID = botTeamUid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None };
        var tr = bus.Gameplay.CountUnits.Invoke(ref team);
        var sunk = Sunk(botUid);
        Log($"P2 spawned UIDs via callback: bot [{string.Join(",", sunk)}] human [{string.Join(",", Sunk(humanUid))}]; team {botTeamUid} units by CountUnits={(tr == null ? -1 : tr.Count)}");
        orderedUnits.Clear(); orderedUnits.AddRange(now.Count > 0 ? now : sunk);
        Groups("after spawn");
    }

    // ---- P1 ----
    void Order(EcsEventBus bus)
    {
        var bot = Sunk(botUid); var hum = Sunk(humanUid);
        if (bot.Count == 0) { Log("P1 skipped: the bot has no units to order"); return; }
        spawnPos = SpawnPos(SpawnPointFor(botTeamUid));
        Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript best = null; float bd = 1e9f;
        foreach (var z in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript>())
        {
            if (z.CapturedBy != null && z.CapturedBy.UID == botTeamUid) continue;
            float d = Vector3.Distance(z.transform.position, spawnPos);   // nearest zone not ours
            if (d < bd) { best = z; bd = d; }
        }
        if (best == null) { Log("P1 skipped: no zone to take"); return; }
        targetPos = best.transform.position; targetZoneUid = best.Data.UID; targetZoneName = best.Data.HUDText;
        // spawn order = pick order: index -> role
        var tanks = new List<int>(); var mounted = new List<int>();
        for (int i = 0; i < bot.Count; i++) { roleOf.TryGetValue((botUid, i), out var r); if (r == "tank") tanks.Add(bot[i]); else if (r != "arty") mounted.Add(bot[i]); }
        if (tanks.Count == 0) { tanks.AddRange(mounted); mounted.Clear(); }
        var cap = new CaptureZoneData { ObjectiveZoneUID = targetZoneUid, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
            UnitList = IntList(tanks).TryCast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(), AggressiveRadius = new AggressiveRadiusData(600, 600, 0) };
        bus.Commands.CaptureObjective.Invoke(cap);
        Log($"P1 CaptureObjective sent: tanks [{string.Join(",", tanks)}] -> zone {targetZoneUid} '{targetZoneName}' at {targetPos}, {bd:0} m from the bot spawn {spawnPos}");
        if (mounted.Count > 0) Move(bus, mounted, targetPos + new Vector3(150, 0, 150), "bot APC + infantry (LoadInTransport)");
        if (hum.Count > 0) Move(bus, hum, targetPos - new Vector3(150, 0, 150), "player tanks (enemy for detection)");
    }

    void Move(EcsEventBus bus, List<int> who, Vector3 to, string what)
    {
        var mv = new MoveComplexData { TargetVector = to, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive,
            TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.UnloadWhenEngaged, AtDestination = NodeAtDestinationAction.UnloadAndEnterRandomBuildings,
            ErrorRadius = 50f, LimitSpeed = true, UnitList = IntList(who).TryCast<Il2CppSystem.Collections.Generic.IReadOnlyList<int>>(), AggressiveRadius = new AggressiveRadiusData(500, 500, 0), NodeID = -9001 };
        bus.Commands.MoveComplex.Invoke(mv);
        Log($"P1 MoveComplex sent: {what} [{string.Join(",", who)}] -> {to} (Fast, load into transport, unload when engaged, enter buildings)");
    }

    void Watch(EcsEventBus bus, float since)
    {
        int all = Units(bus, botUid).Count, atSpawn = Units(bus, botUid, null, spawnPos, 400f).Count;
        var rings = string.Join(" ", new[] { 300f, 1000f, 2000f, 3000f }.Select(r => $"<{r:0}m:{Units(bus, botUid, null, targetPos, r).Count}"));
        int humNear = Units(bus, humanUid, null, targetPos, 1000f).Count, humAll = Units(bus, humanUid).Count;
        int cargo = 0; { var q = new CountUnitsData { WithPlayerUID = botUid, WithGroup = "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = true }; var r = bus.Gameplay.CountUnits.Invoke(ref q); cargo = (r == null ? 0 : r.Count) - all; }
        string status = "";
        foreach (var z in UnityEngine.Object.FindObjectsOfType<Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone.ObjectiveZoneScript>())
            if (z.Data != null && z.Data.UID == targetZoneUid) status = $"{z.CaptureStatus} by={(z.CapturedBy != null ? z.CapturedBy.UID : 0)}";
        Log($"P1 t+{since:0}s bot: {all} units, {atSpawn} still at spawn, {cargo} carried, near '{targetZoneName}' {rings}; player {humNear}/{humAll} within 1 km; zone {status}");
        if (((int)since) % 60 < 10) Groups($"t+{since:0}");
    }

    // ---- helpers ----
    List<int> Units(EcsEventBus bus, int player, string group = null, Vector3? around = null, float radius = 0f)
    {
        var q = new CountUnitsData { WithPlayerUID = player, WithGroup = group ?? "", CategoryFilter = UnitCategoryType.None, UnitTypeFilter = UnitType.None, IncludeCargo = false, IncludeHidden = false };
        if (around.HasValue) { q.AroundPos = around.Value; q.AroundPosRadius = radius; }
        var r = bus.Gameplay.CountUnits.Invoke(ref q);
        var list = new List<int>(); if (r != null) foreach (var x in r) list.Add(x);
        return list;
    }

    int SpawnPointFor(int teamUid)
    {
        int first = 0;
        foreach (var o in sc.ScenarioData._allObjects.Values)
        {
            if (o == null || o.OwnType != MEObjectTypeEnum.SpawnPoint) continue;
            var sp = o.TryCast<SpawnPointData>(); if (sp == null) continue;
            if (first == 0) first = o.UID;
            if (sp.Team != null && sp.Team.DataUID == teamUid) return o.UID;
        }
        Log($"no spawn point linked to team {teamUid}; using first spawn point {first}");
        return first;
    }

    Vector3 SpawnPos(int uid)
    {
        foreach (var o in sc.ScenarioData._allObjects.Values)
            if (o != null && o.UID == uid) { var v = o.TryCast<SpawnPointData>(); if (v != null) return new Vector3(v.Pos.X, v.Pos.Y, v.Pos.Z); }
        return Vector3.zero;
    }

    static Il2CppSystem.Collections.Generic.List<int> IntList(List<int> xs)
    { var l = new Il2CppSystem.Collections.Generic.List<int>(); foreach (var x in xs) l.Add(x); return l; }

    static UnitModData Make(int id, UnitCategoryType cat, int skin, Il2CppSystem.Collections.Generic.List<DeckModData> mods)
    {
        var u = new UnitModData { UnitID = id, Category = cat, SkinId = skin, Items = new Il2CppSystem.Collections.Generic.List<ModDataItem>(), Cargo = new CargoData { Slots = new Il2CppSystem.Collections.Generic.List<UnitModData>() } };
        if (mods != null) foreach (var m in mods) if (m != null) u.Items.Add(new ModDataItem(m.ModID, m.OptionID));
        return u;
    }
}

// FA Commander: the direct orders of the server, the game side (AiDirect.cs has what they say and why). Every order is one command the Commander gives anyway, to the units the server names.
// The lock (Virgil, NOTE139 1c): a unit under a direct order takes no other order of the Commander until that order is done, its time is over, the unit is lost or it is released. The unit leaves the Commander's books (Unbook) and his loops pass
// it by (Locked); every command goes through one of the functions below, which take locked units out of it and count who tried (direct_blocked_<caller>). Left on: radars and artillery auto-fire (a state, no order) and the guard against flying
// into the ground. What the game does by itself is not ours to stop: its own smoke, its choice of targets, panic, a plane without fuel.
// Logs: each order when it comes and what became of it; its first error, then it is off for the match and all units are free.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Role = FreedomArrow.AiRole;
using Uids = Il2CppSystem.Collections.Generic.IReadOnlyList<int>;
namespace FreedomArrow;

internal static partial class Commander
{
    // Rounds: what a plane had to drop; First: when the first round went; Air: it was a plane
    sealed class Hold { public string Id = "", Do = ""; public Bot B; public float At, Until, First = -1f; public Vector3 To; public bool Way, Air, Silent, Quiet, High; public int Zone = -1, Target = -1, Rounds = -1; public Vector3 Seen; }
    static readonly Dictionary<int, Hold> locks = new(); static readonly Dictionary<string, DirectJob> jobs = new(); static readonly Dictionary<int, string> mending = new(); static readonly HashSet<string> untested = new();
    static bool directNow, directOff; static int directLogs, blockLogs; static float beatAt; static Task<string> beat; static int beatTold, beatCleared; static Func<string, Task<string>> askDirect;

    // ---- the lock ----
    static bool Locked(int u) => locks.Count > 0 && locks.ContainsKey(u);
    static bool HeldOne(int u, [CallerMemberName] string by = "")
    {
        if (locks.Count == 0 || directNow || !locks.TryGetValue(u, out var h)) return false; S(h.B, "direct_blocked"); S(h.B, "direct_blocked_" + by); if (Few(blockLogs++, 60)) Log($"bot {h.B.Uid}: {by} wanted unit {u}, which is under direct order {h.Id} ({h.Do}): not given"); return true;
    }
    // takes the locked units out of an order; true: nobody is left in it
    static bool Held(Uids list, string by)
    {
        if (locks.Count == 0 || directNow || list == null) return false; var l = list.TryCast<Il2CppSystem.Collections.Generic.List<int>>(); if (l == null || l.Count == 0) return false;
        for (int i = l.Count - 1; i >= 0; i--) if (HeldOne(l[i], by)) l.RemoveAt(i); return l.Count == 0;
    }
    // SightWatch: bots' units of a blind side that hold fire without an order of the server
    internal static int FreeSide(string side, Il2CppDefaultEcs.EntitySet set)
    {
        var l = new List<int>(); var bus = theBus; if (bus == null) return 0;
        if (bots.Any(b => b.Side == side)) foreach (var (u, x) in entByUid)
        {
            var e = x; if (!e.IsAlive || !e.Has<Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components.HoldFireComponent>() || locks.TryGetValue(u, out var h) && h.Quiet) continue;
            if (Info(e, System.Runtime.CompilerServices.Unsafe.As<Il2CppDefaultEcs.Entity, long>(ref e)).side == side && NativeEcs.Read<Il2CppBrokenArrow.Shared.Ecs.Components.UnitComponent>(e)?.Owner?.TryCast<Il2CppBrokenArrow.Client.Ecs.Utils.PlayerInfo>()?.IsBot == true) l.Add(u);
        }
        if (l.Count > 0) bus.Commands.HoldFireCommand.Invoke(Ints(l), false); return l.Count;
    }
    static void CmdDrive(EcsEventBus bus, MoveComplexData d, [CallerMemberName] string by = "") { if (Held(d.UnitList, by)) return; TripDriven(d.UnitList, d.TargetVector, by); bus.Commands.MoveComplex.Invoke(d); }
    static void CmdUnload(EcsEventBus bus, UnloadCommandData d, [CallerMemberName] string by = "") { if (!Held(d.UnitsList, by)) bus.Commands.UnloadCommand.Invoke(d); }
    static void CmdRefund(EcsEventBus bus, NodeRefundData d, [CallerMemberName] string by = "") { if (!Held(d.UnitList, by)) bus.Commands.RefundCommand.Invoke(d); }
    static void CmdAir(EcsEventBus bus, NodeAirstrikeData d, [CallerMemberName] string by = "") { if (!Held(d.UnitList, by)) bus.Commands.AirstrikeCommand.Invoke(d); }
    static void CmdPrecise(EcsEventBus bus, NodePrecisionStrikeCommandData d, [CallerMemberName] string by = "") { if (!Held(d.UnitList, by)) bus.Commands.PrecisionStrikeCommand.Invoke(d); }
    static void CmdFire(EcsEventBus bus, FireMissionPointData d, [CallerMemberName] string by = "") { if (!Held(d.UnitsList, by)) bus.Commands.FireMissionPointTarget.Invoke(d, out _); }
    static void CmdWall(EcsEventBus bus, FireMissionCreepingData d, [CallerMemberName] string by = "") { if (!Held(d.UnitsList, by)) bus.Commands.FireMissionCreeping.Invoke(d, out _, out _); }
    static void CmdHeight(EcsEventBus bus, AltitudeChangeData d, [CallerMemberName] string by = "") { if (by == nameof(PlaneGuard) || !Held(d.UnitsUIDs, by)) bus.Commands.ChangeAltitudeCommand.Invoke(d); }
    static void CmdCapture(EcsEventBus bus, CaptureZoneData d, [CallerMemberName] string by = "") { if (!Held(d.UnitList, by)) bus.Commands.CaptureObjective.Invoke(d); }
    static void CmdAbility(EcsEventBus bus, Uids units, NodeAbilityEnum what, bool on, bool third = true, [CallerMemberName] string by = "")
    {
        if (what is not (NodeAbilityEnum.Radar or NodeAbilityEnum.ArtilleryAutofire) && Held(units, by)) return; bus.Gameplay.UnitAbility.Invoke(units, 0, "", what, on, third);
    }

    // a unit leaves every book of the Commander, so that no rule waits for it or thinks it is on its way
    static void Unbook(Bot b, int u)
    {
        foreach (var f in b.Forces) { f.Units.Remove(u); f.Riders.Remove(u); } foreach (var g in b.Army.G) { g.Wave.Remove(u); g.Last.Remove(u); g.Post.Remove(u); g.Slot.Remove(u); }
        b.Retreating.Remove(u); b.Rearming.Remove(u); b.RepairAt.Remove(u); b.RepairArrive.Remove(u); b.RepairBestHp.Remove(u); b.RepairProgressAt.Remove(u); b.Pickup.Remove(u); b.PickupFollow.Remove(u); b.DropAt.Remove(u); b.UnloadAt.Remove(u); b.Watch.Remove(u); b.Garrison.Remove(u); b.Cover.Remove(u); b.PullBack.Remove(u); b.TruckHold.Remove(u); b.SupplyTo.Remove(u);
        foreach (var z in b.Cappers.Where(c => c.Value.u == u).Select(c => c.Key).ToList()) b.Cappers.Remove(z); if (b.Raid != null && (b.Raid.Car == u || b.Raid.Escort == u || b.Raid.Men.Contains(u))) b.Raid = null;
        onWay.Remove(u); intents.Remove(u); saving.Remove(u); sorties.Remove(u); bombRuns.Remove(u); climb.Remove(u); heightAt.Remove(u); mending.Remove(u); airHalt.Remove(u);
    }
    // back to the Commander, as a unit that comes from its repair
    static void Free(int u)
    {
        if (!locks.Remove(u, out var h)) return; var b = h.B; if (h.Quiet) try { theBus.Commands.HoldFireCommand.Invoke(Ints(new List<int> { u }), false); } catch (Exception x) { Err("free fire", x); }
        if (!b.Units.TryGetValue(u, out var r) || b.Scouts.ContainsKey(u) || b.AaHelis.Contains(u) || b.Retreating.ContainsKey(u) || b.Forces.Any(f => f.Units.Contains(u) || f.Riders.Contains(u))) return;
        var tf = new TaskForce { Kind = r, Support = r is Role.Arty or Role.AA or Role.Supply, StageAt = Time.unscaledTime, Front = AiRules.FrontAa.On(b.Group.Plus) && r == Role.AA && !b.LrSam.Contains(u) && !b.StaticRadar.Contains(u) && !b.Spaag.Contains(u) }; tf.Units.Add(u); b.Forces.Add(tf);
    }
    static IEnumerable<TaskForce> LockedPlanes(Bot b) { foreach (var (u, h) in locks) if (h.B == b && h.Air) { var tf = new TaskForce { Kind = Role.Air }; tf.Units.Add(u); yield return tf; } }
    static void DirectReset() { locks.Clear(); jobs.Clear(); mending.Clear(); untested.Clear(); directNow = directOff = false; directLogs = blockLogs = 0; beat = null; beatAt = 0f; TowReset(); }
    static void DirectSay(string s) { if (Few(directLogs++, 400)) Log("direct " + s); }

    // ---- once a second ----
    static void Direct(EcsEventBus bus, float now, float age)
    {
        if (llm == null || directOff || age < 0f) return; var box = llm.Box;
        if (box.Orders.Count == 0 && box.Waves.Count == 0 && box.Assigns.Count == 0 && locks.Count == 0 && jobs.Count == 0 && box.Beat <= 0f && beat == null) return;
        try
        {
            theBus = bus; plusNow = true; directNow = true;
            Beat(now, age, box);
            foreach (var o in box.Orders.ToList()) { box.Orders.Remove(o); Start(bus, o, now); }
            foreach (var w in box.Waves) { var g = GroupOf(w.Group, out var b); if (g == null) Told(w.Id, "wave", "refused", $"no group {w.Group}"); else { g.WaveNow = w.Share; g.WaveId = w.Id; } } box.Waves.Clear();
            foreach (var g in bots.Where(b => b.Side == llmSide).SelectMany(b => b.Army.G)) if (g.WaveSaid != null) { Told(g.WaveSaid.Value.id, "wave", g.WaveSaid.Value.ok ? "done" : "refused", g.WaveSaid.Value.what); g.WaveSaid = null; }
            foreach (var a in box.Assigns) Assigned(a); box.Assigns.Clear();
            Holds(bus, now);
            foreach (var j in jobs.Values.Where(j => j.Left <= 0).ToList()) { jobs.Remove(j.Id); Told(j.Id, j.Do, j.State, j.Why); }
        }
        catch (Exception e) { directOff = true; Err("direct orders, off for this match", e); foreach (int u in locks.Keys.ToList()) try { Free(u); } catch { } locks.Clear(); foreach (var j in jobs.Values) llm.Outcomes.Add((j.Id, "refused", "direct orders failed in the game, off for this match")); jobs.Clear(); }
        finally { directNow = false; }
    }
    static void Told(string id, string what, string state, string why) { llm.Outcomes.Add((id, state, why)); var b = bots.FirstOrDefault(b => b.Side == llmSide); if (b != null) S(b, state == "refused" ? "direct_refused" : "direct_" + state); DirectSay($"{id} {what}: {state}{(why == "" ? "" : ", " + why)}"); }
    static BattleGroup GroupOf(string s, out Bot b) { b = null; if (!DirectBox.Group(s, out int uid, out int part)) return null; b = bots.FirstOrDefault(o => o.Uid == uid && o.Side == llmSide); return b != null && b.Army.Live(part) ? b.Army.G[part] : null; }
    static Bot OwnerOf(int u) => bots.FirstOrDefault(b => b.Side == llmSide && b.Units.ContainsKey(u));

    // the units of an order. Named one by one: each is answered for; by group, bot or all: those that can do it
    static List<(Bot b, int u)> Chosen(DirectOrder o, DirectJob j)
    {
        var l = new List<(Bot, int)>();
        if (o.Units.Count > 0) { foreach (int u in o.Units) { var b = OwnerOf(u); j.Total++; if (b == null) j.Not.Add($"uid {u}: not ours or dead"); else l.Add((b, u)); } return l; }
        bool Can(Bot b, int u)
        {
            var r = b.Units[u]; if (r is Role.Other or Role.AirAssault) return false; if (Aboard(u) && o.Do != "release") return false; bool air = r is Role.Air or Role.Heli;
            return o.Do switch { "fire" => r == Role.Arty, "strike" => r == Role.Air, "fly" or "altitude" => air, "home" or "refund" => r == Role.Air, "reverse" => !air && !b.Infantry.Contains(u), "unload" => aboard.ContainsValue(u), "board" => b.Infantry.Contains(u), "smoke" => !air && SmokeLeft(u) != 0, "release" => Locked(u), "move" or "move_fast" => r != Role.Air && (r != Role.Supply || o.Kind != ""), "attack_move" or "capture" or "repair" => r is not (Role.Air or Role.Supply), _ => r != Role.Supply };
        }
        if (o.Group != "") { var g = GroupOf(o.Group, out var b); if (g == null) { j.Not.Add($"no group {o.Group}"); j.Total++; return l; } var ground = b.Forces.Where(f => !f.Support && f.Kind is not (Role.Heli or Role.Air or Role.AirAssault)).SelectMany(f => f.Units).ToHashSet(); l.AddRange(b.Units.Keys.Where(u => b.Army.Of(u) == g.Part && (ground.Contains(u) || Locked(u) && b.Units[u] is not (Role.Air or Role.Heli or Role.Arty or Role.AA)) && Can(b, u) && (o.Kind == "" || KindsOf(b, u).Contains(o.Kind))).Select(u => (b, u))); }
        else if (o.Kind != "") foreach (var b in bots.Where(b => b.Side == llmSide && (o.Bot < 0 || b.Uid == o.Bot))) l.AddRange(b.Units.Keys.Where(u => Can(b, u) && KindsOf(b, u).Contains(o.Kind)).Select(u => (b, u)));
        else foreach (var b in bots.Where(b => b.Side == llmSide && (o.All || b.Uid == o.Bot))) l.AddRange(b.Units.Keys.Where(u => Can(b, u)).Select(u => (b, u)));
        j.Total += l.Count; if (l.Count == 0) { j.Not.Add("no unit there can do it"); j.Total++; } return l;
    }
    static int SmokeLeft(int u)
    {
        try { if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) return -1; return e.Has<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>() ? NativeEcs.EncodedInt<Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components.SmokeAbilityComponent>(e, "CurrentAmmoQuantity") : 0; } catch { return -1; }
    }
    static void Start(EcsEventBus bus, DirectOrder o, float now)
    {
        var j = new DirectJob { Id = o.Id, Do = o.Do }; jobs[o.Id] = j; var l = Chosen(o, j); var a = bots.First(b => b.Side == llmSide); S(a, "direct_orders");
        ObjectiveZoneScript zone = o.Zone == "" ? null : zones.FirstOrDefault(z => z != null && z.Data != null && string.Equals(z.Data.HUDText, o.Zone, StringComparison.OrdinalIgnoreCase)); Seen foe = o.Target < 0 || o.Do == "board" ? null : Known2(a).Concat(Helos(a)).Concat(jets.TryGetValue(a.Side, out var sky) ? sky.Values : Enumerable.Empty<Seen>()).FirstOrDefault(e => e.Uid == o.Target);
        string no = o.Zone != "" && zone == null ? $"no zone {o.Zone}" : o.Target >= 0 && o.Do != "board" && foe == null ? $"target {o.Target} is not seen" : ""; if (no != "") { foreach (var _ in l) j.Not.Add(no); DirectSay($"{o.Id} {o.Do}: {no}"); return; }
        if ((o.Kind != "" || o.Id.StartsWith("his")) && foe == null && zone != null && o.Do is "fire" or "strike") foe = Known2(a).Where(e => now - e.T < 75f && Flat(e.At, zone.transform.position) < 700f).OrderByDescending(e => e.Cost).ThenBy(e => now - e.T).FirstOrDefault();   // a zone: the dearest enemy known there, else its middle
        if (o.Kind != "" || o.Id.StartsWith("his")) { S(a, "his_direct"); S(a, "his_direct_" + o.Do); }
        var place = foe != null ? foe.At : zone != null ? zone.transform.position : o.Point ? new Vector3(o.X, a.Spawn.y, o.Z) : Vector3.zero;
        DirectSay($"{o.Id} {o.Do}: {l.Count} unit(s) [{string.Join(",", l.Take(20).Select(x => x.u))}]{(place == Vector3.zero ? "" : $" at {place.x:0},{place.z:0}")}{(foe != null ? $", target {o.Target}" : "")}, for {o.For:0} s{(o.Do is "fire" or "strike" ? AimedAt(a, place, 130f, now) : "")}");
        if (o.Do is "stop" or "hold_fire" or "free_fire" && untested.Add(o.Do)) DirectSay($"{o.Do} is UNTESTED in the game: first use");
        if (o.Do == "board") { Board(bus, o, j, l, now); return; }
        // more than one to a point: beside each other, seven in a row, 50 apart
        var mid = Vector3.zero; int k = 0; foreach (var (_, u) in l) { var p = PosOf(u); if (p != Vector3.zero) { mid += p; k++; } } var way = place - (k > 0 ? mid / k : a.Spawn); way.y = 0f; way = way.magnitude < 1f ? Vector3.forward : way.normalized; var side = new Vector3(-way.z, 0f, way.x); int n = 0;
        foreach (var (b, u) in l)
        {
            var to = place; if (l.Count > 1 && o.Do is "move" or "move_fast" or "attack_move" or "reverse" or "fly") to += side * (Beside(n) * 50f) - way * (n / 7 * 60f); n++;
            string bad; try { bad = Do(bus, b, u, o, to, zone, foe, now); } catch (Exception x) { bad = "the game refused it: " + (x.InnerException ?? x).Message.Split('\n')[0]; }
            if (bad == "") { if (!locks.ContainsKey(u) && !mending.ContainsKey(u)) j.Done++; } else j.Not.Add($"uid {u}: {bad}");
        }
    }
    static Hold Take(Bot b, int u, DirectOrder o, float now, Vector3 to = default, bool way = false)
    {
        Drop(u, "another order came"); Unbook(b, u); foreach (int r in aboard.Where(k => k.Value == u).Select(k => k.Key).ToList()) { Drop(r, "its ride got an order"); Unbook(b, r); locks[r] = new Hold { Id = o.Id, Do = o.Do, B = b, At = now, Until = now + o.For, Silent = true }; }
        var h = new Hold { Id = o.Id, Do = o.Do, B = b, At = now, Until = now + o.For, To = to, Way = way, Seen = PosOf(u), Air = b.Units[u] == Role.Air }; locks[u] = h; Note(b, u, "Direct"); lastOrder[u] = ("direct " + o.Id, now, to); S(b, "direct_locked_units"); return h;
    }
    // the unit's order before this one ends here
    static void Drop(int u, string why) { if (locks.Remove(u, out var h) && !h.Silent && jobs.TryGetValue(h.Id, out var j)) j.Cut($"uid {u}: {why}"); if (mending.Remove(u, out string id) && jobs.TryGetValue(id, out var m)) m.Cut($"uid {u}: {why}"); }
    static void End(int u, Hold h, bool ok, string why = "") { if (!h.Silent && jobs.TryGetValue(h.Id, out var j)) { if (ok) j.Done++; else if (why == "") j.Late++; else j.Cut($"uid {u}: {why}"); } Free(u); foreach (int r in locks.Where(k => k.Value.Silent && k.Value.Id == h.Id && aboard.GetValueOrDefault(k.Key) == u).Select(k => k.Key).ToList()) Free(r); }   // and those aboard it

    // one unit, one order: "" = given
    static string Do(EcsEventBus bus, Bot b, int u, DirectOrder o, Vector3 to, ObjectiveZoneScript zone, Seen foe, float now)
    {
        var r = b.Units[u]; bool foot = b.Infantry.Contains(u), heli = r == Role.Heli, plane = r == Role.Air; var one = Ints(new List<int> { u }); if (PosOf(u) == Vector3.zero && !Aboard(u)) return "not on the map"; if (r == Role.AirAssault) return "an air assault flight cannot be ordered";
        if (Aboard(u) && o.Do is not "release") return $"aboard {aboard.GetValueOrDefault(u)}"; string verb = o.Do; if (verb is "move" or "move_fast" or "attack_move" && (heli || plane)) verb = "fly";
        switch (verb)
        {
            case "release": { bool had = Locked(u) || mending.ContainsKey(u); foreach (int x in aboard.Where(k => k.Value == u).Select(k => k.Key).ToList()) { Drop2(x); } Drop2(u); return had ? "" : "under no order"; void Drop2(int x) { if (locks.TryGetValue(x, out var h)) End(x, h, false, "released"); if (mending.Remove(x, out string id) && jobs.TryGetValue(id, out var m)) m.Cut($"uid {x}: released"); } }
            case "move": case "move_fast": case "attack_move":
                Take(b, u, o, now, to, true); MoveS(bus, new MoveSimpleData { TargetVector = to, PathfindingMethod = verb == "move" ? PathfindingMethod.Normal : PathfindingMethod.Fast, RulesOfEngagement = verb == "attack_move" ? RulesOfEngagementEnum.Aggressive : RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = one, AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "", AtDestination = NodeAtDestinationAction.Nothing }); return "";
            case "reverse": if (foot || heli || plane) return "vehicles only"; Take(b, u, o, now, to, true); if (Reverse(u, to)) return ""; locks.Remove(u); return "the game took no reverse order";
            case "stop": Take(b, u, o, now); LeaveWay(bus, u); bus.Commands.CancelUnitCommands.Invoke(one, true); gunHalt.Add(u); return "";
            case "unload": if (!aboard.ContainsValue(u)) return "nobody aboard"; Take(b, u, o, now); CmdUnload(bus, new UnloadCommandData { UnitsList = one, Groups = "", TargetPosTag = 0, Blocking = false, Queue = false, UnloadedUnitsBuffer = new Il2CppSystem.Collections.Generic.List<int>(), AggressiveRadius = new AggressiveRadiusData(0, 0, 0) }); return "";
            case "smoke": if (SmokeLeft(u) == 0) return "no smoke charge"; CmdAbility(bus, one, NodeAbilityEnum.Smoke, true); return "";
            case "repair": if (plane) return "a plane goes home instead"; if (r == Role.Supply) return "a supply truck has no repair"; Drop(u, "another order came"); if (locks.ContainsKey(u)) locks.Remove(u); Unbook(b, u); SendToDepot(bus, b, u, now, true); mending[u] = o.Id; return "";
            case "capture": if (plane || heli) return "ground units only"; Take(b, u, o, now).Zone = zone.Data.UID; GunGoes(u, zone.transform.position, now); bus.Commands.CaptureObjective.Invoke(new CaptureZoneData { ObjectiveZoneUID = zone.Data.UID, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Aggressive, UnitList = one, AggressiveRadius = new AggressiveRadiusData(0, 0, 0) }); return "";
            case "fire":
                { if (r != Role.Arty) return "no artillery"; var (min, max) = o.Smoke ? SmokeReach(b, u) : GunRange(b, u); float d = Flat(PosOf(u), to); if (d < min || d > max) return $"{d:0} away, it reaches {min:0} to {max:0}"; if (GunAmmo(bus, u) is >= 0f and < 1f) return "no shells left"; if (o.Smoke && SmokeRounds(bus, u) <= 0) return "no smoke shells";
                  var salvo = o.Salvo == "long" ? DurationEnum.Long : o.Salvo == "medium" ? DurationEnum.Medium : DurationEnum.Short; var end = new Vector3(o.X2, to.y, o.Z2); if (o.Smoke && o.Wall && (Flat(PosOf(u), end) is var d2 && (d2 < min || d2 > max))) return $"the end of the wall is {d2:0} away, it reaches {min:0} to {max:0}";
                  Take(b, u, o, now).Until = now + Math.Min(o.For, salvo == DurationEnum.Short ? 15f : 60f); if (o.Smoke) { Smoke(bus, b, u, to, o.Wall ? end : to, salvo, now); clouds.Add((o.Wall ? (to + end) / 2f : to, now + AiAdvance.Land(AiFacts.SmokeAim(unitIdOf.GetValueOrDefault(u))), b.Side, b.Uid)); return ""; }
                  CmdFire(bus, new FireMissionPointData { UnitsList = one, GroupName = "", TargetGroupName = "", TargetVector = to, AmmoType = AmmoTypeEnum.Basic, Duration = salvo, Dispersion = 60f, ErrorRadius = 0f, Blocking = false, Queue = false }); GunOrdered(bus, u, now); return ""; }
            case "strike":
                { if (!plane) return "planes only"; if (!entByUid.TryGetValue(u, out var e) || !e.IsAlive) return "not on the map"; var load = BotPlaneGuns.Read(e); if (load.known && !load.bombs && !load.rockets && !load.missile) return "nothing left to drop"; var h = Take(b, u, o, now, to); h.Rounds = load.known ? load.rounds : -1; h.Target = foe?.Uid ?? -1; var tf = new TaskForce { Kind = Role.Air };
                  if (load.guidedBombs) { var run = new BombRun { Points = new() { (foe?.Uid ?? 0, to) }, Aim = to, At = now, Guided = true }; if (Strike(bus, b, tf, u, run)) { bombRuns[u] = run; return ""; } }
                  if (Commander.Drop(bus, b, tf, new List<int> { u }, foe?.Uid ?? 0, to)) return ""; locks.Remove(u); Free2(b, u); return "the game took no strike order"; }
            case "attack": if (plane || r == Role.Supply) return plane ? "planes attack with strike" : "it has no weapon"; Take(b, u, o, now).Target = foe.Uid; GunGoes(u, to, now); gunHalt.Add(u); bus.Commands.AttackEnemy.Invoke(new AttackUnitData { TargetUnitUID = foe.Uid, TargetUnitsList = Ints(new List<int> { foe.Uid }), EnemyGroups = "", UnitList = one, Queue = false, IgnoreFOW = false, ChaseInvisible = false, FastMove = false, MoveAndAttack = true }); return "";
            case "fly": if (!heli && !plane) return "aircraft only"; Take(b, u, o, now, to, true); Fly(bus, new TaskForce(), u, to, 0, 0); return "";
            case "altitude": if (!heli && !plane) return "aircraft only"; Take(b, u, o, now); CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = one, Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = o.To == "high", PlanesToHigh = o.To == "high" }); return "";
            case "home": case "refund":
                if (plane) { Drop(u, "another order came"); Unbook(b, u); var tf = new TaskForce { Kind = Role.Air, StageAt = now }; tf.Units.Add(u); b.Forces.Add(tf); GoHome(bus, b, tf, u, $"ordered by the server ({o.Id})", now); return ""; }
                Take(b, u, o, now); CmdRefund(bus, new NodeRefundData { UnitList = one, GroupName = "", BackToBase = true, Blocking = false, Queue = false }); return "";
            case "hold_fire": Take(b, u, o, now).Quiet = true; bus.Commands.HoldFireCommand.Invoke(one, true); return "";
            case "free_fire": bus.Commands.HoldFireCommand.Invoke(one, false); if (locks.TryGetValue(u, out var q) && q.Quiet) { q.Quiet = false; End(u, q, true); } return "";
        }
        return "unknown order";
        static void Free2(Bot b, int u) { locks[u] = new Hold { B = b, Silent = true }; Free(u); }
    }
    // squads into the ride that is named: a drive with exactly these units, to where the ride stands
    static void Board(EcsEventBus bus, DirectOrder o, DirectJob j, List<(Bot b, int u)> l, float now)
    {
        var b = OwnerOf(o.Target); var at = b == null ? Vector3.zero : PosOf(o.Target); int seats = seatsOf.GetValueOrDefault(o.Target) - aboard.Where(k => k.Value == o.Target).Sum(k => Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(k.Key)))); var go = new List<int>();
        foreach (var (own, u) in l)
        {
            int men = Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u))); string no = b == null || at == Vector3.zero ? $"no ride {o.Target}" : own != b ? "another bot's ride" : !b.Infantry.Contains(u) ? "no squad" : Aboard(u) ? $"aboard {aboard.GetValueOrDefault(u)}" : men > seats ? "no seat left" : ""; if (no != "") { j.Not.Add($"uid {u}: {no}"); continue; }
            seats -= men; go.Add(u); Take(b, u, o, now).Target = o.Target;
        }
        if (go.Count == 0) return; if (!Locked(o.Target)) Take(b, o.Target, o, now).Silent = true;
        MoveC(bus, new MoveComplexData { TargetVector = at, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, TransportBehavior = TransportBehaviorEnum.LoadInTransport, DuringRide = DuringRideEnum.StayLoaded, ErrorRadius = 10f, LimitSpeed = false, UnitList = Ints(go.Append(o.Target).ToList()), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), NodeID = -9160 });
    }
    static void Assigned(DirectAssign a)
    {
        var not = new List<string>(); int n = 0; if (!DirectBox.Group(a.Group, out int uid, out int part) || bots.FirstOrDefault(o => o.Uid == uid && o.Side == llmSide) is not { } b) { Told(a.Id, "assign", "refused", $"no group {a.Group}"); return; }
        var l = a.Units.Where(u => b.Units.TryGetValue(u, out var r) && BotForces.Kinds.Contains(r)).ToList(); foreach (int u in a.Units.Except(l)) not.Add($"uid {u}: no tank, IFV or squad of bot {uid}"); int there = part == 0 ? 99 : b.Units.Count(k => b.Army.Of(k.Key) == part && !l.Contains(k.Key) && BotForces.Kinds.Contains(k.Value));
        if (l.Count > 0 && there + l.Count < BotForces.Least) { Told(a.Id, "assign", "refused", $"a group needs {BotForces.Least} units, {a.Group} would have {there + l.Count}"); return; }
        foreach (int u in l) { b.Army.Put(u, b.Units[u], part); n++; } Told(a.Id, "assign", n > 0 ? "done" : "refused", $"{n} of {a.Units.Count} in {a.Group}{(not.Count > 0 ? "; " + string.Join("; ", not.Take(4)) : "")}");
    }

    // is each order done, late or lost
    static void Holds(EcsEventBus bus, float now)
    {
        foreach (var (u, id) in mending.ToList()) { var b = OwnerOf(u); if (b != null && b.Retreating.ContainsKey(u)) continue; mending.Remove(u); if (jobs.TryGetValue(id, out var j)) { if (b != null) j.Done++; else j.Cut($"uid {u}: lost on its way to the repair"); } }
        foreach (var (u, h) in locks.ToList())
        {
            if (!locks.ContainsKey(u)) continue; var b = h.B;
            if (!b.Units.ContainsKey(u))
            {   // gone: a plane near its spawn was sold, one without fuel went home by itself
                bool sold = h.Do is "home" or "refund"; string why = h.Air && b.PlaneSpawns.Count > 0 && b.PlaneSpawns.Min(s => Flat(s.pos, h.Seen)) < 1500f ? "lost: went home without fuel or was sold" : "lost"; End(u, h, sold, sold ? "" : why); continue;
            }
            var p = PosOf(u); if (p != Vector3.zero) h.Seen = p; bool done = false; string end = "";
            switch (h.Do)
            {
                case "unload": done = !h.Silent && !aboard.ContainsValue(u); break;
                case "board": if (!h.Silent) { done = aboard.GetValueOrDefault(u) == h.Target; if (!done && !b.Units.ContainsKey(h.Target)) end = "its ride is lost"; } else if (!locks.Values.Any(o => o.Id == h.Id && !o.Silent)) done = true; break;
                case "capture": done = zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == h.Zone)?.CapturedBy?.UID == b.TeamUid; break;
                case "fire": done = now >= h.Until; break;
                case "attack": if (now - h.At > 3f && !Known2(b).Any(e => e.Uid == h.Target)) done = true; break;
                case "strike":
                    if (entByUid.TryGetValue(u, out var e) && e.IsAlive)
                    {   // the laser for a guided bomb; home when its rounds are away (Osama 27 Dec 2026: bombs first, then survive)
                        if (!h.High && Flat(p, h.To) < 3000f) { h.High = true; CmdHeight(bus, new AltitudeChangeData { UnitsUIDs = Ints(new List<int> { u }), Group = "", Filter = AltitudeChangeUnitFilter.All, SwitchMode = false, HelicoptersToHigh = false, PlanesToHigh = true }); }   // it drops from high up
                        var load = BotPlaneGuns.Read(e); if (load.guidedBombs) { if (bombRuns.TryGetValue(u, out var run) && !run.Taken && now - run.At > 1f) run.Taken = Striking(u); Lase(b, u, p, load.bombCount, now); } if (load.known && h.Rounds >= 0 && load.rounds < h.Rounds) { h.Rounds = load.rounds; h.First = now; }
                        if (h.First >= 0f && now - h.First > 3f || h.Rounds >= 0 && load.known && load.rounds == 0) { End(u, h, true); var tf = b.Forces.FirstOrDefault(f => f.Units.Contains(u)); if (tf != null) GoHome(bus, b, tf, u, $"its direct strike is done ({h.Id})", now); continue; }
                    }
                    break;
                default: done = h.Way && !h.Silent && p != Vector3.zero && now - h.At > 2f && Flat(p, h.To) < (b.Units[u] is Role.Air ? 300f : b.Units[u] is Role.Heli ? 80f : 30f); break;
            }
            if (done) { if (b.StaticRadar.Contains(u) || b.LrSam.Contains(u)) Radar(bus, b, new List<int> { u }, true); End(u, h, true); }
            else if (end != "") End(u, h, false, end); else if (now >= h.Until) End(u, h, h.Do is "altitude" or "hold_fire" or "stop");   // these last for their time
        }
    }

    // ---- the short question ("direct_beat") ----
    static void Beat(float now, float age, DirectBox box)
    {
        if (beat != null)
        {
            if (!beat.IsCompleted) return; var done = beat; beat = null; if (!done.IsCompletedSuccessfully) return;
            using var j = JsonDocument.Parse(done.Result); if (j.RootElement.ValueKind != JsonValueKind.Object) return; int n = Math.Min(Math.Max(0, beatTold - (llm.Cleared - beatCleared)), llm.Outcomes.Count); llm.Outcomes.RemoveRange(0, n); llm.ToldElsewhere(n); box.Read(j.RootElement, (id, state, why) => Told(id, "order", state, why));
        }
        if (box.Beat <= 0f || now < beatAt || askDirect == null) return; beatAt = now + box.Beat; beatTold = Math.Min(60, llm.Outcomes.Count); beatCleared = llm.Cleared;
        beat = askDirect(JsonSerializer.Serialize(new { t = (int)age, last_id = box.LastId, direct_results = llm.Outcomes.Take(beatTold).Concat(Running()).Select(o => new { o.id, o.state, o.why }) }));
    }
    static IEnumerable<(string id, string state, string why)> Running() => jobs.Values.Where(j => j.Left > 0).Take(40).Select(j => (j.Id, "running", j.Why));

    // ---- what the server sees of each unit ("units": true) ----
    static (object ours, object theirs) DirectUnits(EcsEventBus bus, float now)
    {
        var ours = new List<object>(); var riders = aboard.Where(k => k.Value != 0).GroupBy(k => k.Value).ToDictionary(g => g.Key, g => g.Select(k => k.Key).ToArray());
        foreach (var b in bots.Where(b => b.Side == llmSide)) foreach (var (u, r) in b.Units)
        {
            int car = Aboard(u) ? aboard.GetValueOrDefault(u) : 0; var p = car != 0 ? PosOf(car) : PosOf(u); if (p == Vector3.zero) p = b.LastPos.GetValueOrDefault(u); int id = unitIdOf.GetValueOrDefault(u); float hp = 0f; try { hp = bus.Gameplay.GetAverageUnitsHP.Invoke(Ints(new List<int> { u })); } catch { } float top = Math.Max(hp, b.MaxHp.GetValueOrDefault(u, planeHp.GetValueOrDefault(u))), ammo = AmmoPct(bus, u); int smoke = SmokeLeft(u);
            var last = lastOrder.GetValueOrDefault(u); bool line = BotForces.Kinds.Contains(r) || r == Role.Transport; int? shots = null; if (r == Role.Air && entByUid.TryGetValue(u, out var e) && e.IsAlive) { var load = BotPlaneGuns.Read(e); if (load.known) shots = load.rounds; }
            ours.Add(new { uid = u, bot = b.Uid, name = gameDb?.Get(id)?.Name?.Trim() ?? "", role = r.ToString(), group = line ? b.Army.G[b.Army.Of(u)].Id : null, x = (int)p.x, z = (int)p.z, health = top > 0f ? (int)(100f * hp / top) : 0, ammo = ammo < 0f ? (int?)null : (int)ammo, rounds = shots, smoke = smoke < 0 ? (int?)null : smoke, aboard = car == 0 ? (int?)null : car, carries = riders.GetValueOrDefault(u),
                wave = b.Army.G.Any(g => g.Wave.Contains(u)), task = notes.GetValueOrDefault(u), order = last.by, order_age = last.by == null ? (int?)null : (int)(now - last.at), locked = Locked(u) ? locks[u].Id : null });
        }
        var a = bots.FirstOrDefault(b => b.Side == llmSide); var theirs = a == null ? new List<object>() : Known2(a).Concat(Helos(a)).Concat(jets.TryGetValue(a.Side, out var sky) ? sky.Values : Enumerable.Empty<Seen>()).Where(e => e.Uid > 0 && now - e.T < 75f).GroupBy(e => e.Uid).Select(g => g.OrderByDescending(e => e.T).First()).Select(e => (object)new { uid = e.Uid, kind = KindName(e), points = e.Cost, x = (int)e.At.x, z = (int)e.At.z, seen = (int)(now - e.T) }).ToList();
        return (ours, theirs);
    }
}

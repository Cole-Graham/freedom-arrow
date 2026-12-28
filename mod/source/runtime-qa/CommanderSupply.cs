// FA Commander: vehicles with infantry supply go to the squads in buildings that need them (rules and Lateralus's words: AiSupply.cs). Both teams since 28 Dec 2026; Park (CommanderWatch.cs) is off.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Il2CppBrokenArrow.Shared.Ecs;
using Role = FreedomArrow.AiRole;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.MissionEditor.Data.ObjectiveZone;
using Il2CppBrokenArrow.MissionEditor.Data;
using Il2CppNetworkCommon.Enums.Common;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
namespace FreedomArrow;

internal static partial class Commander
{
    static readonly Dictionary<int, (float at, float pct)> squadAmmo = new(); static int supplyRideLogs; static bool ridePointsBroken;
    // share of its supply a vehicle has left, 1 when it cannot be read
    static float RideSupply(int u)
    {
        if (ridePointsBroken || !entByUid.TryGetValue(u, out var e) || !e.IsAlive) return 1f;
        try
        {
            if (!NativeEcs.Compiled<ResupplyAbilityComponent>() || !NativeEcs.Compiled<SupplyDataComponent>()) { ridePointsBroken = true; Log("supply left in a ride: not readable, every ride counts as full"); return 1f; }
            if (!e.Has<ResupplyAbilityComponent>() || !e.Has<SupplyDataComponent>()) return 1f; float max = NativeEcs.Field<ResupplyAbilityComponent, float>(e, "MaxSupplyPoints"); return max > 0f ? Mathf.Clamp01(NativeEcs.Field<SupplyDataComponent, float>(e, "_currentPoints") / max) : 1f;
        }
        catch (Exception x) { ridePointsBroken = true; Log("supply left in a ride: off, " + (x.InnerException ?? x).Message); return 1f; }
    }
    // beside the building, on the side away from the enemy when there is room, and near enough for the supply to reach the squad inside
    static Vector3 SupplySpot(Vector3 at, Vector3 face)
    {
        var dir = at - face; dir.y = 0f; dir = dir.sqrMagnitude < 1f ? Vector3.right : dir.normalized;
        foreach (float deg in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 130f, -130f, 180f })
        {
            var d = Quaternion.Euler(0f, deg, 0f) * dir; for (float r = 20f; r <= AiSupply.Radius - 8f; r += 4f) if (Terrain(at + d * r) is not (3 or 5) && Terrain(at + d * (r + 5f)) != 3) return at + d * r;
        }
        return Behind(at, face, 40f);
    }
    // a hurt squad stays when nobody aims at it and its ride is in reach and has supply; else it walks to the depot
    static bool Supplied(Bot b, int u) { if (AiRules.SupplyByNeed.On(b.Group.Plus) && !aimedAt.ContainsKey(u)) foreach (var (car, k) in parked) if (k.bot == b.Uid && k.squad == u && b.Units.ContainsKey(car) && Flat(PosOf(car), PosOf(u)) <= AiSupply.Radius && RideSupply(car) >= 0.04f) return true; return false; }
    static readonly Dictionary<int, (Vector3 at, float since)> squadStill = new();
    static void SupplyRides(EcsEventBus bus, Bot b, float now)
    {
        if (!AiRules.SupplyByNeed.On(b.Group.Plus) || now < b.NextPark) return; b.NextPark = now + 2.5f; var mine = parked.Where(k => k.Value.bot == b.Uid).ToDictionary(k => k.Key, k => k.Value.squad);
        var foes = Known2(b).Where(e => now - e.T < 60f && e.Type is not (8 or 16)).Select(e => e.At).ToList(); var squads = new List<AiSupply.Squad>(); var where = new Dictionary<int, Vector3>();
        foreach (var u in b.Infantry)
        {
            if (!b.Units.ContainsKey(u) || Aboard(u) || b.Retreating.ContainsKey(u)) continue; var p = PosOf(u); if (p == Vector3.zero || foes.Any(f => Flat(f, p) < 200f)) continue;
            if (!squadAmmo.TryGetValue(u, out var am) || now - am.at > 8f) squadAmmo[u] = am = (now, AmmoPct(bus, u));
            if (!squadStill.TryGetValue(u, out var st) || Flat(st.at, p) > 10f) squadStill[u] = st = (p, now);
            bool missile = MissileTeam(u); int need = AiSupply.Need(missile, am.pct, b.Hp.GetValueOrDefault(u, 1f), mine.ContainsValue(u));
            if (!garrisoned.Contains(u) && (need < 2 || now - st.since < 8f)) continue;   // outside a building only a squad in need that stays where it is
            where[u] = p; squads.Add(new AiSupply.Squad { Id = u, X = p.x, Z = p.z, Missile = missile, Low = am.pct is >= 0f and <= 50f, Need = need });
        }
        var rides = new List<AiSupply.Ride>();
        foreach (var (car, r) in b.Units)
        {
            if (r is not (Role.Transport or Role.Ifv) || !AiFacts.Supply(unitIdOf.GetValueOrDefault(car)) || aboard.ContainsValue(car) || b.Retreating.ContainsKey(car) || saving.ContainsKey(car) || b.DropAt.ContainsKey(car) || b.CargoTrucks.Contains(car) || Locked(car) || onWay.TryGetValue(car, out var gone) && gone.ride && now < gone.until || r == Role.Ifv && b.Army.G[b.Army.Of(car)] is { Owner: not 1 } g && g.Wave.Contains(car)   // an attack keeps its IFVs; onWay: it fetches a squad
                || b.Cappers.Values.Any(c => c.u == car) || b.Raid?.Car == car || b.Raid?.Escort == car || b.Pickup.Values.Any(x => x.t == car) || RideSupply(car) < 0.04f) continue;
            var p = PosOf(car); if (p == Vector3.zero) continue; var ride = new AiSupply.Ride { Id = car, X = p.x, Z = p.z, Ifv = r == Role.Ifv }; foreach (var h in b.HomeT) if (h.Value == car) ride.Home.Add(h.Key); rides.Add(ride);
        }
        var plan = AiSupply.Assign(rides, squads, mine);
        foreach (var car in mine.Keys) if (!plan.ContainsKey(car)) { parked.Remove(car); parkSent.Remove(car); S(b, "supply_ride_free"); }
        foreach (var (car, u) in plan)
        {
            var s = squads.First(q => q.Id == u); var at = where[u]; bool fresh = !mine.TryGetValue(car, out int was) || was != u; if (fresh) parkSent.Remove(car);
            parked[car] = (b.Uid, u, at, now); foreach (var w in b.Army.G) w.Wave.Remove(car); var p = PosOf(car); bool near = Flat(p, at) <= AiSupply.Radius; S(b, near ? "supply_ride_in_reach" : "supply_ride_on_way"); S(b, s.Need == 3 ? "supply_for_empty_atgm" : s.Need == 2 ? "supply_for_damaged" : "supply_for_other");
            if (near && !fresh) continue; if (now - parkSent.GetValueOrDefault(car, -99f) < 15f) continue; parkSent[car] = now; var spot = SupplySpot(at, Facing(b, at, now));
            LeaveWay(bus, car); Drive(bus, new List<int> { car }, new(), spot, 6f, -9130);   // the group drive that brought the squad would take it on into the zone (match g61)
            Note(b, car, "WatchSupply");
            if (fresh && Few(supplyRideLogs++, 80)) Log($"bot {b.Uid} t={now - b.BattleAt:0}: supply vehicle {car} goes to squad {u} ({(s.Need == 3 ? "anti-tank team out of missiles" : s.Need == 2 ? $"at {b.Hp.GetValueOrDefault(u, 1f):P0} health" : "in a building, nothing urgent")}), {Flat(p, at):0} away, stops {Flat(spot, at):0} from it");
        }
    }
}

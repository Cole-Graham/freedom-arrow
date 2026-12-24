// FA Commander, the LLM's team only: the buildings a squad can really go into (Osama 23 Dec 2026, 22:28, Dam: "why ... are the infantry just still running around the open not using buildings").
// Until then every map cell of the type "building" counted. Match g45: 9 of 22 tries on Dam ended outside, squad 274 was sent to buildings 10-40 away five times in a minute and never got in; 5-8 % on other maps.
// The game's own list (BuildingService.Buildings, as BuildingHealth.cs reads it) has each segment's bounds, and its CargoContainerComponent how many soldiers fit. No hook, read once per map.
using System.Collections.Generic;
using System.Linq;
using System;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.Transports.Components;
using Il2CppBrokenArrow.ScriptEngine.Data;
using Il2CppBrokenArrow.Shared.Ecs.Enums;
using Il2CppBrokenArrow.Shared.Ecs.MissionEditor;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppNetworkCommon.Enums.Common;
using UnityEngine;
namespace FreedomArrow;

internal static partial class Commander
{
    sealed class House { public Vector3 At; public int Room; public Il2CppDefaultEcs.Entity E; }
    static readonly Dictionary<long, House> houseAt = new(); static IntPtr housesOf; static bool housesOff; static float housesNext; static int houseCount;
    static bool plusNow; static int menNow;   // whose turn it is (Commander.Tick), and how many men the squad has that looks for a building
    static long HouseCell(float x, float z) => ((long)Mathf.FloorToInt(x / 10f) << 32) ^ (uint)Mathf.FloorToInt(z / 10f);
    static bool RealHouses => plusNow && !housesOff && houseCount > 0;
    static House HouseAt(Vector3 q) { if (!houseAt.TryGetValue(HouseCell(q.x, q.z), out var h) || h.Room < menNow) return null; try { return h.E.IsAlive ? h : null; } catch { return null; } }
    static void MenOf(int u) => menNow = Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u)));
    // the terrain for squads: a building nobody can enter is open ground
    static int CoverType(Vector3 q) { int t = Terrain(q); return t == 3 && RealHouses && HouseAt(q) == null || t == 2 && plusNow && !Trees(q) ? 1 : t; }
    // Osama 24 Dec 2026, Dam: "the fucking infantry keeps on standing in the middile of the open instead of seeking cover when there's a fucking building right next to it". Until then one map cell of forest (10 x 10) under the
    // squad's middle was cover: squad 227 stood 101 s beside a few trees. In the trees = at least 5 of the 8 cells around are forest too
    static bool Trees(Vector3 q)
    {
        if (Terrain(q) != 2) return false; int n = 0; for (int a = -10; a <= 10; a += 10) for (int c = -10; c <= 10; c += 10) if ((a != 0 || c != 0) && Terrain(new Vector3(q.x + a, q.y, q.z + c)) == 2) n++; return n >= 5;
    }
    // One cover at a time (same match): squad 250 was told every 5-8 s to run to a building 20-60 away, each time another one, by two rules in turn; it walked past them for 45 s and entered none. A squad outside cover that
    // was sent to a building or trees keeps to it: no other order until it is there or its time is up; then that door counts as shut for 90 s and it takes the next
    static readonly Dictionary<int, (Vector3 at, float until, bool house)> bound = new();
    static bool Bound(int u, Vector3 p, float now)
    {
        if (!bound.TryGetValue(u, out var c)) return false; if (garrisoned.Contains(u) || !c.house && Flat(p, c.at) < 15f) { bound.Remove(u); return false; } if (now < c.until) return true;
        bound.Remove(u); if (c.house) ShutAt(c.at, now); return false;
    }
    static void Houses(float now)
    {
        if (housesOff || now < housesNext) return; housesNext = now + 2f;
        try
        {
            var world = ShootingSystem._gameContext; var svc = ShellHitSystem._buildingService; if (world == null || world._isDisposed || world.Pointer == housesOf || svc == null || !svc.IsInitialized || svc.Buildings == null) return;
            houseAt.Clear(); paths = null; int n = 0, none = 0, marked = 0; var rooms = new List<int>(); var all = new List<(Il2CppBrokenArrow.Client.Ecs.Building.BuildingSegmentComponent seg, int room, Il2CppDefaultEcs.Entity e)>();
            foreach (var kv in svc.Buildings)
            {
                var seg = kv.Value; if (seg == null || !svc.TryGetBuildingEntityById(kv.Key, out var e) || !e.IsAlive) { none++; continue; }
                int room = e.Has<CargoContainerComponent>() ? (int)NativeEcs.Field<CargoContainerComponent, uint>(e, "MaxCapacity") : 0; if (room <= 0) { none++; continue; } all.Add((seg, room, e)); rooms.Add(room);
            }
            // which of its points lies on the map's building cells: the collider's bounds did not on Dam (2,402 of 109,345 cells)
            var names = new[] { "collider", "root", "shoot", "mesh" }; var hits = new int[4]; string sample = "";
            Vector3 Point(Il2CppBrokenArrow.Client.Ecs.Building.BuildingSegmentComponent s, int k) { try { return k == 0 ? s.ColliderBounds.center : k == 1 ? s.RootPosition : k == 2 ? s.ShootPosition : s.MeshRenderer != null ? s.MeshRenderer.bounds.center : Vector3.zero; } catch { return Vector3.zero; } }
            bool Ground3(Vector3 c) { for (int a = -10; a <= 10; a += 10) for (int d = -10; d <= 10; d += 10) if (Terrain(new Vector3(c.x + a, 0f, c.z + d)) == 3) return true; return false; }
            int step = Math.Max(1, all.Count / 300), tried = 0; for (int i = 0; i < all.Count; i += step) { tried++; for (int k = 0; k < 4; k++) { var c = Point(all[i].seg, k); if (c != Vector3.zero && Ground3(c)) hits[k]++; if (tried <= 3) sample += $" {names[k]} {c:F0}"; } if (tried <= 3) sample += $" size {all[i].seg.ColliderBounds.size:F0} room {all[i].room};"; }
            int by = Array.IndexOf(hits, hits.Max()); Log($"houses: of {tried} tried on building ground: {string.Join(", ", names.Select((x, k) => $"{x} {hits[k]}"))};{sample}");
            housesOf = world.Pointer; if (tried == 0 || hits[by] < 0.4f * tried) { housesOff = true; Log("houses off: no point of the buildings lies on the map's building ground, the map's cells count again"); return; }
            foreach (var (seg, room, e) in all)
            {
                var c = Point(seg, by); if (c == Vector3.zero) continue; var h = new House { At = new Vector3(c.x, 0f, c.z), Room = room, E = e }; n++; houseAt[HouseCell(c.x, c.z)] = h;
                // the building cells joined to its middle, 60 at most
                var open = new Queue<(int x, int z)>(); var seen = new HashSet<(int, int)>(); for (int a = -1; a <= 1; a++) for (int d = -1; d <= 1; d++) open.Enqueue((a, d));
                while (open.Count > 0 && seen.Count < 80) { var (a, d) = open.Dequeue(); if (Math.Abs(a) > 4 || Math.Abs(d) > 4 || !seen.Add((a, d))) continue; var q = new Vector3(c.x + a * 10f, 0f, c.z + d * 10f); if (Terrain(q) != 3) continue; if (houseAt.TryAdd(HouseCell(q.x, q.z), h)) marked++; open.Enqueue((a + 1, d)); open.Enqueue((a - 1, d)); open.Enqueue((a, d + 1)); open.Enqueue((a, d - 1)); }
            }
            houseCount = n; rooms.Sort(); Log($"houses: {n} buildings a squad can enter ({none} it cannot), by their {names[by]}, room for {rooms[0]}-{rooms[^1]} men, half of them {rooms[rooms.Count / 2]} or more; {marked} more map cells belong to them");
        }
        catch (Exception e) { housesOff = true; Log("houses off (the map's building cells count again): " + (e.InnerException ?? e)); }
    }
    // One squad moves while the others stay in their buildings (bounding): with an enemy within 1,200, at most a third of the bot's squads nearby are outside at once
    static bool OthersOut(Bot b, int u, Vector3 p, float now)
    {
        if (HopEnemy(b, p, now) > 1200f) return false; int near = 1, outside = 0;
        foreach (var o in b.Infantry) { if (o == u || Aboard(o) || !b.Units.ContainsKey(o)) continue; var q = PosOf(o); if (q == Vector3.zero || Flat(p, q) > 700f) continue; near++; if (!garrisoned.Contains(o)) outside++; }
        return outside >= Math.Max(1, near / 3);
    }
    // Osama 23 Dec 2026, 22:30: "the moment infantry are fighting, they must seek the nearest building or treeline for cover, they NEVER fight while in the open". Fighting = somebody aims at it, it is under stress, or an enemy
    // seen in the last 15 s is within its own range (300-600). Every second: such a squad outside a building and trees runs to the nearest of the two (a building may be 150 further, 60 when it is being shot at: buildings before trees, Osama 24 Dec 2026), unless it is already closer to the cover it
    // is running to. Until then only when aimed at, once in 15 s, and to a building 200 away before the trees beside it
    static int openLogs; static readonly HashSet<int> justOut = new();   // got out of a vehicle: the first thing is the nearest cover, not the rest of the way on foot
    static void NeverInTheOpen(EcsEventBus bus, Bot b, int u, float now)
    {
        if (garrisoned.Contains(u) || coverBroken) { justOut.Remove(u); return; } var p = PosOf(u); if (p == Vector3.zero || Trees(p) || Bound(u, p, now)) return;
        int id = unitIdOf.GetValueOrDefault(u); float reach = Mathf.Clamp(Math.Max(AiFacts.SoftRange(id), AiFacts.AtRange(id)), 300f, 600f); bool fired = aimedAt.ContainsKey(u) || StressOf(u) > 0, near = false; if (!fired) foreach (var e in Known2(b)) if (now - e.T < 40f && e.Type is not (8 or 16) && Flat(e.At, p) < reach) { near = true; break; }   // 40 s: with 15, squad 151 walked on for 35 s, 455 from an enemy seen 20 s before (match g53)
        bool got = justOut.Remove(u) && HopEnemy(b, p, now) < 1500f; if (!fired && !near && !got) return; shotAt[u] = now; S(b, "caught_in_the_open"); float last = b.SmokeAt.TryGetValue(u, out var t) ? t : -999f; if (now - last < 5f) return;
        MenOf(u); var taken = new HashSet<long>(); Shut(taken, now); foreach (var o in bots) if (o.TeamUid == b.TeamUid) foreach (var (k, c) in o.Cover) if (k != u) taken.Add(Cell(c.at));
        // of two covers about as far the one away from the enemy
        var from = p; var foe = Known2(b).Where(e => now - e.T < 60f && e.Type is not (8 or 16)).OrderBy(e => Flat(e.At, p)).Select(e => e.At).FirstOrDefault(); if (foe != Vector3.zero && Flat(foe, p) < 900f) { var off = p - foe; off.y = 0f; from = p + off.normalized * 40f; }
        bool house = FindCover(from, 300f, taken, out var h, out string hk) && hk.Contains("building"), trees = FindCover(from, 300f, new HashSet<long>(), out var f, out string fk, forestFirst: true) && fk == "forest";
        if (!house && !trees) { S(b, "no_cover_near"); return; } bool into = house && (!trees || Flat(p, h) < Flat(p, f) + (fired ? 60f : 150f)); var spot = into ? h : f; float d = Flat(p, spot);
        if (hops.TryGetValue(u, out var hp) && hp.ArrivedAt < 0f && !hp.Bare && (hp.In || Trees(hp.At)) && now - hp.OrderedAt < 30f && (!fired || Flat(p, hp.At) < d + 30f)) return;   // it is on its way to other cover. Only when shot at does a nearer one count: in match g71 squads were called back to the building they had just left 53 times, 4 s after they went out
        b.SmokeAt[u] = now; MoveS(bus, new MoveSimpleData { TargetVector = spot, PathfindingMethod = PathfindingMethod.Fast, RulesOfEngagement = RulesOfEngagementEnum.Retaliate, Queue = false, UnitList = Ints(new List<int> { u }), AggressiveRadius = new AggressiveRadiusData(0, 0, 0), GroupName = "",
            AtDestination = into ? NodeAtDestinationAction.UnloadAndEnterSingleBuilding : NodeAtDestinationAction.Nothing });
        if (d > 30f) try { bus.Gameplay.UnitAbility.Invoke(Ints(new List<int> { u }), 0, "", NodeAbilityEnum.Sprint, true, true); } catch { }
        if (hp == null) { var c = b.Cover.TryGetValue(u, out var cv) ? cv : (zone: -1, at: spot); hops[u] = hp = new Hop { Zone = c.zone, End = c.at, EndIn = into }; b.Cover[u] = (c.zone, c.at); }
        if (Flat(hp.At, spot) > 5f) { hp.BesideAt = -1f; hp.Again = false; }   // the same door again: its clock runs on, so it is shut in the end
        hp.At = spot; hp.In = into; hp.Last = hp.Bare = false; hp.OrderedAt = now; hp.ArrivedAt = -1f; S(b, into ? "fight_to_building" : "fight_to_trees");
        if (openLogs++ < 80) Log($"bot {b.Uid} t={now - b.BattleAt:0}: squad {u} fights in the open ({(fired ? "aimed at" : near ? "enemy in range" : "just got out")}), runs to {(into ? "a building" : "trees")} {d:0} away");
    }
}

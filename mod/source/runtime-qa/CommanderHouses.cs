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
    static readonly Dictionary<long, House> houseAt = new(); static readonly List<House> houseList = new(); static IntPtr housesOf; static bool housesOff; static float housesNext; static int houseCount;
    static bool plusNow; static int menNow;   // whose turn it is (Commander.Tick), and how many men the squad has that looks for a building
    static long HouseCell(float x, float z) => ((long)Mathf.FloorToInt(x / 10f) << 32) ^ (uint)Mathf.FloorToInt(z / 10f);
    static bool RealHouses => AiRules.RealCover.On(plusNow) && !housesOff && houseCount > 0;
    static House HouseAt(Vector3 q) { if (!houseAt.TryGetValue(HouseCell(q.x, q.z), out var h) || h.Room < menNow) return null; try { return h.E.IsAlive ? h : null; } catch { return null; } }
    static void MenOf(int u) => menNow = Math.Max(1, AiFacts.SquadSize(unitIdOf.GetValueOrDefault(u)));
    // the terrain for squads: a building nobody can enter is open ground
    static int CoverType(Vector3 q) { int t = Terrain(q); return t == 3 && RealHouses && HouseAt(q) == null || t == 2 && AiRules.RealCover.On(plusNow) && !Trees(q) ? 1 : t; }
    // Osama 24 Dec 2026, Dam: "the fucking infantry keeps on standing in the middile of the open instead of seeking cover when there's a fucking building right next to it". Until then one map cell of forest (10 x 10) under the
    // squad's middle was cover: squad 227 stood 101 s beside a few trees. In the trees = at least 5 of the 8 cells around are forest too
    static bool Trees(Vector3 q)
    {
        if (Terrain(q) != 2) return false; int n = 0; for (int a = -10; a <= 10; a += 10) for (int c = -10; c <= 10; c += 10) if ((a != 0 || c != 0) && Terrain(new Vector3(q.x + a, q.y, q.z + c)) == 2) n++; return n >= 5;
    }
    static void Houses(float now)
    {
        if (housesOff || now < housesNext) return; housesNext = now + 2f;
        try
        {
            var world = ShootingSystem._gameContext; var svc = ShellHitSystem._buildingService; if (world == null || world._isDisposed || world.Pointer == housesOf || svc == null || !svc.IsInitialized || svc.Buildings == null) return;
            houseAt.Clear(); houseList.Clear(); paths = null; int n = 0, none = 0, marked = 0; var rooms = new List<int>(); var all = new List<(Il2CppBrokenArrow.Client.Ecs.Building.BuildingSegmentComponent seg, int room, Il2CppDefaultEcs.Entity e)>();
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
                var c = Point(seg, by); if (c == Vector3.zero) continue; var h = new House { At = new Vector3(c.x, 0f, c.z), Room = room, E = e }; n++; houseAt[HouseCell(c.x, c.z)] = h; houseList.Add(h);
                // the building cells joined to its middle, 60 at most
                var open = new Queue<(int x, int z)>(); var seen = new HashSet<(int, int)>(); for (int a = -1; a <= 1; a++) for (int d = -1; d <= 1; d++) open.Enqueue((a, d));
                while (open.Count > 0 && seen.Count < 80) { var (a, d) = open.Dequeue(); if (Math.Abs(a) > 4 || Math.Abs(d) > 4 || !seen.Add((a, d))) continue; var q = new Vector3(c.x + a * 10f, 0f, c.z + d * 10f); if (Terrain(q) != 3) continue; if (houseAt.TryAdd(HouseCell(q.x, q.z), h)) marked++; open.Enqueue((a + 1, d)); open.Enqueue((a - 1, d)); open.Enqueue((a, d + 1)); open.Enqueue((a, d - 1)); }
            }
            houseCount = n; rooms.Sort(); Log($"houses: {n} buildings a squad can enter ({none} it cannot), by their {names[by]}, room for {rooms[0]}-{rooms[^1]} men, half of them {rooms[rooms.Count / 2]} or more; {marked} more map cells belong to them");
        }
        catch (Exception e) { housesOff = true; Log("houses off (the map's building cells count again): " + (e.InnerException ?? e)); }
    }
}

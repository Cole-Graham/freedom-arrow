// Lanes for what the code decides alone (AiRules.OwnLane; Virgil, V204): which group a new or repaired tank joins, which dump a unit repairs at, and the count of the drives across (AiLanes.cs). An order of the general for another lane always wins: a unit he
// bought for a group, or put into one, is not touched, and no group changes its zone here
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Role = FreedomArrow.AiRole;
namespace FreedomArrow;

internal static partial class Commander
{
    static bool OwnLane(Bot b) => AiRules.OwnLane.On(b.Group.Plus);
    static readonly Dictionary<int, (List<OpsZone> zones, List<int> names)> lanesOf = new(); static readonly LaneDrives drives = new(); static bool lanesOff; static int laneLogs;   // lanesOf: by team; zones and spawns do not move
    static void LanesReset() { lanesOf.Clear(); drives.Clear(); lanesOff = false; }
    static int LaneOf(Bot b, Vector3 p)
    {
        if (!lanesOf.TryGetValue(b.TeamUid, out var l)) { if (zones == null || zones.Length == 0) return -1; var z = OpsZones(b, zones, new()); lanesOf[b.TeamUid] = l = (z, AiOps.LaneNames(z, (b.Spawn.x, b.Spawn.z), (b.EnemySpawn.x, b.EnemySpawn.z))); }
        return l.names.Count == 0 ? -1 : AiOps.LaneAt(l.names, l.zones, p.x, p.z, (b.Spawn.x, b.Spawn.z), (b.EnemySpawn.x, b.EnemySpawn.z));
    }
    static void JoinLane(Bot b, int u, string which)
    {
        if (!OwnLane(b) || Tune.LaneJoin.For(b.Uid) < 0.5f || lanesOff || !b.Units.TryGetValue(u, out var role) || role is not (Role.Armor or Role.Ifv) || Aside("lane", b, u, null)) return;
        try
        {
            var p = PosOf(u); if (p == Vector3.zero) return; int lane = LaneOf(b, p), own = b.Army.Of(u); if (lane < 0) return; if (own > 0) { S(b, "lane_join_his_group"); return; }   // B, C and D have the units he named: his order
            var l = b.Army.Groups().Where(g => g.Zone >= 0).Select(g => (g.Part, z: zones.FirstOrDefault(z => z != null && z.Data != null && z.Data.UID == g.Zone), g)).Where(q => q.z != null).Select(q => (q.Part, LaneOf(b, q.z.transform.position), Flat(q.z.transform.position, p), q.Part == 0 || !b.Army.Small.Contains(q.Part) && b.Army.Want.TryGetValue(q.Part, out var w) && w.GetValueOrDefault(role) > 0)).ToList();
            int to = AiOps.LaneGroup(own, lane, l); if (to < 0) { S(b, "lane_join_no_group"); return; } if (to == own) { S(b, "lane_join_own_group"); return; }
            b.Army.Put(u, role, to); foreach (var x in b.Infantry) if (aboard.GetValueOrDefault(x) == u) b.Army.Set(x, to); S(b, "lane_join_" + which); if (Few(laneLogs++, 60)) Log($"bot {b.Uid}: {which} {role} {u} joins {b.Army.G[to].Id}, its lane, in place of {b.Army.G[own].Id}");
        }
        catch (Exception x) { lanesOff = true; Err("lane_join, off from here on", x); }
    }
    static (Vector3 at, float kg, Il2CppDefaultEcs.Entity e) LaneDump(Bot b, List<(Vector3 at, float kg, Il2CppDefaultEcs.Entity e)> l, (Vector3 at, float kg, Il2CppDefaultEcs.Entity e) nearest, Vector3 from)
    {
        int lane = LaneOf(b, from); if (lane < 0 || LaneOf(b, nearest.at) == lane) return nearest; var mine = l.Where(c => LaneOf(b, c.at) == lane && Flat(c.at, from) <= Flat(nearest.at, from) + 1000f).OrderBy(c => Flat(c.at, from)).ToList();
        S(b, mine.Count > 0 ? "lane_repair_own" : "lane_repair_none"); return mine.Count > 0 ? mine[0] : nearest;
    }
    // every 5 s, also with both numbers at 0: the count before and after comes from the matches
    static void Drives(float now)
    {
        if (lanesOff) return;
        try
        {
            foreach (var b in bots)
            {
                if (!OwnLane(b) || b.BattleAt < 0f || now < b.BattleAt) continue; var d = b.EnemySpawn - b.Spawn; d.y = 0f; d = d.normalized;
                foreach (var (u, r) in b.Units)
                {
                    if (r is not (Role.Armor or Role.Ifv)) continue; var p = PosOf(u); if (p == Vector3.zero) continue; var g = b.Army.G[b.Army.Of(u)];
                    string why = drives.See(u, now - b.BattleAt, p.x, p.z, g.Part, g.Zone, b.Retreating.ContainsKey(u), g.Command != null && now - b.BattleAt < g.Command.Until && g.Command.Zone == g.Zone, (d.x, d.z)); if (why != "") { S(b, "drive_across"); S(b, "drive_across_" + why); }
                }
            }
        }
        catch (Exception x) { lanesOff = true; Err("drives across, off from here on", x); }
    }
}

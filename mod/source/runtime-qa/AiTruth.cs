// What the enemy really has, for the general's state only (god_view). Osama 28 Dec 2026, 15:44: "maybe we should give deepseek god's eye view so he can make more informed decisions, his units don't have it but more like deepseek has it" (Virgil, NOTE197).
// Counted in 37 test matches, where 300 points and more stood at a zone he was told about a third of them; of 656 attacks that failed 364 met more than twice what he knew at the start, of 134 that took the zone 5.
// No game type: tools/ai-sim checks it. The Commander feeds it (CommanderTruth.cs) and hands the answer to AiGeneral as one object. Nothing here can be asked for a single unit or its position, so no gun, plane or unit can aim by it
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class EnemyTruth
{
    sealed class One { public float X, Z, Px, Pz, Pt = -1f, Vx, Vz, T; public int Value; public string Kind = ""; public bool Air; }
    readonly Dictionary<long, One> all = new();
    internal const float AtZone = 1000f, Moves = 3f, Sample = 8f, Least = 100f;   // a unit belongs to the nearest zone within AtZone; it moves above 3 a second (6 m/s is a slow walk with a vehicle), measured over 8 s and more; a group on the move under 100 points is not told
    internal void Clear() => all.Clear();
    internal void See(long key, float x, float z, int value, string kind, bool air, float now)
    {
        if (!all.TryGetValue(key, out var u)) all[key] = u = new(); u.X = x; u.Z = z; u.Value = value; u.Kind = kind; u.Air = air; u.T = now;
        if (u.Pt < 0f) { u.Px = x; u.Pz = z; u.Pt = now; } else if (now - u.Pt >= Sample) { u.Vx = (x - u.Px) / (now - u.Pt); u.Vz = (z - u.Pz) / (now - u.Pt); u.Px = x; u.Pz = z; u.Pt = now; }
    }
    // after each look: who was not in it is dead or gone
    internal void Gone(float now) { foreach (var k in all.Where(x => x.Value.T < now).Select(x => x.Key).ToList()) all.Remove(k); }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // where a moving unit goes: the zone ahead of it, within 30 degrees of its way, nearest first; the one it stands in only when it drives at its middle
    static OpsZone Goal(One u, List<OpsZone> zones)
    {
        float v = MathF.Sqrt(u.Vx * u.Vx + u.Vz * u.Vz); if (v < Moves) return null;
        return zones.Where(z => D(u.X, u.Z, z.X, z.Z) is var d && d > z.Radius && ((z.X - u.X) * u.Vx + (z.Z - u.Z) * u.Vz) / (d * v) > 0.866f).OrderBy(z => D(u.X, u.Z, z.X, z.Z)).FirstOrDefault();
    }
    static Dictionary<string, int> Kinds(IEnumerable<One> l) => l.GroupBy(u => u.Kind).ToDictionary(g => g.Key, g => g.Count());
    // detail: zones he goes to or holds, only those with the units by kind (the size: V199)
    // ours: points of ours on the ground within AtZone of a zone
    internal object Tell(List<OpsZone> zones, Func<int, string> name, Func<OpsZone, float> ours, Func<OpsZone, bool> detail = null)
    {
        var ground = all.Values.Where(u => !u.Air).ToList(); if (zones.Count == 0) return null; var home = ground.ToDictionary(u => u, u => zones.OrderBy(z => D(u.X, u.Z, z.X, z.Z)).First() is var z && D(u.X, u.Z, z.X, z.Z) < AtZone ? z : null); var goal = ground.ToDictionary(u => u, u => Goal(u, zones));
        var at = zones.Select(z => { var here = ground.Where(u => home[u] == z).ToList(); int leaving = here.Where(u => goal[u] != null && goal[u] != z).Sum(u => u.Value); return new { z, here, points = here.Sum(u => u.Value), leaving }; }).Where(q => q.points > 0).ToList();
        var moves = ground.Where(u => goal[u] != null && goal[u] != home[u]).GroupBy(u => (from: home[u], to: goal[u])).Select(g => new { g.Key.from, g.Key.to, points = g.Sum(u => u.Value), arrives = g.Select(u => D(u.X, u.Z, g.Key.to.X, g.Key.to.Z) / MathF.Sqrt(u.Vx * u.Vx + u.Vz * u.Vz)).OrderBy(t => t).ElementAt(g.Count() / 2) }).Where(m => m.points >= Least).OrderByDescending(m => m.points).ToList();
        return new
        {
            zones = at.Select(q => new { zone = name(q.z.Id), q.points, units = detail == null || detail(q.z) ? Kinds(q.here) : null, leaving = q.leaving >= Least ? (int?)q.leaving : null }).ToArray(),
            moves = moves.Take(8).Select(m => new { from = m.from == null ? "the road" : name(m.from.Id), to = name(m.to.Id), m.points, arrives_in = (int)Math.Min(m.arrives, 999f) }).ToArray(),
            open = moves.Where(m => m.to.Owner != -1 && ours(m.to) < 1f).GroupBy(m => m.to).Select(g => name(g.Key.Id)).ToArray(),
            total = all.Values.Sum(u => u.Value), air = all.Values.Any(u => u.Air) ? Kinds(all.Values.Where(u => u.Air)) : null
        };
    }
}

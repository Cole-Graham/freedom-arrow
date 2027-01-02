// The places the general may name for his guns (target_ids; Osama 1 Jan 2027, 20:33: "make him more aware of ATGM teams"; Virgil V1077, V1079, V1088, parts A and B). Until now he names a zone and the guns choose there; a missile squad behind a zone he could
// not name at all. Told: up to eight known places, each with a short name that stays with it until it is gone: every enemy missile squad that is known by itself, then whatever stands together for 150 points and more. No free place, no coordinates.
// For a missile squad: how far its missile reaches and how many vehicles of each of his groups stand inside that reach (Osama 20:5x: "It's almost like he doesn't have a conscious about threat ranges"). "guess": only the place it fired from or was last seen at.
// Pure, tested in tools/ai-sim ("missiles"); CommanderMissiles.cs feeds it
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal sealed class AiTarget
{
    internal string Id = "", At = ""; internal int Zone = -1; internal long Key; internal float X, Z, Points, Age, Reach; internal bool Squad, Guess; internal int Missiles, Kills; internal Dictionary<string, int> Units = new(); internal Dictionary<string, int> Ours;
    // what it is, in a few words, only for a missile squad that has fired or is a guess
    internal string Why => Missiles > 0 ? $"fired {Missiles} missile{(Missiles == 1 ? "" : "s")} at ours from there{(Kills > 0 ? $", killed {Kills}" : "")}" : Guess ? "last seen there" : null;
}
internal sealed class TargetBook
{
    internal const int Most = 8; internal const float Heap = 150f, Around = 200f;
    readonly Dictionary<long, int> ids = new(); int next = 1; internal List<AiTarget> Last { get; private set; } = new();
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // squads: the missile squads, one by one. rest: every other known enemy on the ground, one by one, Units with its class. cars: tanks and IFVs of his groups
    internal List<AiTarget> Look(List<AiTarget> squads, List<AiTarget> rest, List<(string group, float x, float z)> cars, List<OpsZone> zones, Func<int, string> name, (float x, float z) spawn, (float x, float z) enemy)
    {
        foreach (var s in squads) { var g = cars.Where(c => D(c.x, c.z, s.X, s.Z) <= s.Reach).GroupBy(c => c.group).OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Count()); s.Ours = g.Count > 0 ? g : null; }
        var l = squads.OrderByDescending(s => s.Ours?.Values.Sum() ?? 0).ThenBy(s => s.Guess).ThenByDescending(s => s.Kills).ThenByDescending(s => s.Missiles).ThenBy(s => s.Age).ThenBy(s => s.Key).Take(Most).ToList();
        // heaps: the dearest first, none within 200 of one that is listed
        var left = rest.ToList(); while (l.Count < Most && left.Count > 0)
        {
            float Sum(AiTarget c) => left.Where(o => D(o.X, o.Z, c.X, c.Z) < Around).Sum(o => o.Points); var c = left.OrderByDescending(Sum).ThenByDescending(o => o.Points).ThenBy(o => o.Key).First(); var h = left.Where(o => D(o.X, o.Z, c.X, c.Z) < Around).ToList(); if (h.Sum(o => o.Points) < Heap) break;
            l.Add(new AiTarget { Key = h.OrderByDescending(o => o.Points).ThenBy(o => o.Key).First().Key, X = c.X, Z = c.Z, Points = h.Sum(o => o.Points), Age = h.Min(o => o.Age), Units = h.SelectMany(o => o.Units).GroupBy(u => u.Key).OrderByDescending(g => g.Sum(u => u.Value)).ToDictionary(g => g.Key, g => g.Sum(u => u.Value)) }); left.RemoveAll(h.Contains);
        }
        foreach (var t in l)
        {
            if (!ids.TryGetValue(t.Key, out int n)) ids[t.Key] = n = next++; t.Id = "T" + n; var z = zones.OrderBy(q => D(q.X, q.Z, t.X, t.Z)).FirstOrDefault(); if (z == null) continue; t.Zone = z.Id;
            float vx = enemy.x - spawn.x, vz = enemy.z - spawn.z, len = MathF.Max(1f, MathF.Sqrt(vx * vx + vz * vz)), far = D(z.X, z.Z, t.X, t.Z), along = ((t.X - z.X) * vx + (t.Z - z.Z) * vz) / len;
            t.At = far <= MathF.Max(250f, z.Radius) ? name(z.Id) : (along > 0.5f * far ? "behind " : along < -0.5f * far ? "in front of " : "beside ") + name(z.Id);
        }
        return Last = l;
    }
    internal AiTarget Of(string id) => Last.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
}

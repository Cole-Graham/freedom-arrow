// "marks": the deployment planner (AiMarks.cs) on every Freedom Arrow map (zones.json, from the released package), 1 to 5 a side, with players who mark
// nothing, one zone, the bots' own zones, or everything. Checks what Lateralus asked for on 22 Dec 2026.
using System.Text.Json;
namespace FreedomArrow;
internal static class MarksSim
{
    internal static int Run(string file, bool verbose)
    {
        var fails = new SortedDictionary<string, (int n, string first)>(); int runs = 0; void Check(bool ok, string rule, string what) { if (!ok) { var f = fails.GetValueOrDefault(rule); fails[rule] = (f.n + 1, f.first ?? what); } }
        foreach (var m in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateArray())
        {
            string map = m.GetProperty("map").GetString(); var sp = m.GetProperty("spawns").EnumerateObject().Select(p => (x: p.Value[0].GetSingle(), z: p.Value[1].GetSingle())).ToList(); if (sp.Count < 2) { Console.WriteLine(map + ": no two sides"); continue; }
            var names = m.GetProperty("zones").EnumerateArray().Select(z => z[0].GetString()).ToList(); int max = int.Parse(map[..1]) >= 4 ? 5 : int.Parse(map[..1]);
            foreach (int side in new[] { 0, 1 })
            {
                var (s, e) = (sp[side], sp[1 - side]); float ax = e.x - s.x, az = e.z - s.z, l2 = ax * ax + az * az;
                var zones = m.GetProperty("zones").EnumerateArray().Select((z, i) => { float x = z[1].GetSingle(), y = z[2].GetSingle(); return new OpsZone { Id = i, X = x, Z = y, Points = z[3].GetInt32(), Rear = ((x - s.x) * ax + (y - s.z) * az) / l2 < Commander_RearShare }; }).ToList();
                int front = zones.Count(z => !z.Rear);
                for (int size = 2; size <= Math.Max(2, max); size++) for (int humans = 1; humans < size; humans++) foreach (bool flip in new[] { false, true })
                {
                    int bots = size - humans; var ids = Enumerable.Range(1, bots).ToList(); string who = $"{map} side {side} {bots} bots {humans} players"; runs++;
                    Dictionary<int, int> Plan(HashSet<int> taken, Dictionary<int, int> before) => AiMarks.Assign(ids, humans, zones, taken, before, s.x, s.z, e.x, e.z, flip);
                    var p = Plan(new(), new()); int k = AiMarks.Share(front, bots, humans); string Names(IEnumerable<int> z) => string.Join(" ", z.Select(i => names[i]));
                    if (verbose && !flip) Console.WriteLine($"{who}: front {front} of {zones.Count}, share {k}: {Names(p.Values)}");
                    Check(p.Count == bots, "every bot has a zone", who); Check(p.Values.All(z => !zones[z].Rear) || front == 0, "no bot marks a rear zone", who);
                    Check(front < 2 || p.Values.Distinct().Count() < front, "a front zone is left for the players", who); Check(p.Values.Distinct().Count() == Math.Min(bots, k), "bots spread out over their share", $"{who}: {Names(p.Values)} share {k}");
                    var same = Plan(new(), p); Check(same.All(kv => p[kv.Key] == kv.Value), "no change without a reason", who);
                    // a player marks the zone of the first bot
                    int hit = p[1]; var q = Plan(new() { hit }, p); if (front >= 2) Check(!q.Values.Contains(hit), "bots leave a zone a player marks", $"{who}: {names[hit]}");
                    Check(Plan(new() { hit }, q).All(kv => q[kv.Key] == kv.Value), "the second plan is stable", who);
                    // the players mark every zone the bots have
                    var all = p.Values.ToHashSet(); var r = Plan(all, p); if (all.Count < front) Check(!r.Values.Any(all.Contains), "bots leave all marked zones when there are others", $"{who}: {Names(all)} -> {Names(r.Values)}");
                    // everything is marked: still a plan
                    Check(Plan(zones.Select(z => z.Id).ToHashSet(), p).Count == bots, "a plan when everything is marked", who);
                    // a mark elsewhere moves nobody who is not in its way
                    var free = zones.Where(z => !z.Rear && !p.ContainsValue(z.Id)).Select(z => z.Id).ToList(); if (free.Count > 0) { var u = Plan(new() { free[^1] }, p); if (AiMarks.Share(front, bots, humans) >= bots && !free.Contains(free[^1])) Check(u.All(kv => p[kv.Key] == kv.Value), "a mark elsewhere moves nobody", who); }
                }
            }
        }
        Console.WriteLine($"{runs} deployments"); foreach (var f in fails) Console.WriteLine($"FAIL {f.Key}: {f.Value.n} times, first {f.Value.first}"); if (fails.Count == 0) Console.WriteLine("all rules hold"); return fails.Count == 0 ? 0 : 1;
    }
    const float Commander_RearShare = 0.35f;
}

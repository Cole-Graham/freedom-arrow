// "marks": the opening plan (AiMarks.cs) on every Freedom Arrow map (zones.json, from the released package), 1 to 5 bots with 0 to 4 players who mark nothing,
// one zone, the bots' own zones, or everything. Checks what Lateralus asked for on 22 Dec 2026.
using System.Text.Json;
namespace FreedomArrow;
internal static class MarksSim
{
    internal static int Run(string file, bool verbose)
    {
        var fails = new SortedDictionary<string, (int n, string first)>(); int runs = 0, pushRuns = 0; void Check(bool ok, string rule, string what) { if (!ok) { var f = fails.GetValueOrDefault(rule); fails[rule] = (f.n + 1, f.first ?? what); } }
        foreach (var m in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateArray())
        {
            string map = m.GetProperty("map").GetString(); var sp = m.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList();
            var names = m.GetProperty("zones").EnumerateArray().Select(z => z[0].GetString()).ToList();
            foreach (int side in new[] { 0, 1 })
            {
                var (own, their) = (sp[side], sp[1 - side]); var (s, e) = (own[0], their[0]); float Near(List<(float x, float z)> l, float x, float z) => l.Min(p => MathF.Sqrt((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z)));
                var zones = m.GetProperty("zones").EnumerateArray().Select((z, i) => { float x = z[1].GetSingle(), y = z[2].GetSingle(), a = Near(own, x, y), b = Near(their, x, y); var o = new OpsZone { Id = i, X = x, Z = y, Points = z[3].GetInt32(), Share = a / (a + b) }; o.Rear = o.Home; return o; }).ToList();
                var line = AiMarks.Contested(zones); string Names(IEnumerable<int> z) => string.Join(" ", z.Select(i => names[i][..1]));
                if (verbose) Console.WriteLine($"{map} side {side}: home {Names(zones.Where(z => z.Home).Select(z => z.Id))} | middle {Names(line.Select(z => z.Id))} | far {Names(zones.Where(z => z.Far).Select(z => z.Id))}");
                for (int bots = 1; bots <= 5; bots++) for (int humans = 0; humans + bots <= 5; humans++) foreach (bool push in new[] { false, true }) foreach (bool flip in new[] { false, true })
                {
                    var ids = Enumerable.Range(1, bots).ToList(); string who = $"{map} side {side} {bots} bots {humans} players{(push ? " push" : "")}"; runs++;
                    Dictionary<int, int> Plan(HashSet<int> taken, Dictionary<int, int> before) => AiMarks.Assign(ids, humans, zones, taken, before, s.x, s.z, e.x, e.z, flip, push);
                    var p = Plan(new(), new()); int k = AiMarks.Share(line.Count, bots, humans), goal = push && bots >= 3 ? AiMarks.PushZone(zones, new()) : -1; if (goal >= 0) pushRuns++; int spread = goal >= 0 ? bots - 2 : bots;
                    if (verbose && !flip && (goal >= 0 || !push) && bots + humans is 3 or 5) Console.WriteLine($"   {bots} bots {humans} players {(goal >= 0 ? "push" : "spread")}: {Names(p.OrderBy(q => q.Key).Select(q => q.Value))}");
                    Check(p.Count == bots, "every bot has a zone", who);
                    Check(p.Values.All(z => !zones[z].Home || line.Any(l => l.Id == z)), "no bot opens on a home zone", $"{who}: {Names(p.Values)}");
                    Check(p.Values.All(z => line.Any(l => l.Id == z) || z == goal), "bots open on the middle zones or the push", $"{who}: {Names(p.Values)}");
                    Check(goal < 0 || p.Values.Count(z => z == goal) == 2, "a push is two bots", $"{who}: {Names(p.Values)}");
                    Check(p.Values.Where(z => z != goal).Distinct().Count() == Math.Min(spread, k), "the others spread out", $"{who}: {Names(p.Values)} share {k}");
                    Check(humans == 0 || line.Count < 2 || line.Any(l => !p.ContainsValue(l.Id)), "a middle zone is left for the players", who);
                    Check(Plan(new(), p).All(kv => p[kv.Key] == kv.Value), "no change without a reason", $"{who}: {Names(p.Values)} -> {Names(Plan(new(), p).Values)}");
                    if (humans == 0) continue;
                    foreach (int hit in p.Values.Distinct())
                    {   // a player marks a zone the bots have
                        var q = Plan(new() { hit }, p); Check(!q.Values.Contains(hit), "bots leave a zone a player marks", $"{who}: {names[hit]}: {Names(p.Values)} -> {Names(q.Values)}");
                        Check(Plan(new() { hit }, q).All(kv => q[kv.Key] == kv.Value), "the second plan is stable", $"{who}: {names[hit]}: {Names(q.Values)} -> {Names(Plan(new() { hit }, q).Values)}");
                    }
                    var all = p.Values.ToHashSet(); var r = Plan(all, p); if (line.Any(l => !all.Contains(l.Id))) Check(!r.Values.Any(all.Contains), "bots leave all marked zones when there are others", $"{who}: {Names(all)} -> {Names(r.Values)}");
                    Check(Plan(zones.Select(z => z.Id).ToHashSet(), p).Count == bots, "a plan when everything is marked", who);
                    var home = zones.FirstOrDefault(z => z.Home && !line.Any(l => l.Id == z.Id)); if (home != null) Check(Plan(new() { home.Id }, p).All(kv => p[kv.Key] == kv.Value), "a mark at home moves nobody", who);
                }
            }
        }
        Console.WriteLine($"{runs} openings, {pushRuns} with a push"); foreach (var f in fails) Console.WriteLine($"FAIL {f.Key}: {f.Value.n} times, first {f.Value.first}"); if (fails.Count == 0) Console.WriteLine("all rules hold"); return fails.Count == 0 ? 0 : 1;
    }
}

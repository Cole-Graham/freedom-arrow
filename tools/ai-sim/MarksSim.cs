// "marks": the opening plan (AiMarks.cs) on every Freedom Arrow map (zones.json, from the released package), 1 to 5 bots with 0 to 4 players who mark nothing,
// one zone after the other, the bots' own zones, or everything. Checks what Lateralus asked for on 22 and 27 Dec 2026.
using System.Text.Json;
namespace FreedomArrow;
internal static class MarksSim
{
    internal static int Run(string file, bool verbose)
    {
        var fails = new SortedDictionary<string, (int n, string first)>(); int runs = 0, pushRuns = 0, steps = 0, pairs = 0, deep = 0, fights = 0; var none = new SortedSet<string>(); void Check(bool ok, string rule, string what) { if (!ok) { var f = fails.GetValueOrDefault(rule); fails[rule] = (f.n + 1, f.first ?? what); } }
        foreach (var m in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateArray())
        {
            string map = m.GetProperty("map").GetString(); var sp = m.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList();
            var names = m.GetProperty("zones").EnumerateArray().Select(z => z[0].GetString()).ToList();
            foreach (int side in new[] { 0, 1 })
            {
                var (own, their) = (sp[side], sp[1 - side]); var (s, e) = (own[0], their[0]); float Near(List<(float x, float z)> l, float x, float z) => l.Min(p => MathF.Sqrt((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z)));
                var zones = m.GetProperty("zones").EnumerateArray().Select((z, i) => { float x = z[1].GetSingle(), y = z[2].GetSingle(), a = Near(own, x, y), b = Near(their, x, y); var o = new OpsZone { Id = i, X = x, Z = y, Points = z[3].GetInt32(), Share = a / (a + b) }; o.Rear = o.Home; return o; }).ToList();
                var line = AiMarks.Contested(zones); string Names(IEnumerable<int> z) => string.Join(" ", z.Select(i => names[i][..1]));
                var real = new HashSet<(int from, int goal)>();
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
                    // a player marks the zone of a bot, then the zone of the next one, until nothing is left; then takes the marks back one by one
                    var marks = new HashSet<int>(); var was = p; var order = new List<int>();
                    void Look(Dictionary<int, int> q, string did)
                    {
                        string all = $"{who}: {did}: {Names(was.Values)} -> {Names(q.Values)}"; var open = line.Where(l => !marks.Contains(l.Id)).ToList(); int g2 = push && bots >= 3 ? AiMarks.PushZone(zones, marks) : -1; steps++;
                        Check(Plan(marks, q).All(kv => q[kv.Key] == kv.Value), "every plan is stable", all);
                        var moved = ids.Where(b => q[b] != was[b]).ToList(); var free = open.Where(l => !q.ContainsValue(l.Id)).ToList();
                        if (did[0] == '+') Check(moved.All(b => marks.Contains(was[b]) || was[b] == g2 || q[b] == g2), "only the bots whose zone was marked move", all);
                        if (did[0] == '+') Check(free.Count == 0 || !moved.Any(b => q[b] != g2 && ids.Any(o => o != b && q[o] == q[b])), "a bot that moves takes a free zone when there is one", all + $" free {Names(free.Select(f => f.Id))}");
                        Check(open.Count == 0 || !q.Values.Any(marks.Contains), "no bot on a marked zone while one is not marked", all);
                        var next = AiMarks.Deeper(q, zones, marks); foreach (var pair in q.GroupBy(x => x.Value).Where(x => x.Count() == 2 && x.Key != g2)) { var got = pair.Select(x => next.GetValueOrDefault(x.Key, -1)).Distinct().ToList(); pairs++; Check(got.Count == 1, "both bots of a pair get the same next zone", all); if (got[0] < 0) { if (marks.Count > 0 && g2 < 0 && !marks.Any(z => zones[z].Far)) none.Add($"{map} side {side} {names[pair.Key]}"); } else { deep++; real.Add((pair.Key, got[0])); var d = zones[got[0]]; Check(d.Far && d.Points >= zones[pair.Key].Points && !marks.Contains(d.Id) && !q.ContainsValue(d.Id), "the next zone is deeper, worth as much and nobody's", all + $" next {names[d.Id]}"); } }
                        was = q;
                    }
                    while (order.Count < zones.Count && was.Values.FirstOrDefault(z => !marks.Contains(z), -1) is >= 0 and var hit2) { marks.Add(hit2); order.Add(hit2); Look(Plan(marks, was), "+" + names[hit2]); }
                    foreach (int back in order) { marks.Remove(back); Look(Plan(marks, was), "-" + names[back]); }
                    var all = p.Values.ToHashSet(); var r = Plan(all, p); if (line.Any(l => !all.Contains(l.Id))) Check(!r.Values.Any(all.Contains), "bots leave all marked zones when there are others", $"{who}: {Names(all)} -> {Names(r.Values)}");
                    Check(Plan(zones.Select(z => z.Id).ToHashSet(), p).Count == bots, "a plan when everything is marked", who);
                    var home = zones.FirstOrDefault(z => z.Home && !line.Any(l => l.Id == z.Id)); if (home != null) Check(Plan(new() { home.Id }, p).All(kv => p[kv.Key] == kv.Value), "a mark at home moves nobody", who);
                }
                // battle: every pair the plans above made. They take their front zone, then both go for the deeper zone, also when a third zone in the middle is still open; beaten there, the promise is over
                foreach (var (first, goal) in real.OrderBy(x => x))
                {
                    var from = zones[first]; fights++;
                    foreach (var z in zones) z.Owner = z.Home ? 1 : 0; var gs = new[] { 1, 2 }.Select(b => new BattleGroup { Bot = b, Zone = from.Id, Promised = true, Deeper = goal }).ToList(); string at = $"{map} side {side} from {names[from.Id]} to {names[goal]}";
                    var us = gs.Select(g => Enumerable.Range(0, 5).Select(i => new OpsUnit { Id = g.Bot * 10 + i, X = s.x + i * 20, Z = s.z, Value = 150f }).ToList()).ToList(); var to = new Dictionary<int, (float x, float z)>(); bool early = false; var there = new bool[2]; float stop = 900;
                    for (float t = 6; t < stop; t += 6)
                    {   // and 60 s more, on their way
                        if (stop == 900 && there.All(x => x)) stop = t + 60;
                        for (int i = 0; i < 2; i++) { foreach (var o in AiOps.Plan(gs[i], us[i], new(), zones, new() { gs[1 - i] }, s.x, s.z, t, t, (x, z) => (x, z))) to[o.Unit] = (o.X, o.Z); if (gs[i].Zone == goal) { there[i] = true; if (from.Owner != 1) early = true; } }
                        foreach (var u in us.SelectMany(u => u)) if (to.TryGetValue(u.Id, out var q)) { float dx = q.x - u.X, dz = q.z - u.Z, l = MathF.Sqrt(dx * dx + dz * dz), k = l < 90f ? 1f : 90f / l; u.X += dx * k; u.Z += dz * k; }
                        if (us.Any(u => u.Count(q => MathF.Abs(q.X - from.X) < 250 && MathF.Abs(q.Z - from.Z) < 250) >= 2)) from.Owner = 1;
                    }
                    Check(!early, "the front zone is taken first", at); Check(there.All(x => x) && gs.All(g => g.Zone == goal), "both bots push on to the deeper zone and stay with it", $"{at}: {string.Join(", ", gs.Select(g => names[g.Zone] + " " + g.Why))}");
                }
            }
        }
        Console.WriteLine($"{runs} openings, {pushRuns} with a push; {steps} marks put or taken back, {pairs} times two bots on one zone, {deep} of them with a deeper zone; {fights} battles");  if (none.Count > 0) Console.WriteLine($"no deeper zone worth as much ({none.Count}): " + string.Join("; ", none)); foreach (var f in fails) Console.WriteLine($"FAIL {f.Key}: {f.Value.n} times, first {f.Value.first}"); if (fails.Count == 0) Console.WriteLine("all rules hold"); return fails.Count == 0 ? 0 : 1;
    }
}

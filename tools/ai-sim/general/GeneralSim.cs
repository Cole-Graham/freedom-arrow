// The LLM general (AiGeneral.cs, models behind tools/ai-general/bridge.py) against the plain Commander on the real maps, in the simulator of duel/Duel.cs.
// general.sh [matches] [map text] [none|general|both]. Every seed is played twice with the same money and purchases: once with the models, once without, so
// the only difference is the orders. Units are a value, a speed and a range: this tests plans, not combined arms and not buying.
using FreedomArrow;
using System.Net.Http;
using System.Text.Json;
internal static class GeneralSim
{
    sealed class U { public int Id, Side, Bot, Zone = -1; public float X, Z, Value, Hp = 1, Speed, GX = float.NaN, GZ; public OpsKind K; public bool Cap; }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };
    const int Bots = 4; const string Url = "http://127.0.0.1:8977/";

    // share of the zone points that side `us` scored; llm: that side gets the models
    static (float share, AiGeneral g) Play(JsonElement map, int seed, string mode, Action<string> log)
    {
        var r = new Random(seed); int side = seed % 2; var names = new List<string>();
        var sp = map.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList(); float NearS(int s, OpsZone z) => sp[s].Min(p => D(p.x, p.z, z.X, z.Z));
        var pos = new List<(float x, float z, int p)>(); foreach (var j in map.GetProperty("zones").EnumerateArray()) { names.Add(j[0].GetString()); pos.Add((j[1].GetSingle(), j[2].GetSingle(), j[3].GetInt32())); }
        List<OpsZone> View(int s) => pos.Select((p, i) => new OpsZone { Id = i + 1, X = p.x, Z = p.z, Points = p.p }).Select(z => { float a = NearS(s, z), b = NearS(1 - s, z); z.Share = a / (a + b); return z; }).ToList();
        var view = new[] { View(0), View(1) }; var owner = new int[pos.Count + 1]; Array.Fill(owner, -1); var cap = new float[pos.Count + 1]; var score = new float[2]; var dead = new float[2]; var us = new List<U>(); int next = 1;
        var money = new float[2, Bots]; for (int s = 0; s < 2; s++) for (int b = 0; b < Bots; b++) money[s, b] = 1100f;
        var gs = new[] { 0, 1 }.Select(s => Enumerable.Range(0, Bots).Select(b => new BattleGroup { Bot = b + 1, Plus = s == 0 }).ToList()).ToArray(); var seen = new Dictionary<int, (U u, float x, float z, float t)>[] { new(), new() };
        for (int s = 0; s < 2; s++) foreach (var (b, z) in AiMarks.Assign(Enumerable.Range(1, Bots).ToList(), 0, view[s], new(), new(), sp[s][0].x, sp[s][0].z, sp[1 - s][0].x, sp[1 - s][0].z, r.Next(2) == 0, r.Next(3) == 0)) { gs[s][b - 1].Zone = z; gs[s][b - 1].Promised = true; }
        AiGeneral gen = null; string match = $"sim-{map.GetProperty("map").GetString().Replace(' ', '_')}-{seed}-{mode}-{Environment.ProcessId}";
        if (mode != "none") gen = new AiGeneral(async (level, state) => { var a = await http.PostAsync(Url + level + "/" + match, new StringContent(state)); string t = await a.Content.ReadAsStringAsync(); return a.IsSuccessStatusCode ? t : throw new Exception(t); }, log, mode == "both", true);
        List<OpsEnemy> Known(int s, float t) => seen[s].Values.Select(q => new OpsEnemy { X = q.x, Z = q.z, Value = q.u.Value, Age = t - q.t }).ToList();
        void Look(int s) { foreach (var z in view[s]) { z.Owner = owner[z.Id] == s ? 1 : owner[z.Id] < 0 ? 0 : -1; z.EnemyIn = us.Any(u => u.Side != s && D(u.X, u.Z, z.X, z.Z) < 220f); z.Rear = z.Owner == 0 && !z.EnemyIn && z.Home; } }
        void Command(float t)
        {
            Look(side); var l = gs[side].Select(g => { var m = us.Where(u => u.Side == side && u.Bot == g.Bot).ToList(); float v = Math.Max(1f, m.Sum(u => u.Value)); return new GeneralGroup { G = g, Money = money[side, g.Bot - 1], X = m.Count == 0 ? sp[side][0].x : m.Sum(u => u.X * u.Value) / v, Z = m.Count == 0 ? sp[side][0].z : m.Sum(u => u.Z * u.Value) / v }; }).ToList();
            gen.Tick(t, l, view[side], id => names[id - 1], Known(side, t), dead[side], dead[1 - side]);
        }
        if (gen != null) { Command(-60f); for (float t = -59f; t < 0f; t++) Command(t); }
        for (float t = 0; t < 1500; t++)
        {
            for (int s = 0; s < 2; s++) for (int b = 0; b < Bots; b++)
            {   // the random numbers are drawn in every second, so both games of a seed get the same purchases
                money[s, b] += 2.6f; float c = 40 + r.Next(0, 6) * 30; int at = r.Next(sp[s].Count), dx = r.Next(-100, 100), v = r.Next(12, 24); if ((int)t % 3 != 0 || money[s, b] < c) continue; money[s, b] -= c; us.Add(new U { Id = next++, Side = s, Bot = b + 1, X = sp[s][at].x + dx, Z = sp[s][at].z, Value = c, Speed = v });
            }
            for (int s = 0; s < 2; s++)
            {
                foreach (var e in us) if (e.Side != s && us.Any(f => f.Side == s && D(f.X, f.Z, e.X, e.Z) < 800f)) seen[s][e.Id] = (e, e.X, e.Z, t);
                foreach (var k in seen[s].Where(q => t - q.Value.t > 75f || q.Value.u.Hp <= 0).Select(q => q.Key).ToList()) seen[s].Remove(k);
            }
            if (gen != null) Command(t);
            if ((int)t % 6 == 0)
                for (int s = 0; s < 2; s++)
                {
                    Look(s); var zones = view[s]; var es = Known(s, t);
                    foreach (var z in zones.Where(z => z.Rear)) if (!us.Any(u => u.Side == s && u.Cap && u.Zone == z.Id)) { var u = us.Where(u => u.Side == s && !u.Cap).OrderBy(u => D(u.X, u.Z, z.X, z.Z)).FirstOrDefault(); if (u != null) { u.Cap = true; u.Zone = z.Id; u.GX = z.X; u.GZ = z.Z; } }
                    foreach (var u in us.Where(u => u.Side == s && u.Cap && owner[u.Zone] == s)) u.Cap = false;
                    foreach (var g in gs[s])
                    {
                        var mine = us.Where(u => u.Side == s && u.Bot == g.Bot && !u.Cap).ToList(); var o = AiOps.Plan(g, mine.Select(u => new OpsUnit { Id = u.Id, X = u.X, Z = u.Z, Value = u.Value * u.Hp }).ToList(), es, zones, gs[s].Where(q => q != g).ToList(), sp[s][0].x, sp[s][0].z, t, t, (x, z) => (x, z));
                        foreach (var q in o) { var u = mine.First(u => u.Id == q.Unit); u.K = q.Kind; u.GX = q.X + (u.Id * 37 % 180) - 90; u.GZ = q.Z + (u.Id * 71 % 180) - 90; }
                    }
                }
            foreach (var u in us) if (!float.IsNaN(u.GX)) { float d = D(u.X, u.Z, u.GX, u.GZ); bool fight = u.K != OpsKind.FallBack && us.Any(e => e.Side != u.Side && D(e.X, e.Z, u.X, u.Z) < 600f); if (d > 5f && !fight) { float k = Math.Min(1f, u.Speed / d); u.X += (u.GX - u.X) * k; u.Z += (u.GZ - u.Z) * k; } }
            var hit = new Dictionary<U, float>(); foreach (var u in us) { var e = us.Where(e => e.Side != u.Side && D(e.X, e.Z, u.X, u.Z) < 700f).OrderBy(e => D(e.X, e.Z, u.X, u.Z)).FirstOrDefault(); if (e != null) hit[e] = hit.GetValueOrDefault(e) + 0.02f * u.Value; }
            foreach (var (e, h) in hit) e.Hp -= h / e.Value; foreach (var u in us.Where(u => u.Hp <= 0)) dead[u.Side] += u.Value; us.RemoveAll(u => u.Hp <= 0);
            for (int i = 1; i <= pos.Count; i++)
            {
                bool a = us.Any(u => u.Side == 0 && D(u.X, u.Z, pos[i - 1].x, pos[i - 1].z) < 220f), b = us.Any(u => u.Side == 1 && D(u.X, u.Z, pos[i - 1].x, pos[i - 1].z) < 220f); if (a == b) { cap[i] = 0; continue; }
                int s = a ? 0 : 1; if (owner[i] != s && (cap[i] += 1) >= 15) { owner[i] = s; cap[i] = 0; }
            }
            if ((int)t % 5 == 0) for (int i = 1; i <= pos.Count; i++) if (owner[i] >= 0) score[owner[i]] += pos[i - 1].p;
        }
        if (gen != null) http.PostAsync(Url + "end/" + match, new StringContent("{}")).Wait();
        return (score[side] / Math.Max(1f, score[0] + score[1]), gen);
    }
    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 1; string want = a.Length > 1 ? a[1] : "", mode = a.Length > 2 ? a[2] : "general"; int par = a.Length > 3 ? int.Parse(a[3]) : 4; bool verbose = a.Contains("-v"); int first = a.Length > 4 && int.TryParse(a[4], out int f) ? f : 0;
        var maps = JsonDocument.Parse(File.ReadAllText("zones.json")).RootElement.EnumerateArray().Where(m => want.Split(',').Any(w => m.GetProperty("map").GetString().Contains(w))).ToList(); var o = new object(); var rows = new List<(float with, float without)>();
        Parallel.ForEach(maps.SelectMany(m => Enumerable.Range(first, n).Select(s => (m, s))), new ParallelOptions { MaxDegreeOfParallelism = par }, q =>
        {
            var without = Play(q.m, q.s, "none", null).share; var (with, g) = Play(q.m, q.s, mode, s => { if (verbose) lock (o) Console.WriteLine($"  [{q.m.GetProperty("map").GetString()} {q.s}] {s}"); });
            lock (o) { rows.Add((with, without)); Console.WriteLine($"{q.m.GetProperty("map").GetString(),-26} seed {q.s}: share of the points with {mode} {with:P0}, without {without:P0}" + (g == null ? "" : $" | {g.Calls} calls, {g.Seconds / Math.Max(1, g.Calls):0.0} s each, {g.Failed} failed, {g.Bad} bad orders")); }
        });
        var d = rows.Select(x => (double)(x.with - x.without)).ToList(); double mean = d.Average(), sd = d.Count > 1 ? Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (d.Count - 1)) : 0;
        Console.WriteLine($"TOTAL {rows.Count} pairs: won {rows.Count(x => x.with > 0.5f)} with {mode}, {rows.Count(x => x.without > 0.5f)} without; mean share {rows.Average(x => x.with):P1} against {rows.Average(x => x.without):P1}, difference {mean * 100:0.0} points +- {1.96 * sd / Math.Sqrt(d.Count) * 100:0.0}; better in {d.Count(x => x > 0.005)}, worse in {d.Count(x => x < -0.005)}");
        return 0;
    }
}

// The LLM general (AiGeneral.cs, models behind tools/ai-general/bridge.py) against the plain Commander on the real maps, in the simulator of duel/Duel.cs.
// general.sh [matches] [map text] [none|general|script|one]. script: no model, every bot is split in three groups that go for different zones, some change every 15 s (tests AiForces and the answer format); one: the same script with one army per bot. Every seed is played twice with the same money and purchases: once with the models, once without, so
// the only difference is the orders. Units are a value, a speed and a range: this tests plans, not combined arms and not buying.
using FreedomArrow;
using System.Net.Http;
using System.Text.Json;
internal static class GeneralSim
{
    sealed class U { public int Id, Side, Bot, Zone = -1; public float X, Z, Value, Hp = 1, Speed, GX = float.NaN, GZ; public OpsKind K; public bool Cap; public AiRole Kind; }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };
    const int Bots = 3; static readonly string Url = $"http://127.0.0.1:{Environment.GetEnvironmentVariable("PORT") ?? "8977"}/";

    // share of the zone points that side `us` scored; llm: that side gets the models
    static (float share, AiGeneral g, float clump, float groups) Play(JsonElement map, int seed, string mode, Action<string> log)
    {
        var r = new Random(seed); int side = seed % 2; var names = new List<string>();
        var sp = map.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList(); float NearS(int s, OpsZone z) => sp[s].Min(p => D(p.x, p.z, z.X, z.Z));
        var pos = new List<(float x, float z, int p)>(); foreach (var j in map.GetProperty("zones").EnumerateArray()) { names.Add(j[0].GetString()); pos.Add((j[1].GetSingle(), j[2].GetSingle(), j[3].GetInt32())); }
        List<OpsZone> View(int s) => pos.Select((p, i) => new OpsZone { Id = i + 1, X = p.x, Z = p.z, Points = p.p }).Select(z => { float a = NearS(s, z), b = NearS(1 - s, z); z.Share = a / (a + b); return z; }).ToList();
        var view = new[] { View(0), View(1) }; var owner = new int[pos.Count + 1]; Array.Fill(owner, -1); var cap = new float[pos.Count + 1]; var score = new float[2]; var dead = new float[2]; var us = new List<U>(); int next = 1;
        var money = new float[2, Bots]; for (int s = 0; s < 2; s++) for (int b = 0; b < Bots; b++) money[s, b] = 1100f;
        var gs = new[] { 0, 1 }.Select(s => Enumerable.Range(0, Bots).Select(b => { var f = new BotForces(); f.Init(b + 1, s == side); return f; }).ToList()).ToArray(); int moves = 0; double clump = 0, live = 0; int looks = 0; var seen = new Dictionary<int, (U u, float x, float z, float t)>[] { new(), new() };
        for (int s = 0; s < 2; s++) foreach (var (b, z) in AiMarks.Assign(Enumerable.Range(1, Bots).ToList(), 0, view[s], new(), new(), sp[s][0].x, sp[s][0].z, sp[1 - s][0].x, sp[1 - s][0].z, r.Next(2) == 0, r.Next(3) == 0)) { gs[s][b - 1].G[0].Zone = z; gs[s][b - 1].G[0].Promised = true; }
        AiGeneral gen = null; string match = $"sim-{map.GetProperty("map").GetString().Replace(' ', '_')}-{seed}-{mode}-{Environment.ProcessId}";
        if (mode != "none") gen = new AiGeneral(mode is "script" or "one" ? (_, state) => Task.FromResult(Script(state, mode == "script")) : async (level, state) => { var a = await http.PostAsync(Url + level + "/" + match, new StringContent(state)); string t = await a.Content.ReadAsStringAsync(); return a.IsSuccessStatusCode ? t : throw new Exception(t); }, log, true) { Free = Environment.GetEnvironmentVariable("FREE") == "1", Spawn = sp[side][0], EnemySpawn = sp[1 - side][0] };
        List<OpsEnemy> Known(int s, float t) => seen[s].Values.Select(q => new OpsEnemy { X = q.x, Z = q.z, Value = q.u.Value, Age = t - q.t, Kind = q.u.Kind.ToString() }).ToList();
        void Look(int s) { foreach (var z in view[s]) { z.Owner = owner[z.Id] == s ? 1 : owner[z.Id] < 0 ? 0 : -1; z.EnemyIn = us.Any(u => u.Side != s && D(u.X, u.Z, z.X, z.Z) < 220f); z.Rear = z.Owner == 0 && !z.EnemyIn && z.Home; } }
        void Command(float t)
        {
            Look(side); var l = gs[side].Select((g, b) => new GeneralBot { Bot = b + 1, Army = g, Money = money[side, b], Units = us.Where(u => u.Side == side && u.Bot == b + 1).Select(u => new GeneralUnit { Group = g.Of(u.Id), Kind = u.Kind, X = u.X, Z = u.Z, Value = u.Value * u.Hp, Fights = !u.Cap }).ToList() }).ToList();
            gen.Tick(t, l, view[side], id => names[id - 1], Known(side, t), dead[side], dead[1 - side]);
        }
        if (gen != null) { Command(-60f); for (float t = -59f; t < 0f; t++) Command(t); }
        for (float t = 0; t < 1500; t++)
        {
            for (int s = 0; s < 2; s++) for (int b = 0; b < Bots; b++)
            {   // the random numbers are drawn in every second, so both games of a seed get the same purchases
                money[s, b] += 2.6f; float c = 40 + r.Next(0, 6) * 30; int at = r.Next(sp[s].Count), dx = r.Next(-100, 100), v = r.Next(12, 24); if ((int)t % 3 != 0 || money[s, b] < c) continue; money[s, b] -= c; us.Add(new U { Id = next++, Side = s, Bot = b + 1, X = sp[s][at].x + dx, Z = sp[s][at].z, Value = c, Speed = v, Kind = Kinds[next % Kinds.Length] });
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
                    foreach (var f in gs[s])
                    {
                        var all = us.Where(u => u.Side == s && u.Bot == f.G[0].Bot && !u.Cap).ToList();
                        if (s == side && gen != null)
                        {
                            var pieces = all.Select(u => { var p = new ForcePiece { Id = u.Id, X = u.X, Z = u.Z, Free = AiOps.EnemyAt(es, u.X, u.Z, 700f) < 60f }; p.Add(u.Kind); return p; }).ToList(); moves += f.Assign(pieces, n => { var z = zones.FirstOrDefault(z => z.Id == (f.G[n].Command?.Zone ?? f.G[n].Zone)); return z == null ? sp[s][0] : (z.X, z.Z); }).Count;
                            for (int n = 1; n < BotForces.Max; n++) { int c = all.Count(u => f.Of(u.Id) == n); if (c > 0 && c < 2 && pieces.All(p => p.Free)) throw new Exception($"group {f.G[n].Id} has {c} units and nobody is in a fight"); }
                        }
                        foreach (var g in f.Groups().ToList())
                        {
                            var mine = all.Where(u => f.Of(u.Id) == g.Part).ToList(); var o = AiOps.Plan(g, mine.Select(u => new OpsUnit { Id = u.Id, X = u.X, Z = u.Z, Value = u.Value * u.Hp }).ToList(), es, zones, gs[s].SelectMany(q => q.Groups()).Where(q => q != g).ToList(), sp[s][0].x, sp[s][0].z, t, t, (x, z) => (x, z));
                            float j = g.Plus && g.WaveValue <= 0f ? 0f : 1f; foreach (var q in o) { var u = mine.First(u => u.Id == q.Unit); u.K = q.Kind; u.GX = q.X + ((u.Id * 37 % 180) - 90) * j; u.GZ = q.Z + ((u.Id * 71 % 180) - 90) * j; }
                        }
                        // the biggest clump of a bot: its largest share of units within 200 of one of them
                        if (s == side && t >= 180 && all.Count >= 5) { looks++; live += f.Groups().Count(); clump += all.Max(u => all.Count(q => D(q.X, q.Z, u.X, u.Z) < 200f)) / (double)all.Count; }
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
        if (gen != null) log($"{moves} pieces changed group");
        return (score[side] / Math.Max(1f, score[0] + score[1]), gen, (float)(clump / Math.Max(1, looks)), (float)(live / Math.Max(1, looks)));
    }
    static readonly AiRole[] Kinds = { AiRole.Armor, AiRole.Inf, AiRole.AT, AiRole.Ifv, AiRole.Inf, AiRole.AT, AiRole.Armor, AiRole.Inf, AiRole.Recon };
    static string Script(string state, bool split)
    {
        using var j = JsonDocument.Parse(state); var r = j.RootElement; int t = r.GetProperty("t").GetInt32(); var spawn = r.GetProperty("our_spawn"); float P(JsonElement e, int i) => (float)e.GetProperty("pos")[i].GetDouble();
        var zs = r.GetProperty("zones").EnumerateArray().Where(z => z.GetProperty("place").GetString() != "our side" || z.GetProperty("enemy_inside").GetBoolean()).OrderBy(z => D(P(z, 0), P(z, 1), (float)spawn[0].GetDouble(), (float)spawn[1].GetDouble())).Select(z => z.GetProperty("zone").GetString()).ToList(); var gs = new List<object>();
        foreach (var b in r.GetProperty("bots").EnumerateArray())
        {
            int id = b.GetProperty("bot").GetInt32(); gs.Add(new { group = id + "A", zone = zs[id % zs.Count], stance = "push" }); if (!split || t / 120 % 5 == 4) continue;   // now and then all of them join again
            gs.Add(new { group = id + "B", units = new { Armor = 1, Inf = 2, AT = 1 }, zone = zs[(id + 1) % zs.Count], stance = "hold", side = "left" }); gs.Add(new { group = id + "c", units = new { Ifv = 1 + t / 60 % 2, Inf = 1, AT = 1 }, zone = zs[id % zs.Count], stance = "push" });
        }
        return JsonSerializer.Serialize(new { plan = "script", groups = gs, buy = new[] { new { bot = 1, unit = "x", count = 1 } }, fires = new[] { new { zone = zs[0], wait = true } } });
    }
    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 1; string want = a.Length > 1 ? a[1] : "", mode = a.Length > 2 ? a[2] : "general"; int par = a.Length > 3 ? int.Parse(a[3]) : 4; bool verbose = a.Contains("-v"); int first = a.Length > 4 && int.TryParse(a[4], out int f) ? f : 0;
        var maps = JsonDocument.Parse(File.ReadAllText("zones.json")).RootElement.EnumerateArray().Where(m => want.Split(',').Any(w => m.GetProperty("map").GetString().Contains(w))).ToList(); var o = new object(); var rows = new List<(float with, float without)>();
        Parallel.ForEach(maps.SelectMany(m => Enumerable.Range(first, n).Select(s => (m, s))), new ParallelOptions { MaxDegreeOfParallelism = par }, q =>
        {
            var (without, _, clump0, _) = Play(q.m, q.s, "none", null); var (with, g, clump1, groups) = Play(q.m, q.s, mode, s => { if (verbose) lock (o) Console.WriteLine($"  [{q.m.GetProperty("map").GetString()} {q.s}] {s}"); });
            lock (o) { rows.Add((with, without)); Console.WriteLine($"{q.m.GetProperty("map").GetString(),-26} seed {q.s}: share of the points with {mode} {with:P0}, without {without:P0}" + (g == null ? "" : $" | {g.Calls} calls, {g.Seconds / Math.Max(1, g.Calls):0.0} s each, {g.Failed} failed, {g.Bad} bad orders, {groups:0.0} groups a bot, biggest clump {clump1:P0} against {clump0:P0}")); }
        });
        var d = rows.Select(x => (double)(x.with - x.without)).ToList(); double mean = d.Average(), sd = d.Count > 1 ? Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (d.Count - 1)) : 0;
        Console.WriteLine($"TOTAL {rows.Count} pairs: won {rows.Count(x => x.with > 0.5f)} with {mode}, {rows.Count(x => x.without > 0.5f)} without; mean share {rows.Average(x => x.with):P1} against {rows.Average(x => x.without):P1}, difference {mean * 100:0.0} points +- {1.96 * sd / Math.Sqrt(d.Count) * 100:0.0}; better in {d.Count(x => x > 0.005)}, worse in {d.Count(x => x < -0.005)}");
        return 0;
    }
}

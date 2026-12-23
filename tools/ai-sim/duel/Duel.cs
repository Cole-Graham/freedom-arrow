// Battle groups of this version (AiOps.cs, AiMarks.cs) against those of an earlier one on every real map: duel.sh [GIT_REF] [matches per map]. A plain model
// (value, speed, range), so it says whether a change of the rules makes the groups worse, not how strong they are in the game.
using FreedomArrow;
internal static class Duel
{
    internal static int kept, planned; internal static double nz, dz, dp, c3, p3, hq, hp;
    sealed class U { public int Id, Side, Bot, Zone = -1; public float X, Z, Value, Hp, Speed, GX, GZ; public OpsKind K; public bool Cap; }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    internal static int Run(int matches, bool verbose, System.Text.Json.JsonElement map)
    {
        if (float.TryParse(Environment.GetEnvironmentVariable("GUARD"), out var gd)) AiOps.Guard = gd; int watch = Environment.GetEnvironmentVariable("WATCH") is { } wm ? int.Parse(wm) : 0; int win = 0, loss = 0; double outN = 0, outO = 0, nN = 0, nO = 0; int waves = 0, backs = 0, stalls = 0, hops = 0; double groupMin = 0;
        for (int m = 0; m < matches; m++)
        {
            var r = new Random(m); int newSide = m % 2; var zones = new List<OpsZone>(); var owner = new Dictionary<int, int>(); var cap = new Dictionary<int, float>();
            var sp = map.GetProperty("spawns").EnumerateObject().Select(p => p.Value.EnumerateArray().Select(q => (x: q[0].GetSingle(), z: q[1].GetSingle())).ToList()).ToList(); float NearS(int s, float x, float z) => sp[s].Min(p => D(p.x, p.z, x, z));
            foreach (var j in map.GetProperty("zones").EnumerateArray()) { int id = zones.Count + 1; zones.Add(new OpsZone { Id = id, X = j[1].GetSingle(), Z = j[2].GetSingle(), Points = j[3].GetInt32() }); owner[id] = -1; cap[id] = 0; }
            float[] sx = { sp[0][0].x, sp[1][0].x }, sz = { sp[0][0].z, sp[1][0].z }; var us = new List<U>(); int next = 1; var money = new float[2, 4]; for (int s = 0; s < 2; s++) for (int b = 0; b < 4; b++) money[s, b] = 1100f;
            var gs = Enumerable.Range(0, 4).Select(b => new BattleGroup { Bot = b, Plus = Environment.GetEnvironmentVariable("PLUS") != "0" }).ToList(); var gp = Enumerable.Range(0, 4).Select(b => new BattleGroupPrev { Bot = b }).ToList(); { var oz = zones; foreach (var z in oz) { float a0 = NearS(newSide, z.X, z.Z), b0 = NearS(1 - newSide, z.X, z.Z); z.Share = a0 / (a0 + b0); } var pl = AiMarks.Assign(new() { 0, 1, 2, 3 }, 0, oz, new(), new(), sx[newSide], sz[newSide], sx[1 - newSide], sz[1 - newSide], r.Next(2) == 0, r.Next(3) == 0); foreach (var (b, z) in pl) { gs[b].Zone = z; gs[b].Promised = true; } } var plan0 = gs.Select(g => g.Zone).ToArray(); var seen = new Dictionary<int, (U u, float x, float z, float t)>[] { new(), new() }; var score = new float[2]; var idle = new float[4]; var lastZone = new int[4];
            for (float t = 0; t < 1500; t += 1f)
            {
                for (int s = 0; s < 2; s++) for (int b = 0; b < 4; b++)
                    { money[s, b] += 2.6f; float c = 40 + r.Next(0, 6) * 30; if ((int)t % 3 == 0 && money[s, b] >= c) { money[s, b] -= c; us.Add(new U { Id = next++, Side = s, Bot = b, X = sp[s][next % sp[s].Count].x + r.Next(-100, 100), Z = sp[s][next % sp[s].Count].z, Value = c, Hp = 1, Speed = r.Next(12, 24), GX = float.NaN }); } }
                for (int s = 0; s < 2; s++)
                {
                    foreach (var e in us) if (e.Side != s && us.Any(f => f.Side == s && D(f.X, f.Z, e.X, e.Z) < 800f)) seen[s][e.Id] = (e, e.X, e.Z, t);
                    foreach (var k in seen[s].Where(q => t - q.Value.t > 75f || q.Value.u.Hp <= 0).Select(q => q.Key).ToList()) seen[s].Remove(k);
                }
                if ((int)t % 6 == 0)
                    for (int s = 0; s < 2; s++)
                    {
                        foreach (var z in zones) { z.Owner = owner[z.Id] == s ? 1 : owner[z.Id] < 0 ? 0 : -1; z.EnemyIn = us.Any(u => u.Side != s && D(u.X, u.Z, z.X, z.Z) < 220f); { float a0 = NearS(s, z.X, z.Z), b0 = NearS(1 - s, z.X, z.Z), ax = sx[1 - s] - sx[s], az = sz[1 - s] - sz[s]; z.Share = a0 / (a0 + b0); z.Rear = z.Owner == 0 && !z.EnemyIn && (s == newSide ? z.Home : ((z.X - sx[s]) * ax + (z.Z - sz[s]) * az) / (ax * ax + az * az) < 0.35f); } }
                        foreach (var z in zones.Where(z => z.Rear)) if (!us.Any(u => u.Side == s && u.Cap && u.Zone == z.Id)) { var u = us.Where(u => u.Side == s && !u.Cap).OrderBy(u => D(u.X, u.Z, z.X, z.Z)).FirstOrDefault(); if (u != null) { u.Cap = true; u.Zone = z.Id; u.GX = z.X; u.GZ = z.Z; } }
                        foreach (var u in us.Where(u => u.Side == s && u.Cap && zones.First(z => z.Id == u.Zone).Owner == 1)) u.Cap = false;
                        var es = seen[s].Values.Select(q => new OpsEnemy { X = q.x, Z = q.z, Value = q.u.Value, Age = t - q.t }).ToList();
                        for (int b = 0; b < 4; b++)
                        {
                            var mine = us.Where(u => u.Side == s && u.Bot == b && !u.Cap).ToList();
                            List<OpsOrder> o; var g = gs[b]; var ous = mine.Select(u => new OpsUnit { Id = u.Id, X = u.X, Z = u.Z, Value = u.Value * u.Hp }).ToList();
                            if (s != newSide) { var gq = gp[b]; o = AiOpsPrev.Plan(gq, ous, es, zones, gp.Where(q => q != gq).ToList(), sx[s], sz[s], t, t, (x, z) => (x, z)); foreach (var q in o) { var u = mine.First(u => u.Id == q.Unit); u.K = q.Kind; u.GX = q.X + r.Next(-90, 90); u.GZ = q.Z + r.Next(-90, 90); } continue; }
                            if (b == 0 && t >= 300f && (int)t % 30 == 0) lock (typeof(Duel)) { nz++; dz += gs.Select(q => q.Zone).Distinct().Count(); dp += gp.Select(q => q.Zone).Distinct().Count(); if (gs.GroupBy(q => q.Zone).Any(q => q.Count() >= 3)) c3++; if (gp.GroupBy(q => q.Zone).Any(q => q.Count() >= 3)) p3++; hq += gs.Count(q => zones.Any(z => z.Id == q.Zone && z.Share < 0.435f && z.Owner == 1 && !z.EnemyIn && AiOps.EnemyAt(es, z.X, z.Z, 900f) < 60f)); hp += gp.Count(q => zones.Any(z => z.Id == q.Zone && z.Share < 0.435f && z.Owner == 1 && !z.EnemyIn && AiOps.EnemyAt(es, z.X, z.Z, 900f) < 60f)); } if (t == 150f) { lock (typeof(Duel)) { planned++; if (g.Zone == plan0[b]) kept++; } } o = AiOps.Plan(g, ous, es, zones, gs.Where(q => q != g).ToList(), sx[s], sz[s], t, t, (x, z) => (x, z));
                            foreach (var q in o) { var u = mine.First(u => u.Id == q.Unit); u.K = q.Kind; u.GX = q.X + r.Next(-90, 90); u.GZ = q.Z + r.Next(-90, 90); }
                            if (g.Zone != lastZone[b]) { hops++; lastZone[b] = g.Zone; } if (g.Wave.Count == 0 && g.Value > 300) { idle[b] += 6; if (idle[b] > 200) { stalls++; idle[b] = 0; if (verbose) Console.WriteLine($"   STALL match {m} t={t} bot {b}: {g.State} zone {g.Zone} {g.Why}"); } } else idle[b] = 0; groupMin++;
                            if (verbose && m == watch && (int)t % 30 == 0) Console.WriteLine($"t={t,4} bot {b} zone {g.Zone,2} [{g.Why}] {g.State} | wave {g.WaveValue:0} at {g.WaveX:0},{g.WaveZ:0}, own {us.Where(u => u.Side == s).Sum(u => u.Value):0} enemy {us.Where(u => u.Side != s).Sum(u => u.Value):0} zones {string.Join("", zones.Select(z => owner[z.Id] == s ? "O" : owner[z.Id] < 0 ? "." : "x"))}");
                        }
                    }
                foreach (var u in us) if (!float.IsNaN(u.GX)) { float d = D(u.X, u.Z, u.GX, u.GZ); bool fighting = u.K != OpsKind.FallBack && us.Any(e => e.Side != u.Side && D(e.X, e.Z, u.X, u.Z) < 600f); if (d > 5f && !fighting) { float k = Math.Min(1f, u.Speed / d); u.X += (u.GX - u.X) * k; u.Z += (u.GZ - u.Z) * k; } }
                var hit = new Dictionary<U, float>(); foreach (var u in us) { var e = us.Where(e => e.Side != u.Side && D(e.X, e.Z, u.X, u.Z) < 700f).OrderBy(e => D(e.X, e.Z, u.X, u.Z)).FirstOrDefault(); if (e != null) hit[e] = hit.GetValueOrDefault(e) + 0.02f * u.Value * u.Hp; }
                foreach (var (e, h) in hit)
                {
                    e.Hp -= h / e.Value; if (e.Hp > 0) continue;
                    float own = us.Where(f => f.Side == e.Side && f.Hp > 0 && D(f.X, f.Z, e.X, e.Z) < 500f).Sum(f => f.Value) + e.Value, en = us.Where(f => f.Side != e.Side && D(f.X, f.Z, e.X, e.Z) < 900f).Sum(f => f.Value); bool o = en > 1.3f * own;
                    if (e.Side == newSide) { nN++; if (o) outN++; } else { nO++; if (o) outO++; }
                }
                us.RemoveAll(u => u.Hp <= 0);
                foreach (var z in zones)
                {
                    bool a = us.Any(u => u.Side == 0 && D(u.X, u.Z, z.X, z.Z) < 220f), b = us.Any(u => u.Side == 1 && D(u.X, u.Z, z.X, z.Z) < 220f); if (a == b) { cap[z.Id] = 0; continue; } int s = a ? 0 : 1;
                    if (owner[z.Id] != s && (cap[z.Id] += 1) >= 15) { owner[z.Id] = s; cap[z.Id] = 0; }
                }
                if ((int)t % 5 == 0) for (int s = 0; s < 2; s++) score[s] += zones.Where(z => owner[z.Id] == s).Sum(z => z.Points);
            }
            if (score[newSide] > score[1 - newSide]) win++; else loss++; waves += gs.Sum(g => g.Launches); backs += gs.Sum(g => g.FallBacks);
            if (verbose) Console.WriteLine($"match {m}: new {score[newSide]:0} old {score[1 - newSide]:0}, waves {gs.Sum(g => g.Launches)}");
        }
return win;
    }
    internal static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 20, w = 0, c = 0; var o = new object(); var ms = System.Text.Json.JsonDocument.Parse(File.ReadAllText("zones.json")).RootElement.EnumerateArray().ToList();
        Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = 8 }, m => { int x = Run(n, false, m); lock (o) { w += x; c += n; Console.WriteLine($"{m.GetProperty("map").GetString(),-26} new won {x} of {n}"); } });
        Console.WriteLine($"TOTAL new won {w} of {c} = {100f * w / c:0}% | on its opening zone at 150 s {100f * kept / Math.Max(1, planned):0}% | different zones of 4 groups: new {dz / nz:0.00} old {dp / nz:0.00} | 3 or more on one zone: new {c3 / nz:P0} old {p3 / nz:P0} | sitting on a quiet home zone: new {hq / nz / 4:P1} old {hp / nz / 4:P1}"); return 0;
    }
}

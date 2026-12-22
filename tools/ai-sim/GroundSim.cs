// Plays AiOps (battle groups) against the old behaviour (every unit straight to a zone as it is bought) on a plain map: ai-sim ground [matches] [-v].
// It finds logic faults (a group that never attacks, hops between zones, trickles in), not balance: units are only a value, a speed and a range.
using FreedomArrow;
internal static class GroundSim
{
    sealed class U { public int Id, Side, Bot, Zone = -1; public float X, Z, Value, Hp, Speed, GX, GZ; public OpsKind K; public bool Cap; }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    internal static int Run(int matches, bool verbose)
    {
        if (float.TryParse(Environment.GetEnvironmentVariable("GUARD"), out var gd)) AiOps.Guard = gd; int watch = Environment.GetEnvironmentVariable("WATCH") is { } wm ? int.Parse(wm) : 0; int win = 0, loss = 0; double outN = 0, outO = 0, nN = 0, nO = 0; int waves = 0, backs = 0, stalls = 0, hops = 0; double groupMin = 0;
        for (int m = 0; m < matches; m++)
        {
            var r = new Random(m); int newSide = m % 2; var zones = new List<OpsZone>(); var owner = new Dictionary<int, int>(); var cap = new Dictionary<int, float>();
            foreach (var (x, z, p) in new[] { (900f, 1500f, 8), (2900f, 1300f, 2), (700f, 2400f, 2), (2100f, 2500f, 4), (3400f, 2600f, 4), (600f, 3300f, 4), (1900f, 3400f, 4), (3300f, 3500f, 2), (1100f, 4600f, 2), (3100f, 4500f, 8) })
            { int id = zones.Count + 1; zones.Add(new OpsZone { Id = id, X = x, Z = z, Points = p }); owner[id] = -1; cap[id] = 0; }
            float[] sx = { 2000f, 2000f }, sz = { 0f, 6000f }; var us = new List<U>(); int next = 1; var money = new float[2, 4]; for (int s = 0; s < 2; s++) for (int b = 0; b < 4; b++) money[s, b] = 1100f;
            var gs = Enumerable.Range(0, 4).Select(b => new BattleGroup { Bot = b }).ToList(); var seen = new Dictionary<int, (U u, float x, float z, float t)>[] { new(), new() }; var score = new float[2]; var idle = new float[4]; var lastZone = new int[4];
            for (float t = 0; t < 1500; t += 1f)
            {
                for (int s = 0; s < 2; s++) for (int b = 0; b < 4; b++)
                    { money[s, b] += 2.6f; float c = 40 + r.Next(0, 6) * 30; if ((int)t % 3 == 0 && money[s, b] >= c) { money[s, b] -= c; us.Add(new U { Id = next++, Side = s, Bot = b, X = sx[s] + r.Next(-900, 900), Z = sz[s], Value = c, Hp = 1, Speed = r.Next(12, 24), GX = float.NaN }); } }
                for (int s = 0; s < 2; s++)
                {
                    foreach (var e in us) if (e.Side != s && us.Any(f => f.Side == s && D(f.X, f.Z, e.X, e.Z) < 800f)) seen[s][e.Id] = (e, e.X, e.Z, t);
                    foreach (var k in seen[s].Where(q => t - q.Value.t > 75f || q.Value.u.Hp <= 0).Select(q => q.Key).ToList()) seen[s].Remove(k);
                }
                if ((int)t % 6 == 0)
                    for (int s = 0; s < 2; s++)
                    {
                        foreach (var z in zones) { z.Owner = owner[z.Id] == s ? 1 : owner[z.Id] < 0 ? 0 : -1; z.EnemyIn = us.Any(u => u.Side != s && D(u.X, u.Z, z.X, z.Z) < 220f); z.Rear = z.Owner == 0 && MathF.Abs(z.Z - sz[s]) < 0.35f * 6000f && !z.EnemyIn; }
                        foreach (var z in zones.Where(z => z.Rear)) if (!us.Any(u => u.Side == s && u.Cap && u.Zone == z.Id)) { var u = us.Where(u => u.Side == s && !u.Cap).OrderBy(u => D(u.X, u.Z, z.X, z.Z)).FirstOrDefault(); if (u != null) { u.Cap = true; u.Zone = z.Id; u.GX = z.X; u.GZ = z.Z; } }
                        foreach (var u in us.Where(u => u.Side == s && u.Cap && zones.First(z => z.Id == u.Zone).Owner == 1)) u.Cap = false;
                        var es = seen[s].Values.Select(q => new OpsEnemy { X = q.x, Z = q.z, Value = q.u.Value, Age = t - q.t }).ToList();
                        for (int b = 0; b < 4; b++)
                        {
                            var mine = us.Where(u => u.Side == s && u.Bot == b && !u.Cap).ToList();
                            if (s != newSide)
                            {
                                foreach (var u in mine)
                                {
                                    var z = zones.FirstOrDefault(z => z.Id == u.Zone); if (z != null && !(z.Owner == 1 && !z.EnemyIn)) continue;
                                    var best = zones.Where(z => !z.Rear && (z.Owner != 1 || z.EnemyIn)).OrderBy(z => D(sx[s], sz[s], z.X, z.Z) * 1.2f / 1000 - 0.75f * MathF.Log2(z.Points + 1)).Skip(b % 3).FirstOrDefault(); if (best != null) { u.Zone = best.Id; u.GX = best.X + r.Next(-80, 80); u.GZ = best.Z + r.Next(-80, 80); }
                                }
                                continue;
                            }
                            var g = gs[b]; var o = AiOps.Plan(g, mine.Select(u => new OpsUnit { Id = u.Id, X = u.X, Z = u.Z, Value = u.Value * u.Hp }).ToList(), es, zones, gs.Where(q => q != g).ToList(), sx[s], sz[s], t, t, (x, z) => (x, z));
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
        Console.WriteLine($"ground: battle groups won {win} of {matches}; died outnumbered: new {outN / Math.Max(1, nN):P0} of {nN}, old {outO / Math.Max(1, nO):P0} of {nO}; per match {waves / (float)matches:0.#} waves, {backs / (float)matches:0.#} fall-backs, {hops / (float)matches:0.#} zone changes, stalls {stalls}");
        return win > loss && stalls <= 2 * matches ? 0 : 1;
    }
}

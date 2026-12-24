// "cover": CoverPath.cs on made-up terrain (villages, tree lines, fields) against the rule before it (the next cover within 260 with the most progress less the open ground). Open ground per way, the longest gap, time.
using System; using System.Collections.Generic; using System.Linq;
namespace FreedomArrow;
internal static class CoverSim
{
    internal static int Run()
    {
        float gapNew = 0f, gapOld = 0f, openNew = 0f, openOld = 0f, lenNew = 0f, straight = 0f; int n = 0, worse = 0; double ms = 0, worst = 0; var gn = new List<float>(); var go = new List<float>();
        for (int seed = 0; seed < 12; seed++)
        {
            var rng = new Random(seed); var t = new byte[300, 300]; void Box(int x, int z, int w, int h, byte k) { for (int i = x; i < x + w; i++) for (int j = z; j < z + h; j++) if (i >= 0 && j >= 0 && i < 300 && j < 300) t[i, j] = k; }
            for (int v = 0; v < 9; v++) { int cx = rng.Next(300), cz = rng.Next(300); for (int h = 0; h < 14; h++) Box(cx + rng.Next(-22, 22), cz + rng.Next(-22, 22), rng.Next(1, 4), rng.Next(1, 4), 3); }
            for (int f = 0; f < 45; f++) { bool along = rng.Next(2) == 0; Box(rng.Next(300), rng.Next(300), along ? rng.Next(8, 30) : 2, along ? 2 : rng.Next(8, 30), 2); } for (int h = 0; h < 90; h++) Box(rng.Next(300), rng.Next(300), 2, 2, 3);   // single farms
            int Read(float x, float z) { int i = (int)(x / 10f), j = (int)(z / 10f); return i < 0 || j < 0 || i >= 300 || j >= 300 ? 0 : t[i, j]; } var path = new CoverPath(Read); static float D(float a, float b, float c, float d) => MathF.Sqrt((a - c) * (a - c) + (b - d) * (b - d));
            for (int k = 0; k < 40; k++)
            {
                float ax = rng.Next(200, 2800), az = rng.Next(200, 2800), bx = rng.Next(200, 2800), bz = rng.Next(200, 2800), d = D(ax, az, bx, bz); if (d is < 300f or > 1100f) continue;
                var w = System.Diagnostics.Stopwatch.StartNew(); var way = path.Route(ax, az, bx, bz, false, (_, _) => false); ms += w.Elapsed.TotalMilliseconds; worst = Math.Max(worst, w.Elapsed.TotalMilliseconds); n++; straight += d;
                float g = 0f, o = 0f, px = ax, pz = az; foreach (var s in way) { g = Math.Max(g, s.Open); o += s.Open; lenNew += D(px, pz, s.X, s.Z); px = s.X; pz = s.Z; }
                float G = 0f, O = 0f, run = 0f; px = ax; pz = az; for (int leg = 0; leg < 40; leg++)
                {   // before
                    float left = D(px, pz, bx, bz), best = left <= 180f ? left - path.Open(px, pz, bx, bz) : -1e9f, qx = bx, qz = bz; bool last = best > -1e9f, found = last; if (left > 90f) for (float dx = -260f; dx <= 260f; dx += 20f) for (float dz = -260f; dz <= 260f; dz += 20f) { float x = px + dx, z = pz + dz, r = MathF.Sqrt(dx * dx + dz * dz), gain = left - D(x, z, bx, bz); if (r is < 45f or > 260f || gain < 30f) continue; int c = path.At(x, z); if (c is not (2 or 3)) continue; float s = gain - (c == 3 ? 0f : 15f) - path.Open(px, pz, x, z); if (s > best) { best = s; qx = x; qz = z; found = true; last = false; } } else last = true;
                    if (!found && !last) { float m = Math.Min(120f, left); qx = px + (bx - px) * m / left; qz = pz + (bz - pz) * m / left; } float e = path.Open(px, pz, qx, qz); O += e; run += e; G = Math.Max(G, run); if (path.At(qx, qz) is 2 or 3) run = 0f; px = qx; pz = qz; if (last) break;
                }
                gapNew += g; gapOld += G; openNew += o; openOld += O; gn.Add(g); go.Add(G); if (g > G + 15f) worse++;
            }
        }
        gn.Sort(); go.Sort(); Console.WriteLine($"{n} ways, {straight / n:0} long on average, walked {lenNew / n:0} | longest open gap: before {gapOld / n:0} (90 % under {go[n * 9 / 10]:0}), now {gapNew / n:0} (90 % under {gn[n * 9 / 10]:0}); worse on {worse} | open ground in all: before {openOld / n:0}, now {openNew / n:0} | {ms / n:0.0} ms a way, worst {worst:0.0}"); return gapNew < gapOld && openNew < openOld * 1.1f ? 0 : 1;
    }
}

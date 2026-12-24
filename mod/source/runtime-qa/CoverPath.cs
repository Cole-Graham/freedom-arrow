// The way of a squad from cover to cover: buildings and forest (Osama 23 Dec 2026: "infantry does not move cover to cover, I want it to be hopping from building to building, right now they're still walking across the
// open"; Lateralus: "infantry should bound from cover to cover, that can be buildings but also forest"). CommanderHop.cs took the one next cover that looked best, up to 260 away, however open the ground before it was.
// Now the whole chain is searched (Dijkstra over the covers between the squad and its goal): each leg costs its open ground and the square of it, so three gaps of 60 are far better than one of 180.
// No game types: tools/ai-sim ("cover") tests it. read(x, z) = the map's terrain type: 2 forest, 3 building, 5 water; asked once per 10 x 10 and kept.
using System;
using System.Collections.Generic;
namespace FreedomArrow;

// A stop in the trees costs as much as 120 of way more than one in a building (25 until 24 Dec 2026, Osama: "infantry should be prioritizing cover in buildings over trees"; the start of match g66: 46 % of the squads' time in
// trees, 27 % in buildings)
internal sealed class CoverPath
{
    internal struct Stop { public float X, Z, Open; public int Kind; }   // Kind 3 building, 2 forest, 0 the goal itself. Open: open ground on the leg to it
    readonly Func<float, float, int> read; readonly Dictionary<long, byte[]> chunks = new(); const int N = 32; const float Step = 10f, Grid = 40f;
    internal CoverPath(Func<float, float, int> read) { this.read = read; }
    internal int At(float x, float z)
    {
        int i = (int)MathF.Floor(x / Step), j = (int)MathF.Floor(z / Step), a = i >> 5, b = j >> 5; long k = ((long)a << 32) ^ (uint)b; if (!chunks.TryGetValue(k, out var c)) { chunks[k] = c = new byte[N * N]; for (int n = 0; n < c.Length; n++) c[n] = 255; }
        int at = (i & 31) * N + (j & 31); if (c[at] == 255) c[at] = (byte)Math.Clamp(read((i + 0.5f) * Step, (j + 0.5f) * Step), 0, 254); return c[at];
    }
    static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // open ground on the straight line; water as a wall
    internal float Open(float ax, float az, float bx, float bz) { float d = D(ax, az, bx, bz), o = 0f; for (float s = 10f; s < d; s += 15f) { int t = At(ax + (bx - ax) * s / d, az + (bz - az) * s / d); if (t is not (2 or 3)) o += t == 5 ? 400f : Math.Min(15f, d - s + 5f); } return o; }

    internal List<Stop> Route(float ax, float az, float bx, float bz, bool endInCover, Func<float, float, bool> taken)
    {
        float all = D(ax, az, bx, bz); bool cut = all > 1200f; if (cut) { bx = ax + (bx - ax) * 1200f / all; bz = az + (bz - az) * 1200f / all; all = 1200f; endInCover = false; }
        var p = new List<(float x, float z, int kind)> { (ax, az, 0), (bx, bz, endInCover ? 3 : 0) }; float room = all * 1.35f + 120f, pad = 0.2f * all + 80f;
        if (all > 60f)
            for (float gx = MathF.Floor((Math.Min(ax, bx) - pad) / Grid) * Grid; gx <= Math.Max(ax, bx) + pad; gx += Grid) for (float gz = MathF.Floor((Math.Min(az, bz) - pad) / Grid) * Grid; gz <= Math.Max(az, bz) + pad; gz += Grid)
            {
                float mx = gx + 20f, mz = gz + 20f; if (D(ax, az, mx, mz) + D(mx, mz, bx, bz) > room) continue; int kind = 0; float best = 9999f, x = 0f, z = 0f;
                for (float u = 5f; u < Grid; u += Step) for (float v = 5f; v < Grid; v += Step) { int t = At(gx + u, gz + v); if (t is not (2 or 3)) continue; float s = Math.Abs(u - 20f) + Math.Abs(v - 20f) + (t == 3 ? 0f : 100f); if (t == 2 && s < best) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (At(gx + u + a * Step, gz + v + b * Step) != 2) s += 6f; if (s < best && !taken(gx + u, gz + v)) { best = s; kind = t; x = gx + u; z = gz + v; } }
                if (kind != 0 && D(ax, az, x, z) > 35f && D(bx, bz, x, z) > 35f) p.Add((x, z, kind));
            }
        foreach (float reach in new[] { 300f, 650f, 99999f })
        {
            int n = p.Count; var cost = new float[n]; var from = new int[n]; var done = new bool[n]; Array.Fill(cost, float.MaxValue); cost[0] = 0f; from[0] = -1;
            while (true)
            {
                int u = -1; for (int i = 0; i < n; i++) if (!done[i] && cost[i] < float.MaxValue && (u < 0 || cost[i] < cost[u])) u = i; if (u < 0 || u == 1) break; done[u] = true;
                for (int v = 1; v < n; v++)
                {
                    if (done[v]) continue; float d = D(p[u].x, p[u].z, p[v].x, p[v].z); if (d > reach || d < 1f) continue; float low = cost[u] + 0.3f * d + 15f; if (low >= cost[v]) continue;
                    float o = Open(p[u].x, p[u].z, p[v].x, p[v].z), c = low + o + o * o / 60f + (p[v].kind == 2 ? 120f : 0f); if (c < cost[v]) { cost[v] = c; from[v] = u; }
                }
            }
            if (cost[1] == float.MaxValue) continue; var way = new List<Stop>(); for (int i = 1; i > 0; i = from[i]) way.Add(new Stop { X = p[i].x, Z = p[i].z, Kind = p[i].kind, Open = Open(p[from[i]].x, p[from[i]].z, p[i].x, p[i].z) }); way.Reverse(); if (cut) way.RemoveAt(way.Count - 1); if (way.Count > 0) return way;
        }
        return new List<Stop> { new Stop { X = bx, Z = bz, Kind = endInCover ? 3 : 0, Open = Open(ax, az, bx, bz) } };
    }
}

// FA Commander: which tank tows which broken vehicle where (CommanderTow.cs does it). Osama 28 Dec 2026, 15:09: "let deepseek tow units that are imobilized back to fobs to repair, the red engine units" (Virgil, NOTE187 and V295).
// No game type: "ai-sim ... jobs-test" checks it. 1 = 2 m
using System;
using System.Collections.Generic;
using System.Linq;
namespace FreedomArrow;

internal static class AiTow
{
    internal struct Spot { public int Id; public float X, Z, Value; }
    internal static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    // no known enemy within so many units of the place
    internal static bool Clear(float x, float z, List<(float x, float z)> foes, float keep) => !foes.Any(f => D(f.x, f.z, x, z) < keep);
    // the dearest broken vehicle first; for it the nearest dump and the nearest tank that may tow it. None: null. A vehicle within supply of a dump is repaired where it stands; the way there and the way to the dump must be clear at both ends
    internal static (int tower, int broken, float x, float z)? Pick(List<Spot> broken, List<Spot> tanks, List<(float x, float z)> dumps, List<(float x, float z)> foes, Func<int, int, bool> may, float worth, float reach, float far, float clear, float supply)
    {
        foreach (var v in broken.Where(v => v.Value >= worth).OrderByDescending(v => v.Value).ThenBy(v => v.Id))
        {
            if (!Clear(v.X, v.Z, foes, clear)) continue; var to = dumps.Where(q => Clear(q.x, q.z, foes, clear)).OrderBy(q => D(q.x, q.z, v.X, v.Z)).Cast<(float x, float z)?>().FirstOrDefault(); if (to is not { } home) continue;
            float way = D(home.x, home.z, v.X, v.Z); if (way <= supply || way > far) continue;
            foreach (var t in tanks.Where(t => t.Id != v.Id && D(t.X, t.Z, v.X, v.Z) <= reach).OrderBy(t => D(t.X, t.Z, v.X, v.Z)).ThenBy(t => t.Id)) if (may(t.Id, v.Id)) return (t.Id, v.Id, home.x, home.z);
        }
        return null;
    }
    // where the tower stops: past the dump, so that the vehicle on its rope, 20 behind it, stands in the supply
    internal static (float x, float z) Stop(float fromX, float fromZ, float x, float z, float past) { float d = D(fromX, fromZ, x, z); return d < 1f ? (x, z) : (x + (x - fromX) / d * past, z + (z - fromZ) / d * past); }
}

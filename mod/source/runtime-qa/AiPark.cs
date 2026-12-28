// FA Commander, the ordinary bots: anti-air stands 150 m on the card (75 here) or more from every building (no game types: tools/ai-sim "regular" checks it).
// Lateralus 28 Dec 2026, with a picture of a C-RAM beside a factory hall: "they need to keep their anti-air at least 150m away from buildings, you can see in this screenshot the CRAM is right next to a building and thus doesn't even
// have a clean line of sight around most of it". Until then only buildings of 8 or more in height counted, and a long-range SAM only weighed how much sky they hide.
using System;
using System.Collections.Generic;
namespace FreedomArrow;

internal static class AiPark
{
    internal const float Clear = 85f;   // 75, and 10 because the map is read every 20
    internal static float Nearest(List<(float x, float z)> houses, float x, float z) { float d = float.MaxValue; foreach (var h in houses) { float dx = h.x - x, dz = h.z - z, s = dx * dx + dz * dz; if (s < d) d = s; } return d == float.MaxValue ? 9999f : MathF.Sqrt(d); }
    // added to a spot's cost when it is too near a building: every clear spot comes first; when there is none, the one furthest from the buildings
    internal static float TooNear(float clear) => clear >= Clear ? 0f : 10000f + (Clear - clear) * 100f;
    // the cheapest spot; cost: what else counts, float.MaxValue = not there
    internal static bool Pick(List<(float x, float z)> houses, IEnumerable<(float x, float z)> spots, Func<float, float, float> cost, out float bx, out float bz, out float clear)
    {
        float best = float.MaxValue; bx = bz = clear = 0f;
        foreach (var (x, z) in spots) { float c = cost(x, z); if (c >= best) continue; float n = Nearest(houses, x, z); c += TooNear(n); if (c < best) { best = c; bx = x; bz = z; clear = n; } }
        return best < float.MaxValue;
    }
}

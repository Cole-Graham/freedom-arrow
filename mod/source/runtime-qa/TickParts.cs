// Battle-tick timing (Lateralus 17 Dec 2026, thread Lateralus2: "PvP doesn't run anywhere near this slow ... something else is dragging the
// performance down"). In the dev.9 vs AI test "Freedom Arrow.OnUpdate" took 7.7 ms a frame at 378 units, against under 0.2 ms in the 12 Dec
// 5v5 Skirmish at 416 units; PerfProbe measures the callback as a whole. This splits it: once a minute in battle, one "FA_TICK_PARTS" line with
// the ms per frame of each part of Runtime.OnUpdate. Measurement only: no hooks, two clock reads per part per frame.
using MelonLoader;
namespace FreedomArrow;

internal static class TickParts
{
    static readonly string[] Names = { "conquest", "probe", "commander", "tally+botrows", "other battle ticks" };
    static readonly long[] sum = new long[5]; static int frames; static float next = -1f;
    internal static void Add(params long[] t)
    {
        if (!Runtime.InBattle) { frames = 0; System.Array.Clear(sum); return; }
        for (int i = 0; i < 5; i++) sum[i] += t[i + 1] - t[i];
        frames++;
        float now = UnityEngine.Time.unscaledTime; if (next < 0) next = now + 60f;
        if (now < next || frames == 0) return;
        next = now + 60f;
        double f = System.Diagnostics.Stopwatch.Frequency / 1000.0;
        MelonLogger.Msg("FA_TICK_PARTS 60 s, " + frames + " frames: " + string.Join(" | ", Names.Select((n, i) => $"{n} {sum[i] / f / frames:0.000} ms per frame")));
        frames = 0; System.Array.Clear(sum);
    }
}

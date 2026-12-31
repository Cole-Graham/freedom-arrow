// Dev builds only (UserData/FreedomArrow/Native/measure.txt, put in by native_hook.data_step): what the models of this mod cost, to compare two ways of making one (Osama 31 Dec 2026: "You said our current solution has no performance
// issues right? Can we test his unity native method on the Ajax"; Virgil V627-3). Only clocks and log lines, no hook of its own: the two hooks FANative has call it.
//   FANATIVE cost 60 s: ms per frame FANative takes (its update, its share of new models, the track guard).
//   FANATIVE cost of new models: per model, ms from one new model to the next one of the same frame (the game's whole work for one unit), FANative's part of it, and the longest frame of the second in which it came.
using System.Diagnostics;
using UnityEngine;

namespace FANative;

static class Measure
{
    internal static bool On; static MelonLoader.MelonLogger.Instance log;
    sealed class S { public int n, pairs; public long total, most, ours; public float longest; }
    static readonly Dictionary<string, S> made = new(); static readonly List<string> fresh = new();
    static string last; static long lastAt; static int lastFrame = -1; static float newAt = -1, longest;
    static long update, models, tracks; static int frames, trackCalls; static float since = -1;
    static double Ms(long t) => t * 1000.0 / Stopwatch.Frequency;
    internal static void Start(string dir, MelonLoader.MelonLogger.Instance l) { On = File.Exists(Path.Combine(dir, "measure.txt")); log = l; if (On) l.Msg("FANATIVE cost: measuring on (dev build), log lines only"); }
    static string Name(GameObject g) { var n = g == null ? "?" : g.name; return n.EndsWith("(Clone)") ? n[..^7] : n; }
    // t = the clock when the game handed the new model to the hook; called when the hook is done with it
    internal static void Model(GameObject g, long t)
    {
        long now = Stopwatch.GetTimestamp(); var name = Name(g); int f = Time.frameCount;
        if (last != null && f == lastFrame && made.TryGetValue(last, out var p)) { long d = t - lastAt; p.pairs++; p.total += d; if (d > p.most) p.most = d; }
        if (!made.TryGetValue(name, out var s)) made[name] = s = new S();
        s.n++; s.ours += now - t; models += now - t; if (!fresh.Contains(name)) fresh.Add(name);
        last = name; lastAt = t; lastFrame = f; newAt = Time.realtimeSinceStartup;
    }
    internal static void Track(long t) { tracks += Stopwatch.GetTimestamp() - t; trackCalls++; }
    internal static void Frame(long t)
    {
        long now = Stopwatch.GetTimestamp(); update += now - t; frames++; float at = Time.realtimeSinceStartup, dt = Time.unscaledDeltaTime * 1000f; if (since < 0) since = at;
        if (newAt >= 0)
        {
            if (at - newAt < 1f) longest = Math.Max(longest, dt);
            else if (at - newAt > 3f)
            {
                foreach (var n in fresh)
                {
                    var s = made[n]; s.longest = longest;
                    log.Msg($"FANATIVE cost of new models: {n} x{s.n}: {(s.pairs > 0 ? $"{Ms(s.total) / s.pairs:0.00} ms each on average, most {Ms(s.most):0.00} ({s.pairs} made back to back in one frame)" : "never two in one frame")}, FANative's part {Ms(s.ours) / s.n:0.000} ms each; longest frame until 1 s after the last new one {longest:0} ms");
                }
                foreach (var n in fresh) made.Remove(n);
                fresh.Clear(); last = null; newAt = -1; longest = 0;
            }
        }
        if (at - since < 60f) return;
        log.Msg($"FANATIVE cost {at - since:0} s, {frames} frames: {Ms(update + models + tracks) / frames:0.0000} ms per frame (update {Ms(update) / frames:0.0000}, new models {Ms(models) / frames:0.0000}, track guard {Ms(tracks) / frames:0.0000} in {trackCalls / (float)frames:0.0} calls)");
        since = at; frames = trackCalls = 0; update = models = tracks = 0;
    }
}

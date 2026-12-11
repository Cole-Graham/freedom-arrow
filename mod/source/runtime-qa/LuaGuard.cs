using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.MissionEditor.LuaBridge;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;

// Lua scripts and dead units (Lateralus 10 Dec 2026, thread Lateralus4: "look into whether we can make the script more robust and not break when
// orders are given to dead units", then "go"). The map scripts (PvE AI, vs-AI buying) hold LuaUnit handles; every LuaUnit query or order reads
// the unit's Entity, and on a unit that has died the call throws a CLR exception that Lua's pcall does not catch, so the LuaNode ends with
// CompleteWithError and the AI stops for the rest of the match (BrokenArrowAI notes: IsIdle, GetHealPercentage, MoveTo, even IsAlive).
// Guard: a prefix on each LuaUnit query/order method (24, not the property getters, not ToString) skips the method when Entity.IsAlive is
// false and returns nothing instead: IsAlive/IsIdle false, numbers 0, position (0,0,0), unit lists empty, orders do nothing.
// Timing (same request: find what makes the AI's 1 s pass expensive): calls and time of every LuaUnit method and getter, every LuaMap method and
// LuaNode.Frame (the whole script tick), one FREEDOM_ARROW_LUA_PERF line a minute while any ran.
// Runs only when a Lua script calls into the game (map scripts, AI); never for players' units. Logs: install line, first 5 blocked calls,
// first error once, then guard and timing off for the session.
internal static class LuaGuard
{
    sealed class Stat { public string Name; public long Calls, Ticks, Max; }
    static readonly Dictionary<MethodBase, Stat> stats = new();
    static volatile bool off;
    static int blocked, blockedSaid;
    static float nextReport = -1f;
    static Exception error;

    public static void Install(HarmonyLib.Harmony h)
    {
        int guarded = 0, timed = 0;
        var tPre = new HarmonyMethod(typeof(LuaGuard), nameof(TimePre)) { priority = Priority.First };
        var tPost = new HarmonyMethod(typeof(LuaGuard), nameof(TimePost)) { priority = Priority.Last };
        void Time(MethodInfo m, string name, HarmonyMethod guard)
        {
            stats[m] = new Stat { Name = name };
            if (guard != null) { h.Patch(m, prefix: guard, postfix: tPost); guarded++; }
            else h.Patch(m, prefix: tPre, postfix: tPost);
            timed++;
        }
        foreach (var m in typeof(LuaUnit).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (m.Name == "ToString" || m.Name.StartsWith("set_", StringComparison.Ordinal)) continue;
            if (m.Name.StartsWith("get_", StringComparison.Ordinal)) { if (m.Name is "get_UID" or "get_Name" or "get_Cost" or "get_UnitRole") Time(m, "LuaUnit." + m.Name[4..], null); continue; }
            var r = m.ReturnType;
            string g = r == typeof(void) ? nameof(PreVoid) : r == typeof(bool) ? nameof(PreBool) : r == typeof(int) ? nameof(PreInt)
                     : r == typeof(Vector3) ? nameof(PreVec) : r == typeof(Il2CppReferenceArray<LuaUnit>) ? nameof(PreUnits) : null;
            if (g == null) throw new MissingMethodException($"LuaUnit.{m.Name} returns {r.Name}: no guard for it");
            Time(m, "LuaUnit." + m.Name, new HarmonyMethod(typeof(LuaGuard), g) { priority = Priority.First });
        }
        if (guarded < 20) throw new MissingMethodException($"LuaUnit: only {guarded} methods found");
        foreach (var m in typeof(LuaMap).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            if (!m.Name.StartsWith("get_", StringComparison.Ordinal) && !m.Name.StartsWith("set_", StringComparison.Ordinal) && m.Name != "ToString") Time(m, "LuaMap." + m.Name, null);
        var frame = AccessTools.Method(AccessTools.TypeByName("Il2CppBrokenArrow.ScriptEngine.Nodes.Custom.LuaNode") ?? throw new TypeLoadException("LuaNode"), "Frame")
                    ?? throw new MissingMethodException("LuaNode.Frame");
        Time(frame, "LuaNode.Frame", null);
        MelonLogger.Msg($"FREEDOM_ARROW_LUA_GUARD installed: {guarded} LuaUnit query/order methods guarded (dead unit: skipped, empty result), "
            + $"{timed} Lua methods timed incl. LuaNode.Frame; runs only when a map/AI Lua script calls the game, never for players' units");
    }

    static void TimePre(out long __state) => __state = Stopwatch.GetTimestamp();
    static void TimePost(long __state, MethodBase __originalMethod)
    {
        if (off || __state == 0) return;
        try
        {
            long d = Stopwatch.GetTimestamp() - __state;
            if (!stats.TryGetValue(__originalMethod, out var s)) return;
            s.Calls++; s.Ticks += d; if (d > s.Max) s.Max = d;
        }
        catch (Exception e) { Fail(e); }
    }

    // true = unit gone: skip the game's method.
    static bool Dead(LuaUnit u, string what)
    {
        if (off) return false;
        try
        {
            if (u != null && u.Entity.IsAlive) return false;
            blocked++;
            if (blockedSaid++ < 5) MelonLogger.Msg($"FREEDOM_ARROW_LUA_GUARD blocked {what} on a dead unit ({(u == null ? "null" : "uid " + u.UID)}): skipped, empty result; the script keeps running");
            return true;
        }
        catch (Exception e) { Fail(e); return false; }
    }
    static bool PreVoid(LuaUnit __instance, out long __state, MethodBase __originalMethod) { __state = Stopwatch.GetTimestamp(); return !Dead(__instance, __originalMethod.Name); }
    static bool PreBool(LuaUnit __instance, ref bool __result, out long __state, MethodBase __originalMethod) { __state = Stopwatch.GetTimestamp(); if (!Dead(__instance, __originalMethod.Name)) return true; __result = false; return false; }
    static bool PreInt(LuaUnit __instance, ref int __result, out long __state, MethodBase __originalMethod) { __state = Stopwatch.GetTimestamp(); if (!Dead(__instance, __originalMethod.Name)) return true; __result = 0; return false; }
    static bool PreVec(LuaUnit __instance, ref Vector3 __result, out long __state, MethodBase __originalMethod) { __state = Stopwatch.GetTimestamp(); if (!Dead(__instance, __originalMethod.Name)) return true; __result = Vector3.zero; return false; }
    static bool PreUnits(LuaUnit __instance, ref Il2CppReferenceArray<LuaUnit> __result, out long __state, MethodBase __originalMethod) { __state = Stopwatch.GetTimestamp(); if (!Dead(__instance, __originalMethod.Name)) return true; __result = new Il2CppReferenceArray<LuaUnit>(0); return false; }

    static void Fail(Exception e) { if (off) return; off = true; error = e; }

    // Main thread, now and then (Runtime.OnLateUpdate).
    internal static void Report()
    {
        if (error != null) { MelonLogger.Error("FREEDOM_ARROW_LUA_GUARD_FAILED: guard and timing off for this session; Lua calls are vanilla again. " + error); error = null; }
        float now = UnityEngine.Time.unscaledTime;
        if (nextReport < 0f) { nextReport = now + 60f; return; }
        if (now < nextReport || off) return;
        nextReport = now + 60f;
        if (!stats.Values.Any(s => s.Calls > 0)) return;
        double f = 1000.0 / Stopwatch.Frequency;
        var frame = stats.Values.FirstOrDefault(s => s.Name == "LuaNode.Frame");
        string head = frame != null ? $"LuaNode.Frame {frame.Calls} calls {frame.Ticks * f:0} ms (max {frame.Max * f:0.0} ms)" : "";
        var top = stats.Values.Where(s => s.Calls > 0 && s.Name != "LuaNode.Frame").OrderByDescending(s => s.Ticks).Take(14)
            .Select(s => $"{s.Name} {s.Calls}x {s.Ticks * f:0.0} ms (max {s.Max * f:0.00})");
        MelonLogger.Msg($"FREEDOM_ARROW_LUA_PERF 60 s: {head}; dead-unit calls blocked {blocked} | " + string.Join(" | ", top));
        foreach (var s in stats.Values) { s.Calls = 0; s.Ticks = 0; s.Max = 0; }
        blocked = 0;
    }
}

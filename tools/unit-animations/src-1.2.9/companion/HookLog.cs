using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MelonLoader;

#if FA129_COMPANION
namespace FA099bAnimationFix;
#else
namespace FA129;
#endif

// Hook logging (Osama, 6 Dec 2026): every hook logs one line when it installs or
// fails, with the method it patches; logs its first few actions; and logs its
// first error once, then turns itself off.
internal sealed class Hook
{
    private const int FirstActs = 3;
#if FA129_COMPANION
    private const string Module = "companion";
#else
    private const string Module = "pivots";
#endif
    internal readonly string Id;
    private volatile bool off;
    private int acts;

    internal Hook(string id) => Id = id;

    internal bool Off => off;

    internal static string Describe(MethodBase m) => m == null ? "<missing>" :
        m.DeclaringType?.FullName + "." + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")";

    // Game code runs for every unit; FA mod methods run only for FA models.
    internal static string Scope(MethodBase m) =>
        m?.DeclaringType?.Namespace?.StartsWith("Il2Cpp", StringComparison.Ordinal) == true ? "ALL UNITS (game method)" : "FA mod method only";

    internal bool Patch(HarmonyLib.Harmony harmony, MethodBase target, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod finalizer = null)
    {
        if (target == null)
        {
            MelonLogger.Warning($"FA_HOOK_MISSING [{Module}] {Id}: target method not found; hook not installed");
            return false;
        }
        try
        {
            harmony.Patch(target, prefix: prefix, postfix: postfix, finalizer: finalizer);
            MelonLogger.Msg($"FA_HOOK_INSTALLED [{Module}] {Id}: {Describe(target)} " +
                $"[{(prefix != null ? "prefix " : "")}{(postfix != null ? "postfix " : "")}{(finalizer != null ? "finalizer" : "")}] scope={Scope(target)}");
            return true;
        }
        catch (Exception error)
        {
            MelonLogger.Error($"FA_HOOK_FAILED [{Module}] {Id}: {Describe(target)}; {error}");
            return false;
        }
    }

    internal void Acted(string detail)
    {
        if (acts >= FirstActs) return;
        int n = Interlocked.Increment(ref acts);
        if (n <= FirstActs) MelonLogger.Msg($"FA_HOOK_ACT [{Module}] {Id} #{n}/{FirstActs}: {detail}");
    }

    internal void Fail(Exception error)
    {
        if (off) return;
        off = true;
        MelonLogger.Error($"FA_HOOK_ERROR [{Module}] {Id}: first error, hook now OFF for this session: {error}");
    }
}

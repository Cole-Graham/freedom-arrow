using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
namespace FreedomArrow;
// Bought planes spawn every 1.5 s instead of 2.5 (Lateralus 28 Dec 2026, thread Lateralus2: "Yes make them spawn every 1.5 seconds, only for planes").
// The game queues what a player buys at each spawn point and works it off one by one: SpawnCommand.OnActivate puts a TimerComponent of 2.5 s (a constant in the code) on the
// spawn point, IsCompleted waits until it is gone, OnComplete makes the unit. So the first plane waits too. After the game has set the timer for a plane, we lower it.
// Every PC does this for its own purchases only. The server takes planes faster than this: bots' planes, which do not use this queue, come 0.2 to 0.4 s apart online.
// Hook: SpawnCommand.OnActivate, once for each unit a player buys. Log: FREEDOM_ARROW_PLANE_INTERVAL.
internal static class PlaneSpawnInterval
{
    const float Vanilla = 2.5f, Planes = 1.5f; const string Tag = "FREEDOM_ARROW_PLANE_INTERVAL SpawnCommand.OnActivate";
    static bool disabled; static int said;
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            var method = AccessTools.Method(typeof(SpawnCommand), "OnActivate") ?? throw new MissingMethodException(Tag);
            var args = method.GetParameters();
            if (args.Length != 1 || args[0].ParameterType != typeof(Entity)) throw new MissingMethodException("Unexpected signature");
            if (!NativeEcs.Compiled<TimerComponent>()) throw new MissingMemberException("TimerComponent getter");
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(PlaneSpawnInterval), nameof(After)));
            MelonLogger.Msg($"{Tag} installed: bought planes every {Planes} s (game: {Vanilla} s), other units unchanged");
        }
        catch (Exception e) { Disable("install", e); }
    }
    static void Disable(string stage, Exception error) { if (disabled) return; disabled = true; MelonLogger.Error($"{Tag} {stage} failed, off: planes spawn every {Vanilla} s. {error}"); }
    static unsafe void After(SpawnCommand __instance, Entity __0)
    {
        if (disabled || !Runtime.IsApplied) return;
        try
        {
            if (__instance == null || __instance.TargetUnitType != UnitType.Aircraft || !__0.IsAlive || !__0.Has<TimerComponent>()) return;   // a cancelled purchase gets no timer
            float now = NativeEcs.Field<TimerComponent, float>(__0, "CurrentTime"); var live = (float*)NativeEcs.Pointer<TimerComponent>(__0);   // CurrentTime is the first field
            if (now != Vanilla || *live != Vanilla) throw new InvalidOperationException($"timer {now} / {*live}, expected {Vanilla}");
            *live = Planes;
            if (said++ < 3) MelonLogger.Msg($"{Tag} plane {__instance._orderUnitData?.Id}: spawns in {Planes} s");
        }
        catch (Exception e) { Disable("timer", e); }
    }
}

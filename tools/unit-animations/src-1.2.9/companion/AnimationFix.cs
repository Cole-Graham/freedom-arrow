using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FA099bAnimationFix.AnimationFix), "FA Vehicle Animation Corrections", "1.0.1", "FA animation project")]
namespace FA099bAnimationFix;

public sealed class AnimationFix : MelonMod
{
    internal static readonly Hook WheelHook = new("wheel bone lookup (FAModels.Mod.Find prefix)");
    internal static readonly Hook PitchHook = new("British main-gun pitch (GunPivot.FindPitch postfix)");

    public override void OnInitializeMelon()
    {
        Type models = AccessTools.TypeByName("FAModels.Mod");
        MethodInfo lookup = models?.GetMethod("Find", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(Transform), typeof(string) }, null);
        if (lookup?.ReturnType != typeof(Transform)) lookup = null;
        bool ok = WheelHook.Patch(HarmonyInstance, lookup, prefix: new HarmonyMethod(typeof(AnimationFix), nameof(Wheel))
        { priority = HarmonyLib.Priority.First });
        var findPitch = AccessTools.Method(AccessTools.TypeByName("FAUnitAnimations.GunPivot"), "FindPitch");
        ok &= PitchHook.Patch(HarmonyInstance, findPitch, postfix: new HarmonyMethod(typeof(AnimationFix), nameof(BritishPitch)));
#if !WHEEL_TEST
        try { MuzzleVisuals.Install(HarmonyInstance); }
        catch (Exception error) { ok = false; LoggerInstance.Error("FA_HOOK_FAILED [companion] muzzle visuals not installed: " + error.Message); }
#endif
        if (ok) LoggerInstance.Msg("FA_VEHICLE_ANIMATION_CORRECTIONS_READY");
        else LoggerInstance.Warning("FA_VEHICLE_ANIMATION_CORRECTIONS_PARTIAL: see the hook lines above.");
    }

    private static bool Wheel(Transform __0, string __1, ref Transform __result)
    {
        if (WheelHook.Off) return true;
        try
        {
            bool original = WheelRoll.Resolve(__0, __1, ref __result);
            if (!original) WheelHook.Acted("wheel " + __1 + " -> " + (__result ? __result.name : "null"));
            return original;
        }
        catch (Exception error) { WheelHook.Fail(error); return true; }
    }

    // FAModels can bind the first streamed level before UnitBuilder publishes its
    // selected turret IDs. The British models have unambiguous native main-gun paths.
    private static void BritishPitch(Transform __0, string __1, ref Transform __result)
    {
        if (PitchHook.Off || __result || !__0) return;
        try { BritishPitchCore(__0, __1, ref __result); if (__result) PitchHook.Acted("pitch bone " + __1); }
        catch (Exception error) { PitchHook.Fail(error); }
    }

    private static void BritishPitchCore(Transform __0, string __1, ref Transform __result)
    {
        switch (__1)
        {
            case "ids=292,293;root/body/turret_0/weapon_0_1_2":
                __result = __0.Find("root/root_scale/body/turret_0/weapon_0_1_2");
                break;
            case "id=15;root/body/turret_0/weapon_0_1_2":
                __result = __0.Find("root/body/turret_0/weapon_0_1_2");
                break;
        }
    }

    public override void OnLateUpdate()
    {
#if !WHEEL_TEST
        ScopedFlash.Update();
        MuzzleVisuals.UpdateTracers();
#endif
        WheelRoll.UpdateAll();
    }

#if !WHEEL_TEST
    public override void OnDeinitializeMelon() => ScopedFlash.Clear();
#endif
}

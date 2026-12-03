using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FA099bAnimationFix.AnimationFix), "FA Vehicle Animation Corrections", "1.0.0", "FA animation project")]
namespace FA099bAnimationFix;

public sealed class AnimationFix : MelonMod
{
    public override void OnInitializeMelon()
    {
        Type models = AccessTools.TypeByName("FAModels.Mod");
        MethodInfo lookup = models?.GetMethod("Find", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(Transform), typeof(string) }, null);
        if (lookup?.ReturnType != typeof(Transform))
            throw new MissingMethodException("FAModels.Mod.Find(Transform, string)");
        HarmonyInstance.Patch(lookup, prefix: new HarmonyMethod(typeof(WheelRoll), nameof(WheelRoll.Resolve))
        { priority = HarmonyLib.Priority.First });
        var findPitch = AccessTools.Method(AccessTools.TypeByName("FAUnitAnimations.GunPivot"), "FindPitch");
        HarmonyInstance.Patch(findPitch, postfix: new HarmonyMethod(typeof(AnimationFix), nameof(BritishPitch)));
#if !WHEEL_TEST
        MuzzleVisuals.Install(HarmonyInstance);
#endif
        LoggerInstance.Msg("FA_VEHICLE_ANIMATION_CORRECTIONS_READY");
    }

    // FAModels can bind the first streamed level before UnitBuilder publishes its
    // selected turret IDs. The British models have unambiguous native main-gun paths.
    private static void BritishPitch(Transform __0, string __1, ref Transform __result)
    {
        if (__result || !__0) return;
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
        MuzzleVisuals.UpdateTracers();
#endif
        WheelRoll.UpdateAll();
    }
}

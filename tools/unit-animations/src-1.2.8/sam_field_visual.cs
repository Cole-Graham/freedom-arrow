using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using UnityEngine;

namespace FAUnitAnimations;

internal static class SamFieldVisual
{
    internal static bool Install(HarmonyLib.Harmony harmony) =>
        BuilderHooks.Patch(harmony,"HQ-11 and HQ-16 vertical launch",
            AccessTools.Method(typeof(ProjectileSpawnerHelper),nameof(ProjectileSpawnerHelper.SpawnMissile)),
            new HarmonyMethod(typeof(SamFieldVisual),nameof(AlignDirection)){priority=Priority.First});

    private static void AlignDirection(ProjectileSpawnerHelper.ShellSpawnData __0)
    {
        if(__0==null || __0.IsSavedProjectile)return;
        var weapon=RotorMotion.ReadComponent<WeaponComponent>(__0.WeaponEntity)?.WeaponInfo;
        // The Buk carrier animates its original hidden emitter while tracking.
        // The two FA launch banks remain upright. Align the initial vector only.
        if(weapon!=null && weapon.IsVerticalLauncher && (weapon.Id==2010583 || weapon.Id==2010611))
            __0.InitialDirection=Vector3.up;
    }

    // These two six-coordinate signatures are the original calibrated markers
    // for the four- and eight-cell banks. The cylinder axes in both meshes
    // point along local +Z at transport rest. New rigs with explicit modes
    // take precedence. The four-cell bank has two distinct parent skeletons.
    internal static bool IsLegacyTransport(string[] parts)
    {
        const string truck = "root/body/turret_0/weapon_0";
        const string trailer = "root/pritsep/turret_0/weapon_0";
        return (parts[1] == truck || parts[1] == trailer) &&
               (parts[2] == "0.0000,1.7100,-5.3600,0.0000,1.3100,-2.4000" ||
                parts[2] == "0.0000,2.1400,-5.5100,0.0000,1.8200,-2.6650");
    }
}

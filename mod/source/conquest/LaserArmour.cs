using HarmonyLib;
using MelonLoader;
using Il2CppDefaultEcs;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;

namespace FreedomArrow.Conquest;
// LSDW laser: no health damage through armour (Lateralus 8 Dec 2026, thread 1568104480459722894: "Is there any way we can override that damage
// against units with more than 30 armor so that it doesn't actually do any damage (but still does the suppression damage ...)"; then "I want it to
// be the armor of the face that was hit ... limited to as low as 15 armor ... while still allowing it to do damage to those helicopters").
// The LSDW pulse (ammo 2019387, 0.08 damage, 70 stress) has ArmorTargeted 0, so the game gives it unlimited penetration and every pulse does its
// full damage to any armour. The AI only fires a weapon whose damage scores above 0 (target-and-ammo-selection.md), so the damage stays in the data.
// Postfix on BattleSystemHelpers.CalculateHitDamage, real hits only (CombatHooks.MarkRealHit), after the overpressure blend and before the crit and
// shot-log postfix: when the target is not infantry and not an aircraft (Units.Type 2 / 8 / 16) and the face hit (Top when forceTop is set) has
// more than MaxArmour KE or HEAT armour, the hit's health damage is 0. AI scoring is not a real hit, so the AI keeps firing. Stress keeps the
// pulse's StressDamage blast term; only the share that comes from health damage goes. Helicopters and planes keep the native damage.
// Logs: install line, the first 5 changed hits, first error then off.
public sealed partial class Prototype
{
    const int LaserAmmo = 2019387, LaserMaxArmour = 15;
    static bool laserArmourOff;
    static int laserArmourLogged;
    static void InstallLaserArmour()
    {
        var m = AccessTools.Method(typeof(BattleSystemHelpers), "CalculateHitDamage") ?? throw new MissingMethodException("BattleSystemHelpers", "CalculateHitDamage");
        instance!.HarmonyInstance.Patch(m, postfix: new HarmonyMethod(typeof(Prototype), nameof(LaserArmourAfter)) { priority = Priority.VeryHigh });
        MelonLogger.Msg($"FREEDOM_ARROW_LASER_ARMOUR installed: BattleSystemHelpers.CalculateHitDamage (postfix, real hits by ammo {LaserAmmo} only): no health damage to ground vehicles and ships when the face hit has more than {LaserMaxArmour} armour");
    }
    public static void LaserArmourAfter(Entity __0, Ammunitions __2, bool __4, ArmorSides __5, ref float __result)
    {
        if (laserArmourOff || !realHit || __2 == null || __2.Id != LaserAmmo || __result <= 0) return;
        try
        {
            if (!__0.IsAlive || !__0.Has<UnitComponent>()) return;
            var data = NativeEcs.Read<UnitComponent>(__0).UnitData; if (data == null) return;
            int type = (int)data.Type; if ((type & (2 | 8 | 16)) != 0) return;   // infantry, helicopters and planes keep the damage
            var side = __4 ? ArmorSides.Top : __5;
            int ke = BattleSystemHelpers.GetArmorBySideAndType(data, EnumOf(__2.ArmorTargeted, 1), side);
            int heat = BattleSystemHelpers.GetArmorBySideAndType(data, EnumOf(__2.ArmorTargeted, 2), side);
            if (Math.Max(ke, heat) <= LaserMaxArmour) return;
            float before = __result; __result = 0f;
            if (Interlocked.Increment(ref laserArmourLogged) <= 5)
            {
                MelonLogger.Msg($"FREEDOM_ARROW_LASER_ARMOUR {data.HUDName} {side} face KE {ke} / HEAT {heat}: health damage {before:0.###} -> 0");
                ShotLine("laser_armour", new { unit = data.Id, side = side.ToString(), ke, heat, before = Math.Round(before, 3) });
            }
        }
        catch (Exception e) { laserArmourOff = true; MelonLogger.Error("FREEDOM_ARROW_LASER_ARMOUR_FAILED: native laser damage for this session. " + e.Message); }
    }
}

using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Animations;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Client.Ecs.Effects.Systems;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.Client.Ecs.Render.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;

namespace FAUnitAnimations;

internal static class ZzcShotVisuals
{
    private sealed class Shot
    {
        internal Transform Owner;
        internal int Weapon;
        internal WeaponsVfxContainer Container;
        internal GameObject Prefab;
    }

    [ThreadStatic] private static Shot current;
    private static PropertyInfo closure, container, weapon, station;
    private static bool warned;

    internal static bool Install(HarmonyLib.Harmony harmony)
    {
        var system = typeof(WeaponShootingEffectsSystem);
        const BindingFlags nested = BindingFlags.Public | BindingFlags.NonPublic;
        var display = system.GetNestedTypes(nested).FirstOrDefault(t =>
            t.GetProperty("weaponCom")?.PropertyType == typeof(WeaponComponent) &&
            t.GetProperty("animationContainerObject")?.PropertyType == typeof(Transform) &&
            t.GetProperty("effectSpawnPosition")?.PropertyType == typeof(Vector3));
        var machine = display?.GetNestedTypes(nested).FirstOrDefault(t =>
            t.GetProperty("__4__this")?.PropertyType == display &&
            t.GetProperty("vfxContainer")?.PropertyType == typeof(WeaponsVfxContainer) && t.GetMethod("MoveNext") != null);
        if (machine == null) return BuilderHooks.Patch(harmony, "ZZC-07 shot visual callback", null);
        closure = machine.GetProperty("__4__this");
        container = machine.GetProperty("vfxContainer");
        weapon = display.GetProperty("weaponCom");
        station = display.GetProperty("animationContainerObject");
        var enter = typeof(ZzcShotVisuals).GetMethod(nameof(Enter), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(machine);
        bool ok = BuilderHooks.Patch(harmony, "ZZC-07 shot visual callback", machine.GetMethod("MoveNext"),
            new HarmonyMethod(enter), finalizer: new HarmonyMethod(typeof(ZzcShotVisuals), nameof(Leave)));
        ok &= BuilderHooks.Patch(harmony, "authored muzzle shot request", system.GetMethod("SpawnShotVfx"),
            new HarmonyMethod(typeof(ZzcShotVisuals), nameof(Request)), finalizer: new HarmonyMethod(typeof(ZzcShotVisuals), nameof(Leave)));
        ok &= BuilderHooks.Patch(harmony, "ZZC-07 world flash", typeof(VfxHandler).GetMethod("Play"),
            postfix:new HarmonyMethod(typeof(ZzcShotVisuals), nameof(Place)));
        ok &= BuilderHooks.Patch(harmony, "ZZC-07 local flash", typeof(VfxHandler).GetMethod("PlayWithLocalPoint"),
            postfix:new HarmonyMethod(typeof(ZzcShotVisuals), nameof(Place)));
        MelonLogger.Msg("FA_ZZC_FLASH_HOOKS callback=" + display.Name + " complete=" + ok);
        return ok;
    }

    private static void Enter<T>(T __instance, out Shot __state)
    {
        __state = current;
        current = null;
        try
        {
            var capture = closure.GetValue(__instance);
            if (capture == null) return;
            var component = (WeaponComponent)weapon.GetValue(capture);
            int id = component?.WeaponInfo?.Id ?? 0;
            if (!ZzcMuzzle.Supports(id)) return;
            var parent = (Transform)station.GetValue(capture);
            if (!parent) parent = component.AnimationReferenceObject;
            var model = parent ? parent.GetComponentInParent<UnitPrefabRoot>(true) : null;
            var effects = (WeaponsVfxContainer)container.GetValue(__instance);
            if (model && effects != null) current = new Shot { Owner = model.transform, Weapon = id, Container = effects };
        }
        catch (Exception ex)
        {
            if (!warned) { warned = true; MelonLogger.Warning("ZZC-07 visual capture: " + ex.Message); }
        }
    }

    private static void Leave(Shot __state) => current = __state;

    private static void Request(ref Entity __0, ref Entity __1, AmmunitionVFXPreset __2, out Shot __state)
    {
        __state = current;
        current = null;
        try { current = RequestContext(__0, __1, __2); }
        catch (Exception error)
        {
            if (!warned) { warned = true; MelonLogger.Warning("Authored muzzle request: " + error.Message); }
        }
    }

    private static Shot RequestContext(Entity unit, Entity weaponEntity, AmmunitionVFXPreset preset)
    {
        if (!preset || !preset.AmmunitionCollection || !preset.AmmunitionCollection.Shot) return null;
        var w = RotorMotion.ReadComponent<WeaponComponent>(weaponEntity);
        int id = w?.WeaponInfo?.Id ?? 0;
        if (!ZzcMuzzle.Supports(id)) return null;
        var parent = w.AnimationReferenceObject;
        var model = parent ? parent.GetComponentInParent<UnitPrefabRoot>(true) : null;
        if (!model)
        {
            var view = RotorMotion.ReadComponent<ViewComponent>(unit)?.gameObject;
            if (view) model = view.GetComponentInChildren<UnitPrefabRoot>(true);
        }
        return model ? new Shot { Owner = model.transform, Weapon = id, Prefab = preset.AmmunitionCollection.Shot } : null;
    }

    private static bool Tip(VfxHandler handler, out Vector3 position, out Quaternion rotation, out Transform frame)
    {
        position = default;
        rotation = default;
        frame = null;
        var shot = current;
        if (shot == null || handler == null) return false;
        var prefab = handler.Prefab;
        if (!prefab) return false;
        if (shot.Container != null)
        {
            if (shot.Container.VfxHandler?.Pointer != handler.Pointer && shot.Container.Prefab != prefab) return false;
        }
        else if (shot.Prefab != prefab) return false;
        return ZzcMuzzle.TryGetFrame(shot.Owner, shot.Weapon, out position, out rotation, out frame);
    }

    private static void Place(VfxHandler __instance)
    {
        if (!Tip(__instance, out var point, out var rotation, out var frame)) return;
        if (__instance.Transform) __instance.Transform.SetPositionAndRotation(point, rotation);
        if (__instance._parentAttached)
        {
            __instance._parentAttached = frame;
            // AutoUpdateTransform rotates this displacement without scaling it.
            // The Lynx replacement has a scaled renderer under the donor hull.
            __instance._parentAttachedOffset = Quaternion.Inverse(frame.rotation) * (point - frame.position);
            __instance._parentOverrideRotation = Quaternion.Inverse(frame.rotation) * rotation;
            __instance._parentLocalOffset = true;
        }
    }
}

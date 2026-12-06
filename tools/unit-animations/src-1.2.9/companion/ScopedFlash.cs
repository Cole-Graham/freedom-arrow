using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Animations;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Client.Ecs.Effects.Pool;
using Il2CppBrokenArrow.Client.Ecs.Effects.Systems;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;
using UnityEngine;

#if FA129_COMPANION
namespace FA099bAnimationFix;
#else
namespace FA129;
#endif

// Each shot is resolved from its native burst coroutine. The game owns all pool
// state and keeps its own parent and offsets for the entire lifetime of the FX.
internal static class ScopedFlash
{
    internal delegate bool Resolver(WeaponComponent weapon, Transform owner, Transform station,
        Vector3 capturedOrigin, IntPtr closure, Vector3 nativePosition,
        out Vector3 point, out Quaternion rotation, out Transform frame);

    private sealed class Binding
    {
        internal VfxHandler Handler;
        internal int Version;
        internal Transform Visual, Parent, Frame, Owner;
        internal Vector3 LocalTip, Offset, NativePoint, LastPoint;
        internal Quaternion LocalRotation, Override, NativeRotation, LastRotation;
        internal bool Local;
#if !FA129_COMPANION
        internal int WeaponId, RetryUntil, Checked = -1;
        internal WeaponsVfxContainer Container;
#endif
    }

    private struct Before
    {
        internal int State, Fired, Version;
        internal VfxHandler Pending;
        internal object Closure;
        internal WeaponsVfxContainer Container;
    }

    private static readonly Dictionary<IntPtr, Binding> Active = new();
    private static readonly List<IntPtr> Finished = new();
    private static PropertyInfo closure, container, pending, state, fired, weapon, station, origin;
    private static Resolver resolve;
    // Logging (Osama 6 Dec): the shot coroutine runs for every unit's weapon; the pool tick every frame.
    internal static readonly Hook ShotHook = new("muzzle flash on shot coroutine (WeaponShootingEffectsSystem burst MoveNext)");
    internal static readonly Hook TickHook = new("muzzle flash follow (EffectsPoolService.PostLateTick)");

    internal static bool Install(HarmonyLib.Harmony harmony, Resolver callback)
    {
        if (resolve != null) return true;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic;
        var display = typeof(WeaponShootingEffectsSystem).GetNestedTypes(all).SingleOrDefault(t =>
            t.GetProperty("weaponCom")?.PropertyType == typeof(WeaponComponent) &&
            t.GetProperty("animationContainerObject")?.PropertyType == typeof(Transform) &&
            t.GetProperty("effectSpawnPosition")?.PropertyType == typeof(Vector3));
        var machine = display?.GetNestedTypes(all).SingleOrDefault(t =>
            t.GetProperty("__4__this")?.PropertyType == display &&
            t.GetProperty("vfxContainer")?.PropertyType == typeof(WeaponsVfxContainer) &&
            t.GetMethod("MoveNext", Type.EmptyTypes) != null);
        if (machine == null)
        {
            ShotHook.Patch(harmony, null);
            return false;
        }
        closure = machine.GetProperty("__4__this");
        container = machine.GetProperty("vfxContainer");
        pending = machine.GetProperty("_vfxHandler_5__5");
        state = machine.GetProperty("__1__state");
        fired = machine.GetProperty("_fired_5__3");
        if (pending?.PropertyType != typeof(VfxHandler) || state == null || fired == null)
        {
            MelonLogger.Warning("FA_HOOK_MISSING " + ShotHook.Id + ": coroutine fields changed; hook not installed");
            return false;
        }
        weapon = display.GetProperty("weaponCom");
        station = display.GetProperty("animationContainerObject");
        origin = display.GetProperty("effectSpawnPosition");
        HarmonyMethod Hook(string name) => new(typeof(ScopedFlash).GetMethod(name, all | BindingFlags.Static).MakeGenericMethod(machine));
        resolve = callback;
        if (!ShotHook.Patch(harmony, machine.GetMethod("MoveNext", Type.EmptyTypes), prefix: Hook(nameof(Enter)), postfix: Hook(nameof(Exit))))
        {
            resolve = null;
            return false;
        }
        var tick = typeof(EffectsPoolService).GetMethod("PostLateTick", Type.EmptyTypes);
        TickHook.Patch(harmony, tick, postfix: new HarmonyMethod(typeof(ScopedFlash), nameof(Update)));
        return true;
    }

    // First error turns the shot hook off and lets every effect keep its native pose.
    private static void Warn(Exception error) => ShotHook.Fail(error);

    private static void Enter<T>(T __instance, out Before __state)
    {
        __state = default;
        if (ShotHook.Off) return;
        try
        {
            var handler = (VfxHandler)pending.GetValue(__instance);
            __state = new Before {
                Closure = closure.GetValue(__instance), Container = (WeaponsVfxContainer)container.GetValue(__instance),
                State = (int)state.GetValue(__instance), Fired = (int)fired.GetValue(__instance),
                Pending = handler, Version = handler?.Version ?? 0
            };
        }
        catch (Exception error) { Warn(error); }
    }

    private static bool Playing(VfxHandler handler) => handler != null && !handler.IsDestroyed &&
        !handler.IsFree && !handler.IsCooled && handler.Transform && handler.Transform.gameObject.activeInHierarchy;

    private static void Exit<T>(T __instance, Before __state)
    {
        try
        {
            if (ShotHook.Off || resolve == null || __state.Closure is not Il2CppObjectBase capture || __state.Container == null) return;
            int after = (int)state.GetValue(__instance);
            int count = (int)fired.GetValue(__instance);
            // State 0 waits after a Play. Resuming the final wait can merely
            // dispose the burst. Its last increment then has no accompanying FX.
            if (after == -2 && count <= (__state.State == 0 ? __state.Fired + 1 : 0)) return;
            if (after == 0 && __state.State == 0 && count <= __state.Fired) return;
            if (after != 0 && after != -2) return;
            var c = __state.Container;
            var h = (VfxHandler)pending.GetValue(__instance) ?? __state.Pending ?? c.VfxHandler;
            if (!Playing(h) || !c.Prefab || h.Prefab != c.Prefab) return;
            // The compiler clears the temporary at completion. For overlapping
            // bursts the suspended machine can still own the older handler.
            if (__state.Pending != null)
            {
                if (__state.Pending.Pointer != h.Pointer || __state.Version != h.Version) return;
            }
            else if (c.VfxHandler?.Pointer != h.Pointer || c.PreviousVfxHandlerVersion != h.Version) return;
            Active.Remove(h.Pointer);
            var w = (WeaponComponent)weapon.GetValue(capture);
            if (w == null) return;
            var at = (Transform)station.GetValue(capture);
            if (!at) at = w.AnimationReferenceObject;
            if (!at) return;
            var model = at.GetComponentInParent<UnitPrefabRoot>(true);
            if (!model) return;
            var owner = model.transform;
            var visual = h.Transform;
            var parent = h._parentAttached;
            if (parent && !parent.IsChildOf(owner)) return;
            if (!resolve(w, owner, at, (Vector3)origin.GetValue(capture), capture.Pointer, visual.position,
                out var point, out var rotation, out var frame))
            {
#if !FA129_COMPANION
                // A streamed mesh can arrive after the original shot. Hold only
                // an identity snapshot. Do not move anything until an exact match.
                int id = w.WeaponInfo?.Id ?? 0;
                if (parent && h._isTransformUpdate && FAUnitAnimations.ZzcMuzzle.Supports(id))
                    Active[h.Pointer] = new Binding {
                        Handler=h, Version=h.Version, Visual=visual, Parent=parent, Owner=owner,
                        Local=h._parentLocalOffset, Offset=h._parentAttachedOffset, Override=h._parentOverrideRotation,
                        WeaponId=id, Container=c, RetryUntil=Time.frameCount+12
                    };
#endif
                return;
            }
            if (!frame || !frame.IsChildOf(owner)) return;
            if (visual == frame || frame.IsChildOf(visual)) return;
            if (parent && h._isTransformUpdate)
            {
                Active[h.Pointer] = new Binding {
#if !FA129_COMPANION
                    WeaponId=w.WeaponInfo.Id, Container=c, RetryUntil=Time.frameCount+12,
#endif
                    Handler = h, Version = h.Version, Visual = visual, Parent = parent, Frame = frame, Owner = owner,
                    LocalTip = frame.InverseTransformPoint(point), LocalRotation = Quaternion.Inverse(frame.rotation) * rotation,
                    Local = h._parentLocalOffset, Offset = h._parentAttachedOffset, Override = h._parentOverrideRotation,
                    NativePoint = visual.position, NativeRotation = visual.rotation, LastPoint = point, LastRotation = rotation
                };
            }
            visual.SetPositionAndRotation(point, rotation);
            ShotHook.Acted("flash moved for weapon " + (w.WeaponInfo?.Id ?? 0) + " on " + owner.name);
        }
        catch (Exception error) { Warn(error); }
    }

    private static bool Owns(Binding b)
    {
        var h = b.Handler;
        return Playing(h) && h.Version == b.Version && h.Transform == b.Visual && b.Parent &&
            h._parentAttached == b.Parent && h._isTransformUpdate && h._parentLocalOffset == b.Local &&
            h._parentAttachedOffset.Equals(b.Offset) && h._parentOverrideRotation.Equals(b.Override);
    }

    private static bool AtLastPose(Binding b) =>
        b.Visual.position == b.LastPoint && b.Visual.rotation == b.LastRotation;

    private static void Restore(Binding b)
    {
        // A recycled handler belongs to the next caller. Only undo our own last
        // pose when the original playback still owns every native reference.
        if (!ReferenceEquals(b.Frame,null) && Owns(b) && AtLastPose(b)) b.Visual.SetPositionAndRotation(b.NativePoint, b.NativeRotation);
    }

    internal static void Clear()
    {
        foreach (var b in Active.Values)
        {
            try { Restore(b); }
            catch (Exception error) { TickHook.Fail(error); }
        }
        Active.Clear();
    }

    internal static void Update()
    {
        if (Active.Count == 0) return;
        if (ShotHook.Off || TickHook.Off) { Clear(); return; }
        Finished.Clear();
        foreach (var item in Active)
        {
            var b = item.Value;
            try
            {
                if (!Owns(b)) { Finished.Add(item.Key); continue; }
#if !FA129_COMPANION
                if (!b.Owner || !b.Owner.gameObject.activeInHierarchy || !b.Parent.IsChildOf(b.Owner) ||
                    b.Container?.VfxHandler?.Pointer != b.Handler.Pointer ||
                    b.Container.PreviousVfxHandlerVersion != b.Version || b.Container.Prefab != b.Handler.Prefab)
                {
                    Finished.Add(item.Key);
                    continue;
                }
                int now=Time.frameCount;
                if (b.Checked!=now)
                {
                    b.Checked=now;
                    if (!FAUnitAnimations.ZzcMuzzle.TryGetFrame(b.Owner,b.WeaponId,out var tip,out var rot,out var current) ||
                        !current || !current.IsChildOf(b.Owner) || current.IsChildOf(b.Visual))
                    {
                        if (!ReferenceEquals(b.Frame,null)) { Restore(b); b.RetryUntil=now+12; }
                        b.Frame=null;
                        if (now>=b.RetryUntil) Finished.Add(item.Key);
                        continue;
                    }
                    if (!b.Frame) { b.NativePoint=b.Visual.position; b.NativeRotation=b.Visual.rotation; }
                    b.Frame=current;
                    b.LocalTip=current.InverseTransformPoint(tip);
                    b.LocalRotation=Quaternion.Inverse(current.rotation)*rot;
                }
                if (!b.Frame) continue;
#endif
                if (!b.Frame || !b.Owner || !b.Owner.gameObject.activeInHierarchy ||
                    !b.Frame.gameObject.activeInHierarchy || !b.Frame.IsChildOf(b.Owner) || !b.Parent.IsChildOf(b.Owner))
                {
                    Restore(b);
                    Finished.Add(item.Key);
                    continue;
                }
                if (!AtLastPose(b))
                {
                    b.NativePoint = b.Visual.position;
                    b.NativeRotation = b.Visual.rotation;
                }
                b.LastPoint = b.Frame.TransformPoint(b.LocalTip);
                b.LastRotation = b.Frame.rotation * b.LocalRotation;
                b.Visual.SetPositionAndRotation(b.LastPoint, b.LastRotation);
                TickHook.Acted("flash followed on " + (b.Owner ? b.Owner.name : "?"));
            }
            catch (Exception error) { Finished.Add(item.Key); TickHook.Fail(error); }
        }
        foreach (var key in Finished) Active.Remove(key);
    }
}

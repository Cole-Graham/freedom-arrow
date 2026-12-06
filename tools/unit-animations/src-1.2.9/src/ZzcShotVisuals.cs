using System;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using UnityEngine;

namespace FAUnitAnimations;

internal static class ZzcShotVisuals
{
    internal static bool Install(HarmonyLib.Harmony harmony) => FA129.ScopedFlash.Install(harmony, Resolve);

    private static bool Resolve(WeaponComponent weapon, Transform owner, Transform station,
        Vector3 capturedOrigin, IntPtr closure, Vector3 nativePosition,
        out Vector3 point, out Quaternion rotation, out Transform frame) =>
        ZzcMuzzle.TryGetFrame(owner, weapon?.WeaponInfo?.Id ?? 0, out point, out rotation, out frame);
}

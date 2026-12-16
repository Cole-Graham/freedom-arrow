using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.Configs;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.GameSettings.Services;
using Il2CppBrokenArrow.Client.Ecs.Spawn;
using Il2CppBrokenArrow.DataBase.Models;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using Il2CppNetworkCommon.Enums.Common;
using MelonLoader;
using UnityEngine;

namespace FreedomArrow;

// Lateralus, 15 Dec 2026, thread 1582589950434611354. In BA 27085931 InitPlaneFly
// writes the prefab BEFORE movement stores TransformComponent. Both are available
// at CreateUnitEcs -> InitializeAbilities (0x3ac7e7). No per-frame adjustment.
internal static class PlaneSpawnAltitude
{
    const string Tag = "FREEDOM_ARROW_PLANE_SPAWN UnitEcsBuilder.InitializeAbilities";
    static bool disabled;
    static int changed, skipped;

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            var method = AccessTools.Method(typeof(UnitEcsBuilder), "InitializeAbilities")
                ?? throw new MissingMethodException(Tag);
            var args = method.GetParameters();
            if (!method.IsStatic || method.ReturnType != typeof(void) || args.Length != 4 ||
                args[0].ParameterType != typeof(Units) || args[1].ParameterType != typeof(UnitModelInfo) ||
                args[2].ParameterType != typeof(Entity).MakeByRefType() || args[3].ParameterType != typeof(SettingsService))
                throw new MissingMethodException("Unexpected spawn signature");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(PlaneSpawnAltitude), nameof(Before)));
            MelonLogger.Msg(Tag + " installed, dev only");
        }
        catch (Exception e) { Disable("install", e); }
    }

    static void Disable(string stage, Exception error)
    {
        if (disabled) return;
        disabled = true;
        MelonLogger.Error($"{Tag} {stage} failed, disabled. {error}");
    }

    static void Before(Units __0, UnitModelInfo __1, in Entity __2)
    {
        if (disabled || !Runtime.IsApplied) return;
        try
        {
            if (__0 == null || __0.Type != UnitType.Aircraft) return;
            var preset = __0.CurrentMobility?.FlyPreset;
            var config = GameConfig.Instance?.PlanesConfig;
            var map = GameController.Instance?.MapMetaData;
            if (preset == null || config == null || map == null || !__2.IsAlive || !__2.Has<TransformComponent>())
            {
                if (++skipped <= 5) MelonLogger.Warning($"{Tag} skipped unit={__0.Id}, missing spawn data");
                return;
            }
            var pos = NativeEcs.Property<TransformComponent, Vector3>(__2, "Position");
            if (!float.IsFinite(pos.x) || !float.IsFinite(pos.z)) return;
            // Same clamped terrain pixel as SpawnCommand.OnComplete, even off map.
            // GetPixelSafe returns a native ref, so read the array by value instead.
            int x = Math.Clamp(map.WorldToPixelX(pos.x), 0, map._maxX);
            int z = Math.Clamp(map.WorldToPixelY(pos.z), 0, map._maxY);
            float ground = map._pixels[checked(x * map._stride + z)].Height;
            if (!PlaneSpawnPolicy.TryHeight(ground, config.LowAltitude, config.HighAltitude,
                preset.LowAltitudeIsDefault, preset.OverrideAltitude, preset.OverrideAltitideRatio, pos.y, out float y))
            {
                if (++skipped <= 5) MelonLogger.Msg($"{Tag} unchanged unit={__0.Id} ground={ground} sim={pos.y}");
                return;
            }

            // Simulation decisions never depend on the local camera or model position.
            var next = pos;
            next.y = y;
            NativeEcs.SetSpawnPosition(__2, next);
            float actual = NativeEcs.Property<TransformComponent, Vector3>(__2, "Position").y;
            if (actual != y) throw new InvalidOperationException($"Simulation Y {actual} expected {y}");
            var root = __1?.PrefabRootScript?.transform;
            if (root == null)
            {
                if (++skipped <= 5) MelonLogger.Warning($"{Tag} unit={__0.Id} sim={pos.y}->{actual}, missing model");
                return;
            }
            var visual = root.position;
            float oldVisual = visual.y;
            visual.y = y;
            root.position = visual;
            float shown = root.position.y;
            if (!float.IsFinite(shown) || MathF.Abs(shown - y) > 0.01f)
                throw new InvalidOperationException($"Model Y {shown} expected {y}");
            if (++changed <= 12)
                MelonLogger.Msg($"{Tag} unit={__0.Id} preset={preset.Id} ground={ground} sim={pos.y}->{actual} model={oldVisual}->{shown}");
        }
        catch (Exception e) { Disable("spawn", e); }
    }
}

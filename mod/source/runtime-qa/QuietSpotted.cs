using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Components;
using Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems;
using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
using Il2CppBrokenArrow.Shared.Ecs.Components;
using Il2CppDefaultEcs;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Quiet spotted penalty (Lateralus 10 Dec 2026 18:0x PST, thread Lateralus3: "spotted penalty is a bit too strong against units that are not firing
// their weapons ... lowers it to 1.7 if the unit being spotted has been emitting no extra flash value within the last 10 seconds"; then "flash above
// 1.0", "buildings should also drop to 1.7", "queue it"). Lowered 1.7 -> 1.2 (Lateralus 12 Dec 2026 01:5x PST, thread Lateralus: "low it from 1.7 -> 1.2").
// Game rule (FogOfWarUnit.CalculateVisionRangeForTarget): spotting range = optics x stealth x max(WeaponFlash, SpottedPenalty). SpottedPenaltySystem
// writes FogOfWarComponent.SpottedPenalty (+0x14) only when the spotted state changes: 1 unseen, else SpottedPenalty / SpottedPenaltyBuildings (2.2).
// WeaponFlash (+0x10) is 1 when quiet; each shot adds FlashPerShot (cap 2.2) and WeaponFlashSystem lowers it once a second.
// WeaponFlashSystem.Update (0x7714D0, BA 27085931) also raises it, once a second: flash = max(flash - FlashReduction, floor), where
// floor = SpottedPenalty while the unit is spotted (else 1.0). So a spotted unit's flash sits at its penalty without firing
// (12 Dec 2026, Lateralus's dev.9 editor test: Abrams with 0% ammo showed flash 2.2), and flash cannot tell a shot apart.
// Shots (Lateralus 12 Dec 2026 12:3x, thread Lateralus: "can we do this by tracking the last time it actually fired one of its weapons?"):
// a postfix on ShootingSystem.WeaponForceFire (0x8BF7D0), the game's shot and the only game code that adds a weapon's FlashPerShot to
// WeaponFlash, records the time per unit (the weapon's ParentComponent.Root, else the weapon entity). So it fires wherever the game's own
// flash rises. Every 0.25 s game time: a spotted unit that has not fired for 10 s gets SpottedPenalty 1.2 (open ground and buildings alike);
// when it fires, the game's value (2.2) comes back. Hook: WeaponForceFire runs for every shot of every unit (main thread; a lookup and
// one dictionary write). Logging: install line, first 3 shots recorded, first 5 penalty changes, first error once, then the rule turns off.
static class QuietSpotted
{
    const float Quiet = 1.2f, QuietSeconds = 10f, Step = 0.25f;
    const int MaxLog = 5;
    static IntPtr hasFog, getFog, getFogCode;
    static bool broken; static int logged; static float next; public static bool Off => broken;
    static EntitySet units; static IntPtr unitsWorld;
    static readonly Dictionary<ulong, float> lastShot = new();
    static int shotsLogged;
    static readonly Dictionary<ulong, float> gamePenalty = new();
    public static unsafe void Install(HarmonyLib.Harmony h)
    {
        hasFog = SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1", typeof(FogOfWarComponent));
        getFog = SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1", typeof(FogOfWarComponent));
        getFogCode = *(IntPtr*)getFog;
        if (getFogCode == IntPtr.Zero) throw new InvalidOperationException("Entity.Get<FogOfWarComponent> has no code");
        var fire = AccessTools.Method(typeof(ShootingSystem), "WeaponForceFire") ?? throw new MissingMethodException("ShootingSystem.WeaponForceFire");
        h.Patch(fire, postfix: new HarmonyMethod(typeof(QuietSpotted), nameof(ShotAfter)));
        MelonLogger.Msg($"FREEDOM_ARROW_QUIET_SPOTTED installed: spotted penalty {Quiet:g} after {QuietSeconds:g} s without firing (open and buildings); shots from ShootingSystem.WeaponForceFire (postfix, every shot of every unit), penalty in late update");
    }
    public static void SceneChanged() { try { units?.Dispose(); } catch { } units = null; unitsWorld = IntPtr.Zero; lastShot.Clear(); gamePenalty.Clear(); }
    // The game's shot: remember when the unit (the weapon's root entity) last fired.
    public static void ShotAfter(in Entity __0)
    {
        if (broken) return;
        try
        {
            var weapon = __0;
            if (!weapon.IsAlive) return;
            var unit = weapon.Has<ParentComponent>() ? NativeEcs.Field<ParentComponent, Entity>(weapon, "Root") : weapon;
            if (!unit.IsAlive) unit = weapon;
            ulong key = System.Runtime.CompilerServices.Unsafe.As<Entity, ulong>(ref unit);
            lastShot[key] = Time.time;
            if (shotsLogged++ < 3) DiagnosticLog.Write("quiet_spotted_shot", new { unit = key.ToString("X16"), unitHasFog = SpottingCap.Has(hasFog, unit), t = Time.time });
        }
        catch (Exception x)
        {
            broken = true;
            MelonLogger.Error("FREEDOM_ARROW_QUIET_SPOTTED_FAILED (shot record): off for this session, the game's spotted penalty applies to new spots. " + x.Message);
        }
    }
    public static unsafe void LateUpdate()
    {
        if (broken || getFogCode == IntPtr.Zero || !Runtime.IsApplied) return;
        float now = Time.time; if (now < next) return; next = now + Step;
        try
        {
            var world = Il2CppBrokenArrow.Client.Ecs.BattleSystem.Systems.ShootingSystem._gameContext;
            if (world == null || world._isDisposed) return;
            if (unitsWorld != world.Pointer) { SceneChanged(); units = world.GetEntities().With<FogOfWarComponent>().AsSet(); unitsWorld = world.Pointer; }
            var list = units._entities; int n = Math.Min(units.Count, list?.Length ?? 0);
            for (int i = 0; i < n; i++)
            {
                var e = list[i]; if (!e.IsAlive || !SpottingCap.Has(hasFog, e)) continue;
                float* fow = (float*)((delegate* unmanaged<Entity*, IntPtr, IntPtr>)getFogCode)(&e, getFog);
                if (fow == null) continue;
                ulong key = System.Runtime.CompilerServices.Unsafe.As<Entity, ulong>(ref e);
                float flash = fow[4], pen = fow[5];   // WeaponFlash 0x10, SpottedPenalty 0x14
                if (pen <= 1.0001f) { gamePenalty.Remove(key); continue; }   // not spotted
                if (pen != Quiet) gamePenalty[key] = pen;   // the game's own value (2.2 open or building)
                float full = gamePenalty.TryGetValue(key, out var g) ? g : pen;
                bool quiet = !lastShot.TryGetValue(key, out var t) || now - t >= QuietSeconds;
                float want = quiet ? Math.Min(Quiet, full) : full;
                if (pen == want) continue;
                fow[5] = want;
                if (logged++ < MaxLog) DiagnosticLog.Write("quiet_spotted", new { entity = key.ToString("X16"), before = pen, after = want, quiet, flash, t = now });
            }
        }
        catch (Exception x)
        {
            broken = true;
            MelonLogger.Error("FREEDOM_ARROW_QUIET_SPOTTED_FAILED: off for this session, the game's spotted penalty applies. " + x.Message);
        }
    }
}

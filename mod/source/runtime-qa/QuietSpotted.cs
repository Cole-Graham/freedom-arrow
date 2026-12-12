using Il2CppBrokenArrow.Client.Ecs.FogOfWar.Components;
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
// (12 Dec 2026, Lateralus's dev.9 editor test: Abrams with 0% ammo showed flash 2.2). A shot is therefore counted only when flash
// rises above both the previous sample and the current penalty; the game's floor never does that. Until 0.9.13-dev.9 any flash
// above 1.0 counted as a shot, so the floor (1.2 or 2.2) restored 2.2 a second after every change and the rule never held.
// Every 0.25 s game time: a unit whose WeaponFlash was above 1.0 at any time in the last 10 s keeps the game's penalty; a spotted unit quiet for 10 s
// gets 1.2 (open ground and buildings alike); when it flashes again, the game's value comes back. No Harmony hook: the same FogOfWarComponent
// read/write as SupplyStealth. Logging: install line, first 5 changes, first error once, then off.
static class QuietSpotted
{
    const float Quiet = 1.2f, QuietSeconds = 10f, Step = 0.25f;
    const int MaxLog = 5;
    static IntPtr hasFog, getFog, getFogCode;
    static bool broken; static int logged; static float next;
    static EntitySet units; static IntPtr unitsWorld;
    static readonly Dictionary<ulong, float> lastFlash = new();
    static readonly Dictionary<ulong, float> prevFlash = new();
    static readonly Dictionary<ulong, float> gamePenalty = new();
    public static unsafe void Install()
    {
        hasFog = SpottingCap.Store("MethodInfoStoreGeneric_Has_Public_Boolean_0`1", typeof(FogOfWarComponent));
        getFog = SpottingCap.Store("MethodInfoStoreGeneric_Get_Public_byref_T_0`1", typeof(FogOfWarComponent));
        getFogCode = *(IntPtr*)getFog;
        if (getFogCode == IntPtr.Zero) throw new InvalidOperationException("Entity.Get<FogOfWarComponent> has no code");
        MelonLogger.Msg($"FREEDOM_ARROW_QUIET_SPOTTED installed: spotted penalty {Quiet:g} after {QuietSeconds:g} s with WeaponFlash <= 1 (open and buildings); late-update, no hook");
    }
    public static void SceneChanged() { try { units?.Dispose(); } catch { } units = null; unitsWorld = IntPtr.Zero; lastFlash.Clear(); prevFlash.Clear(); gamePenalty.Clear(); }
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
                float prev = prevFlash.TryGetValue(key, out var pf) ? pf : 1f; prevFlash[key] = flash;
                if (flash > prev + 0.005f && flash > Math.Max(pen, 1f) + 0.005f) lastFlash[key] = now;   // a shot, not the floor
                if (pen <= 1.0001f) { gamePenalty.Remove(key); continue; }   // not spotted
                if (pen != Quiet) gamePenalty[key] = pen;   // the game's own value (2.2 open or building)
                float full = gamePenalty.TryGetValue(key, out var g) ? g : pen;
                bool quiet = !lastFlash.TryGetValue(key, out var t) || now - t >= QuietSeconds;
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

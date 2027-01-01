using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMemoryController;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
namespace FreedomArrow;
// The look of the Taiwanese tanks' canister round (Osama 1 Jan 2027: "the canister shots looked like normal HE", "I want the cluster to fire like a shotgun"; Virgil V903 1a, step 1 of 2; the cone
// of pellets comes later as an effect of our own on the shell). Dev builds only, because the round is in dev builds only.
// A copy of the base game's fused tank round made once per start, as VfxImpactSwap.cs makes the Grad's: the tank's own muzzle blast, nothing glowing in flight, and bullet hits instead of a shell burst for
// every kind of hit, the fuse's too (a preset without one makes ExplosionEventSystem.TryGetEffectPrefab log an error). No hook, nothing per shot, no number of the round changes.
// WHY NOT A PRESET OF THE GAME: a unit keeps the muzzle effect of the FIRST round a barrel has fired for all later ones (WeaponShootingEffectsSystem.SpawnShotVfx, WeaponsVfxContainer.Prefab is only set while
// it is empty). A round with another muzzle than the tank's would either not show it or give it to the darts.
// STEP 2 (Virgil V901 2a, V903 1c): the cone of pellets on the shell and the small hits over the patch are effects of our own in the native set FX (tools/native-models/FAEffects/BuildEffect.cs). Where that set
// is installed they take the empty places here; where it is not, the look stays as above. Both are loaded once and held.
// Off: a file UserData/FreedomArrow/canister-look.off; the round then keeps the preset of its row (the M830A1's burst).
// Logging: install line, one line when the copy is made and when the round is pointed at it, first error once, then off with the game's own effect restored.
static class CanisterLook
{
    const string TankKey = "AMMUNITION_VFX_PRESET_ROUND_120mm_RADIOFUSE", BulletKey = "AMMUNITION_VFX_PRESET_MINIGUN_12.7x99mm_Shooting_RADIOFUSE", NewKey = "FA_VFX_PRESET_TANK_CANISTER", Round = "ROC Round 105 Cheetah TC113 Canister";
    const float Step = 2f;
    static bool broken, asked; static int id = -1; static float next; static AmmunitionVFXPreset copy;
    static readonly string[] Own = { "FA/FX/canister_cone", "FA/FX/canister_hits" };
    static readonly AsyncOperationHandle<GameObject>[] load = new AsyncOperationHandle<GameObject>[2]; static AsyncOperationHandle<Il2CppSystem.Collections.Generic.IList<UnityEngine.ResourceManagement.ResourceLocations.IResourceLocation>> where;
    static int own, tries;      // 0 look for the set, 1 look for the addresses, 2 loading, 3 in place or not there
    public static void Install()
    {
        broken = File.Exists(Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "canister-look.off"));
        MelonLogger.Msg(broken ? "FREEDOM_ARROW_CANISTER_LOOK off (canister-look.off)" : $"FREEDOM_ARROW_CANISTER_LOOK installed: '{Round}' uses {NewKey} (tank muzzle, no tracer, bullet hits) once both presets are loaded; check every {Step:g} s, no hook");
    }
    public static void LateUpdate()
    {
        if (broken) return;
        float now = Time.unscaledTime; if (now < next) return; next = now + Step;
        try
        {
            var rows = DataBaseService._instance?.RawAccess?.Ammunitions?._rows; if (rows == null) return;
            if (id < 0) { foreach (var e in rows) if (e.Value?.Name == Round) { id = e.Key; break; } if (id < 0) { broken = true; MelonLogger.Msg("FREEDOM_ARROW_CANISTER_LOOK: no such round in this build, off"); return; } }
            if (!rows.TryGetValue(id, out var row) || row == null) return;
            var ctx = Il2CppBrokenArrow.Shared.Ecs.Other.ResourcesManager._memoryService?.GlobalContext?.TryCast<MemoryContext>(); var assets = ctx?._assets; if (assets == null) return;
            if (!assets.ContainsKey(NewKey) || copy == null || copy.WasCollected)
            {
                if (row.FXPreset == NewKey) row.FXPreset = TankKey;      // never leave the round on a missing name
                if (!Build(ctx, assets)) return;
            }
            if (own < 3) Pellets();
            if (row.FXPreset == NewKey) return;
            if (row.FXPreset != TankKey) throw new InvalidOperationException($"round {id} FXPreset is {row.FXPreset}, expected {TankKey}");
            row.FXPreset = NewKey; MelonLogger.Msg($"FREEDOM_ARROW_CANISTER_LOOK round {id} -> {NewKey}");
        }
        catch (Exception e) { Fail(e); }
    }
    static bool Build(MemoryContext ctx, Il2CppSystem.Collections.Generic.Dictionary<string, IMemoryElement> assets)
    {
        var tank = VfxImpactSwap.Preset(assets, TankKey); var bullet = VfxImpactSwap.Preset(assets, BulletKey);
        if (tank?.AmmunitionCollection == null || bullet?.AmmunitionCollection == null)
        {
            if (!asked) { asked = true; if (tank == null) ctx.Load(TankKey); if (bullet == null) ctx.Load(BulletKey); }
            return false;
        }
        var b = bullet.AmmunitionCollection; var col = UnityEngine.Object.Instantiate(tank.AmmunitionCollection); col.name = NewKey + "_COLLECTION"; col.hideFlags = HideFlags.DontUnloadUnusedAsset;
        col.Tracer = new Il2CppReferenceArray<GameObject>(0); col.TracerOptions = new Il2CppReferenceArray<VfxTracerOptions>(0);      // TryGetRandomTracer says "none" for an empty list
        col.VehicleImpact = VfxImpactSwap.Copy(b.VehicleImpact); col.InfantryImpact = VfxImpactSwap.Copy(b.InfantryImpact); col.GroundImpact = VfxImpactSwap.Copy(b.GroundImpact);
        col.BuildingImpact = VfxImpactSwap.Copy(b.BuildingImpact); col.WaterImpact = VfxImpactSwap.Copy(b.WaterImpact); col.RadioFuseImpact = VfxImpactSwap.Copy(b.RadioFuseImpact);
        if (col.RadioFuseImpact == null || col.RadioFuseImpact.Length == 0 || col.Shot == null) throw new InvalidOperationException("no fuse effect or no muzzle effect");
        copy = VfxImpactSwap.Register(assets, TankKey, NewKey, tank, col); if (own == 3 && load[0].IsValid()) own = 2;      // made again after the game dropped the first: the pellets go in again
        MelonLogger.Msg($"FREEDOM_ARROW_CANISTER_LOOK built: muzzle {col.Shot.name}, fuse {VfxImpactSwap.Names(col.RadioFuseImpact)}, ground {VfxImpactSwap.Names(col.GroundImpact)}, vehicle {VfxImpactSwap.Names(col.VehicleImpact)}");
        return true;
    }
    // The native loader reads the set's catalog in the menu; until then its addresses are unknown, and asking for an unknown one would log an error
    static void Pellets()
    {
        if (own == 0) { if (!File.Exists(Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "FreedomArrow", "Native", "FX", "addresses.txt"))) { own = 3; MelonLogger.Msg("FREEDOM_ARROW_CANISTER_LOOK: no effects of our own installed"); return; } own = 1; where = Addressables.LoadResourceLocationsAsync(Own[0]); return; }
        if (own == 1)
        {
            if (!where.IsDone) return; int n = where.Status == AsyncOperationStatus.Succeeded && where.Result != null ? where.Result.Cast<Il2CppSystem.Collections.Generic.ICollection<UnityEngine.ResourceManagement.ResourceLocations.IResourceLocation>>().Count : 0; Addressables.Release(where);
            if (n == 0) { if (++tries > 60) { own = 3; MelonLogger.Warning("FREEDOM_ARROW_CANISTER_LOOK: the set FX is installed but its catalog was not read, no pellets"); } else where = Addressables.LoadResourceLocationsAsync(Own[0]); return; }
            for (int i = 0; i < 2; i++) load[i] = Addressables.LoadAssetAsync<GameObject>(Own[i]); own = 2; return;
        }
        if (!load[0].IsDone || !load[1].IsDone) return; own = 3; var col = copy.AmmunitionCollection;
        for (int i = 0; i < 2; i++) if (load[i].Status != AsyncOperationStatus.Succeeded || load[i].Result == null) { MelonLogger.Warning($"FREEDOM_ARROW_CANISTER_LOOK: {Own[i]} did not load"); return; }
        col.Tracer = new Il2CppReferenceArray<GameObject>(new[] { load[0].Result }); col.GroundImpact = new Il2CppReferenceArray<GameObject>(new[] { load[1].Result }); col.InfantryImpact = new Il2CppReferenceArray<GameObject>(new[] { load[1].Result });      // no tracer options: the game then sets nothing on the effect
        MelonLogger.Msg("FREEDOM_ARROW_CANISTER_LOOK: cone of pellets on the shell and small hits on the ground in place");
    }
    static void Fail(Exception e)
    {
        broken = true;
        try { var rows = DataBaseService._instance?.RawAccess?.Ammunitions?._rows; if (rows != null && rows.TryGetValue(id, out var row) && row.FXPreset == NewKey) row.FXPreset = TankKey; } catch { }
        MelonLogger.Error("FREEDOM_ARROW_CANISTER_LOOK_FAILED: off for this session, the round keeps the game's own effect. " + e.Message);
    }
}

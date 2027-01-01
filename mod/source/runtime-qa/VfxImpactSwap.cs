using Il2CppBrokenArrow.Client.Ecs.Effects;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMemoryController;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Grad HE rocket with the 152 mm shell's impact effects (Lateralus 11 Dec 2026 17:5x PST, thread Lateralus3: "queue 1 for the next dev build", option 1 =
// a runtime copy of the Grad's effect set with the 152 mm explosions; data change in tools/pla-specs/lateralus/grad_152_1211.py).
// Game rule (27085931): a round's FXPreset string is looked up by name in MemoryService.GlobalContext (MemoryContext._assets, name -> IMemoryElement)
// on each shot and hit (ExplosionEventSystem.Update -> GetOrLoadAsset -> TryGetEffectPrefab). The lookup returns the entry's Asset without a validity
// check. The Grad HE preset is shared by 6 other FA rockets (Ogon, PHL-11, PHL-81, Lynx 107 x2, ROC 117), so it is not edited in place.
// What this does, at most once every 2 s (no Harmony hook, nothing per shot):
//  1. When the Grad HE and 152 mm HE presets are loaded (asks the game to load them if not), copies the Grad preset and its collection. The copy keeps
//     the Grad's launch flash, tracer, trail, smoke burst, fuse and interception effects and takes the 152 mm vehicle, infantry, ground, building and
//     water impacts. It is added to the table under its own name (a MemoryLabelElement, the game's entry type for label-loaded assets).
//  2. Points round 66 (database row) at that name. Whenever the entry is missing, round 66 goes back to the Grad's own name first.
// Logging: install line, one line when the copy is made and when round 66 is pointed at it (first 3 times), first error once, then off with the
// game's own effect restored.
static class VfxImpactSwap
{
    const string GradKey = "AMMUNITION_VFX_PRESET_MLRS_122mm_Grad_HE", ShellKey = "AMMUNITION_VFX_PRESET_SHELL_152-155mm_HE";
    const string NewKey = "FA_VFX_PRESET_MLRS_122mm_Grad_HE_152mm_Impact";
    const int Ammo = 66;
    const float Step = 2f;
    static bool broken, asked; static int logged; static float next;
    static AmmunitionVFXPreset copy;
    public static void Install() =>
        MelonLogger.Msg($"FREEDOM_ARROW_VFX_SWAP installed: round {Ammo} uses {NewKey} (Grad launch/trail + 152 mm impacts) once both presets are loaded; check every {Step:g} s, no hook");
    public static void LateUpdate()
    {
        if (broken) return;
        float now = Time.unscaledTime; if (now < next) return; next = now + Step;
        try
        {
            var ms = Il2CppBrokenArrow.Shared.Ecs.Other.ResourcesManager._memoryService; if (ms == null) return;
            var ctx = ms.GlobalContext?.TryCast<MemoryContext>(); var assets = ctx?._assets; if (assets == null) return;
            var row = Row();
            if (!assets.ContainsKey(NewKey) || copy == null || copy.WasCollected)
            {
                if (row != null && row.FXPreset == NewKey) row.FXPreset = GradKey;   // never leave the round on a missing name
                if (!Build(ctx, assets)) return;
            }
            if (row != null && row.FXPreset != NewKey)
            {
                if (row.FXPreset != GradKey) { Fail(new InvalidOperationException($"round {Ammo} FXPreset is {row.FXPreset}, expected {GradKey}")); return; }
                row.FXPreset = NewKey;
                if (logged++ < 3) DiagnosticLog.Write("vfx_swap_round", new { ammo = Ammo, preset = NewKey, t = now });
            }
        }
        catch (Exception e) { Fail(e); }
    }
    static Il2CppBrokenArrow.DataBase.Models.Ammunitions Row()
    {
        var rows = DataBaseService._instance?.RawAccess?.Ammunitions?._rows;
        return rows != null && rows.TryGetValue(Ammo, out var a) ? a : null;
    }
    internal static AmmunitionVFXPreset Preset(Il2CppSystem.Collections.Generic.Dictionary<string, IMemoryElement> assets, string key) =>
        assets.TryGetValue(key, out var e) ? e?.Asset?.TryCast<AmmunitionVFXPreset>() : null;
    static bool Build(MemoryContext ctx, Il2CppSystem.Collections.Generic.Dictionary<string, IMemoryElement> assets)
    {
        var grad = Preset(assets, GradKey); var shell = Preset(assets, ShellKey);
        if (grad?.AmmunitionCollection == null || shell?.AmmunitionCollection == null)
        {
            if (!asked) { asked = true; if (grad == null) ctx.Load(GradKey); if (shell == null) ctx.Load(ShellKey); DiagnosticLog.Write("vfx_swap_load", new { grad = grad != null, shell = shell != null }); }
            return false;
        }
        var s = shell.AmmunitionCollection;
        var col = UnityEngine.Object.Instantiate(grad.AmmunitionCollection); col.name = NewKey + "_COLLECTION"; col.hideFlags = HideFlags.DontUnloadUnusedAsset;
        col.VehicleImpact = Copy(s.VehicleImpact); col.InfantryImpact = Copy(s.InfantryImpact); col.GroundImpact = Copy(s.GroundImpact);
        col.BuildingImpact = Copy(s.BuildingImpact); col.WaterImpact = Copy(s.WaterImpact);
        copy = Register(assets, GradKey, NewKey, grad, col);
        DiagnosticLog.Write("vfx_swap_built", new { key = NewKey,
            ground = Names(col.GroundImpact), vehicle = Names(col.VehicleImpact), building = Names(col.BuildingImpact), shot = col.Shot?.name });
        return true;
    }
    // A copy of a preset with the collection col, in the game's table under key; the entry is of the kind of the original's (CanisterLook.cs uses it too)
    internal static AmmunitionVFXPreset Register(Il2CppSystem.Collections.Generic.Dictionary<string, IMemoryElement> assets, string from, string key, AmmunitionVFXPreset preset, AmmunitionVFXCollection col)
    {
        var p = UnityEngine.Object.Instantiate(preset); p.name = key; p.hideFlags = HideFlags.DontUnloadUnusedAsset; p.AmmunitionCollection = col;
        var label = assets.TryGetValue(from, out var e) ? e?.TryCast<MemoryLabelElement>()?._memoryLabel : null;
        assets[key] = new IMemoryElement(new MemoryLabelElement(label, p).Pointer); return p;
    }
    internal static Il2CppReferenceArray<GameObject> Copy(Il2CppReferenceArray<GameObject> a)
    {
        if (a == null) return null;
        var r = new Il2CppReferenceArray<GameObject>(a.Length); for (int i = 0; i < a.Length; i++) r[i] = a[i]; return r;
    }
    internal static string Names(Il2CppReferenceArray<GameObject> a) { var l = new List<string>(); if (a != null) foreach (var g in a) l.Add(g?.name); return string.Join(",", l); }
    static void Fail(Exception e)
    {
        if (broken) return;
        broken = true;
        try { var row = Row(); if (row != null && row.FXPreset == NewKey) row.FXPreset = GradKey; } catch { }
        MelonLogger.Error("FREEDOM_ARROW_VFX_SWAP_FAILED: off for this session, the Grad keeps its own effect. " + e.Message);
    }
}

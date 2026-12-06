# FAUnitAnimationPivots 1.2.9 + FA099bAnimationFix 1.0.1 (focolate, 6 Dec 2026) with hook logging

Source: focolate's FA-1.2.9-source.zip (thread 1579069972938752000). His binaries: pivots 7529777C, companion 99C50523.
This folder = his `src/` and `companion/` plus logging (LOGGING.diff), built against BA 27085931 with dotnet 8 (net6.0 target).
Status: NOT on codex/development. Code needs Osama or Lateralus pass. FIX_DLL_HELD in anim_hook.py is unchanged (companion still held).

## What 1.2.9 removes (the 5 Dec all-units effects bug)
VfxHandler.Play / PlayWithLocalPoint, SpawnShotVfx, ProjectileSpawnerHelper.SpawnMissile prefix (pivots), and in the companion
VfxHandler.Play / PlayWithLocalPoint / AutoUpdateTransform, SpawnShotVfx, ProjectileSpawnerHelper.AddVfx.

## Hooks left (log id = FA_HOOK_INSTALLED line)
Game methods, ALL UNITS:
- muzzle flash on shot coroutine: WeaponShootingEffectsSystem burst coroutine MoveNext (prefix+postfix; once per DLL)
- muzzle flash follow: EffectsPoolService.PostLateTick (postfix, every frame)
- station calibration and preview: UnitModelBuilder.InitAnimations (prefix+postfix)
- Sprut model selection: UnitModelBuilder.CreateUnitModel (prefix)
- repaired cupola registration: UnitModelBuilder.IntegrateBaseTurret (postfix)
- FAModels view bridge: UnitModelBuilder.InitView/InitInfantryView (only with FAModels GUID 6222c139)
FA mod methods only: FAModels.Mod.Find (3 prefixes), FAModels.Mod.Apply, FAModels.Mod.Kept, FAUnitAnimations.GunPivot.FindPitch.

## Log lines
- FA_HOOK_INSTALLED / FA_HOOK_MISSING / FA_HOOK_FAILED [pivots|companion] <id>: <Type.Method(args)> [prefix postfix] scope=...
- FA_HOOK_ACT ... #n/3: first 3 times each hook changes something
- FA_HOOK_ERROR ... first error, hook now OFF for this session (original game method keeps running)
Not wrapped: the FAModels 0.3.52 callback that the view bridge re-adds as a direct postfix (FAModels' own code).

## Document change log
- 2026-12-06 02:45 PST (America/Los_Angeles) — Added logged 1.2.9 source and DLLs on codex/batch/osama/pivots-1.2.9-logging (Osama 02:18 "I need you to add logging").

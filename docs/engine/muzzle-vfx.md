# Muzzle flashes, tracers and shell starts on FA models

**Summary.** Read this before you move a muzzle flash, tracer, exhaust or shell start on any FA unit.

- **FA vehicles are vanilla stand-ins.** FAModels hides the stand-in's renderers and puts our meshes on its bones. The stand-in still supplies the weapon points, so a flash appears where the stand-in's barrel ended, not where ours does.
- **The game bakes those weapon points into a per-unit offset** when the unit is built. Muzzle flashes and shell starts read that offset.
- **Do it this way:** write that offset once, on the FA unit's own weapon, after the model swap. Every unit has its own `WeaponComponent`, so the stand-in type and vanilla units are not touched. No Harmony hook is needed. `MuzzleOffsets.cs` does this (test build `0.9.11-dev.29-muzzle1`, ZZC-07; Lateralus saw the flash move onto the ZZC-07 barrel while the ZBL-08 kept its own, 6 Dec 2026).
- **Never do it this way:** do not hook shared game code that runs for every unit, such as `VfxHandler.Play`, `PlayWithLocalPoint`, `AutoUpdateTransform`, `WeaponShootingEffectsSystem.SpawnShotVfx`, `ProjectileSpawnerHelper.AddVfx` or `SpawnMissile`. focolate's kit 1.2.8 did, and from 0.9.11-dev.1 to dev.28 every unit's guns fired in the wrong direction on screen and SEAD missiles flew sideways and died without an explosion.
- **Any new DLL or hook needs a pass from Osama or Lateralus,** with logging (see `AGENTS.md`, "Code needs Osama or Lateralus").

Basis: read from the game code of BA 27085931 (`GameAssembly.dll`, il2cpp dump) on 6 Dec 2026, and one Skirmish test log by Lateralus (6 Dec 21:03 UTC). Turret traverse and several units at once are not tested yet.

---

## How the game places a shot

1. **Unit build** (`UnitEcsBuilder.OptimizeShellSpawns`, RVA 0x39E300). For each weapon, the game takes each `ShellSpawn` Transform on the prefab and stores `offset = Inverse(anchor.rotation) * (ShellSpawn.position - anchor.position)` with `WeaponShellSpawnData.SetShellSpawnOffset` (0x8B0170, which also sets `_useOffset`). The anchor is `WeaponComponent.AnimationReferenceObject`. After this, moving the `ShellSpawn` Transform does nothing.
2. **Shell start** (`ProjectileSpawnerHelper.GetWeaponShootingPosition`, 0x87C480): `anchor.position + anchor.rotation * offset`. `WeaponShellSpawnData.GetShellSpawnPosition` (0x8AFFF0, inlined at its callers) uses `ShellSpawn.position` while `_useOffset` is false.
3. **Muzzle flash** (`WeaponShootingEffectsSystem.Update` → `SpawnShotVfx`, 0x78A150 → 0x789920): the game reads `ShellSpawnsData[ShellSpawnNums[i]].ShellSpawnOffset` and plays the flash at the anchor plus that offset.
4. **Tracers and exhausts** follow the projectile's own `VFX_point` / `FlashPoint` (`ProjectileSpawnerHelper`), so they start where the shell starts.

**Native layout (BA 27085931).** `WeaponComponent` +0x50 `AnimationReferenceObject`, +0x58 `ShellSpawnsData`. `WeaponShellSpawnData` is 0x30 bytes: `ShellSpawn` +0x00, offset +0x08 (3 floats), `_useOffset` +0x28. Array length at +0x18, elements from +0x20. Check these again after every BA update.

## How to add a unit

1. **Measure the barrel tip** on the FA model part that carries the barrel, in that part's local space. focolate's kit already measured many: `tools/unit-animations/src-1.2.8/ZzcMuzzle.cs` and `vehicle-effects/muzzles/MuzzleRecipes.g.cs` (`muzzle-flash-v1.2.8.json`, `muzzle-geometry-v1.2.8.json`).
2. **Add a rule** to `MuzzleOffsets.cs`: weapon id, the strings the part's mesh name must contain (FAModels names meshes `FAM_<file>_<bone>_<n>`; include the model hash so other models with the same weapon are not matched), and the tip.
3. **Test in a Skirmish** with the FA unit beside a unit that uses the same weapon or stand-in. Check `Latest.log`: `FREEDOM_ARROW_MUZZLE_OFFSETS installed`, then `… set <unit> weapon <id>: … offset (old) -> (new)`, and no `_FAILED` line.

## Things that are not settled

- **Turret traverse:** whether the flash stays on the barrel when the turret and gun turn. The flash adds the offset to the anchor; if that add is not rotated, it drifts.
- **Shell starts move too.** Real rounds start at the new tip. That is the game's own mechanism, but it is a small gameplay change.
- **Several weapons, one id:** the ZZC-07 has two weapon entities with the 30 mm id 2009045. Both got the same offset; the Type 86 coax rule (2009053) never ran.
- **Missile launch angle** (HQ-11 / HQ-16 upright tubes): fix it in data (`IsVerticalLauncher`, elevation), not with a `SpawnMissile` hook. Waiting for Osama or Lateralus (`unit-animations.md`).
- **Native prefabs:** loading our own Unity bundles with our own weapon points would remove the stand-in problem completely. Pinned as backlog item 12; not tried.

## History

- 30 Nov 2026: focolate's unit animations 1.2.7 (no shared-code hooks), shipped in 0.9.10.
- 3 Dec: kit 1.2.8 added `ZzcShotVisuals` (`VfxHandler.Play` / `PlayWithLocalPoint`, setting `_parentLocalOffset` on pooled effects, which the game never clears), `SamFieldVisual` (`SpawnMissile` prefix on a 0x60-byte struct taken by value) and `FA099bAnimationFix.dll`. His notes say the merged kit was not run in game; we shipped it in dev builds untested.
- 5 Dec: Lateralus found the broken effects; removing `FAUnitAnimationPivots.dll` fixed them. `a6808242` removed the two hooks (dev.29).
- 6 Dec: `MuzzleOffsets.cs` on `codex/batch/lateralus/muzzle-offsets` (`785f86b1`), test build `0.9.11-dev.29-muzzle1`. Not in `codex/development`.

## Document change log

- 2026-12-06 13:2x PST (America/Los_Angeles) — New page, at Lateralus's request ("make a note to explain all this to anyone working on VFX from now on").

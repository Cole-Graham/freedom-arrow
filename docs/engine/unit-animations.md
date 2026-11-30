# Unit animations (focolate's add-on)

**Short answer:** China units (221 `PLA ...` models.json entries) get moving turrets, guns, recoil, doors, rotors and launcher racks from focolate's
"FA unit animation pivots" v1.2.7. A dev or test **model build** adds it to Models & music; a release or RC model build removes it again.
Nothing in the game data changes: the add-on only moves parts of our replacement models to follow what the native unit already does.

## How it works
- **Rigged copies.** FAModels models are one mesh per native bone. focolate's `animation.rigs` holds, for each model file, a recipe that
  splits its triangles onto more bones (turret, gun, hatch, rotor, rack). The build writes the result as a new file,
  `<model>_faa_<family>.fam`, plus a copy of its `.mat.json`. The geometry, UVs and materials stay bit-identical; only the bone of each triangle changes.
  The original file stays in the package: it is the source for the next build.
- **models.json.** The unit's entry (and its variants) names the `_faa_` copies, and `align` is false where the rig needs it.
  `UserData/FAModels/unit-animations.json` keeps each unit's `align` value from before, so the add-on can be undone exactly.
- **Driver.** `Mods/FAUnitAnimationPivots.dll` (MelonLoader, visual only) hooks FAModels (`Find`, `Apply`, `Kept`) and two game methods
  (`UnitBuilder.InitAnimations`, `UnitBuilder.IntegrateBaseTurret`; both called directly in 1.2.2.1, not inlined). Every frame it copies
  the native turret, gun, door and rotor transforms onto the new bones. It acts only on models whose file name contains `_faa_`.
  No threads, no network, no file writes; it reads `models.json` once (Sprut repair).
- **Matchmaking.** `ThirdPartyGuard` puts the DLL on ArrowQueue's cosmetic list, so it does not change the build code.

## In the build (`tools/pla-specs/package.py` -> `tools/unit-animations/anim_hook.py`)
1. Every model build first undoes the add-on of the base Assets: `_faa_` names back to the originals, old copies, the DLL and the side file out.
2. A dev/test build (version with `-`, not an RC) applies it again for every rigged `PLA ...` unit whose files are byte-identical
   (sha256) to the files focolate rigged. A unit whose model changed since then keeps its plain model and is listed as `skipped` in the build log.
3. A release/RC build stops after step 1, and the hook refuses a package that still has a copy or the DLL.
4. Gameplay-only builds keep the paired Models & music, so the add-on arrives with the next model build.

## Upkeep
- When a China model changes, its rig no longer matches and that unit goes back to unanimated (build log). focolate rebuilds the rig
  with his tools (`author.py`, `pack_rigs.py`) from the new model; replace `tools/unit-animations/animation.rigs`.
- To add the other 45 rigged FA units (Blue Dragons, new US/RU units), add their name prefix to `SCOPE` in `anim_hook.py`.
- Not rigged yet: PLA Shaanxi HMV3, HMV3 Cargo, Catalogue ZBD-05, SX2190, ZBL-191 HJ-10, PHZ-11.

## Verified (30 Nov 2026, against Assets 0.2.124)
- All 1,008 rig source files byte-identical in 0.2.124; 221 PLA units applied, 0 skipped, 828 copies, 562 materials.
- Output byte-identical to focolate's own `build_overlay.py` (all 828 copies, 562 materials, 227 PLA entries, the DLL).
- A second dev pass gives the same result; a release pass gives back the 0.2.124 models.json exactly.
- Not yet seen in game; FPS with the add-on (China 5v5 Skirmish) not measured.

# Unit animations (focolate's add-on)

> **Muzzle flashes and effects:** read [muzzle-vfx.md](muzzle-vfx.md) first. Never hook shared effect or missile code for one unit (5 Dec 2026 bug).

**Short answer:** all 266 rigged FA units (221 China, 45 others such as Blue Dragons and the new US/RU units) get moving turrets, guns, recoil, doors, rotors and launcher racks from focolate's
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
1. Every model build first undoes the add-on of the base Assets: `_faa_` names back to the originals, moved originals back from the store,
   old copies, the DLL and the side file out.
2. A dev/test build (version with `-`, not an RC) applies it again for every rigged unit (`SCOPE` in `anim_hook.py`) whose files are byte-identical
   (sha256) to the files focolate rigged. A unit whose model changed since then keeps its plain model and is listed as `skipped` in the build log.
3. A release/RC build stops after step 1, and the hook refuses a package that still has a copy or the DLL.
4. Gameplay-only builds keep the paired Models & music, so the add-on arrives with the next model build.

## Upkeep
- When a China model changes, its rig no longer matches and that unit goes back to unanimated (build log). focolate rebuilds the rig
  with his tools (`author.py`, `pack_rigs.py`) from the new model; replace `tools/unit-animations/animation.rigs`.
- The store is deck-only. If it is lost, a release build stops (it cannot put the originals back); rebuild it from any Assets
  package made before the add-on (0.2.124 or older) by extracting the rig source files under their sha256.
- `SCOPE = ('PLA ',)` limits it to China again.
- `FAUnitAnimationPivots.dll` is our build of `src-1.2.8` (one FA change, below), not focolate's binary 2e18c272. Rebuild after a source change:
  `dotnet build src-1.2.8/FAUnitAnimationPivots.csproj -c Release -p:GameRoot=<game dir>` and copy the DLL over. Apart from that change,
  it differs from his binary only by compiler version.
- Rotors in the Armory (Osama 3 Dec: "Take off the helicopters spinning in armory"): `RotorMotion.Tick` turned every visual rotor
  (`visual-main` 335 deg/s, `visual-tail` 755 deg/s) at all times, Arsenal and Armory too. `InBattle` now turns one only when the model has
  a battle entity (`UnitBattleInfoSetComponent`, the same lookup the Z-11WB cabin gun uses), checked once a second; otherwise the blades stay
  at rest. Rotors that follow a native transform are unchanged. Not yet checked in game.
- Not rigged yet: PLA Shaanxi HMV3, HMV3 Cargo, Catalogue ZBD-05, SX2190, ZBL-191 HJ-10, PHZ-11.

## Verified (30 Nov 2026, against Assets 0.2.124)
- All 1,008 rig source files byte-identical in 0.2.124; 266 units applied, 0 skipped, 1,008 copies, 904 originals moved out.
- Copies byte-identical to focolate's own `build_overlay.py` (all 1,008).
- A second dev pass over the first gives the same file set and models.json (originals read from the store); a release pass
  gives back the 0.2.124 file set, models.json and every .fam byte for byte.
- Not yet seen in game; FPS with the add-on (China 5v5 Skirmish) not measured.

## Fix kit 1.2.8 (focolate, 2 Dec 2026; in the build from 3 Dec)
**Short answer:** focolate's fix pack (thread 1577711274374996149, `FA--.zip` sha256 `542613c4…`) now runs inside every model build,
right after the 1.2.7 rigs. It adds revised bindings, follow-up meshes, 748 wheel splits, 14 barrel repairs, the 1.2.8 pivots DLL
and a second DLL, `Mods/FA099bAnimationFix.dll` (wheel roll, muzzle-flash and tracer placement; visual only, on the cosmetic list).
Osama's 2 Dec review still applies. His data-table changes are **not** in the build: they wait for Osama or Lateralus (below).

---
- **Code:** `anim_hook._kit()` calls focolate's own `build_publisher.export` and `build_combined.wheel_overlay`, unchanged, on a
  temporary tree of the models the rigs step just made. Every input is checked against his sha256 list. Held units are left out of
  his tables (slot audit, bindings, follow-ups, wheel index) before it runs, and a unit whose model no longer matches his checksums is
  left out on the next try (build log `kit_1_2_8.excluded_for_changes`); the rest applies. (0.9.11-dev.1 skipped the whole kit because
  the Preview PzH 2000 mesh had changed; fixed 3 Dec.)
- **Held units** keep their 1.2.7 entry and files: `REJECT` (11), `PREVIEW` (now with UK Challenger 2, Warrior, Warrior 2, Ajax,
  Bulldog), `TURN_ONLY` (3) and planes; 94 entries on 0.9.10 data. The kit's own release would re-animate all of them: its QA table
  calls the rejected units "original whole model selected" and puts back the exact files Osama rejected.
- **Wheel splits over original names:** the kit writes 20 wheel meshes under the original file names (Catalogue ZBD-05, PHZ-11 and three UK
  units). The hook renames them `<model>_faa_whl.fam` (with a copy of the material), so the originals in the pack stay as they were and
  the next build's checksum test still passes. A held unit that shares the file (ZBD-86G shares `m_zbd86`) keeps the plain original.
- **Names:** the undo pattern is now `_faa_[0-9a-z_]+` (`_faa_<family>`, `_faa_<family>_rev`, `_faa_field_rev`, `_faa_whl`).
- **Not used from the kit:** its new `animation.rigs` (the binding recipes are made against our 1.2.7 copies, so the 1.2.7 rigs stay),
  `merge_ztz80` / `merge_launchers` (data tables), and its manifest update (package.py makes its own).
- **Driver sources:** `tools/unit-animations/src-1.2.8/` (C#, focolate's notes `整合交付.md`, `开发者说明.md`).

### Verified (3 Dec 2026, deck, against Assets 0.2.137 = live 0.9.10)
- Kit applied: 23 entries changed, 1,101 files, 748 wheel meshes, 20 wheel originals renamed, 94 held.
- Every file of every non-held unit (1,284) is byte-identical to focolate's own `build_combined.py` output on the same input.
- Held units: entries and all their files identical to 0.9.10.
- A second build over the first gives the same models.json and the same bytes for every referenced file.
- Both DLLs resolve every game reference on BA 27034064 and 27085931 (pivots 181/181, fix 67/67). The DLLs were not rebuilt from source.
- Not yet seen in game.

### Verified (3 Dec 2026, on the 0.9.11-dev.1 package)
- Kit applied, 0 units excluded for changes: 23 entries, 829 files, 588 wheel meshes (Preview wheels no longer go through the kit).
- 0.2.137 parity re-checked: all 1,284 non-held files still byte-identical to focolate's own builder.

### Waiting for Osama or Lateralus: focolate's data-table changes (gameplay)
These are in his kit (`merge_ztz80.py`, `merge_launchers.py`) and change the build code, so they are not applied:
- Turret traverse: PLZ-70 360° → ±22.5° (player request in his QA table); PLZ-83 ±15° → 360°; PTL-02 ±10° → 360°;
  Catalogue Type 59D (unit 1061 only, new turret 2091061) ±10° → 360°.
- Vertical launch: HQ-9A, HQ-9B, HQ-11, HQ-16 weapons `IsVerticalLauncher` true, elevation −10°…90°; HQ-9 launcher turrets fixed
  (no traverse) on the S-300PM model. Without this, his driver shows the tubes upright while the missile still leaves at the old angle.
- PHL-03: own copies of the Smerch turret rows (3901300–3901303, weapons 3901304–3901307); the Smerch itself is unchanged.
- ZBD-86 Recon: HJ-73 on its own mount (turret 2018885); "no ATGM" uses the empty pylon 160. (ZBD-86G / Recon animations are held anyway.)
- None of the new IDs clash with 0.9.10-dev data or the reserved ROC, Light Brigade, UK or SCORPION blocks.

## Document change log

- 2026-12-06 13:2x PST (America/Los_Angeles) — Added the pointer to muzzle-vfx.md.

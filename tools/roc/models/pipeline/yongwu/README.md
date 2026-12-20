# Yongwu Project model (Tim Gery, #roc, 11 Dec 2026)

ROC M60A3 TTS hull + Cheetah 105 turret, XT112 gun and RWS M2, shown when the M60A3 TTS loadout has the "Yongwu" option
(`ROC M60A3 Yongwu`, tools/roc/yongwu_1211.py) through the `variants` entry in roc-models.json.

Recipe (run from work/yongwu-1211/model, Blender 5.2.3):
1. v8 geometry: `yongwu_kitbash.py` (SHIFT=0.4) -> `move.py` (SX=-0.40) -> `patch2.py` -> `scale2.py` (turret 110 %, gun and RWS original size).
2. `camo.py` (v8 -> v14): turret, roof sight and gun repainted in the M60A3 hull's three paint colours (3D noise blobs, 1.1 m). RWS unchanged.
3. `export.py`: GLB in the M60A3 GLB frame, padded so famconv centres it on the M60A3 centre; LENGTH printed (10.300 = scale 1).
4. `roc-20261125/tools/finish_one.sh yongwu 10.300 91000 53000`.
5. `merge_fams.py`: each level = staged M60A3 hull submeshes (shared sheets tex3/tex10) + Yongwu turret submeshes -> roc-20261125/yongwu.
6. stage_roc.py copies roc-20261125/yongwu and adds the variant; battle-only turret sheets trimmed to 4.0 MB.

Measured 11 Dec: hull vertices within 1 mm (median) of the M60A3 .fam; 88,983 / 50,454 / 33,445 / 26,477 triangles.
Not yet seen in game.

## Yongwu v2 model (Tim Gery 11 Dec 07:4x)

Option `ROC M60A3 Yongwu v2` -> roc-20261125/yongwu2: preview v2 (`yw_v2.blend`: turret 0.4 m forward, sight still in the turret front),
`scale3.py` (turret 110 %, gun and RWS original size), `camo.py`, `export.py`, `finish_one.sh yongwu2 10.300 91000 53000`,
`SLUG=yongwu2 OWN=11,12 TWIN= merge_fams.py`. 88,879 / 50,322 / 33,444 / 26,443 triangles. Not yet seen in game.

## Turret 95 % and 0.2 m rearward, both versions (Tim Gery 11 Dec 09:3x)

"For both Warrior variants, the turret is shifted 0.2 meters rearward, and its size is reduced by 5% (excluding the remote weapon station
and gun barrel)." Warrior = Yongwu (勇武). `scale5.py` on the finished blends (`yw_v14.blend` -> `yw_v15.blend`, `ywv2_v1.blend` -> `ywv2_v2.blend`):
turret (and the Yongwu roof sight) x0.95 about the same turret ring point as the 110 % step, so the turret is now 104.5 % of the Cheetah 105's;
the barrel moves with its mantlet exit point and the RWS with its base (both original size); then all of them +0.2 m in Y (rearward, front is -Y).
The turret is now 0.2 m forward of the M60A3 ring instead of 0.4 m. Export LENGTH is 9.723 (the gun no longer reaches as far forward), so
`finish_one.sh yongwu 9.723 91000 53000` and `finish_one.sh yongwu2 9.723 91000 53000`, then `merge_fams.py` as before.

Then Tim Gery 11 Dec 09:4x: "For both configurations of the "Yongwu," the turret is shifted forward by 0.1 meters." `TS=1 DY=-0.1 scale5.py`
(`yw_v15` -> `yw_v16`, `ywv2_v2` -> `ywv2_v3`): turret, sight, barrel and RWS 0.1 m forward. Net result against the 07:5x models: turret 95 %
and 0.1 m rearward (0.3 m forward of the M60A3 ring). LENGTH 9.923: `finish_one.sh yongwu 9.923 91000 53000`, `finish_one.sh yongwu2 9.923 91000 53000`.
Yongwu 88,767 / 50,130 / 33,204 / 26,324 triangles; Yongwu v2 88,666 / 49,990 / 33,158 / 26,265. Hull within 1 mm of the M60A3 box.
Three-view sheets: `threeview.py` (tv16_yw, tv16_ywv2), 9.68 m long with the gun, 3.65 m wide, 4.01 m high. Not yet seen in game.

Then Tim Gery 11 Dec 09:5x: "Revert to the previous version and provide me with the three-view drawing." The 0.1 m forward step is undone:
the models are `yw_v15` / `ywv2_v2` again (turret 95 %, 0.2 m rearward), LENGTH 9.723 (`finish_one.sh yongwu 9.723 91000 53000`,
`finish_one.sh yongwu2 9.723 91000 53000`, merge_fams.py, stage_roc.py). Three-views tv15_yw / tv15_ywv2: 9.58 x 3.65 x 4.01 m.

## Turret finish, both versions (Tim Gery 20 Dec 2026 04:4x-05:3x) - STAGED 20 Dec 12:10 PST, not built

"The turret on the Yongwu modification and the turret on the M60A3 MLU do not match the hull in terms of rendering ... For the style, please refer
to the turret on the Cheetah 105"; then, on the Yongwu's front filler block: "I want to apply the same rendering to this piece of armor as well",
"I hope to reduce this discrepancy", and "Alright, set it up like that" on the last preview. M60A3 MLU = option `ROC M60A3 Yongwu v2` (card name
since d5e595c7).

Cause (read from the staged files, previewed in Blender, not seen in game): `camo.py` repainted the seller's flat Mosaic sheets, so the turret
never got the Cheetah's finished look. The turret sheet (yongwu tex8, yongwu2 tex10) had no normal map and no mask; the gun sheets had flat masks;
the battle gun sheet (lo tex2) had an empty mask (occlusion 0), which shades the gun tube black. `patch2.py` gave the filler block and the roof
sight housing one texture point each.

Recipe (work/yongwu-turret-1220, rigging-prep venv, Blender 5.2.3 for labels.py):
1. `labels.py` on `yw_v8.blend` / `ywv2_s.blend` = camo.py steps 1-3: the approved camo texels and colours per sheet.
2. `OLD=.../roc-20261125/{slug}/ PRE=src_ compose.py`: each turret sheet = the Cheetah's finished staged sheet, camo colour x the Cheetah
   sheet's light and dark; normal and mask = the Cheetah's. Battle sheets = the same at their sizes; no file added to a battle model.
3. `OLD=... PRE=src_ block_island.py`: an island for the block top on the Yongwu turret sheet (plate texels, bevelled edge as on the Cheetah).
4. `block_uv.py STAGE fam_yongwu`: block top -> island, block walls and sight housing -> clean plate areas, block-top normals = the plate beside it.
5. `mkstage.py`: final/src/<slug> (for roc-20261125/<slug>) and final/stage (battle sheets with the mip levels stage_roc.py drops).
6. `fit_turret.py` (after a copy of final/ to final-full/): the Arsenal turret set at colour 1152, normal 768, mask 640.
7. `apply.sh` copies both with a backup. It overwrites 62 staged and 62 source files and adds 4 (`turret-finish-files.txt`). Then a Models &
   music build. `preview_prep.py` decodes a model's sheets for the preview renders.

Approval and checks (Lateralus 20 Dec 12:04 PST #roc: "Approved as long as its within normal texture budgets and performance checks"):
- Battle textures: no file added, every file the same size. Each turret's own battle sheets are 3.958 MiB against the 4.0 MiB (+2 %) budget
  in stage_roc.py (calculated with its rule on the new files).
- Meshes (read from the .fam files): the same triangles and pieces before and after in all 4 Yongwu levels (89,013 / 50,487 / 33,411 / 26,575
  triangles, 14 pieces; M60A3 MLU .fam files are not changed: 13 pieces). perf_gate.py does not check .fam models.
- Arsenal textures: the finish adds a normal map and a mask to the Arsenal turret sheet. At 1536 px each that is +6.3 MB per Arsenal model, on
  models that already are above the 1.5x-vanilla Arsenal rule (all sheets a model draws, colour + normal: Yongwu 61.1 Mpx, M60A3 MLU 69.5 Mpx,
  rule 9.4 Mpx; this is the state since the 2 Dec ROC quality pass, the M60A3 hull sheets included). So `fit_turret.py` sizes the set to add
  nothing: 3,101,508 bytes against the old 3,145,708-byte colour sheet (-44,200 bytes per model). Preview against the 1536 set: mean
  difference 0.38 / 0.45 of 255 (post5.jpg). The 1536 set is kept in work/yongwu-turret-1220/final-full/ and needs a yes for its weight.
- Applied 20 Dec 12:10 PST with the model-stage lock held: backup work/yongwu-turret-1220/backup-20261220-121022/ (62 stage + 62 source
  files), 66 + 66 files compared equal after the copy. Not built, not seen in game.
- Open, not part of this change: the Arsenal texture weight of the ROC quality-pass models against the 1.5x rule (Lateralus or Osama).

## Document change log

- 2026-12-11 07:3x PST (America/Los_Angeles): first version.
- 2026-12-11 07:5x PST (America/Los_Angeles): added the Yongwu v2 model.
- 2026-12-11 09:5x PST (America/Los_Angeles): turret 95 % and 0.2 m rearward on both versions.
- 2026-12-11 09:5x PST (America/Los_Angeles): turret 0.1 m forward on both versions (net 0.1 m rearward); three-view sheets.
- 2026-12-11 09:5x PST (America/Los_Angeles): reverted the 0.1 m forward step (Tim Gery); models are turret 95 %, 0.2 m rearward.
- 2026-12-20 05:4x PST (America/Los_Angeles): turret finish recipe for both versions (prepared, not staged).
- 2026-12-20 12:1x PST (America/Los_Angeles): turret finish staged after Lateralus's approval; Arsenal turret set fitted to add no weight (fit_turret.py).

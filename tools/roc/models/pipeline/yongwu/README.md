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

## Document change log

- 2026-12-11 08:0x PST (America/Los_Angeles): first version.

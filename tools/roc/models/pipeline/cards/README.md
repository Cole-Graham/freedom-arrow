# ROC vehicle/aircraft card art (Shawn, 28 Nov 2026)

Run from `work/roc-20261125/cards/veh` (models in `../../veh/models`, PNG textures; drivers use the infantry atlas).

- `plate.py` builds the hangar background from a vanilla card (`ref/Texture2D_MTV.png`) by removing the vehicle with its `_BASIC` mask (`align.py` finds the mask offset).
- `render2.py` (Blender 5.2) renders a `.fam` at its in-game `SCALE`/`YAW`, with glass and cut-outs as FAModels draws them (`.mat.json`). `FIXED=1` = one camera for all ground units (true relative size, calibrated on the M41D 8.12 m -> 374 px like the vanilla M1A2 SEP v3 9.77 m -> ~450 px); `WIDE` = bigger frame, same px/m.
- `comp2.py` composites card + softened catcher shadow; `FIT=W,CX,BY` frames aircraft like their vanilla parent card.
- `batch.sh` = ground units, `air.sh` = aircraft. Long trucks (HF-IIE, TK-III) use WIDE=2.0 and the vanilla HEMTT scale (~36 px/m, K 0.295).
- Output `out/<slug>.png` -> `mod/source/runtime-qa/icons/FA_ROC_VEH_<SLUG>-Portrait.png` (816x548 opaque, like vanilla), listed in CardIcons.cs; `roc.py` VEH_PORTRAITS sets PortraitFileName.

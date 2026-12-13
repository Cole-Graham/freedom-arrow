# ROC ground vehicle scale fixes (13 Dec 2026)

**Summary.** random23333 (Tim, #roc) asked for the ROCA JAB & ROCN LCC ground vehicles to match real-world length and width within 3%, and for Armory and battle models to match. 54 `.fam` files (Armory, battle and LODs of 10 units plus the CM-11 ERA and the four v2 Arsenal models) are fixed. ROC models are not stored in git: the fixed files stay in `work/roc-scale-1213/fixed/UserData/FAModels/` with their sha256 in `manifest.json`, and `apply_fixed.py --apply` puts them into the ROC model sources after approval (originals backed up). The audit, method, sources and both rounds are in `REPORT.md`; before/after sheets in `previews/`.

---

- `before-after.json`: overall bounding box before and after per card and model; `fix-log.json`: scale per axis; `roc-models.patch.json`: Thunderbolt-2000 dust point (applied in `tools/roc/models/pipeline/stage_roc.py`).
- `scripts/`: measuring (`famread.py`, `measure.py`, `dims.py`, `roc_dims.py`, `vanilla_bounds.py`, `air_dims.py`, `rotor.py`), fixing (`fix_round1.py`, `fix.py`) and the comparison sheets (`compare.py`, `sheet.py`).
- Weapon, muzzle and launch points are not part of the ROC model data: FAModels and the native builder keep the stand-in vanilla prefab's points (`BuildRocNative.cs` only moves `dust_point`). So the rescale does not move them, and there is nothing to update in data. Moving them with the model would need a builder change (see the PR).

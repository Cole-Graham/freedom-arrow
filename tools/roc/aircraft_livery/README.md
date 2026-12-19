# ROC aircraft liveries on vanilla models (13 Dec 2026)

**Summary.** random23333 (Tim, #roc) asked for the ROC F-16A, F-16V, AH-1W, UH-60M, CH-47SD, OH-58D and AH-64E to use vanilla Broken Arrow models with ROC liveries. Each livery is a new 2048 colour atlas made from the vanilla atlas (`mod/source/UserData/FreedomArrow/FA_ROC_*_ALBEDO.png`), applied only to the ROC unit by MirrorSkin (`mirror-skins.json`, `"all": true`), the same route as the ROC M1A2T camo. Vanilla textures are not changed. The full review history (13 rounds) is in `REPORT.md`; previews are in `previews/`.

---

- `paint.py SPEC` writes one livery: recolour by the vanilla brightness ratio, erase vanilla markings in 3D boxes, project markings per side with a depth test, and report decal texels that other surfaces share (mirrored UVs). Spec options: `zy`/`xz` position, `rot` + `h_is_glyph`, `font` (file#face), `vref` (shared vertical box so separate characters share one baseline), `symmetric` (for texels both sides share), `xr`/`yr` (ignore parts outside a band, also for occlusion), `flatten`, `zones`.
- `extract.py` reads the vanilla prefabs (meshes, UVs, materials, textures) block by block from `units_assets_all_*.bundle` (about 300 MB RAM). `BUNDLE=… OUT=…` reads another bundle; `live-check.json` is the 13 Dec comparison with the live game bundle (identical textures and meshes for all 7).
- `brender.py` / `sheet.sh` make the Blender preview renders; `grid.py`, `mirror_grid.py`, `mirror_profile.py`, `where_shown.py`, `overlap_check.py` are the placement and UV-sharing checks.
- Run from `work/roc-air-livery-1213` (the specs use paths relative to it). Fonts: AR PL UKai TW (nixpkgs `arphic-ukai`, Arphic Public License) and Rajdhani Bold (OFL), copied to `work/roc-air-livery-1213/fonts/`; not in git.

# ROC Infantry face variants (12 December 2026)

**APPLIED 12 Dec 14:24 (Shawn1989: "A"): the faces are on 8 ROC bodies; ASSC A and Marine SF are unchanged (Shawn 14:05). See "All bodies" below. The ROC Infantry-only card table further down is superseded.**

**Shawn1989's 6 male heads (ROC Faces.blend, Head 1-6) are on the ROC Infantry body as 6 extra bodies, `roc_infantry_f1` to `roc_infantry_f6`. The 12 cards that used the ROC Infantry body now mix the current head and the 6 new ones.**

Shawn1989, #roc, 12 Dec 2026: "Can you add more variations of faces for ROC infantry models? Please use the male faces in the blender ... to replace some of the current infantry model's face and randomly arrange these faces to different models".

## What changed

- **Bodies:** each face body is the shipped `roc_infantry_{0,1,2}.fas` with only the head replaced. Body, vest, helmet, chin strap and arms are unchanged and share the body atlas. The head is a second material with its own texture, `roc_faceN.png` (512 px; battle copy `roc_faceN_b.png`, 256 px). Size per face: about 3.5 MB of `.fas` and 0.4 MB of `.fat`.
- **Triangles:** the new head has the old head's triangle count at each detail level (2,204 / 448 / 187), so each body stays at 28,000 / 7,000 / 3,000.
- **Cards** (`assign_faces.py`, seed 1212, head 0 = current): a squad shows its main head on soldiers 0, 2, 4... and its alt head on soldiers 1, 3, 5...; a vehicle crew uses the main head only. FAModels has only these two slots per card, so one squad shows at most 2 faces.

| Card | Main | Alt |
|---|---|---|
| DMS Team 5034 | current | face 4 |
| Mech. Riflemen 5040 | face 6 | face 3 |
| TOW-2A Team 5058 | face 1 | current |
| FGM-148 Team 5060 | face 3 | face 5 |
| Spike Team 5063 | face 1 | face 4 |
| Kestrel ATGM Team 5067 | face 3 | face 2 |
| Crews 5025 / 5049 / 5050 / 5051 / 5054 / 5055 | face 5 / face 1 / face 4 / face 6 / current / face 2 | - |

## Method

1. `blender -b "ROC Faces.blend" -P export_heads.py -- heads 2204 448 187` - bake each head, triangulate, decimate to the old head's count per level.
2. `python build_faces.py ROC_INF/lod heads "Face Gen" out` - find the old head (Head-rigid triangles in the old head's atlas tile; the tile is measured from the rig's `SM_twhead` vertices), remove it, add the new head rigid on `Head`.
   - Fit: scale from the width and depth of the top 12 cm of the skull, centred like the old head, nose tip on the old nose tip.
   - The new jaws are fuller, so the head is then scaled down in 1 % steps (floor 85 %) until at most 2 % of the chin-strap vertices are more than 2 mm inside the face. Faces 2 and 5 stop at the 85 % floor.
   - Head N uses the Face Gen image its material uses in the .blend: 1 = 30_0, 2 = 20_0, 3 = 60_0, 4 = 40_0, 5 = 50_0, 6 = 70_0. `10_0.jpg` is in the folder but no head uses it.
3. Copy the `.fas` to `inf/lod`, convert the face PNGs with `fat-all/conv.py` to `inf/fat`, run `assign_faces.py infantry-bodies-roc.json`.
4. `stage_roc.py` stages every texture a staged body names (new 12 Dec), so a restage keeps the face textures.

`render_head.py IN.fas OUT.png ANGLE DIST` renders a head close-up (Cycles).

## Neck and hair (12 December 2026, later)

Shawn1989, 13:14: "Make sure the neck is not exposed. And add some short hairs paint on the back of head".

- **Neck:** the fitted heads are smaller than the old head, so their necks ended about 7 cm higher and left a gap into the collar. `build_faces.py` now stretches everything below the chin down to 1 cm under the old neck bottom and widens it towards the old neck's bottom ring (about 1.8-2x at the bottom).
- **Hair:** `hair.py heads_full "Face Gen" hair` paints a dark buzz cut over each face texture before `build_faces.py` uses it. The hairline runs from the forehead down to the nape at 34 % of the head's height; the ears stay bare. `heads_full` = `export_heads.py` with no decimation (`99999 99999 99999`).

## All bodies (12 December 2026, 13:38-14:24)

Shawn1989: 13:38 "add them to all the ROC infantry models including marines and reservists. But the same rules apply"; 14:05 "Do not change anything on ASSC A and Marine SF for now"; 14:24 "A" (apply to the other 8 bodies).

- **Bodies with faces:** ROC Infantry, T112 / SF Scout (infjp), Reservist, Reservist with glasses, Marine, SF Snipers ghillie (sf4), SF Section (sf2), ASSC B. 48 face bodies, `roc_KEY_fN_{0,1,2}.fas`. ASSC A and Marine SF keep their current heads.
- **Builder:** `build_faces2.py KEY` (replaces `build_faces.py`). Each LOD's atlas is packed on its own, so the old head's tile is found per LOD from `atlas_KEY/roc_KEY_L.fas`. Fit to the body's own head; skin kept 3 mm behind its own gear (helmet, strap, glasses, goggles, cap, hair); neck stretched into the collar, pushed out to the old neck and capped 3 mm inside the innermost collar, vest or gear (the ASSC A preview showed the neck through its collar). Head triangle budget = old head + the body's spare under 28k / 7k / 3k.
- **Run:** `pass1.sh KEYS` (head counts) -> `pass2.sh KEYS` (heads + bodies) -> `render_all.sh ANGLE` (previews). Copy the face bodies to `inf/lod`, face PNGs to `inf/lod` and `.fat` to `inf/fat`, then `assign_faces2.py infantry-bodies-roc.json`.
- **Cards** (`assign_faces2.py`, seed 1212; 0 = current head; every head is used 6-7 times): squads get two different heads (main on soldiers 0, 2, 4..., alt on 1, 3, 5...); Reservist and ASSC cards put the second head on their glasses / goggles body; crews take one. SF Snipers' new alt copies are cut-out like their main body (`altCutout`).

## Not checked (all bodies)

- Not yet seen in a game; needs a Models & music build.

## Not checked

- Not yet seen in a game. Needs a Models & music build.
- The face textures are Shawn's plus the painted hair (no AO or tone match to the body). Faces 1, 3 and 6 are paler than the current head.

## Strap and chin cup over the skin (12 December 2026, later)

Shawn1989, #roc 19:59 UTC: "Fix issues like this" (T112 face 2: a dark jagged patch on the cheek).

- **Cause:** the T112 chin strap showed through the face. `build_faces2.py` kept every head *vertex* 3 mm behind the gear, but the lower-detail heads (T112: 1,655 triangles) have large triangles whose flat faces still cut through the strap between their vertices. It was not the hair paint.
- **Fix:** `strapfix.py out2 out3 KEYS` runs on each finished LOD body. It samples the head gear surface (triangles rigid on Head in the body material), casts a ray from the head centre through each sample and finds where the head surface covers the gear. Above the brow (nose tip + 3.5 cm, under the helmet) the skin moves in; below it the strap, chin cup and glasses move out, so the face keeps its shape. Pushes are blended smoothly (no creases) and repeated until no sample is covered.
- **Result (144 files):** covered gear samples 19,476 -> 4 (4 left on ROC Infantry face 1 LOD0). Previews: before/after sheets for all 8 bodies, Cycles renders only, not seen in game.

## One scale per head (12 December 2026, later)

Shawn1989, #roc 03:46 UTC 13 Dec: face 5 "quite small" against the helmet, others "a bit large"; fit them "by following the same scale as vanilla infantry model". Approved at 04:4x UTC ("OK").

- **Cause:** the per-axis fit matched each head's nose-to-chin length to the old head's. Shawn's 6 heads are almost the same size (crown to chin 2.30-2.35, width 1.91-1.98), only the lower face differs, so face 5 was squashed about 14% in height and face 6 stretched about 4%.
- **Fix:** `build_faces2.py` now uses one uniform scale per head, sqrt(width ratio x depth ratio) at nose height against the body's own current head. Chin and nose tip placement, neck and hair are unchanged; `strapfix.py` was run again on all 144 files.
- **Result:** faces on one body differ in scale by about 3% at most (ROC Infantry 0.0925-0.0949). Triangle budget 28k/7k/3k kept. The 144 face bodies are staged in `build-inputs/roc-stage` and `roc-20261125/inf/lod` (previous files in `roc-faces-1212/stage-backup/pre-size-1212`). Not in 0.9.14-dev.1 (build 513, built before this); needs the next Models & music build. Not seen in a game.

## Document change log

- 2026-12-12 05:5x PST (America/Los_Angeles) - Created: 6 face bodies, card arrangement, method and limits.
- 2026-12-12 06:2x PST (America/Los_Angeles) - Neck stretched into the collar; short hair painted on the back of the head (Shawn1989).
- 2026-12-12 06:3x PST (America/Los_Angeles) - Held for Shawn's preview approval: rules reverted, faces out of the stage.
- 2026-12-12 06:4x PST (America/Los_Angeles) - Applied to 8 bodies (not ASSC A / Marine SF) at Shawn's "A"; build_faces2.py, assign_faces2.py.
- 2026-12-12 12:0x PST (America/Los_Angeles) - Strap and chin cup kept over the skin (strapfix.py), 144 bodies restaged.
- 2026-12-12 20:5x PST (America/Los_Angeles) - One uniform scale per head (Shawn1989 approved); 144 bodies restaged; section order fixed so this log is last.

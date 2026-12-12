# ROC Infantry face variants (12 December 2026)

**HELD (Shawn1989 12 Dec 13:21: "Show me previews before building into the mod"): the card rules are back to the current head and the face files are out of the ROC stage until Shawn approves. To apply: `assign_faces.py infantry-bodies-roc.json`, copy the face `.fas`/`.fat` into the stage.**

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

## Not checked

- Not yet seen in a game. Needs a Models & music build.
- The face textures are Shawn's plus the painted hair (no AO or tone match to the body). Faces 1, 3 and 6 are paler than the current head.

## Document change log

- 2026-12-12 05:5x PST (America/Los_Angeles) - Created: 6 face bodies, card arrangement, method and limits.
- 2026-12-12 06:2x PST (America/Los_Angeles) - Neck stretched into the collar; short hair painted on the back of the head (Shawn1989).
- 2026-12-12 06:3x PST (America/Los_Angeles) - Held for Shawn's preview approval: rules reverted, faces out of the stage.

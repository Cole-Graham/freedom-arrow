# Unit cards in focolate's style

Makes the coloured unit card of a vehicle or aircraft from our own model: focolate's recipe (his hangar without the vehicle, our model from the same angle, both put
together), without an image generator, so the picture shows exactly the model in the game. First used 27 December 2026 for 21 China units (Osama). Work in a scratch folder.

1. `unpack.py FAM OUTDIR`: model and textures (BC1/3/5/7, also crunched) to PNG. Needs `texture2ddecoder`, `numpy`, `pillow`.
2. `batch.py high [slug...]`: Blender 5.2 renders with and without the floor shadow (`render.py`; `units.json` = slug: unit id, model, yaw; `env.json` = camera and light).
   The camera is 22 m away with a 64 mm lens for an 8.5 m vehicle and moves back with the length, so every card has the same perspective.
3. `comp.py` puts the render on `plates/foc_ground.png` or `foc_air.png` (made by `plates.py` from two of focolate's cards); `comp.json` = size, place and brightness per unit.
4. Save as `mod/source/runtime-qa/icons/FA_FOC_<unit id>-Portrait.jpg` (816x548) and the cut-out as `.mask.png`. CardIcons.cs loads every picture with that prefix. The cut-out makes the unit panel at the
   bottom of the battle screen (grey cut-out, colour on mouse-over); vehicles, aircraft and squads all need it, and the build stops without it (`card_cutouts.py`).
5. Add the unit id in `tools/pla-specs/osama_cards_1227.py`.

Europe, 28 December 2026 (64 pictures): `europe_1228.py` does steps 3 to 5 for all renders at once: size after the vehicle's length, brightness after `comp_eu.json` (set so that the
vehicle is as bright as on focolate's cards), contact sheet, and with `--put` the pictures and `osama_cards_europe_1228.json`. It reads `ids_europe.json` (slug: units that share the picture).
`batch.py high` renders the floor shadow with 8 samples (it is blurred anyway) and skips pictures that exist.

The Shaanxi SX2121, SX2306 and SX2306 Cargo have no Chinese model yet (the game shows the LMTV and the HEMTT), so they keep those pictures.

## Squad cards in the game's art style (29 December 2026)

Osama picks a photo; the card is a new painting after it, not the photo with a filter (29 Dec 03:14: "you need to be stylizing these to the game's art style", "look at how the red is done").
Table: `tools/pla-specs/osama_cards_squads_1229.py`; pictures `icons/FA_EU_INF_<name>-Portrait.png` (816x548, soft fade) and `.mask.png`.
No European squad shows a picture of another faction (Osama 30 Dec 2026); the data check stops on one. A squad without a photo of its own takes a card of its nation: `STAND_IN` in the table.

What makes a card look like the game's own:
- Keep the photo's own composition: the same people, places, poses and equipment; only light, colour, background haze and rendering change (Osama 29 Dec 03:24: "you deviated kinda far from the original images"). Say in the
  image text "laid over each other, the outlines must match" and list every person; no added people, explosions or gear.
- One strong colour for the whole picture (steel blue, amber, storm green, dusk violet, forest green, red). One hero in front, sharp and dark; the others sink into dust, rain, mist or smoke.
- Faces in shadow, camouflage paint or a scarf: generic men, no likeness of the people in the photo. No yellow training caps, no flags of another country, no readable names.
- Special forces = red, and THE RED IS THE LIGHT: it hits the soldiers from one side only (goggles, scarf, forearm, rifle), the rest is nearly black, the cloth has no tan or green of its own.
  Wrong: evenly lit men in a row with red smoke behind them. Compare with DELTA_FORCE and SPETSNAZ_ALPHA.
- Head below the top sixth (the name is there), nothing important in the right eighth and the lowest quarter (icons and stats).

Steps:
1. Take two of the game's cards with the wanted colour from the `unitportraits` bundle as the style guide.
2. Image generator (Codex image edit) with photo + the two cards. Text of the Gurkha card as a pattern:

```
Use your built-in image generation (image edit) tool to make exactly ONE picture. Do not write any code to draw it.

FIRST attached image = a reference photograph: take from it the soldiers' poses, their arrangement, uniforms, camouflage pattern, headgear, equipment and weapons.
SECOND and THIRD attached images = unit cards of the strategy game Broken Arrow. They are the ART STYLE to match exactly.

Paint a new Broken Arrow unit card of the scene in the photograph. It must look like it was made by the same artist as the second and third image, NOT like a photograph with a filter:
- Digital matte painting / photobash key art: painterly brushed detail, hard gritty micro-contrast on cloth and gear, dramatic light, crushed darks.
- The whole picture lives in ONE strong colour mood: burnt amber and dark olive, warm dust, as in the second image.
- Depth in layers: the big shouting soldier on the right with the raised kukri knife sharp, contrasty and dark against a much lighter hazy background; everyone behind sinks into atmosphere with less contrast.
- Atmosphere everywhere: thick amber smoke, flying dirt and dust, sparks, splashes of earth.
- Background: a battlefield in amber smoke with a faint ridge line; two distant explosions of earth.
- Faces are mostly in deep shadow under the headgear, with camouflage paint or scarf: generic soldiers, no likeness of the people in the photograph.
- British Gurkhas: dark green berets with the small silver crossed kukris badge, green-brown DPM woodland uniforms, curved kukri knives raised in a war cry. Keep about five men; the men further back are half lost in the smoke. A small faded Union Jack on the front man's sleeve is fine.
- Correct anatomy: two arms and two hands each, five fingers, rifles straight and complete, held as in the photograph. No yellow or orange training caps or tape on the weapons.
- No text, numbers, name tapes, logos, watermark, border or frame.
Frame: landscape 1536x1024, the main figures fill the frame from head to about the knees like in the game cards, some air above the heads. The lowest fifth is dark and quiet (it fades out in the game).
Save the picture as gen/GURKHAS_art1.png in the current folder and check that the file exists. Then stop.
```
3. `squad_finish.py NAME PICTURE X Y WIDTH [RED]`: crop to 816x548 and the fade of the game's cards (reads `van/AIRBORNE.png`, writes `gen/`; solid above, transparent only at the bottom). Width and height must be multiples of 4, or `CardIcons.cs`
   copies the picture without its transparency.
4. `squad_preview.py OUT.jpg COLUMNS "Name=PICTURE" ...`: the picture under a card layout, next to the game's own cards. Judge it there.
5. Cut-out: `tools/icons-src/card_art_masks.py`. Then the table. Men only, as on the game's MECH_RIFLEMEN_BASIC: a vehicle behind them goes (`squad_men.py`, one box per man).

The photos are press pictures without a stated licence: check that before a public release.

The Dutch squads and the German boarding / coastal squads (03:22, "those cards look awful, they need to be like the loading screen style"): made the same way, in two passes. Pass 1 paints the card from the photo;
pass 2 gives the generator its own picture plus the game card and asks only for "camera steps back, highest head one sixth to one fifth below the upper edge, right sixth empty" and, for special forces, "THE RED IS STRONGER".
A filter over the photo was tried first and thrown out. Sources of the photos: `docs/credits/euro-squad-photos.md`.

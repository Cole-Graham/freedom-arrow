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

## Squad cards from photos (29 December 2026)

Osama picks the photo; table in `tools/pla-specs/osama_cards_squads_1229.py`, pictures `icons/FA_EU_INF_<name>-Portrait.png` (816x548 with the soft fade) and `.mask.png`.
- `squad_photo.py NAME PHOTO X Y WIDTH [red|day] ['*BRIGHTNESS']` crops, grades and fades. `red` = special forces: night with a red glow, as `FA_CN_INF_SF_CQC`. `day` = all others.
  It takes the fade from `ref/SF_CQC.png` (a copy of that card) and writes to `gen/`.
- The people stay as photographed. Changed: yellow blank-firing caps and tape (dark), flags of another country (plain patch), readable name tapes (blurred).
- The SAS photo was relit by an image generator (same men and poses). The recon photo is upright: its sky and meadow are extended to both sides, the man is the original.
- The width and height must be multiples of 4: for other sizes `CardIcons.cs` copies the picture without its transparency.
- The sources are press photos without a stated licence: check that before a public release.
- `squad_style_osama.py` (the Dutch squads and the German boarding / coastal squads) paints the look from the photo itself, without an image generator: the cut-out separates the people from the
  background, the background is darkened and coloured, light comes from one side, smoke and sparks go on top. Kind `sf` = near-black purple grey, red smoke, red light; kind `line` = one colour tone per card.
  Input: `b2/src` (816x548 crop) and `b2/masks` (cut-out) beside the script. Then add the fade of `FA_EU_INF_SAS-Portrait.png` as transparency. Sources of the photos: `docs/credits/euro-squad-photos.md`.

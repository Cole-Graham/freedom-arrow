# M1E3 Abrams in the SEP v3's paint (28 Dec 2026)

Osama, 28 Dec 2026: "can you please use the vanilla Abrams textures?", "there are these streaks on the textures".

- **Cause of the streaks:** the 12 sheets that came with the model were cut into thousands of strips with no gap between them. In the smaller mip levels neighbouring strips bleed into each other as pale lines.
- **Fix:** `uv.py` makes a new layout in 3 sheets (hull, turret, running gear; bolts, wheels and track links share islands). `bake.py` and `edge.py` move colour, normals, AO, position and edge wear onto it (Blender Cycles). `tile.py` cuts seamless paint and dust tiles from the vanilla sheet US_Abrams_1. `compose.py` paints the new sheets by box projection.
- **Battle levels:** `export.py` with `LOD=0|1|2` reduces every loose piece on its own (a piece that cannot be reduced must not eat the budget of the turret shell) and draws the track links as boxes.
- `stage_set.py` put it into the model stage and native set 0.2.189. The scripts name their work folders (`work/new-assets-1221/m1e3v2`, Virgil's scratch); they are kept as the record of the recipe, not as a general tool.

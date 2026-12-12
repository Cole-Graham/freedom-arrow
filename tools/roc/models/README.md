# ROC models

**ROC model files are ROC-only add-ons. They are not staged into the live Models & music; a ROC test installer copies them into `UserData/FAModels` and takes them out again.**

## T91 rifle (25 November 2026)

- **Source:** `Object001` in Shawn's `ROC Infantry.blend` (cgmodel 781683), textures `T_T65A2_Color.png` / `T_T65A2_Normal.png`. Shawn: "You can use T91 rifle from the infantry model called 'ROC Infantry'".
- **Recipe** (work/roc-20261125, the weapons-1125 pipeline):
  - `blender -b "ROC Infantry.blend" -P export_obj.py -- Object001 t65.fbx`
  - `blender -b -P weapons-1125/tools/wconv.py -- t65.fbx t91_v.glb 2617 0,-22.6,-90 T_T65A2_Color.png T_T65A2_Normal.png` (the seller scene tilts the rifle 22.6°; 2,617 = vanilla rifle budget, the AK-74M)
  - `famconv.py t91_v.glb models w_roc_t91 --length 0.9 --tex-max 1024` (and `w_roc_t91_lo`, same mesh), then `fat-all/conv.py`.
- **Result:** 2,587 triangles, 1024 px, 0.9 m, muzzle +Z like `w_qbz191`.
- **Hand rules:** every ROC squad carrying T91, T91K1, T91 CQC or T65K2 as its main gun (9 rules in roc3). Weapon IDs are read from the built package, never typed by hand. Offset `[0, -0.19, 0.19]` is a first guess from the QBZ-191 / QCQ-171 grips; adjust from in-game screenshots.

## Vehicles, planes and helicopters (25 November 2026, overnight)

- **Pipeline:** `pipeline/` (copied from work/roc-20261125/tools). FBX: `batch_veh.sh` (fbx2glb + famconv); .blend: `blend2glb.py`; .max: `max2glb.py` + `texlink.py`; jets/helicopters: `plane_prep.py` (drop stores/gear, nose +X, up +Z, `UPSIGN=1` when the guess is upside down); then `finish_one.sh SLUG LENGTH ARMORY_MAX BATTLE_MAX` (armory 2048 px / battle 1024 px .fam, cuts with battle-lod/lod2.py, glass, LOD1 60 % / LOD2 35 %, .fat); `stage_roc.py` builds the ROC-only model set.
- **Card links:** `roc-models.json` (models.json entries keyed by ROC card Name). 16 cards: CM-34, CM-33, CM-22, CM-11, CM-21, CM-32, M41D, Antelope, Thunderbolt-2000, Kung Feng VI, Tien Kung III, Land Sword II, F-16V, F-5F, M110A2, UH-60M (S-70C file). CM-26 converted, no card.
- **Not used:** AH-64E, F-16A, Mirage 2000, M60A3 TTS, CM-25 (War Thunder extracts; AH-64E, F-16A, Mirage and M60A3 were later converted from Shawn's own files, CM-25 stays vanilla); F-CK-1 (the .max import throws parts out of place); C-130HE (mesh named `SK_West_Transport_C130J_LOD0`, Osama to judge); Hsiung Feng IIE and Chung Xiang II (files not usable / not shared).
- **Known limits:** helicopter rotors are part of the body (no spin yet); the model files are not in git (work/roc-20261125/stage, 527 MB).

## Infantry bodies (25 November 2026)

**All 7 ROC bodies (6 sources plus the SF Scout recolour) are on the BA 40-bone soldier skeleton, with 3 LODs each (28k / 7k / 3k triangles at most). They cover all 14 ROC infantry cards. They are not yet in a game build.**

- ROC Reservist: Reserver 5042, Reserver Kestrel 5043.
- ROC Infantry: DMS Team 5034, Mech. Riflemen 5040.
- ROC Infantry 2: Mech. Riflemen T112 5039, SF Snipers 5046, SF Snipers M107 5047. The 51k-triangle M1 helmet is cut to about 4k first.
- ROC Marine: Marine AT 5035, Marine 5038, Reserve Marine 5041.
- ROC Marine SF: Marine Frogmen CQC 5036, Marine Frogmen 5037.
- SF Scout 5044: the ROC SF 1 body with the ROC Infantry camo on the uniform (Shawn, 25 Nov). `recamo_sf1.py` finds the large camo areas of SF 1's body texture and keeps the boots (`uv_zmask.py`: faces wholly below 0.20 m). Shawn found the first generated pattern odd, so `quilt_roc.py` now fills those areas with real ROC Infantry fabric: 320 px pieces from clean areas of the trousers and coat back, joined along minimum-difference seams (image quilting), with the baked fabric folds flattened. The pieces are scaled by texel density (trousers 1412, coat 1256, SF 1 1617 px/m). Fold shading comes from SF 1's Black texture. The vest, helmet and gloves are unchanged.
- SF Section 5045: Shawn wants the ROC SF2 body. That file is not in the models folder yet, so the rule points to the plain ROC SF 1 body as a stand-in.

Rules file: `infantry-bodies-roc.json`. FAModels on this branch reads every `infantry-bodies-*.json` beside `infantry-bodies.json` and approves the ROC block 5000-5999. A bad add-on file is skipped alone, so the PLA rules still load. The pinned `infantry-bodies.json` is not changed. The `roc_` file names are not counted by the `pla2_` payload check.

---

**Method** (`pipeline/infantry/`, run from the work folder with Blender 5.2.3):

1. `rig_roc.py KEY roc_bodies.json Ranger.glb OUT`: moves the source arms onto the native Ranger arms (ArmFit), copies the Ranger surface weights and makes head gear and vests rigid. It also renders `landmarks0/1.png` and `rest0/1.png`.
2. Landmarks: ROC Reservist and ROC SF 1 use their own arm bones. SF 1's bones lie on -Y in the FBX, so `bonerot [-90,0,0]` turns them upright. The other 4 bodies have no skeleton (ROC Infantry's helper empties all sit at 0,0,0). `lm_auto.py` measures the arm joints from the mesh, and the same measurement on the Ranger mesh is the target, so the two biases cancel.
3. Measured accuracy of `lm_auto.py` against real skeletons (`lm_validate.py`): wrist 1.5-2.8 cm, elbow 4.2-10.9 cm, shoulder 2.9-9.4 cm. Part of the shoulder difference is rig convention: the shoulder bone is at x = 0.149 m on SF 1 and 0.246 m on the Ranger.
4. SF 1's mesh has shape keys (`Basis`, `V_None`). With shape keys, Blender keeps the basis key and drops edits to the vertices, so SF 1's arm fit was silently lost and its arms stayed near a T-pose. `rig_roc.py` now clears shape keys first. SF 1 and SF Scout also use measured landmarks now, like the other skeleton-less bodies.
5. The GTA Marine hands hang below ArmFit's z > 0.86 m limit, which stretched them. Each side of the separate hand mesh (`hand_meshes`) now moves whole with the rigid hand transform.
6. `pipe_body.sh KEY RIGS`: atlas (`roc_` prefix), `decimate_fas.py` LODs, `_0_b` battle texture copies and `.fat` files.
7. `pose_sheet.sh KEY RIGS`: rest pose plus a test pose (arms, legs, head, spine).

## New models and fixes (26 November 2026)

**4 more cards have ROC models: AH-64E, F-CK-1, C-130HE and Chung Hsiang II (Shawn's 26 November uploads). The Antelope's 3 War Thunder-named textures are replaced by BA Codex's own. 20 vehicle and aircraft cards now have ROC models. They are not yet in a game build.**

- **AH-64E:** 30.1k triangles (battle 28.9k, LODs 17.3k / 9.8k), 16.4 m. The 8 Hellfires, 2 rocket pods and 2 Hellfire rails are dropped (the game draws stores on its own pylons). Rotors are static (Shawn: proceed).
- **F-CK-1:** from the new FBX (the .max import was unusable). 55.1k (battle 47.5k, LODs 28.4k / 14.2k), 14.21 m. TC-1, TC-2 and drop tanks dropped; landing gear kept, as on the F-16V (dropping it left open gear bays).
- **C-130HE:** 26.8k (LODs 16.0k / 9.4k), 29.79 m long, 39.7 m span. The mesh is the game's own C-130J (`ROC__Transport_C130J_LOD0`) with Shawn's ROC textures.
- **Chung Hsiang II:** 11.0k (LODs 6.6k / 3.8k), 6.6 m as modelled.
- **Antelope:** `antelope_own_tex.py` draws new headlight, cab-glass and wire-grille textures in the same layout (only the lamp positions are read from the old sheet). Old files are kept in `veh/ante_own/orig/`.
- **UH-60M and CM-21:** kept as converted (Shawn 26 November: proceed; the UH-60M rotor does not spin).

---

**Gotchas found on 26 November**
- `plane_prep.py` guesses "up" from the canopy. On the AH-64E and the F-CK-1 the cockpit sits below the model's middle, so both came out upside down; `UPSIGN=1` fixes it. It also takes the longest extent as the fuselage: use `LONG=1` for aircraft wider than long.
- `famconv.py` measures `--length` along the longer flat axis. The C-130 and the UAV were scaled by their wingspan (C-130: 22 m span) until `FCX=--turn` was passed through `finish_one.sh`.
- `fbx2glb.py` sets a material to BLEND when its colour map has an alpha channel, and it can pair a material with another material's opacity map. The AH-64E and F-CK-1 hulls looked hollow; `glb_alpha.py` sets them OPAQUE (canopy: MASK).
- `conv.py` (fat) skips files that already exist: move the old `.fat` away before rebuilding a texture.
- `stage_roc.py` now also stages the infantry bodies, `infantry-bodies-roc.json` and the T91 rifle, because it empties the stage folder first.

## M60A3 TTS, canopy glass and texture budget (26 November 2026, later)

**The M60A3 TTS has its ROC model (21 cards now). Aircraft canopies are clear glass. Armory textures of 13 models are fitted to the team budget. Not yet in a game build.**

- **M60A3 TTS:** from Shawn's new FBX (Substance textures). 9.44 m, Armory 91k / battle 53k triangles (LODs 36.6k / 25.3k). Textures fitted to the budget: Armory 134 → 11 MB, battle 33 → 3 MB.
- **Canopy glass (Shawn: "correct color (not a blue color) ... like glass"):** F-5F (its canopy was a solid deep-blue material), F-16V, UH-60M (`玻璃` windows were opaque) and F-CK-1 now use FAModels `clearGlass` (neutral, colour ignored). The F-CK-1 canopy shared the airframe texture and was only cut out; `canopy_split.py` moves the 660 see-through canopy faces to their own glass material.
- **LOD material files:** every ROC `_lo_static_l1/l2.fam` now has a `.mat.json` (a copy of the battle one), as the live models do; without it the glass settings were lost at distance.
- **Armory texture budget (Osama 24 Nov: about 1.5x vanilla = 9.4 Mpx colour + normal):** `tex_budget.py` shrinks in 3/4 steps the texture with the most pixels per square metre of surface it covers. Applied to Antelope, C-130HE, CM-11, CM-21, CM-26, CM-34, Land Sword II, M110A2, M41D, Thunderbolt-2000, Tien Kung III, UH-60M and M60A3. Fighters (F-CK-1, F-16V, F-5F) stay above vanilla detail, as the rule says. Battle textures were not changed (except the new M60A3); the battle budget is per role and a batch needs Osama's go.

---

**Gotchas**
- `fbx2glb.py` (shared tool) falls back to a sibling material's opacity map (M60A3: the body got the camo net's). `fbx2glb_roc.py` is a ROC copy that only takes a material's own opacity map; the shared tool is unchanged.
- Substance exports name files `<part>_Base_color.png` / `_Normal_DirectX.png`: copy them to `<material>_BaseColor.png` / `_Normal.png` and flip the normal's green channel (DirectX → OpenGL).
- `glass.py` now also handles untextured (colour-keyed) glass materials and Chinese names, and leaves coloured light lenses alone.

## F-16A and Mirage 2000-5, with 2 Mirage paint schemes (26 November 2026, afternoon)

**The F-16A and the Mirage 2000-5 have ROC models (23 cards now). The Mirage has 2 skins on the Arsenal paint button. CM-25 stays on its vanilla model (Shawn). Not yet in a game build; the paint add-on needs the ROC FAModels DLL.**

- **F-16A:** from Shawn's new FBX (modelled about 10x too large; scaled to 15.06 m). Arsenal 111k triangles (cut from 160k), battle 53.9k, LODs 32.2k / 19.1k. The 9 missiles are dropped; the landing gear stays, as on the F-16V and F-CK-1.
- **Mirage 2000-5:** 31.1k triangles (LODs 19.0k / 11.5k), 14.36 m. The MICA, fuel tanks, racks and ground plane are dropped. The file is upside down for `plane_prep.py`: `UPSIGN=1`.
- **Mirage skins (Shawn: "2 basecolor skins for Mirage 2000, make them options for the unit in game"):** Default = ROC_Mirage_01 (blue-grey), Grey camo = ROC_Mirage_02. Only the colour map changes. `m_roc_mirage_{static,lo_static}_tex0@GreyCamo.fat` is the second skin, made with the same LANCZOS resize famconv uses (the default matched its source exactly). The battle LODs share the battle texture, so they change with it.
- **Paint add-on:** `paint-schemes-roc.json` (here and in the stage) lists the ROC units with schemes. The ROC-branch FAModels reads `paint-schemes-*.json` add-ons next to the live `paint-schemes.json`; a bad add-on is skipped alone. Swatches are `paint/ROC_Mirage_2000_5@{Default,GreyCamo}.png`. The choice is local, as for the live schemes.
- **Glass:** both canopies use `clearGlass`. The F-16A's targeting-system material shares the interior texture, so that texture is stored twice (tex0 and tex4, 5.6 MB in the Arsenal); not fixed.
- Recipe: `pipeline/new6_raw.sh`, `pipeline/new6_finish.sh`, `pipeline/stage_roc.py` (paint section).

## Plane finish and vanilla F-16 glass, as on the French preview (26 November 2026, afternoon)

**All 7 ROC planes now use the finish of the French-preview Rafale and Mirage. The 5 fighters use the game's own F-16 canopy glass (Osama: "use the Rafale and mirage materials we have on the French preview ... on all the planes", "vanilla f-16 glass transplant from vanilla for all the fighters"). Not yet seen in game.**

- **Glass (F-16A, F-16V, F-5F, F-CK-1, Mirage 2000-5):** `cockpitDonor US_F16_Glass`, the same as the French Rafale and Mirage. Until the F-16 glass is in memory, the old clear glass is the `fallback`. The canopy UVs are squeezed into the vanilla F-16 glass patch (`glassuv.py`, u 0.003-0.145, v 0.928-0.998) in all 4 files of each plane, so the soap-film map shows as a faint tint, not waves. This replaces the clear glass of the morning. The F-5F's dark blue and green canopy colours no longer show (the donor ignores them). The C-130HE keeps clear glass (it is not a fighter).
- **Mirage 2000-5:** the same C5 FBX as the French Mirage 2000D (`m_mirage2k`, md5 1620dec6). Shawn's folder also has its metal and roughness maps (downloaded now), so the mask is built from them and used as painted (metallic 1 / smoothness 0 in the .mat.json, as `m_mirage2k`). Both paint schemes share it.
- **F-16A, F-16V:** the seller's specular maps (F-16A `combat_jet_alternative2_specular`, `combat_jet_interior_specular`; F-16V `F16_Body_Spec`) become the mask (metal and smoothness = normalised specular). The Rafale ranges apply: metal 0.35-0.45, smoothness 0.35-0.80.
- **F-5F, F-CK-1, C-130HE, Chung Hsiang II:** no metal or gloss maps came with them, so they get the Rafale's middle values on every part: metallic 0.40, smoothness 0.55. The F-5F's untextured parts had been metallic 1 / smoothness 1 (mirror-like).
- Originals: `veh/x/<slug>/pre-matfix/`. Recipe: `pipeline/plane_finish.py` (reads the originals, so a rerun does not squeeze the UVs twice). `render_fam_alpha.py` now shows the remaps and the donor glass (as a grey tint).

## Hsiung Feng IIE, weathered (26 November 2026, evening)

**The Hsiung Feng IIE has its ROC model and a new card (unit 5048, Iskander template, as Shawn's sheet says). Its textures have moderate mud low down and light wear high up (Shawn: "do not make it look too old or overly damaged"). Not yet in a game build.**

- **Source:** Shawn's FBX with 7 PBR texture sets (UE export: `lambertNN` / `WorldGridMaterial58` files; mapped to the FBX materials `standardSurface1_Inst*` by matching the textures packed in his .blend). UE normals are DirectX: green flipped. The ORM maps are split into AO, roughness and metallic. Two tiny `WorldGridMaterial` parts (UE grid placeholder) are dropped.
- **Size:** 9.3 m as modelled, 4 launch tubes. Arsenal 120k triangles (cut from 146k; 12 detailed wheels are about 100k), battle 49.7k, LODs 29.9k / 18.3k. Arsenal textures fitted to the budget: 8.0 Mpx. Battle textures not budgeted (needs Osama's go). No separate glass (the cab windows are painted).
- **Weathering (`pipeline/weather_hf2e.py`):** `pipeline/bake_geo.py` bakes per material, on Vengeance, the height and up-facing direction (and with `EDGE=1`, 2 cm bevel edges). Mud: full below about 0.25 m and gone by 0.9 m, with fractal noise, plus crevices (AO) below 1.3 m; the wheels get an even lighter coat; mud is rough and not metallic. Upper body (above about 0.8 m): bare metal on baked edges (about 1-2 % of the surface), small dark paint chips (about 1 %), and light dust on up-facing surfaces. Unweathered textures stay in `veh/x/hf2e/tex/`.
- **Lighter pass (Shawn 26 Nov 20:2x: "looks fine, but can be a bit lighter"):** mud opacity 0.72 → 0.55 (wheels 0.6 → 0.45), mud gone by 0.75 m instead of 0.9 m, worn metal 0.9 → 0.65, chips 0.7 → 0.5, dust 0.16 → 0.10. Mud now covers about 11 % of the main body (was 23 %). The first pass is kept in `veh/x/hf2e/texw-v1/`.
- **Cab glass, Woodland camo (Shawn 26 Nov 21:5x, with 2 reference photos):**
  - **Glass:** the cab windows were solid black texels (8.4 % of the cab sheet). `canopy_split.py` moves the 114 cab faces that sample pure black (max channel ≤ 14) to their own glass part; `tint_glass.py` gives it dark tinted glass (colour 0.10, 0.12, 0.13, opacity 0.82, smoothness 0.95, metallic 0.3) in all 4 files. FAModels takes the opacity from the part's colour, so the colour is written into the .fam files.
  - **Camo (paint button, scheme `Camo` = "Woodland camo"):** colours are the M60A3 body texture's own camo colours (medians of its green 57,66,50, brown 87,71,62 and dark grey 47,50,57). `uvpos.py` rasterises the world position of every texel from the UVs (CPU, no render), and `camo_hf2e.py` lays a 3D noise pattern on it (patches about 1-2 m on the model), so the camo runs across UV seams. Only texels near each sheet's main paint colour change (blue-grey body, white cab), scaled by their own brightness so panel lines and shading stay; wheel hubs go plain green as in the photo. The lighter mud and wear are applied on top with the same noise, so they match the default. 14 `@Camo` textures (Arsenal and battle), swatches `paint/ROC_Hsiung_Feng_IIE@{Default,Camo}.png`, listed in `paint-schemes-roc.json`.
  - **Size (open question):** the model's wheels are 0.61 m across; a real truck wheel (315/80R22.5) is about 1.07 m. So the model is about 0.57 of real size (9.3 m; the real tractor and trailer are about 16 m). Not changed until Shawn or Osama say.

## CM-12 converted, CM-26 out (27 November 2026, after midnight)

**CM-12 has its own ROC model now, and CM-26 is out of the ROC set (Shawn: "Use the current model called CM-11 for CM-12 cuz I checked the model is correct, remove CM-26 from the deck"). 25 cards have ROC models. Not yet in a game build.**

- **CM-12:** from `CM-12.zip` (cgmodel 680292; its file is named `CM11.fbx`, which Shawn confirmed is the right CM-12). Seller maps `_c` colour, `_n` normal, `_ao`, `_s` specular (turned into roughness 0.7 dull to 0.2 shiny), `_a` cut-outs (track, Browning, bullets and M60 are alpha MASK, `glb_alpha.py`). 9.3 m like the CM-11. Arsenal 119.9k triangles (from 147.6k), battle 59.1k, LODs 41.4k / 28.5k. Arsenal textures fitted to the budget: 7.1 Mpx.
- **CM-26:** it never had a card. It is no longer staged (`stage_roc.py`); its converted files stay in `veh/` only.
- **Hsiung Feng IIE size:** kept at 9.3 m as modelled (Shawn: "happy with Hsiung Feng IIE size for now").

## EC225 Super Puma in ROC SAR paint; HEMTT, Patriot PAC-2, PAC-3 MSE and RQ-7 cards (27 November 2026, after midnight)

**Five new ROC cards (units 5049-5053). The EC225 has its own model, repainted in the ROC Air Force SAR scheme from Shawn's two photos; the other four use the current Freedom Arrow models and data, as Shawn asked. Not yet in a game build.**

- **EC225:** Shawn's model (H225 game model, 46.5k triangles, 16.4 m), one 2048 sheet with AO / roughness / metal (`mga_orm`: R AO, G roughness, B metal). The 30 window parts shared the body material and its alpha map: `ec225_glass.py` gives them their own glass part and the body is OPAQUE; `tint_glass.py` makes them dark tinted (0.10, 0.12, 0.13, opacity 0.65). Battle uses the full model (46.5k, under the 60k cap), LODs 27.8k / 16.4k.
- **Paint (`livery_ec225.py`):** laid out in 3D from `uvpos.py` (body only: interior, rotors, gear and glass left out with `SKIP`). Sky blue cabin, dark blue engine deck and fin cap, white belly and tail boom, yellow tail-boom band, black nose radome; on both sides a red cross on a white disc behind the last window and the ROC roundel (blue disc, white 12-ray sun). Only the seller's navy / white / red livery texels change; a faint smooth noise keeps the paint from looking flat. The "2251" numbers are not drawn.

## New T91 rifle and Kestrel-1 launcher models (27 November 2026, ~01:00)

**Shawn's new T91 and Kestrel models replace the old T91 and give the Kestrel-1 its own model. Not yet in a game build; the Kestrel position in the hands is a first guess.**

- **T91:** `T91战斗步枪.FBX` (14.6k triangles, 0.95 m, one 1024 colour map `Hui.jpg`, no normal map). `wconv.py ... 2617 0,0,90 Hui.jpg -` (muzzle was -X) → 2,587 triangles, `famconv --length 0.953 --tex-max 1024`. Same file names (`w_roc_t91*`), so the 9 T91 hand rules are unchanged (offset `[0, -0.19, 0.19]`). The old T91 files are kept in `t91/old-1125/`.
- **Kestrel-1:** `火箭筒.obj` (cgmodel 732057, 229k triangles, 1.40 m, 4096 PBR TGA). `wconv.py ... 2617 0,0,-90` (muzzle +X; pistol grip behind the front grip) → 2,587 triangles, `famconv --length 1.40 --tex-max 1024`. The two loose rocket models are not used (the game's own projectile flies).
- **Kestrel hand rules (4):** slot `special` (FAModels' launcher slot), weapon 2900002 (Kestrel-1, from the ROC report), on Marine AT 5035, Marine 5038, Mech. Riflemen T112 5039 and Reserver Kestrel 5043. Offset `[0, -0.16, 0.07]` puts the pistol grip where the rifles' grip sits; adjust from in-game screenshots.
- `stage_roc.py` now stages every `w_roc_*` weapon. `roc-weapon-rules.json` (13 rules) is the copy in this folder.

## SF Scout from ROC SF 4 (ghillie), AN/TWQ-1 card (27 November 2026, ~02:00)

**SF Scout now uses Shawn's ROC SF 4 body: the ROC Infantry soldier in a ghillie suit, with a night-vision helmet and goggles. The ghillie's see-through strips are kept with a new cut-out option in the ROC FAModels. SF Section keeps the ROC SF 1 body (no ROC SF2 file was ever uploaded). AN/TWQ-1 Avenger card added (unit 5054). Not yet in a game build.**

- **Body `sf4`** (`roc_bodies.json`): ROC SF 4.blend (cgmodel 781683 family, 37.6k triangles, 9 meshes). Head, helmet, NVG and goggles rigid on Head; arms, coat and ghillie (`JiLiFu`) fitted with ArmFit; measured landmarks. `rig_roc.py` with `NORENDER=1` (no diagnostic renders on the deck); `ALPHA=1 pipe_body.sh sf4 rigs_sf4` keeps the alpha of the ghillie texture in the atlas (9.5 % of the sheet is see-through). LODs 27.9k / 7.0k / 3.0k.
- **Cut-out:** `infantry-bodies-roc.json` rule 5044 has `"cutout": true`; the ROC FAModels (`InfantryBodies.cs`) draws such bodies with alpha MASK, cutoff 0.5 (double-sided, as every FAModels material). Other bodies are unchanged.
- `stage_roc.py` stages only the bodies a rule uses, so the old `roc_sfscout` recolour is no longer shipped (kept in `inf/`).

## SF 4 ghillie sleeves on the arms; SF Section = ROC SF2 (27 November 2026, ~02:30)

- **Ghillie sleeves (Shawn: "make sure the arm and the hand in ROC SF 4 are align with the Ghillie suit's"):** the ghillie was modelled in a T-pose (sleeves level at z 1.45 m out to 0.80 m) while the soldier's arms hang in an A-pose. `ghillie_pose.py` bends each sleeve onto the arm's centre line (coat + arm slices) by arc length, keeping its cross-section, and writes `ROC SF 4 posed.blend`. Measured on the source: coat sleeve to ghillie 9.8 → 1.5 cm (median), forearm 28 → 3.9 cm, hand 36 → 12.6 cm (the hands come out of the sleeves). The arm landmarks were measured from the T-posed sleeves before; they now follow the real arms (hand at z 1.10 m instead of 1.51 m). Re-rigged and re-built (27.9k / 7.0k / 3.0k).
- **SF Section 5045 = ROC SF2** (`JGSF_soldier_01`, 10.6k triangles, Japanese-gunner style textures). The file is 1.62 m tall, so it is scaled to 1.83 m like the other ROC bodies (`scale` 0.01128). One mesh, fitted with ArmFit and measured landmarks; LODs 10.6k / 7.0k / 3.0k.

## TK-III cab fixed; CM-34 Desert and Mosaic paint (27 November 2026, ~02:30)

- **Tien Kung III cab (Shawn's screenshot: the cab looked open/broken):** the cab material (`chetou1`) was alpha BLEND, because its colour map carries the window cut-outs in its alpha (6.5 % of the sheet), so the whole cab drew as see-through and sorted wrongly. `canopy_split.py` moves the 30 window faces (alpha < 0.5) to their own glass part, the cab is OPAQUE (`glb_alpha.py`), and `tint_glass.py` makes the windows dark tinted glass (0.10, 0.12, 0.13, opacity 0.80). Rebuilt: 21.0k triangles (LODs 12.6k / 7.4k), 14.0 m, Arsenal textures 7.4 Mpx. Old files in `veh/x/tk3/pre-glass/`.
- **CM-34 paint (Shawn: "add more paint options to CM34"):** his folder has two more colour sets beside the default green: `SHAMO` (desert) and `MAISAIKE` (mosaic). They become the paint schemes `Dust` ("Desert") and `Mosaic` ("Mosaic camo"), 12 `@Scheme` textures (hull, wheels, gun; Arsenal and battle) at the shipped sizes, made with the same LANCZOS resizes as the default (the default matched its source exactly).

## CM-33 removed; weathering, camo and PBR infantry (27 November 2026, morning)

- **CM-33 removed (Shawn: "the CM-33 model quality is too poor, so just delete that unit"):** `roc.py` `REMOVED` takes the card out of the ROC spec and the Arsenal (`DisplayInArmory` false); its model rule is gone from `roc-models.json`. Transports are now CM-21, CM-32 and CM-34.
- **Weathering (`pipeline/weather_fam.py SLUG GLB LENGTH [K]`):** faded paint, crevice grime (AO), vertical streaks, dust on top faces, edge wear, small chips and mud below `MUD_TOP` m (mud keeps the surface detail and is written into the mask). It needs the texel position map from `pipeline/uvpos.py`. Applied to Tien Kung III, Thunderbolt 2000 and Land Sword II (M60A3/M110A2 look), CM-21, CM-22 and, lighter, the EC225. Unweathered textures stay in `veh/x/<slug>/pre-weather/`.
- **Camo (`pipeline/camo3d.py SLUG GLB LENGTH SPEC.json [SCHEME]`):** paints a 3D woodland or block pattern on the texels near the model's old camo colours and keeps their shading. Specs in `pipeline/camo/`. CM-22 has the CM-26 woodland colours (tracks skipped); CM-21 is redrawn in the same woodland.
- **CM-32:** the hull had no usable UVs and a flat cartoon colour. `cm32_uv.py` unwraps it to a 2048 sheet, `dilate_islands.py` fills the island gaps, and camo3d + weather_fam give Default (woodland), `Dust` ("Desert") and `Mosaic` schemes like the CM-34. No baked AO or normal detail yet (the source is untextured).
- **CM-21 transparency (Shawn: "check if the CM21 model has any transparency issues"):** the whole body material was alpha BLEND; it is OPAQUE now in all 4 material files. CM-32 Seat/Net/Text parts are OPAQUE too.
- **EC225 (Shawn: "looks like a toy"):** `livery_ec225.py` v2 adds per-part detail, panel cavities from the normal map and exhaust soot, then light weathering (K 0.45, `MUD_TOP` 0.5).
- **Infantry PBR (Shawn: follow the latest Chinese paratroopers):** `pipeline/infantry/atlas_pbr.py` builds all 7 ROC bodies with area-weighted atlas tiles, a PBR mask from ORM / roughness+metallic / GTA `_spec_` maps, AO in the colour and light sharpening. Old atlases in `inf/lod/old-pbr/` and `inf/fat/old-pbr/`.

## CM-32 v3 and the FBX pack (27 November 2026, ~04:00)

- **CM-32 v3:** the v2 previews showed near-white roof hatches and vision-block frames (the seller's `Interior_Color` material, colour 0.71) and mid-grey tyres (0.154). `cm32_uv.py` now puts the interior parts on the camo sheet too (58,486 painted faces) and makes the tyres rubber (0.03, rough 0.9); Seat, Net and Text stay OPAQUE (`glb_alpha.py`). Rebuilt with `finish_one.sh cm32 7.0 60000 31000` (60.9k / 32.4k, LODs 20.2k / 14.8k), new position map, the three schemes and weathering again. v2 files in `veh/x/cm32/v2/`.
- **Preview fix:** `render_fam_alpha.py` now multiplies a texture by its sub-mesh colour, as FAModels does (`_BaseColor` × map).
- **FBX pack for Shawn:** `export_fam_fbx.py MODEL.fam OUTDIR NAME` writes the Arsenal mesh as FBX with PNG textures (2048 from `tex_full/` where present; colour tints baked in; `_mask` split into Metallic/Roughness). Pack: Tien Kung III, Land Sword II, Thunderbolt 2000, EC225, CM-32 (+ Desert/Mosaic maps), on Sam's Drive, link-shared, file `1N3VgWNIATBO-fRq1u-zJBWpH54ueh0Cs`.
- **Infantry preview:** `infantry/render_fas_pbr.py` renders a `.fas` with its normal map and PBR mask.
- **Infantry atlas v2 (`atlas_pbr.py`):** the shelf packing left 23-42 % of each sheet empty. Tiles are now skyline-packed and then grown (largest surface first, 8 px steps) into the free space. Sheet use: reservist 58 → 85 %, infantry 66 → 94 %, infantry2 65 → 75 %, marine 75 → 89 %, marine SF 77 → 91 %, SF 4 77 → 99 %, SF2 71 → 70 % (two parts, no room to grow). No tile got smaller. All 7 bodies rebuilt and staged; v1 files in `inf/lod/old-pbr1/`.

## Infantry fixes from Shawn's in-game check; test build roc6 (27 November 2026, afternoon)

- **ROC Infantry black belly patch and Marine / Marine SF grey side flap:** both vests were rigid on Spine2. In the rifle stance the chest turns against the hips, so the vest's lower edge swung out (Marine: side strap by the arm; ROC Infantry: a gap showing the dark inside). `rig_roc.py` now has a `torso` rigid mode: body weights transferred from the game soldier, minus arm, hand and head bones (vest belly now Spine 93 % / Spine1 5 % instead of Spine2 100 %). Used for `SM_vestHeadGear` (infantry) and `s_m_y_marine_03_model_001` (marine, marinesf).
- **SF2 and Infantry 2 shoulder "wings":** the JGSDF vest shoulders and flaps stood up to 7 cm above the sleeves. `infantry/shoulder_flaps.py` presses everything above a shoulder line (sleeve top, sloping 2 % of the height up to the collar edge) toward it (K 0.15), on new `... shoulders.blend` sources; head, helmet, headset and collar unchanged.
- **Kestrel-1:** scale 0.75 on all 4 rules (units 5035, 5038, 5039, 5043).
- Rebuilt and staged: infantry, marine, marinesf, sf2, infantry2 (old files in `inf/lod/old-pbr2`, rigs in `inf/rigs_*.pre-1127`).

## Shawn's second and third in-game lists; test build roc7 (27 November 2026, afternoon)

- **CM-34 card:** `flatten` in roc.py: no custom-option rows (the 30mm "Dragoon" turret is the fixed weapon, SRAT/Trophy gone), 40 pts, name "CM-34 Clouded Leopard". Model turned 180° (`yaw` in roc-models.json; it faced backwards).
- **CM-32 rebuilt (`cm32_kitbash.py`):** CM-34 hull and wheels (turned 180°, CM-34 textures and Dust/Mosaic files), the CM-32's 3 rear antennas and tail box, and the vanilla Stryker ICV Mk19 station (prefab US_STRYKER_ICV_MK19: turret_0/weapon_0 part of mesh ICV, its pedestal, Mk19 gun; packed normal map unpacked) on the roof where the old station stood.
- **CM-22** uses the CM-21 model (alias in stage_roc.py). **M41D** ×1.4 (`scale`; it was 5.8 m with the gun, the real M41 is 8.2 m and 3.2 m wide).
- **CM-11 / CM-12 shadows:** their normal maps were DirectX-style. `normal_convention.py` (curl test; the M60A3 maps flipped by hand on 26 Nov read OpenGL) — green channel flipped for cm11/cm12. Other models that read DirectX (CM-34, M110A2, F-CK-1, TK-III, TB2000, EC225, Mirage, F-16A...) are listed for Shawn, not changed.
- **Glass:** Kung Feng VI, HF-IIE, Antelope and Land Sword II cabs use the vanilla 9K51 Grad glass (new FAModels cockpit token RU_BM_21_Grad_glass); Antelope door windows (`antelope_windows.py`) and Land Sword II windows (`split_windows.py`, boxes in camo/lsw2_windows.json) split from painted body faces; F-CK-1 windscreen (`fck1_windscreen.py`) and the C-130HE use the vanilla F-16 glass. Chung Hsiang II has no glass part.
- **Dust streaks:** `weather_fam.py STREAK=fine` (~5 cm wide, ~30 cm long, fainter) on TB2000, TK-III and Land Sword II.
- **F-16V:** Arsenal model gets the F-16A's landing gear and is lifted 0.62 m (`f16v_gear.py`); battle model unchanged (gear up).
- **EC225:** real ROC Blue Sky White Sun on both sides (`ec225_roundel.py`: 12 straight rays, ring and disc 30:17:15).
- **Infantry:** shoulders shaped to a smooth curve after rigging (`infantry/fas_shoulders.py`; Infantry 2 flatter, rise 0.015).

## In-game lists 4 and 5; test build roc8 (27 November 2026, evening)

- **Marine / Reserve Marine grey flap by the arm:** the real cause was weights, not the vest. A few upper-arm vertices just past the shoulder joint were weighted to the spine, so in the rifle stance they stayed with the chest and stretched a sheet to the elbow. `infantry/fas_armweights.py` moves torso weight on those vertices to the arm (all 7 bodies; Marine stretched area in a 70 degree arm-down test 357 -> 92 cm2).
- **Marine green gear** (belt, straps, thigh pouch, knee pads) desaturated 55 % and darkened to 72 % (`infantry/darken_green.py`, new `*_dark.png` sources; camo green untouched).
- **SF Scout and Mech. Riflemen T112:** new body `infjp` = ROC Infantry body with the Infantry 2 face and helmet (`infantry/make_infjp.py`), helmet recoloured dark green.
- **CM-32 / CM-33 / CM-34:** `cm32_kitbash.py cm32|cm33` builds the CM-34 hull with the old CM-32 base plate, smoke-grenade arcs and side box, antennas seated on the roof, and the vanilla Stryker station: M2 Browning (CM-32) or Mk19 (CM-33). The bare CM-34 turret plate gets camo (`cm34_panel_camo.py`, colour + Dust/Mosaic sets). CM-33 and CM-34 are Unit-variant options of the CM-32 card.
- **Glass:** HF-IIE and Land Sword II donor-glass UVs re-projected like the Grad windscreen (`glass_planar_uv.py`); F-CK-1 front windscreen moved from the body to glass (`fck1_windscreen2.py`).
- **CM-11:** tracks and roof items from BLEND to MASK; hull mask smoothness lowered on the dark patches (`cm11_shine.py`).
- **Stage:** copies only the .fat files a staged model uses.

## In-game list 6 (27 November 2026, night; queued, no build yet)

- **Data (roc.py):** Tien Kung III without machine guns or B-kit (PAC-3 MSE style); Land Sword II 4x TC-2 only; M41D gun = PT-76 D-56TS copy with the PT-76 rounds, 35 pts; CM-11 / CM-12 armour = M10 Booker, -10 pts; MTV card 5055.
- **EC225:** roundel redrawn from the official National Emblem SVG (`ec225_qtbr.py`).
- **Glass:** AH-64E = vanilla `US_AH_64_Glass` (planar UVs 0.38 per metre); UH-60M = vanilla `US_UH60M_glass`, UVs squeezed into that sheet's glass patch (u 0.872, v 0.596).
- **MTV crew:** FAModels body rules take `"crew": true`; the vehicle's own crew LODs (lod_0/1/2, 40-bone soldier skeleton) get the ROC Infantry body.

## Card art and the F-5E (27 November 2026, night; no build yet)

- **Card art:** 8 portraits from Shawn's Drive folder (`FA_ROC_INF_*-Portrait.png`, 816x549 with the vanilla bottom fade; SF Snipers, SF Section and Marine Frogmen cropped above the BROKEN ARROW logo). Loadout variants show their base card's art.
- **F-5E** (Shawn's `F-5E_Land.blend`) replaces the F-5F card's model (slug `f5f`; old files in `veh/x/f5f/pre-f5e/`): `f5e_composite.py` bakes the hull node mix (colour + panel lines overlay + dirt) and a line normal map; `f5e_blend2glb.py` makes a gear-down (Arsenal) and gear-up (battle) GLB; `f5e_finish.sh` converts (Arsenal 91k, battle 41.6k, LODs 27k/15.6k); `f5e_mat.py` gives the fighter finish and F-16 donor glass. Battle orientation needs `UPSIGN=1` in plane_prep (without gear the canopy test flips it).

## Patriot PBR and wheels: HF-IIE and Thunderbolt-2000 (27 November 2026, night; no build)

- **Wheels** (`patriot_wheels.py SLUG TEX[:split]`): the vanilla Patriot PAC-2 tyre sidewall + hub disc and tread strip make a new wheel sheet; each wheel (pieces grouped by the biggest piece) gets a disc map on its sides and the tread wrapped round. HF-IIE: its own wheel sheet tex5 (12 wheels). Thunderbolt-2000: 8 wheels + spare split off tex1 onto `_wheel.png`.
- **Surface:** HF-IIE masks remapped (`patriot_pbr.py`: metal x0.3, smoothness 0.22-0.50); Thunderbolt-2000 had no masks, so `patriot_mask_from_colour.py` makes one from the paint.
- Kung Feng VI, Land Sword II and Tien Kung III wait for Shawn's verdict on these two.

## ASSC, army camo and test build roc10 (27 November 2026, night)

- **ASSC** (card 5056): Shawn's two-variant model (`x/ROC SF 5`, split into `ROC SF 5 a/b.blend`), rigged as `assc_a` (FAST helmet dark green, NVG, face mask) and `assc_b` (goggles down, see-through lens); every second soldier is `assc_b` (FAModels alt body).
- **ROC Army camo** (`infantry/army_yellow.py`): grass-yellow digital blocks on the army camo sheets of infantry, infjp, infantry2, sf2, reservist, reservist2 and both ASSC bodies (`*_army.png`); Marine sheets unchanged.
- **Build:** roc9 (build 401) was packed but not published (Shawn asked for the camo change first); roc10 = build 402.

## Kestrel-1 on the Reserve Marine and Reserver (3 December 2026, evening; no build)

**Both squads now show the Kestrel-1 model instead of the M72.** Tim Gery 3 Dec 20:1x (#roc): "Change the M72 rocket launcher models on the backs of the Reserve Marine and Reserver units to the Kestrel-1 model, similar to that used by the ROC Riflemen T112".

- Their Kestrel-1 weapon (2900002, `ModelFileName` M72LAW) had no FAModels rule, so the game drew its own M72.
- `roc-weapon-rules.json`: 2 new `special` rules, copies of the T112 rule (5039: `w_roc_kestrel.fam`, scale 0.75, offset [0, -0.16, 0.07]) for Reserve Marine 5041 and Reserver 5042, then Reserve Scout 5044 (Tim Gery 20:1x: "i want changed Reserve Scout too"). 16 rules. Also copied to `work/roc-20261125/t91/rules.json` so `stage_roc.py` gives the same file.
- Comes with the next dev model build (Models & music); a gameplay-only build does not change it. Not seen in a game yet.

## CM-32 / CM-33 / CM-34 Mosaic camo painted in 3D (3 December 2026, evening; WITHDRAWN 21:3x, see the hull fix below)

**The Mosaic (digital) blocks are now square and straight on the vehicle.** Osama 3 Dec 20:4x (#roc): "the digital camo is stretched and not straight. It should be straight".

- The old Mosaic sheets drew square blocks on the texture sheet, so on the hull the blocks came out slanted and bent.
- `pipeline/mosaic3d.py`: each texel takes the block of its own 3D point, projected along the face's main axis (sides: length x height, roof: width x length, front/back: width x height). Block 0.17 m, clumps of about 3 x 3 blocks; colours = Default sheet x multiplier (base, light green, slate, dark), so weathering, rivets and panel lines stay. Only texels that were camouflaged on the old Mosaic sheet change (wheels, tyres, glass and gun parts stay).
- Run on the CM-34 hull (shared by CM-32/33/34): `m_roc_cm34_static_tex0/1/2@Mosaic` (Arsenal) and `m_roc_cm34_lo_static_tex0/1/2@Mosaic` (battle and LODs). Same 3D points, so Arsenal and battle match.
- Staged in `work/roc-20261125/stage`; the old 6 files are in `work/roc-20261125/pre_mosaic3d/`. Ships with the next Models & music build. Offline renders only; not seen in a game yet.

## F-5E with the vanilla F-16's weathering, option A (3 December 2026, evening; staged, no build)

**The F-5E keeps its camo and gets the F-16's grime and wear.** Osama 3 Dec 20:4x (#roc): "take the material textures from the vanilla F-16 and put it on the F-5E tiger"; 20:51: "A".

- The two planes' UV layouts differ, so the F-16 sheets can't be used as they are. `pipeline/f5e_f16_weathering.py` takes the F-16 grime layer (vanilla export `F16_1_BaseMap`, panel lines blurred out) and multiplies it, tiled, into `m_roc_f5f_static_tex0`; the battle sheet `m_roc_f5f_lo_static_tex0` is the same image at 1024.
- Finish (metal/gloss), bump maps and markings unchanged, as in the approved preview. The red stars stay until Osama decides.
- Staged in `work/roc-20261125/stage`; old files in `work/roc-20261125/pre_f5e_f16/`. Ships with the next Models & music build. Offline renders only.

## CM-32 / CM-33 / CM-34 Arsenal hull mapping fix (3 December 2026, night; staged, no build)

**The Arsenal hulls now use the seller's own mesh and mapping, so the texture and digital camo sit straight on the plates.** Osama 3 Dec 20:3x-21:2x (#roc): "the textures on the side seem stretched across through the middle. Kind of bent", "the whole texture is not mapped right", then "Option 1" (the seller's CM-34 hull and mapping).

- Cause: the Arsenal `.fam` hulls (sheet `m_roc_cm34_static_tex0`, 18,248 triangles) bent the seller's texture layout: side plates merged, camo blocks slanted, curved lines down the side. The battle hulls (4,978 triangles = the seller's `cm34.glb` hull, same UVs) were right.
- `pipeline/cm3x_hull_from_battle.py`: each Arsenal `.fam` (CM-34, CM-32, CM-33) gets its battle hull sub-mesh (same game space, checked by bounding box), renamed to the Arsenal sheet. Run on `work/roc-20261125/stage/UserData/FAModels` and `work/roc-quality-1202/out/fam`; originals in `pre_hullfix/` beside each.
- The 3D Mosaic repaint above is withdrawn (the 6 original `@Mosaic` files are back in the stage); with the right mapping the seller's MAISAIKE sheet is straight as it is.
- Ships with the next Models & music build. Offline renders only.

## F-5E back to the Rafale-style finish (4 December 2026; staged, no build)

**The F-5E's F-16 weathering (option A, 3 December) is withdrawn. Its two colour sheets are back to the French-preview (Rafale) finish it had before.** Osama 4 Dec: "you added the wrong F-5 build, you need to revert the materials to what we had before, the rafale style".

- `m_roc_f5f_static_tex0.fat` and `m_roc_f5f_lo_static_tex0.fat` in `work/roc-20261125/stage` are copied back from `work/roc-20261125/pre_f5e_f16/` (md5 6e240aa3 / 10f2e241). The finish (metallic 0.40, smoothness 0.55), bump maps, markings and F-16 donor glass were not changed by option A and stay.
- The weathered sheets are kept in `work/roc-20261125/f5e_f16_weathered_0412/`. `pipeline/f5e_f16_weathering.py` stays as a record; do not rerun it.
- Ships with the next Models & music build.

## M41D Arsenal mapping fix and Taiwan v2 tinted windows (5 December 2026, night; staged, no build)

**The M41D Arsenal model is back on the seller's mesh, so its camo, side text and road wheels are no longer stretched. The four Taiwan v2 models have strongly tinted windows.** Osama 5 Dec 00:2x: "the m41 textures are stretched like the ifv we did the cm 32 the other day, mid hull is stretched one way, and the wheels have lines through them"; 00:3x: "we should tint these windows, since the inside is empty", "we should tint all of them strongly".

- **M41D cause:** the 2 Dec quality pass (`work/roc-quality-1202/sub`) subdivided the Arsenal mesh (5,974 -> 27,554 triangles), and the subdivision smoothed the seller's UVs across seams. The battle model (`m_roc_m41d_lo_static`) kept the seller's mesh and mapping and was right.
- **M41D fix:** the stage `m_roc_m41d_static.fam` is the seller conversion again (`work/roc-20261125/veh/models`, md5 bde88eef); textures and `.mat.json` unchanged (same sheet names and UV layout). The subdivided file is in `work/roc-20261125/pre_m41fix_1205/`.
- The same quality pass also subdivided CM-11, CM-12, CM-21, CM-32, CM-33, Antelope, HF-IIE, Kung Feng VI, Land Sword II, M110A2, M60A3, MTWV, TB2000 and Tien Kung III. Not checked one by one yet.
- **Tint:** `pipeline/tw_v2_glass_tint.py`. Window glass (triangle centre above 1.5 m; all glass on TK-III and KF-VI) becomes an opaque, glossy (smoothness 0.95, metal 0) smoked blue-grey, linear 0.025 / 0.033 / 0.042 (about sRGB 44 / 51 / 57). Lamp covers stay clear glass. Old set in `work/tw-models-1204/basic_pre_tint_1205`.
- Ships with the next Models & music build. Offline renders only.

## Land Sword II v2 and HF-IIE v2 at full seller detail (5 December 2026, night; staged, no build)

**Both models now keep every part at the seller's full detail. Only the absurdly dense tyre tread and one chrome part are trimmed.** Osama 5 Dec 01:0x: "woah the Landsword 2 is messed up, we might need to keep it really high poly, all of htese models"; then "1 million is still too high but let's take it a step at a time".

- **Cause:** the seller's tyres are sculpt-dense (Land Sword II: one 2.2M-triangle tyre mesh; HF-IIE: four tyre meshes of 0.37-3.0M plus a 2.4M chrome part). The 4 Dec export cut the whole Land Sword II by one ratio (350k / 2.73M = 13 %), so the body, pods and bed lost most of their shape. It also switched off the seller's subdivision on three HF-IIE parts.
- **Fix:** `pipeline/tw_v2_blend_export.py` with `CAP=60000 KEEPSUB=1`: parts over 250k triangles are cut to 60k each; everything else is exported as the seller made it, subdivision kept. Land Sword II 565,699 triangles (was 356k), HF-IIE 1,125,557 (was 451k). Tien Kung III (14.7k) and Kung Feng VI (15.0k) were already at full seller detail.
- Same glass, layers and window tint as before (`tw_v2_ownskin.py`, `tw_v2_glass_tint_hd.py`). Old set in `work/tw-models-1204/basic_pre_hd_1205`.
- Next step agreed with Osama: bring HF-IIE down from about 1M once the look is confirmed.
- Ships with the next Models & music build. Offline renders only.

## Cheetah 105 from Shawn's Cloud Leopard 105 D2 files (9 December 2026; staged, no build)

**The Cheetah 105 card (`tools/roc/cheetah105_1209.py`) has its own model: Shawn's Cloud Leopard 105 D2, with the 5-step layer pass on its own Armory sheets and three paint options: Default, Dust and Mosaic.** Shawn1989 9 Dec 15:2x (#roc): "Use the model in this link for Cheetah 105 ... Enhance the textures by the same ways Osama did for other FA models. Add 3 paint scheme in the folder as options."

- **Source:** Shawn's Drive folder (3 FBX + 3 .blend + textures), in `work/cheetah105-model-1209/src`. The model is built on our CM-34 Arsenal .fam (hull, wheels and turret parts use `m_roc_cm34_static_tex0/1/2`), plus a new barrel, hull add-ons, turret armour, RWS and M2.
- **One mesh for all three schemes:** the Mosaic file moves 11,136 hull and 9,408 barrel triangles to their own "V24" sheets; the vertices are otherwise identical. `cheetah105/bake_v24.py` bakes the Default and Dust paint of those triangles into the V24 layout (numpy rasteriser, Default UVs sampled per texel). The Mosaic file's mesh carries every scheme, and a paint option only swaps textures.
- **Conversion:** `blend2glb.py` from a copy of the .blend in its own folder (its relative paths otherwise find the Mosaic originals), then `famconv.py --length 8.505` (1:1 with the CM-34: wheel height 2.219 vs 2.226 m). Arsenal 164,848 triangles (full detail); battle cut to 40,117 with `lod2.py`; LODs 23,954 / 14,605. Yaw 180 in `roc-models.json`, as the CM-34.
- **`cheetah105/post_fam.py`:** the Arsenal model's CM-34 parts use the shared CM-34 Arsenal sheets (their look5 layers and Dust / Mosaic files), as the CM-32 does. Battle keeps its own 1024 copies, because the CM-34 battle UVs differ. M2 colour alpha: gun MASK 0.5, ammo belt OPAQUE.
- **Paint:** `cheetah105/schemes.py` writes `@Dust` / `@Mosaic` for every own sheet at the converted size (LANCZOS). Barrel and hull17 come from Shawn's `@Dust` / `@Mosaic` files; V24 from the bake (Dust) or his Mosaic sheets; turret armour from his three files; battle CM-34 copies from the CM-34's own scheme files. `paint-schemes-roc.json`: `ROC Cheetah 105` = Dust, Mosaic.
- **Layers:** the same 5-step bake as the ROC ground models (`vanilla_look.py`, `vanilla_mask.py`, `normal_bake.py`: the 1 Dec Vengeance versions, same EDGE / BEVEL / AO settings), on the 5 own Arsenal sheets x 3 schemes. It ran on the deck CPU (`work/look5/cheetah105/run_local.sh`), because Vengeance had Broken Arrow open, then `post_local.sh` (mkmask, lighten, blendn, .fat). Arsenal only; battle textures as converted.
- Ships with the next Models & music build (dev only). Offline renders only; not seen in game.

## CM-11 ERA model on the ERA option (9 December 2026; staged, no build)

**When the CM-11 Brave Tiger loadout has the ERA option, the tank shows Shawn's ERA model.** Shawn1989 9 Dec 19:2x (#roc): "Add this model to the CM-11 Brave Tiger Era option ... When upgrading to Era version. Can switch to the model."

- **Source:** Shawn's Drive folder (`CM-11 ERA.blend`, FBX, textures), in `work/cm11era-1209/src` (`pipeline/cm11era/dl.py`). The file is our 5 Dec CM-11 Arsenal export plus a 10,433-triangle ERA kit on one 1024 sheet (`m_roc_cm11_armor_tex1`).
- **Fit:** `blend2glb.py` + `famconv.py` (no scaling) put the hull at our staged CM-11 exactly: 0 of 49,121 hull vertices off at 1 mm (`cm11era/cmp.py`).
- **Models** (`cm11era/build_era.py`): the staged CM-11 .fams + the ERA kit. Arsenal 61,342 triangles; battle 51,523; LODs 30,355 / 16,389. The ERA kit is cut with `lod2.py` to 5,925 / 5,067 / 4,473 (battle cull drops pieces under 6 cm: bolts).
- **Textures:** hull parts keep the CM-11's own sheets. The ERA Arsenal sheet (upscaled to 2048) gets the same 5-step bake as the ROC ground models (`work/look5/cm11era`, deck CPU). Shawn's `_n_s` map is edge wear, so smoothness is the CM-11's flat 24. Battle uses a 512 copy.
- **Colour match** (Shawn 9 Dec 19:41: "The color/brightness/hue of ERA look a bit different from the hull and turret"): `cm11era/match_colour.py` moves the ERA sheet's CIE Lab mean and spread to the CM-11 hull sheet's, both before the layer bake and measured at the texels the meshes use. Lightness was 50 on the ERA vs 23 on the hull; after: 22.8 / a 0.5 / b 3.7 (hull 23.0 / 0.5 / 3.7). Then the bake and battle copy were redone.
- **PBR and 3 more bricks** (Shawn 10 Dec 02:4x, in-game screenshots: "PBR textures don't match the Hull and turret's, such as the reflective affects and the normal channel ... add more ERA on the front hull"): measured at used texels, shipped hull (`roc-quality-1202/out/png` tex1) vs ERA: metal 78 vs 8, smoothness 142 vs 30, AO 202 vs 229, ERA normal broken (R spread 81). `cm11era/fix_pbr.py` rebuilds the ERA set: colour Lab-matched to the shipped hull (the 9 Dec match used the pre-quality sheet), metal and smoothness from Shawn's edge-wear map + lightness histogram-matched to the hull, AO mean/spread matched, normal = Shawn's map + lightness detail. After: metal 77 / smoothness 142 / AO 202, normal spread 35/32 (hull 25/39). `cm11era/add_bricks.py`: +1 brick at the +X end and +2 at the -X end of the rear glacis row (his marks, matched to a render from his angle), copies of the row's end bricks with their 4 bolts. Arsenal 61,564 tris; battle 51,553; LODs 30,357 / 16,419.
- **Shine fix** (Shawn 11 Dec 08:39, in-game screenshot: "Era texture still not match the main body, especially the reflection value"): measured at used texels, the 10 Dec means matched (smoothness 128 vs hull 140) but the hull's smoothness is an even grunge level that ignores the paint (correlation with lightness -0.19) while the ERA's followed it (0.88): black camo matte, light panels glossy. The bake AO also left 15% of ERA texels as flat grey bricks (~110). `cm11era/fix_shine.py`: smoothness = the hull's own grunge patch, quantile-matched to the hull (after 140, p10/p50/p90 95/145/178 vs hull 94/146/178; correlation with paint -0.02); AO = 9 px median, at least 200. Colour, metal and normal kept: a hull-like dark-paint metal driver turned the ERA's near-black camo into a black mirror in the render. Old masks in `work/cm11era-1209/pre_shine_1211`. Arsenal + battle masks; needs a Models & music build.
- **Switch:** `roc-models.json` `ROC CM-11` has `variants` = option `ROC CM-11 ERA` (option 28033 in 0.9.12-dev.4) -> `m_roc_cm11era_*` (FAModels `OptionVariants.cs`, as the ZTZ-99B). Finished set in `roc-20261125/cm11era`, copied by `stage_roc.py`.
- **Also fixed:** `roc-models.json` had no `ROC Cheetah 105` entry (8381688a staged its files only), so the Cheetah 105 would have kept its stand-in model. Added.
- Offline renders only; not seen in game. Needs a Models & music build.

- **10 Dec fix, CM-34 parts upside down** (Shawn 10 Dec 02:5x in-game screenshot: "Wrong Texture/UV on the hull and wheels", "Incorrect Shades on the hull"): Shawn built the model on our 5 Dec FBX export (`work/roc-fbx-shawn-1205`), whose CM-34 PNGs are the vertical flip of the sheets the game loads (mean abs diff 0.0 flipped, 10.6-17.9 as is). `cheetah105/vflip34.py` flips V (FAM v' = -v - 1) on every CM-34-textured submesh of the Arsenal, battle and LOD .fams in `roc-20261125/veh/models` (pre-flip copies in `work/cheetah105-model-1209/pre_vflip_1210`). `cheetah105/stage_unpack.py` decodes a staged .fam's textures for renders. Tyres, rims and hull panels now render right.

- **10 Dec, CM-34 finish + icon + card** (Shawn 02:5x: "Too plain, no metalic and reflective effects", "enhance the textures by similar ways for CM-34. Then create units icon and unit cards"): `cheetah105/match34.py` gives the own Arsenal sheets (tex0, 1, 2, 9, 12) the CM-34 hull sheet's finish, measured at used texels: metal, smoothness and AO matched in distribution (V24 smoothness was 2/255, CM-34 140), detail normal where flatter than the CM-34; shared by the three schemes; old masks/normals in `work/cheetah105-model-1209/pre_match34_1210`. Icon `FA_PLA_VEH_ROC_CHEETAH105` (`work/roc-20261125/icons/roc_icons.py cheetah105`), card `FA_ROC_VEH_CHEETAH105-Portrait` (cards pipeline, FIXED camera, YAW 180, as the CM-34), set in `tools/roc/cheetah105_1209.py`.
- **11 Dec fix, spots and shadow** (Shawn 11 Dec 01:51 #roc, two in-game screenshots: "Fix the strange spots and shadow on the hull and turret"): `match34.py` stretched the look5 bake AO, with its sampling specks, to the CM-34's AO spread, so the specks went near-black (the hull-side mottle). It also drove metal and smoothness half from paint lightness and added a detail normal from paint lightness, which tilted whole panels (the dark turret shading). `cheetah105/clean34.py` rebuilds the 5 own sheets' masks and normals: AO = look5 AO with a 5 px median and a light stretch (darkest 150); metal and smoothness = the 10 Dec values blurred 9 px at half contrast (same mean, so the shine stays); normal = the look5 normal. `cheetah105/render_full.py` is `render_fam_alpha.py` plus AO and normal maps; the plain renderer ignores both, which is why the 10 Dec renders hid the specks. Old files in `work/cheetah105-model-1209/pre_clean34_1211`. Arsenal model only; needs a Models & music build.
- **11 Dec fix 2, front cheek shadow** (Shawn 11 Dec 08:2x #roc, two in-game screenshots: "very strange shadow on both front side armor"): the turret sheet tex9 is laid out mirror-symmetric, but the look5 bake left smooth normal-map streaks on one side only: on the +x cheek plate (mean tilt 14 deg; its Default/Dust colour baked 11-15 levels darker; smoothness 123 against 147 on the other cheek) and on the -x front plate beside the cheek. `cheetah105/cheek_mirror.py` copies the mirror texel (normal X flipped, mask, Default and Dust colour) where one side's low-frequency tilt is over 6 deg and 4 deg above its mirror: 48,198 texels (2% of the sheet), right-cheek tilt 14 -> 2.5 deg. Mosaic colour kept. Old files in `work/cheetah105-model-1209/pre_cheek_1211`. Arsenal model only; needs a Models & music build.

## ROCLT model and Cheetah 105 battle sheets (11 December 2026; staged, no build)

**ROCLT (the M41D's +40 option, unit 5077) has its own model. The Cheetah 105's battle-model hull sheets are rebuilt. Both are staged for the next Models & music build.**

- **ROCLT (Shawn1989, #roc):** the seller M41D hull (`x/M41D/FBX_x/M41D_low.fbx`) + the vanilla BA M1A1 HC turret, M2 and loader's M240 (`US_M1A1HC`, extracted with `vanilla-export-20261123/extract.py` and `build_blend.py`) at 93.5% (turret 3.15 m wide, hull 3.29 m), on the hull centre line, + 14 ERA tiles on the upper glacis.
  - Paint: `tools/roc/roclt_camo.py` bakes the M1A2T woodland method (3D noise, 0.8 m pieces, brown 30% / slate 40% / green 30%) in the M41D hull's own paint colours into the turret atlas and an ERA swatch; turret and ERA take the hull's metal 0.475 / roughness 0.51. The ROCLT hull sheet is the M41D's without the two side stencils.
  - Build: `pipeline/roclt_kitbash.py STEM 0.935 <camo dir>` with `EXPORT=x/roclt/roclt.glb`, then `finish_one.sh roclt 8.36 40000 30000`: 26,360 triangles (battle 26,360, LODs 16,027 / 11,157). The M2/M240 normal maps came in as Unity AG packing (fully tilted) and are flat. Battle textures cut to the MBT budget (18.7 -> 3.7 MB). No yaw or scale: the gun is on +Z like the M41D.
  - Stand-in: US_M1A1HC (firing points of the M1A1 HC: main gun, coax, commander M2, loader M240). The model is static, as every ROC vehicle.
- **Cheetah 105 battle sheets (Tim Gery, #roc: hull near black in battle, fine in the Scene Editor):** the battle model's tex12/tex2 masks were empty (AO 0). `pipeline/cheetah105/lo_from_full_1211.py` rebuilds them from the Arsenal sheets; `stage_roc.py` runs it after staging.

## Infantry face variants (12 December 2026)

**Shawn1989's 6 heads are on the ROC Infantry body as `roc_infantry_f1` to `f6`, mixed with the current head over the 12 cards that use that body. Details, card list and method: `pipeline/infantry/faces/README.md`.**

## Document change log

- 2026-11-25 03:4x PST (America/Los_Angeles) — T91 rifle converted; recipe and first grip offset.
- 2026-11-25 04:4x PST (America/Los_Angeles) — 16 ROC vehicle/aircraft models converted overnight; pipeline and card links recorded.
- 2026-11-25 10:4x PST (America/Los_Angeles) — 6 ROC infantry bodies rigged with LODs; add-on body rules and FAModels ROC range recorded.
- 2026-11-25 11:2x PST (America/Los_Angeles) — SF Scout recoloured to ROC camo; SF Section waits for ROC SF2.
- 2026-11-25 13:5x PST (America/Los_Angeles) — SF Scout camo rebuilt from real ROC fabric; SF 1 arm-fit fix (shape keys); matte previews.
- 2026-11-26 02:51 PST (America/Los_Angeles) — AH-64E, F-CK-1, C-130HE and Chung Hsiang II converted; Antelope textures replaced; stage includes infantry and T91.
- 2026-11-26 03:11 PST (America/Los_Angeles) — M60A3 TTS converted; canopy glass fixed on 4 aircraft; LOD material files; Armory texture budget on 13 models.
- 2026-11-26 12:54 PST (America/Los_Angeles) — F-16A and Mirage 2000-5 converted; Mirage second skin as a paint scheme through a ROC paint add-on file.
- 2026-11-26 14:52 PST (America/Los_Angeles) — French-preview finish on all 7 ROC planes; vanilla F-16 glass on the 5 fighters.
- 2026-11-26 20:11 PST (America/Los_Angeles) — Hsiung Feng IIE converted and weathered; card 5048 added.
- 2026-11-26 20:30 PST (America/Los_Angeles) — Hsiung Feng IIE weathering made lighter (Shawn).
- 2026-11-26 22:08 PST (America/Los_Angeles) — Hsiung Feng IIE: dark tinted cab glass and optional Woodland camo (paint scheme); size question recorded.
- 2026-11-27 00:05 PST (America/Los_Angeles) — CM-12 converted from Shawn's file; CM-26 removed from the ROC stage.
- 2026-11-27 00:33 PST (America/Los_Angeles) — EC225 converted and repainted in ROC SAR colours; 5 new cards noted.
- 2026-11-27 01:06 PST (America/Los_Angeles) — New T91 model; Kestrel-1 model and 4 launcher hand rules.
- 2026-11-27 01:46 PST (America/Los_Angeles) — SF Scout = ROC SF 4 ghillie body with cut-out; AN/TWQ-1 card.
- 2026-11-27 01:50 PST (America/Los_Angeles) — SF 4 ghillie sleeves bent onto the arms; SF Section = ROC SF2 body.
- 2026-11-27 02:15 PST (America/Los_Angeles) — TK-III cab glass fixed; CM-34 Desert and Mosaic paint schemes.
- 2026-11-27 03:36 PST (America/Los_Angeles) — CM-33 removed; weathering on TK-III, TB2000, LSW2, CM-21, CM-22, EC225; CM-22/CM-21 woodland; CM-32 UV + 3 schemes; CM-21 opaque; PBR infantry atlases.
- 2026-11-27 03:59 PST (America/Los_Angeles) — CM-32 v3 (interior parts on the camo sheet, rubber tyres); preview tint fix; FBX + PNG pack for Shawn.
- 2026-11-27 04:13 PST (America/Los_Angeles) — Infantry atlas v2: skyline packing with tile growth; 7 bodies rebuilt.

- 2026-11-27 14:38 PST (America/Los_Angeles) — Vest torso weights (infantry, marines), JP shoulder press, Kestrel 75 %; test build roc6.
- 2026-11-27 15:15 PST (America/Los_Angeles) — Second and third in-game lists (CM-34 card, CM-32 rebuild, glass, M41D, CM-22, CM-11 normals, F-16V gear, EC225 roundel, streaks); test build roc7.
- 2026-11-27 18:46 PST (America/Los_Angeles) — In-game lists 4-5 (arm weights, Marine green, infjp body, CM-32/33/34 variants, roof camo, glass UVs, F-CK-1 windscreen, CM-11 shine); test build roc8.
- 2026-11-27 19:29 PST (America/Los_Angeles) — In-game list 6 queued (TK-III, LSW2, M41D, CM-11/12, MTV + crew bodies, EC225 emblem, UH-60M / AH-64E glass); no build.
- 2026-11-27 19:54 PST (America/Los_Angeles) — ROC card art (8 portraits) and the F-5E model for the F-5F card; no build.
- 2026-11-27 20:01 PST (America/Los_Angeles) — Patriot wheels and surface on HF-IIE and Thunderbolt-2000; no build.
- 2026-11-27 21:18 PST (America/Los_Angeles) — ASSC bodies, ROC Army grass-yellow camo, F-5E name, card art; test build roc10.
- 2026-12-03 20:13 PST (America/Los_Angeles) — Kestrel-1 model rules for Reserve Marine 5041 and Reserver 5042; no build.
- 2026-12-03 20:16 PST (America/Los_Angeles) — Kestrel-1 model rule for Reserve Scout 5044; no build.
- 2026-12-03 20:58 PST (America/Los_Angeles) — CM-32/33/34 Mosaic camo painted in 3D (straight blocks); staged, no build.
- 2026-12-03 21:03 PST (America/Los_Angeles) — F-5E with the vanilla F-16 weathering (option A); staged, no build.
- 2026-12-03 21:33 PST (America/Los_Angeles) — CM-32/33/34 Arsenal hulls from the battle (seller) mesh; 3D Mosaic repaint withdrawn; staged, no build.
- 2026-12-04 23:36 PST (America/Los_Angeles) — F-5E F-16 weathering withdrawn; Rafale-style sheets restored in the stage; no build.
- 2026-12-05 00:30 PST (America/Los_Angeles) — M41D Arsenal back on the seller mesh (stretch fix); Taiwan v2 windows strongly tinted; staged, no build.
- 2026-12-05 01:13 PST (America/Los_Angeles) — Land Sword II v2 and HF-IIE v2 rebuilt at full seller detail (only tyre tread / chrome cut); staged, no build.
- 2026-12-09 15:5x PST (America/Los_Angeles) — Cheetah 105 model from Shawn's Cloud Leopard 105 D2 files: one mesh for Default / Dust / Mosaic, look5 layers on its own Arsenal sheets; staged, no build.
- 2026-12-09 19:38 PST (America/Los_Angeles) — CM-11 ERA model (Shawn) shown on the ERA option via FAModels variants; Cheetah 105 entry added to roc-models.json; staged, no build.
- 2026-12-09 19:55 PST (America/Los_Angeles) — CM-11 ERA sheet colour matched to the hull (Lab transfer) and re-baked; staged, no build.
- 2026-12-10 03:05 PST (America/Los_Angeles) — CM-11 ERA PBR maps matched to the shipped hull sheet, 3 glacis bricks added (Shawn); staged, no build.
- 2026-12-10 03:50 PST (America/Los_Angeles) — Cheetah 105 CM-34 parts V-flipped to match the game sheets (5 Dec export was flipped); staged, no build.
- 2026-12-10 03:50 PST (America/Los_Angeles) — Cheetah 105 own sheets get the CM-34 finish; unit icon and card art; staged, no build.
- 2026-12-11 00:38 PST (America/Los_Angeles) — Cheetah 105 front cheek bake streaks repaired from the mirror side (Shawn); staged, no build.
- 2026-12-11 00:46 PST (America/Los_Angeles) — CM-11 ERA smoothness and AO rebuilt to match the hull's even shine (Shawn); staged, no build.
- 2026-12-11 04:07 PST (America/Los_Angeles) — ROCLT model staged (Shawn); Cheetah 105 battle hull masks rebuilt (Tim); staged, no build.
- 2026-12-12 05:55 PST (America/Los_Angeles) — Infantry face variants: Shawn's 6 heads as roc_infantry_f1-f6, mixed over 12 cards; stage_roc.py stages body face textures (Shawn1989).

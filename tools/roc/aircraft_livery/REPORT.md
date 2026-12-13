# ROC aircraft on vanilla models with ROC liveries (review stage)

**Summary.** random23333 asked in #roc (13 Dec 2026) for the six ROCA JAB & ROCN LCC aircraft to use vanilla Broken Arrow models with ROC liveries from the attached reference sheets. Each aircraft now has a new 2048 × 2048 colour atlas made from its vanilla atlas. The vanilla textures are not changed: the new files are separate `FA_ROC_*` textures, applied only to the ROC units by the existing MirrorSkin config, the same route as the ROC M1A2T camo. Nothing is in the mod or the repo yet. Unit data, weapons and stats are not touched. All images are Blender preview renders of the vanilla meshes with the new textures, not in-game screenshots.

---

## What is staged (`stage/`)

- `UserData/FreedomArrow/FA_ROC_{F16A,F16V,UH60M,AH1W,CH47SD,OH58D}_ALBEDO.png`: the six liveries (RGBA, vanilla alpha kept).
- `UserData/FreedomArrow/mirror-skins.json`: the current `codex/development` file (8173adf0) plus six new `"all": true` entries. `mirror-skins.ROC-air-entries.json` holds only the six new entries.
- `previews/FINAL_*.png`: left, right and 3/4 renders of each aircraft.

| Unit (row) | Model after | Model before | Vanilla atlas used | MirrorSkin prefix (exclude) |
|---|---|---|---|---|
| ROC F-16A (5015) | vanilla F-16C Fighting Falcon, `US_F16block52` (Stryker Cavalry unit 285) | native `FA/USRU/rocf16a` (FAModels `m_roc_f16a_*`) | `F16_1_BaseMap` (`US_F16 1`) | `US_F16` (`_Glass`) |
| ROC F-16V (5014) | vanilla F-16V Viper, `US_F16block70` (Stryker Cavalry unit 284) | native `FA/USRU/rocf16v` | `F16_1_BaseMap` (shared with the F-16C) | `US_F16` (`_Glass`) |
| ROC UH-60M (5024) | vanilla UH-60M Blackhawk, `US_UH60M` (unit 81) | native `FA/USRU/rocuh60m` | `UH_60_M_UH-60M_BaseMap` (`US_UH60M`) | `US_UH60M` (`_glass`) |
| ROC AH-1W (5057) | vanilla AH-1W Supercobra, `US_AH-1W Super_Cobra` (unit 87) | native `FA/USRU/rocah1w` | `US_AH1W_VMtl458_1_BaseMap` (`US_AH-1W 1`) | `US_AH-1W` (`_Glass`) |
| ROC CH-47SD (5031) | vanilla CH-47 Chinook, `US_Ch47` (unchanged) | same | `CH47_Base_Color1` (`CH47 1`) | `CH47 ` (`GLASS`) |
| ROC OH-58D (5030) | vanilla OH-58D Kiowa Warrior, `US_OH58Kiowa` (unchanged) | same | `US_OH58Kiowa_1_BaseMap` (`US_OH58Kiowa 1`) | `US_OH58Kiowa` (`_glass`) |

Source: `units_assets_all_1645fd571438db658efed11f2b078e94.bundle` (deck game copy, 29 Oct), prefabs under `Assets/Resources_moved/ModelPrefabs/{Aircraft,Helicopters}/`, materials under `Assets/Models/US/{US_F16,US_UH-60M,US_AH_1W,US_CH47_2024,US_OH58KIOWA}/`. LOD0 meshes: `F_16C`/`F_16V` + `closed`/`open`, `US_MH60`, `AH1W`, `Chassis`, `Kiova_base`; LOD1/2 are the `02_`/`03_` meshes of each and use the same atlas (checked in LOD1 renders).

## Liveries

| Unit | Base colour | Markings (nose to tail, left side) |
|---|---|---|
| F-16V | #5E666E | low-vis roundel aft of the wing root (both sides); fin 6727 in #2A3038 (both sides); low-vis wing roundel top left and bottom right (position is a guess on the sheet) |
| F-16A | #8B898B, upper surfaces #636363 | the mod's current F-16V livery recreated: white-sun grey roundels (fuselage both sides, both upper wings), fin red-sun art and badge cut from the current texture, serial 6653 |
| UH-60M | #4B4B3A | 911 on the engine cowling; tail boom roundel, 陸, 軍 |
| AH-1W | #3B403A | tail boom roundel, 陸, 軍, 551; fin badge |
| CH-47SD | #4A4C42 | 陸, 軍, roundel, 7303 on the lower fuselage side |
| OH-58D | #3E433C | tail boom roundel, 陸, 軍, 630; fin badge |

- 陸 is nearest the nose on both sides; digits read left to right on both sides. Each side is drawn separately and the tool counts decal texels that the other side's triangles also use. Every staged decal has 0 such texels except the AH-1W roundels (191 and 192 edge texels), where a mirror image looks the same. A few OH-58D boom texels (7–57 per marking, under 1.2%) also sit on a small surface that does not face the side.
- Vanilla US markings removed: UNITED STATES ARMY and U.S. ARMY text and emblems, MARINES, US stars, the AH-1W nose snake art and engine spade, the F-16 tail code (SP, AF 92 901), the blue fin stripe and the wing badges.
- Method (`scripts/paint.py`, one JSON spec per unit in `specs/`): painted texels keep their vanilla brightness ratio (panel lines, dirt, shading) under the new colour; markings are projected along the view onto the visible surface only (depth test).

## Not done or needs a decision

- **Not tested in game.** The renders use Blender lighting, not the game's shader.
- **Fin flash:** none of the reference sheets show one on these aircraft, so none was added.
- **Army Aviation fin badge** (AH-1W, OH-58D): simplified placeholder art (gold wreath, wings, star), not the official emblem.
- **AH-1W:** the boom strip at about 3.0–3.35 m behind the origin uses mirrored UVs, so 陸軍 there would read backwards on one side. The row is about 1.1 m further aft than in the photo.
- **CH-47SD:** the upper fuselage side shares texels with the roof, so markings there also showed on the roof. They sit on the vertical lower side instead (about 1.2 m up).
- **F-16V:** the lower wing surfaces share texels left and right, so the "bottom right" roundel shows under both wings.
- **F-16A serial:** kept 6653 from the current livery, as asked. The reference sheet says F-16A uses the F-16V scheme with a new serial; Tim can choose.
- **Skipped:** UH-60M small square marking and tail-pylon text, and AH-1W/OH-58D small fin text (the sheets say they can be skipped).
- **Paint button:** for these ROC units every vanilla paint scheme (`US_F16 1..8` etc.) shows the ROC livery. The UH-60M `UH-60M Base Color N` materials use another layout and do not match the prefix.
- **Game version:** the atlases come from the deck copy dated 29 Oct. Before integration, confirm the live units bundle still has these atlases (same bundle name); if not, re-run `scripts/extract.py` and the specs.

## Integration steps (not applied; models need a Models & music build)

1. Copy the six PNGs and `mirror-skins.json` to `mod/source/UserData/FreedomArrow/`. `package.py` ships `FA_ROC_*.png` in dev and test builds only and removes `ROC ...` MirrorSkin entries from releases.
2. Take ROC F-16A, F-16V, UH-60M and AH-1W off their FA models. Removing them from FAModels `models.json` alone is **not enough**. `native_hook.model_step` compares against the native set's stamp entry when a name is missing, so those units would stay native. They must also come out of `native-map.json` and `stamp.json` in the newest native set (now `work/native-sets/0.2.168`), or the next set build must leave them out.
3. No `units.json` change: their rows already point at the vanilla prefabs, and stats, weapons and the F-16A portrait stay as they are.

## Round 2 fixes (random23333, 13 Dec 02:1x)

- **F-16A / F-16V:** fin serials moved to the middle of the fin (F-16V 6727 at about 5.55 m aft, 3.95 m up; F-16A 6653 below the badge and red-sun art, all moved toward the fin centre). F-16V serial is now light grey #E0E3E6.
- **All helicopters:** the right side now reads left to right in the same order as the left side ("roundel 陸軍 551", "roundel 陸軍 630", "roundel 陸軍", "陸軍 roundel 7303"). `paint.py` mirrors the left row's spacing about its midpoint (`"rows"` in the spec). This overrides the reference sheets' 軍陸 note, as asked. AH-1W row moved 0.15 m further aft so the new right-side layout also stays off the mirrored strip (0 shared texels).
- **CH-47SD:** Army Aviation badge (roundel over a gold wreath with crossed white weapons, simplified art) on both sides of the aft rotor pylon.
- **OH-58D:** fin badge moved down to mid-fin (2.0 m up).
- **UH-60M:** large weathering blotches removed (`"flatten"`: paint divided by its local level over about 14 texels; panel lines kept). Base is a uniform #4B4B3A.
- **AH-64E (new):** vanilla AH-64E Guardian `US_AH64E` (Special Operations Forces unit 270), atlas `US_AH64_longbow003_AH_64_Green_BaseMap` (material `US_AH_64_Green`) → `FA_ROC_AH64E_ALBEDO.png`, base #45463C. 818 on the upper fairing below the mast, "roundel 陸軍" on the rear fuselage, low-vis #3A3C38 fin badge and "AH-64E". MirrorSkin prefix `US_AH_64` (exclude `_Glass`). ROC AH-64E (row 5000) already points at `US_AH64E`; its native address `FA/USRU/rocah64e` must also come out of the native set.

## F-5E scale check against the vanilla F-16 (measured model bounds, no change)

- Vanilla F-16C (`US_F16block52`) in game: 15.10 m long, 9.23 m span. Real F-16: 15.06 m, 9.45 m bare wing (USAF), so the game's F-16 is 1.003 / 0.977 of real.
- ROC F-5E (row 5013, key "ROC F-5F", native `FA/USRU/rocf5f`): 14.45 m long, 8.00 m span, Armory and battle model the same.
- Real F-5E: 14.45 m, 8.13 m (NAVAIR). At the F-16's ratios the target is 14.49 m and 7.94 m: the model is −0.3% in length and +0.8% in span.
- F-5E ÷ F-16 in game: length 0.957 (real 0.959), span 0.867 (real 0.860). Within 3%, no fix needed.
- If the unit is meant to be the two-seat F-5F (15.72 m), the model is 8.1% short. Its row name says F-5F and its HUD name says F-5E Tiger II.

## Round 3 fixes (random23333 fix sheets, 13 Dec 02:3x)

- **Helicopter order reverted:** the roundel (CH-47SD: 陸) is nearest the nose on both sides, so the right side reads "551 軍陸 roundel", "630 軍陸 roundel", "軍陸 roundel", "7303 roundel 軍陸". The round 2 `"rows"` mirroring is removed from the specs.
- **F-16V:** 6727 is 0.40 m tall (about 18% of the fin), centred 4.7 m aft and 3.5 m up (lower-middle fin, ahead of the rudder hinge), in a plain #454C53. Fuselage and wing roundels toned down to a #9AA2AA disc.
- **F-16A:** red-sun art 1.5 m tall (about 2x), anchored in the upper-rear corner with the flames forward and down; badge 0.46 m (1.5x) in the forward-middle; 6653 at the F-16V serial spot in #454C53; new blue #2A3C9A / white checker band, 2 rows of 34 squares, along the fin base (y 3.12–3.26 m).
- **OH-58D:** boom row shrunk to 0.14–0.16 m and moved to y 1.49 m (boom 1.28–1.70 m), starting at 2.17 m aft, right behind the engine fairing. Fin badge replaced by the white sun / gold wreath / crossed weapons badge, with small "OH-58D" and "80061" below.
- **AH-64E:** 陸軍 moved about 3 roundel widths behind the roundel (陸 at 4.62 m aft). 818 is on the front of the engine nacelle.
  - **UV limit:** the nacelle's left and right sides share one texture area, so normal digits would read backwards on one side. 818 is drawn exactly left-right symmetric (8, a plain bar for 1, 8), so it reads 818 on both sides. The 1 has no flag.
- **OH-58D:** about 2% of the 630 texels (bottom edge) are shared with the other side; not visible in the renders.
- **F-5E:** confirmed single-seat by random23333; no scale change.

## Round 4: AH-64E to the Hobby Master HH1226 guide (random23333, 13 Dec 02:5x)

- **818:** light grey, 0.20 m tall, on the side of the upper fairing just aft of the rotor mast, above the engine nacelle (4.5% of its texels at the lower edge are shared with the other side).
- **Roundel:** 0.42 m, on the rear fuselage just behind the nacelles (2.85 m aft, 1.85 m up).
- **陸軍:** light grey, 0.22 m, halfway between the roundel and the fin (5.55 and 5.85 m aft). It sits at 1.38 m, the middle of the tail boom there, which is lower than the roundel because the boom is only about 0.5 m tall at that point. 陸 is nearest the nose on both sides.
- **Top:** 陸 / roundel / 軍 across the upper fuselage behind the mast (1.8 m aft), and 818 behind them (2.18 m aft). Top-view markings ignore the rotor blades (`"yr"` height band), because the blades above that spot share texture with each other and showed the marking on all four.
- **Fin:** "AH-64E" and "10018" in #3A3C38 on the lower fin; the low-vis badge stays.
- No camo or shark mouth: plain ROCA olive #45463C.

## Round 5: AH-64E to the Hobby Master model photos (random23333, 13 Dec 03:1x)

Fuselage length used for the percentages: nose 5.4 m to tail 9.3 m aft = 14.7 m.
- **818:** 0.27 m (about 2% of length), upper half of the engine nacelle side, 0.75 m aft (37% of the nacelle from its front). The nacelle sides share texture, so the digits are drawn symmetric again (8, plain 1, 8).
- **Roundel:** 0.56 m (1.33x the round 4 size), 3.27 m aft (59%), 1.70 m up.
- **陸軍:** 0.21 m, 陸 4.70 m and 軍 4.98 m aft (67–69%), starting about 2.3 roundel widths behind the roundel. 1.36 m up, on the vertical side of the boom. At 1.5 m and above it sits on the boom's upper chamfer, which shows from above (the "extra 陸軍 on top"). 陸 is nearest the nose on both sides: left reads 陸軍, right 軍陸, matching the photo.
- Fin text and top group unchanged.

## Round 6: AH-64E final tweaks (random23333, 13 Dec 03:4x)

- **Roundel:** 0.56 m kept, moved aft and down off the nacelle trailing edge to 3.60 m aft, 1.45 m up (rear fuselage mid-height: 0.91–1.99 m there).
- **陸軍:** 0.39 m glyphs (70% of the roundel), Noto Sans CJK TC Light, light grey; 陸 4.75 m and 軍 5.17 m aft, 1.45 m up. Level: the boom's bottom edge in the model is horizontal (0.91 m from 3.6 to 7.6 m aft, measured from the side render).
- **818:** 0.24 m glyphs, tilted 5° to follow the nacelle's lower edge, which slopes down toward the tail (estimated from the side render). It is still the symmetric 8-bar-8 shape because the nacelle sides share texture; each side's tilt mirrors correctly.
- **Fin:** small low-vis roundel (#262824 disc, 0.22 m) above "AH-64E" (0.16 m) and "10018" (0.13 m), all darker #262824. They were missing because the tail rotor, which sits on the left of the fin, hid the fin in the projection. Fin markings now ignore parts outside the fin's x band (`"xr"` now also applies to occlusion).
- On the left side the tail rotor still covers the fin in a still render; with the rotor spinning in game it should show.

## Round 7: AH-64E fonts and fin (random23333, 13 Dec 03:5x)

- **陸軍:** 0.30 m glyphs (54% of the roundel, the ratio measured on the Hobby Master photo: roundel about 100 px, 陸 about 54 px), Noto Serif CJK TC Light (Ming style), light grey. 陸 at 5.17 m aft, so the gap to the roundel is 1.14 m (2.0 roundel widths). Baseline tilted 1.7°, rising toward the tail with the boom's bottom edge (about 0.84 m at 3 m aft to 0.96 m at 8 m aft, read from a gridded side render). Correction: round 6 said the boom bottom was level; that reading came from a silhouette scan that picked up another part.
- **818:** Liberation Sans Bold (Arial metrics), still the symmetric 8-bar-8 shape, 0.24 m, 5° tilt.
- **Fin:** small low-vis roundel (0.20 m), "AH-64E" (0.12 m) and "10018" (0.11 m) centred at 8.9–9.0 m aft, 2.15–2.55 m up: the gap between the two lower tail-rotor blades in their rest pose on the left side, and the middle of the fin on the right side.

## Round 8: AH-64E text angle (random23333 markup, 13 Dec 04:0x)

- Round 7's 1.7° tilt had the wrong sign (tail up). Both baselines now drop toward the tail on both sides: 818 1.8° (nacelle top edge), 陸軍 / 軍陸 1.7° (boom bottom edge), using the angles random23333 measured on the render. The decal is projected along x, so the angle in the side view is exactly the tilt given.
- Not done: aligning to the panel edges in UV space. The vertex data for those edges is noisy (antennas, fairings), so a fitted edge angle was not more reliable than the measured one. The tilt is applied in the side-view projection instead.
- 818 is still the symmetric shape on shared nacelle texels; each side's tilt mirrors correctly.

## Round 9: AH-64E text angle 4.0° / 3.5° (random23333, 13 Dec 04:0x)

- 陸軍 / 軍陸 4.0° and 818 3.5°, both dropping toward the tail on both sides, as requested.
- Check on the 2400 px side render: the boom's bottom silhouette, scanned every 0.1 m from 5.0 to 7.2 m aft, drops 1.7° toward the tail on both sides (0.737 m to 0.683 m). In the overlay (`previews/overlay_boom.png`) the 4° baseline is visibly steeper than that edge. The nacelle top edge could not be isolated cleanly from the fairing above it, so 818 has no measured reference.
- Open question for random23333: which edge the 3.5–4° reading follows. The round 8 file (1.7° / 1.8°) can be restored by changing the two `rot` values in `specs/ah64e.json`.

## Round 10: AH-64E text angle settled (random23333, 13 Dec 04:1x)

- **陸軍 / 軍陸:** back to 1.7° tail-down (parallel to the measured boom bottom edge, 1.68° left / 1.66° right), lowered from 1.45 m to 1.24 m, level with the lower half of the roundel. Both sides.
- **818:** the two dark nacelle stripes measured on the 2400 px render sit at 1.00 m and 1.55 m aft at every height from 2.40 to 2.70 m, so they are vertical. 818 is now upright and square to them (0° tilt); the round 7–9 tilts are removed.
- Overlay: `previews/overlay_r10.png`.

## Round 11: AH-64E fonts and colour (random23333, 13 Dec 04:1x)

- **陸軍 / 軍陸:** AR PL UKai TW (Kai / regular-script brush; Arphic Public License), copied from nixpkgs `arphic-ukai` into `fonts/`. Size, position and 1.7° unchanged.
- **818:** Rajdhani Bold (squared block digits, OFL; nothing DIN or Eurostile is installed on the deck), still the symmetric 8-bar-8 shape on the shared nacelle texels. Size and position unchanged; tilt 1.5° tail-down, so it runs parallel to the 陸軍 baseline. This replaces round 10's 0°.
- **Colour:** #B4BCC2 for both; the fin text stays #262824.
- Overlay `previews/overlay_r11.png`, clean close-up `previews/closeup_r11.png`.

## Round 12: helicopter text style (random23333, 13 Dec 04:2x)

- **AH-64E:** 陸 unchanged; 軍 moved 0.010 m down so its centre sits on the 1.7° line from 陸 (1.230 m at 5.50 m aft). Both characters are now cropped to the same vertical box (the ink box of "陸軍", `"vref"` in the spec), so they share one baseline and scale.
- **AH-1W, UH-60M, CH-47SD, OH-58D:** 陸 / 軍 in AR PL UKai TW with the same shared box, serials (551, 911, 7303, 630) in Rajdhani Bold, all #B4BCC2. Positions, sizes, angles and order unchanged. Roundels and fin badges are unchanged.
- F-16A and F-16V textures are byte-identical to the round 3 files.

## Round 13: one olive for all helicopters (random23333, 13 Dec 04:3x)

- Sampled from the vanilla `US_OH58Kiowa_1_BaseMap`: median of 272,372 texels on the OH-58D tail boom (3.6–4.6 m aft) and cabin side (±0.5 m, 1.3–1.9 m up) = **#393A31** (57, 58, 49); the interquartile median is the same.
- All five helicopters use base #393A31 (was AH-1W #3B403A, UH-60M #4B4B3A, CH-47SD #4A4C42, OH-58D #3E433C, AH-64E #45463C). Each texel keeps its vanilla brightness ratio, so panel lines and grime stay.
- AH-1W: blotches removed with the UH-60M settings (`flatten` radius 14, chroma tolerance 0.45).
- Markings, fonts, positions and marking colours are unchanged.

## Document change log

- 2026-12-13 02:05 PST (America/Los_Angeles) — First version: six ROC aircraft liveries on vanilla models staged for Tim's review (random23333 request in #roc).
- 2026-12-13 02:45 PST (America/Los_Angeles) — Round 2: fin serials, same reading order on both sides, CH-47 pylon badge, OH-58D badge lower, UH-60M blotches removed, AH-64E added, F-5E scale check.
- 2026-12-13 03:15 PST (America/Los_Angeles) — Round 3: fix sheets applied (helicopter order reverted, F-16 fin layouts, OH-58D boom row and badge, AH-64E serial and spacing).
- 2026-12-13 03:35 PST (America/Los_Angeles) — Round 4: AH-64E markings to the Hobby Master guide.
- 2026-12-13 04:00 PST (America/Los_Angeles) — Round 5: AH-64E markings to the Hobby Master model photos.
- 2026-12-13 04:25 PST (America/Los_Angeles) — Round 6: AH-64E roundel, 陸軍 size and font, 818 tilt, fin markings.
- 2026-12-13 04:45 PST (America/Los_Angeles) — Round 7: AH-64E 陸軍 size, gap, tilt and serif font; 818 font; fin markings centred.
- 2026-12-13 05:05 PST (America/Los_Angeles) — Round 8: AH-64E text baselines tilted tail-down (sign fix).
- 2026-12-13 05:20 PST (America/Los_Angeles) — Round 9: AH-64E text tilt 4.0°/3.5° with render edge check.
- 2026-12-13 05:35 PST (America/Los_Angeles) — Round 10: AH-64E 陸軍 1.7° and lowered; 818 upright to the nacelle stripes.
- 2026-12-13 05:50 PST (America/Los_Angeles) — Round 11: AH-64E Kai 陸軍, block-digit 818, #B4BCC2, 818 at 1.5°.
- 2026-12-13 06:05 PST (America/Los_Angeles) — Round 12: AH-64E 軍 on the 陸 baseline; Kai / Rajdhani / #B4BCC2 text on all helicopters.
- 2026-12-13 06:20 PST (America/Los_Angeles) — Round 13: unified helicopter olive #393A31; AH-1W blotches removed.

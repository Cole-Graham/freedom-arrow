# ROC (ROCA JAB & ROCN LCC) vehicle model scale audit — draft for Tim

**Summary.** Vanilla Broken Arrow vehicles are modelled at real size (1 game unit = 1 m). On length, 4 of the 5 baselines are within 3.3% of the published figure. Most ROC tanks and tracked vehicles match within 3% on length. The problems are on the trucks and launchers: three Armory models are a different size from their battle model (up to 21%), and some wheeled vehicles are too wide. No model files were changed.

---

## Method

- **ROC models:** the staged `.fam` files in `build-inputs/roc-stage/UserData/FAModels`, with the `scale` from `tools/roc/models/roc-models.json` (codex/development `8173adf0`). Both the Armory model (`file`) and the battle model (`battle`) were measured.
- **Vanilla models:** read only the needed prefabs from `units_assets_all` (block-by-block reader, 270 MB peak memory). LOD0, active parts only, crew removed. Skinned meshes are posed with their bones.
- **Measures** (sampled triangle surfaces, metres):
  - `L` = overall length (gun forward on tanks). `L hull` drops thin parts such as gun barrels.
  - `W` = widest body section that runs at least 0.6 m along the vehicle (drops mirrors).
  - `H` = roof height with at least 0.25 m² of roof at that height (drops antennas and whips).
- **Real figures:** web research, sources below. Heights in sources rarely say where they are measured, so height is a cross-check only. Length is the deciding axis.
- Scripts: `work/roc-scale-1213/scripts/` (`vanilla_bounds.py`, `lazybundle.py`, `measure.py`, `roc_dims.py`, `sheet.py`). Raw numbers: `roc-dims.json`.

## Baseline (vanilla, in-game ÷ real)

| Vanilla model | In game L / W / H (m) | Real L / W / H (m) | Ratio L / W / H |
|---|---|---|---|
| AAVP-7A1 | 7.94 / 3.11 / 3.07 | 7.94 / 3.27 / 3.26 (Wikipedia); 8.16 L (afvdatabase A1) | 1.000 (0.973) / 0.95 / 0.94 |
| M1A1 HC | 9.90 (hull 7.91) / 3.75 / 2.73 | 9.78 gun fwd, hull 7.93 / 3.66 / 2.89 (USMC) | 1.012 (hull 0.997) / 1.02 / 0.94 |
| M2A3 (hull prefab only) | 6.54 / 3.33 / — | 6.55 / 3.28 (3.60 with tiles) | 0.998 / 1.02 / — |
| HEMTT (M977) | 9.85 / 2.79 / 3.09 | 10.19 / 2.44 / 2.84 (FAS) | 0.967 / 1.14 / 1.09 |
| AN/TWQ-1 Avenger (hull prefab) | 5.29 / 2.26 / — | 4.95 / 2.18 / 2.64 (FAS) | 1.069 / 1.04 / — |
| Cross-check: M60 hull | 6.80 / 3.61 | 6.946 / 3.631 (Foss) | 0.979 / 0.99 |

- **Length ratio ≈ 1.00** (tracked 0.997–1.012; HEMTT 0.967; Avenger 1.069 is the outlier).
- **Not uniform per axis:** vanilla wheeled vehicles run 4–14% wide (HEMTT, Avenger, Stryker), the AAV 5% narrow. Heights depend on the source's reference point.
- **Hidden scale:** the M1A1 HC prefab has a `root_scale` node at **0.89**. Its raw mesh is about 11% oversize and the game shrinks it. Other baselines are at 1.0.
- So: target = real size, ±3% on length.

## ROC vehicles (in game vs real; deviation = in game ÷ real − 1)

| Unit | Real L / W / H (m) | In game L / W / H (m) | Deviation L / W | Fix scale (uniform) | Status |
|---|---|---|---|---|---|
| CM-11 Brave Tiger (+ ERA) | 9.30 gun fwd, hull 6.95 / 3.63 / 3.09 | 9.30, hull 6.98 / 3.81 / 3.15 | 0.0% (hull +0.4%) / **+5.0%** | 1.00 (width only) | Flag W |
| CM-12 | 9.30, hull 6.95 / 3.65 / 3.1 | 9.30, hull 6.90 / 3.60 / 3.23 | 0.0% (hull −0.7%) / −1.4% | 1.00 | OK |
| M60A3 TTS (+ Yongwu, Yongwu v2) | 9.44, hull 6.95 / 3.63 / 3.28 | 9.44, hull 7.11 / 3.65 / 3.16 | 0.0% (hull +2.4%) / +0.6% | 1.00 | OK |
| M41D (model scale 1.4) | 8.212 / 3.198 / 3.075 incl. AA MG; hull 5.81 | 8.12, hull 5.62 / 3.17 / 2.90 | −1.1% (hull −3.3%) / −0.9% | ≈1.02 (scale 1.4 → 1.43), optional | Borderline (hull) |
| ROCLT (M41D + M1A1 turret, fictional) | M41D hull 5.81 / 3.198 | hull 5.72 / 3.23 | hull −1.5% / +1.0% | 1.00 | OK |
| M110A2 | 10.73 / 3.15 / 3.14 | 10.73 / 3.29 / 3.03 | 0.0% / **+4.4%** | 1.00 (width only) | Flag W |
| CM-21 / CM-22 (same model) | 4.863 / 2.686 / 2.5 | 4.90 / 2.66 / 2.19 | +0.8% / −1.0% | 1.00 | OK |
| CM-32 / CM-33 / CM-34 / CM-34 AACV | 7.0 / 2.7 / 2.23–2.3 | 7.00 / 2.93 / 2.85–3.13 (with weapon station) | 0.0% / **+8.5%** | 1.00 (width only) | Flag W |
| Cheetah 105 | ≈8 / 3.2 / 2.9–3.8 by prototype (press, low confidence) | 8.51, hull 7.60 / 3.11 / 3.69 | **+6.4%** / −2.8% | 0.94 (only if 8 m is right) | Flag, check |
| Antelope | no launcher figure; HMMWV M1097A2 4.84 / 2.18 / 1.83 | 4.90 / 1.94 / 3.46 (with launcher) | +1.2% / **−11%** | 1.00 (width only) | Flag W |
| MTWV | Navistar 7000-MV 9.6 / 2.42 / 3.15 (low confidence) | 8.06 / 2.87 / 3.41 | **−16%** / **+18.6%** | no uniform fix | Flag, check |
| Kung Feng VI (battle + Armory) | no launcher figure; M809 series 8.10 / 2.49 / 2.97 | 7.60 / 2.54 / 3.28 | **−6.2%** / +2.0% | 1.066 (low confidence) | Flag, check |
| Kung Feng VI v2 (Armory model) | as above | 6.70 / 2.08 / 2.45 | **−17%** / **−16%** | 1.209 vs M809, or 1.134 to match the battle model | Flag |
| Thunderbolt-2000 | no figure; MAN TGS MIL 8x8 width 2.55 | 10.40 / 2.72 / 3.78 | — / **+6.7%** | — | Unverified |
| Tien Kung III | no figure (semi-trailer + tractor) | battle 14.00 / 3.10 / 3.90; Armory v2 14.95 / 3.27 / 4.10 | Armory **+6.8%** vs battle | 0.936 on the Armory v2 model | Flag (mismatch) |
| Land Sword II | no figure (MAN TGM 18.320 4x4) | battle 10.00 / 3.33 / 3.94; Armory 8.23 / 2.68 / 3.02 | battle **+21.5%** vs Armory | 0.823 on battle (if the Armory size is right) | Flag (mismatch) |
| Hsiung Feng IIE | no figure | battle 16.00 / 3.24 / 4.48; Armory 13.26 / 2.68 / 3.14 | battle **+20.7%** vs Armory | no — they are different models (different trailer) | Flag (mismatch) |

Fix scale = real ÷ in-game length, applied to all three axes. A width-only error can't be fixed with a uniform scale without making the length wrong; it needs a mesh edit or a per-axis scale, which is Tim's call. Vanilla wheeled vehicles are also 4–14% wide, so a +4–8% width matches the vanilla style.

## Caveats

- No published dimensions exist for the Thunderbolt-2000, Kung Feng VI, Tien Kung III, Land Sword II and Hsiung Feng IIE launcher vehicles, or for the Cheetah 105 length. Chassis figures stand in where noted.
- Production Antelope is on a Toyota Dyna truck. The HMMWV was the prototype. Our model is HMMWV-sized.
- Production Thunderbolt-2000 is on a MAN TGS 8x8, not an M977 HEMTT.
- "CM-34 AACV" and "ROCLT" are not real designations (ROCLT is our M41D with an M1A1 turret).
- Heights are not used for flags: sources do not say if they include the cupola, sight, weapon station or launcher.
- Aircraft and helicopters are not in this audit. Vanilla-model cards (M1A2T, HIMARS, M109A5/A7, JLTV, Humvee GMV, M1167, HEMTT, AAV7, Avenger, Patriot) are skipped as baselines.
- Measured on model files, not in the game. Nothing changed.

## Sources

EN Wikipedia: CM-11, CM12, CM-21, CM-32, M48, M41, M60, M110, M809, Navistar 7000, AAV, HEMTT, M2, M1, Antelope. ZH Wikipedia: 雲豹裝甲車, M41D輕戰車, CM-12戰車, 雷霆2000, 工蜂六型, 陸劍二, 天弓三型, 捷羚. GlobalSecurity: cm32, cm11, cm21, m110, hmmwv-specs, m2-specs. FAS: m1, hmett, avenger, m113. USMC M1A1 fact file; AM General M1097A2R sheet; Rheinmetall TGS MIL 8x8 brochure; Army-Technology CM-32; Army Recognition M2A3; afvdatabase LVTP7.

## Aircraft (added 13 Dec, same method)

**Summary.** Vanilla aircraft are also real size (length ratio 0.988 to 1.009). Fixed-wing ROC models match within 2% on length. Three helicopters and the Chung Shyang II drone are off. The Armory and battle models are the same size on every ROC aircraft.

**Baseline (vanilla, in game ÷ real)**

| Vanilla | In game | Real (source) | Ratio |
|---|---|---|---|
| AH-64E | L 17.52, rotor 14.67 (x extent) / 15.14 (tip circle), fuselage 15.16 | 17.73 rotors turning, rotor 14.63, fuselage 14.68 (UK MoD) / 15.06 (Wikipedia) | 0.988 / 1.003–1.035 / 1.007–1.033 |
| UH-60M | L 19.93, rotor 16.10, fuselage 15.35 | 19.75, 16.36, 15.24 (Lockheed Martin) | 1.009 / 0.984 / 1.007 |
| AH-1W | L 17.59 (blade fore-aft), fuselage 14.30 | 17.68, fuselage 13.67–13.89 (NAVAIR / Wikipedia) | 0.995 / 1.03–1.05 |
| F-16C Block 52 | L 15.10, span 9.23 | 15.06, 9.45 bare wing (USAF) | 1.003 / 0.977 |
| C-130J-30 | L 34.29, span 40.77 | 34.37, 40.41 (Lockheed Martin) | 0.998 / 1.009 |
| MQ-9 (outlier) | L 8.90, span 20.14 | 11.0, 20.1 (USAF) | 0.81 / 1.00 |

Helicopter rotor = 2 × the largest blade-tip distance from the hub (top views in `sheet-rotors.png`). Fuselage = length below the main rotor, tail rotor included.

**ROC aircraft**

| Unit | Real L / span or rotor (m) | In game | Deviation | Fix scale | Status |
|---|---|---|---|---|---|
| AH-64E (model scale 0.975) | fuselage 14.68–15.06 / rotor 14.63 | fuselage 15.10 / rotor 15.07 | +0.3–2.9% / +3.0% (same as the vanilla AH-64E by this method) | 1.00 | OK |
| UH-60M | 19.75 rotors turning, fuselage 15.24 / rotor 16.36 | 19.76, 15.48 / 15.27 | 0.0%, +1.6% / **−6.7%** | rotor blades only (≈1.07) | Flag rotor |
| AH-1W | fuselage 13.67–13.89 / rotor 14.63 | 14.75 / 14.53 | +6–8% (+3.1% vs the vanilla AH-1W model) / −0.7% | none (body vs rotor) | Borderline |
| EC225 | fuselage 16.79 (low confidence) / rotor 16.20 (Airbus) | 14.82 / 14.40 | **−11.7% / −11.1%** | **1.125** | Flag |
| F-16V | 15.03 / 9.45 | 15.06 / 9.37 | +0.2% / −0.8% | 1.00 | OK |
| F-16A | 15.03 / 9.45 bare, 9.96 rails | 15.06 / 9.65 | +0.2% / +2.1% (−3.1%) | 1.00 | OK |
| F-5E Tiger II (key "ROC F-5F", single-seat model) | F-5E 14.45 / 8.13 (NAVAIR) | 14.45 / 8.00 | 0.0% / −1.6% | 1.00 | OK (−8.1% if it is meant to be the two-seat F-5F, 15.72 m) |
| F-CK-1 and F-CK-1 A MLU | 14.21 / 9.00 bare, 9.46 over launchers | 14.21 / 8.64 | 0.0% / **−4.0%** (−8.7%) | 1.00 (span only) | Flag span |
| Mirage 2000-5 | 14.36 / 9.13 | 14.36 / 9.11 | 0.0% / −0.2% | 1.00 | OK |
| C-130HE | 29.79 / 40.41 (USAF, feet values) | 29.79 / 39.69 | 0.0% / −1.8% | 1.00 | OK |
| Chung Shyang II (Albatross) | 5.3 / 8.6 or 8.0 (Wikipedia, low confidence) | 6.60 / 7.38 | **+24.5% / −14%** | none (proportions) | Flag, check source |

Not covered: MQ-9B SkyGuardian (vanilla MQ-9 model; the vanilla MQ-9 itself is 19% short). Heights not used: they include the landing gear.

Aircraft sources: Boeing AH-64; UK MoD DE&S AH-64E; Lockheed Martin UH-60M brochure; NAVAIR AH-1W and F-5; Airbus H225 technical page; USAF F-16, C-130 and MQ-9 fact sheets; Lockheed Martin F-16 Block 70/72 card and C-130J fast facts; GlobalSecurity IDF specs; Army Recognition Mirage 2000-5F; Wikipedia NCSIST Albatross.

## Size fixes, ground vehicles (13 Dec, staged for review)

**Summary.** 40 corrected `.fam` files were written to `work/roc-scale-1213/fixed/UserData/FAModels/`. The ROC stage and the repo are not changed. Lengths are unchanged where the real length was already within 3%. Widths are corrected to within 3% of the published width. Four Armory and battle pairs now match. Applying the fix needs Tim's OK, then a copy into the stage, a native set rebuild and a Models & music build.

Before and after sizes are in `fixed/before-after.json`. The scale for each unit is in `fixed/fix-log.json`. The previews are `fix-width.png` and `fix-armory-battle.png`. Thunderbolt-2000 also needs `dustPoint` x 0.95 → 0.891 (`fixed/roc-models.patch.json`).

## Size fixes, round 2 (13 Dec, chassis references from random23333)

**Summary.** The review folder now holds 54 `.fam` files. These units changed against round 1: Cheetah 105, Kung Feng VI, Thunderbolt-2000, Tien Kung III, Hsiung Feng IIE, Land Sword II. The vanilla Patriot PAC-2 body measures 16.09 m in game (real 17.06 m with the M983, FM 3-01-85), and that is the length target for both tractor-trailers. The round-1 Hsiung Feng IIE fix was wrong: the battle model was already Patriot-length. The Armory model now grows to 16.00 m instead. Land Sword II's direction is confirmed (MAN TGM 4x4 8.42 m). Antelope is not changed: Dyna generation unknown. Exact numbers: `fixed/before-after.json`, `fixed/fix-log.json`; previews `fix2-side.png`, `fix2-top.png`; Thunderbolt-2000 dust point → [0.891, 0.276, 3.129].

## Antelope (13 Dec, Toyota Dyna U300-U400 reference from random23333)

**Summary.** No change needed. The closest U300-series Dyna is the ABG-TRU300 (standard cab, 1,890 mm body): 4,840 x 1,890 x 2,185 mm, wheelbase 2,525 mm (221616.com catalogue, <https://221616.com/catalog/toyota/dyna/199905_201206/846785/>). The Armory and battle models are both 4.90 x 1.94 m: +1.2% length and +2.6% width, already within 3%. The 2.19 m overall width includes the mirrors. The Armory and battle models are already the same size.

## Document change log

- 2026-12-12 23:59 PST (America/Los_Angeles) — First draft for Tim's review (random23333 request in #roc).
- 2026-12-13 00:20 PST (America/Los_Angeles) — Added the aircraft audit (random23333 request in #roc).
- 2026-12-13 00:45 PST (America/Los_Angeles) — Added the staged ground-vehicle size fixes (random23333 request in #roc).
- 2026-12-13 01:05 PST (America/Los_Angeles) — Round 2 fixes with chassis references; reversed the round-1 Hsiung Feng IIE direction.
- 2026-12-13 01:00 PST (America/Los_Angeles) — Antelope checked against the Dyna U300 series; within 3%, no change.

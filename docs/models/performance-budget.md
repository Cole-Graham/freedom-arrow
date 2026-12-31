# Model performance budget

**Every model build checks each native battle model against a budget and stops when one breaks it.** The budget keeps the problems we fixed in December 2026 from coming back. China went from 88.5 to 120.1 FPS in the 162-unit Airbase test (0.9.13c to 0.9.15-dev.16).

The checker is `tools/native-models/perf_gate.py`. The limits and exemptions are in `tools/native-models/perf_budget.json`. `tools/pla-specs/package.py` runs it on every model build.

## What it checks

- **Passenger seats.** No seat placeholders (`UnitSeatAnimation` 2). In 0.9.14 they cost about 1.8 ms per frame in the 162-unit test. Fix: run `native_pack.py`, which removes them.
- **Far level.** The last detail level has at most 2 pieces. `native_pack.py` adds a one-piece far level for every model.
- **Pieces per detail level.** At most 35 separate pieces on each of levels 0, 1 and 2. The 0.9.14 ZBD-05 had 43, and 121 before the detail-level fix. Fix: merge parts in the model, or run `native_pack.py`.
- **Animated parts.** At most 60 wheel, door and gun pivots per model (FAA parts). Unit Animation Pivots moves each one every frame while the unit is on a near detail level.
- **Packed.** The bundle in the build must be the packed copy pinned in `pack_inputs.json`. A new or changed model that did not go through `native_pack.py` fails. A release or RC build also reads `pack_inputs_release.json`: units whose release bundle differs from the dev one.

- **Links that move nothing: none.** A link is a Unity constraint: a part that follows, aims at or turns with another part. Unity works each one out in every frame, also when nothing hangs on it. 240 Warriors ran at 54.9 fps with four such links, at 60.4 with the links on fixed points, and at 91.8 with the links off (dev.8, 31 December 2026). Bodies of the base game bring them along for rods and pistons that our models do not have. `tools/native-models/idle-links.json` names the models whose pairs the packer switches off (`off`), and the models that keep idle links, with their number and the reason (`leave`). The build stops when a model has more than its number, 0 for a model that is not named. All kinds of constraint count (`idle_links.py`). Not seen by the check: a link that is switched on only while the game runs, and a part that the game looks up by name at run time.
- **Triangles and textures in battle: at most 1.25 times vanilla** (Lateralus, 27 December 2026: "Yes 1.25x sounds good"). The full detail level has at most 1.25 times the vanilla median triangles of the unit's role. The textures the battle model draws have at most 1.25 times the vanilla median memory of the role. A tank may have 57,149 triangles and 9.1 MiB. A model that units of several roles use gets the highest limit. Fix: cut detail level 0, or halve the battle (`_lo`) sheets, masks first.
  - The medians: `role_tris` in `perf_budget.json` and `role_mib` in `arsenal-budget.json`.
  - Only drawn textures count. The bundle also holds sheets of the hidden vanilla stand-in and of the wreck.
  - 22 models were over on 27 December 2026 (21 on textures, 3 on triangles). They are in `known_over` with their numbers. They pass while they do not get heavier. Lower or remove an entry when a model is cut. Only Lateralus changes the factor or adds an entry.
  - The build prints the models without a limit: no unit uses them, or the role has no vanilla median (the Type 052D ship).

Armory-only models (`*armory*`) are not checked: they are never in a battle.

## When a model fails

The build prints one line per problem, for example:

```
PERF GATE fa_pla2_assets_fa_pla2_zbd05.bundle: 43 pieces on detail level 0 (limit 35) - merge parts or run native_pack.py
```

1. Run `python tools/native-models/native_pack.py <source root> <out dir>` on the new model and copy the output into the pin list and the build cache (see the top of `native_pack.py`).
2. If the model still fails, reduce its parts in Blender.
3. Only Osama or Lateralus may approve an exemption. Add it to `exempt` in `perf_budget.json` with the rule, the reason, who approved it and the date.

To check a game or package folder by hand:

```
python tools/native-models/perf_gate.py <folder with UserData/FreedomArrow/Native>
```

## Current exemptions (19 December 2026, updated)

- **XM30** (USRU2 test unit): packed from 73 to 40 pieces per level, still over the 35 limit. Approved by Lateralus on 19 December 2026. (The USRU and USRU2 sets were packed on 19 December 2026 and are no longer exempt.)
- **Three PLA models** (Y-8 family, GJ-11, JH-7A): `native_pack.py` had nothing to change, because they have one or two pieces per level.

## Arsenal texture limit: 15x vanilla, counted in memory

**The textures an Arsenal model draws may take at most 15 times the vanilla texture median of the unit's role in memory.** Lateralus raised the limit from 7x to 15x on 20 December 2026 20:18 PST ("use a new limit of 15x for all models"), after the J-36, J-50 and ZTZ-99B2 looked bad in dev.23 at 7x. The history of the 4x and 7x steps follows. Lateralus set the limit on 20 December 2026: first "a hard limit of 4x vanilla budget for arsenal", then, after the ZTZ-99B2 bolt test, "Lets go with this as the in-memory limit (7x) but I still want crunch-compression for the download". The rule and the medians are in `tools/native-models/arsenal-budget.json`. The tool is `tools/native-models/arsenal_budget.py`.

- **What counts:** the colour, normal and mask file of every sheet the Arsenal model names, default skin. A `.fat` file is the graphics card's own format, so its size is its size in memory.
- **The medians:** the same vanilla medians the battle budget uses (15 November 2026 audit). Tanks 7.3 MiB, so a tank's Arsenal limit is 51.1 MiB. A vanilla unit draws one texture set in the Arsenal and in battle.
- **Why:** before the limit a ROC or China tank drew 75 to 400 MiB in the Arsenal. A vanilla M1A1 HC draws about 13 MB.
- **Why 7x:** on the ZTZ-99B2 the bolts on the turret front are fairly sharp again when the whole-tank sheet is 6144 px (about 4 mm per texel). With DXT1 colour that model weighs 6.8x. Test files: `work/arsenal-4x-1220/knee`.

Arsenal sheets end as crunched files, in the formats vanilla uses: opaque colour as DXT1 (half the memory per pixel of BC7), and colour that uses its alpha, masks and normal maps as DXT5. Memory is counted in those formats, read from each file's header.

How a model over the limit is sized (`arsenal_budget.py fit`):

1. Masks first, and only as far as the limit needs it: one size down, then to half the colour sheet's size. One sheet at a time, small parts first.
2. If the model is still over, the sheet with the most colour pixels per square metre goes one size down: colour sheet and normal map together, the mask at half. This repeats.
3. A cut sheet goes one size up again where the model still stays within the limit.

**A normal map is never cut before its colour sheet.** The bolts, panel lines and anti-slip surfaces of these models are in the normal maps. Measured on the ZTZ-99B2 on 20 December 2026 (`work/arsenal-4x-1220/knee2`, fine detail against the original): colour 4096 with a 2048 normal map 62%, colour 6144 with a 2048 normal map 67%, colour 4096 with a 6144 normal map 76%, colour and normal map 6144 82%, normal map 8192 94%. The first bolt test (which set 7x) was rendered without that tank's normal map and is void.

**Check a fit before you report it:** render or look at the model with every map the game loads, and read each model's size against its limit. The first 7x fit halved every normal map and mask of a model over the limit in one step; the J-36 ended at 37 of its 65 MiB.

The original files stay in the source folders and in `work/arsenal-4x-1220/orig/`. Always fit from the originals.

```
python tools/native-models/arsenal_budget.py audit <stage>/UserData/FAModels ...
python tools/native-models/arsenal_budget.py fit <stage>/UserData/FAModels ... --scope frozen --apply --crunch-list LIST
tools/native-models/crunch.sh LIST
```

**Crunch (download size):** `crunch.sh` sends the listed files to Vengeance, where Unity's own compressor (`Editor/FACrunch.cs`) rewrites each `.fat` with crunched data (TextureFormat 28 or 29), and puts them back. Measured on 20 December 2026 at quality 100: a 4096 colour sheet goes from 22.4 MB to 2.5 MB, a 3072 mask from 12.6 to 1.8 MB, a 3072 normal map from 12.6 to 1.5 MB, in 1 to 3 seconds each. Crunch does not change the size in memory. Unity loads crunched bytes through the same `LoadRawTextureData` call FAModels and the native builder use; this was checked in the editor, not yet in the game.

**Every skin follows the limit** (Lateralus, 20 December 2026: "all skins should follow the new standards"). A paint scheme sheet (`<sheet>@<Scheme>.fat`) has at most the size of its default sheet, and it is crunched when the default sheet is. `arsenal_budget.py scheme_gate` checks this in every model build, for battle sheets too.

**Native units:** their Arsenal models are bundles built on Vengeance, and the full inputs exist only there (`~/ba-native/in/<set>`). `native_arsenal_fit.sh` (with `native_arsenal_fit.py`) sizes and crunches them there, then `build-sets.sh` rebuilds the sets. The same files go into the deck stages, because a model build compares the stage files with the set's stamp.

**After a stage rebuild** (`stage.py`, `stage_roc.py`) the stage holds full-size files again and a model build stops. Put the fitted files back from `work/arsenal-4x-1220/` (`final3/install.py`, `native/finish3.py sync`, `schemes/install.py --apply`, `fix2/install.py`, under the stage lock). Fit and crunch again only for a model that changed.

**The check reads the package, not only the stage.** A file that an earlier Models & music still holds counts when FAModels would load it. On 20 December this found an 8192 normal map of the ZTZ-99B2 that the stage did not have.

**State on 20 December 2026 (native set 0.2.186, limit 15x):** every Arsenal model with a role limit is within 15x and crunched. Native: 321 models, 29 over 15x, 15,844 MiB in memory in total (20,172 before any limit); 127 files resized, 3,150 crunched. FAModels-drawn: 17 units, 292 files. The dry run of the model-build steps passes (343 native units, 0 performance, Arsenal or scheme problems). Set 0.2.186 is not yet seen in game. dev.23 and dev.24 carry the 7x set 0.2.185.

**Originals:** a refit always starts from the original files. On Vengeance the native build inputs pointed into the installed game, and a dev.24 install overwrote them on 20 December. The originals of Models & music 0.2.181 are now kept in `~/ba-native/arsenal-originals-0.2.181` (checked by CRC); on the deck they are in `work/arsenal-4x-1220/orig/` and in the 0.2.181 package.

**Open:** the Armory bundles also hold textures of the vanilla stand-in model (track, rust and stand-in body sheets, not crunched): 4,128 MiB in memory over 321 bundles, 12.9 MiB per bundle on average. They are not counted by the limit. With them, 80 Armory bundles are over 7x.

**Build check:** every model build stops when an Arsenal model that ships as FAModels files is over the limit. Run the `fit` command after a model stage is rebuilt (`stage.py`, `stage_roc.py`), because a rebuild brings the full-size files back.

**Native units (open on 20 December 2026):** their Arsenal models are bundles built on Vengeance. They are cut with `fit --scope all` on the build inputs, together with a rebuild of the native sets. Until then the two models under `native_pending` in the rule file are skipped by the build check, because a native unit uses the same files.

## What the gate does not catch

- New kinds of problems we have not seen yet. The 162-unit Airbase benchmark (`work/fps-1214/phase3/bench1218`, original corner camera, 1080p) is the check for those. Run it on request for large model batches.
- FAModels-built models (`.fam`, 17 frozen units) and infantry bodies. They have triangle and texture budgets from the 15 Nov battle-weight audit, but the build does not check them.
- Triangles of the farther detail levels. The triangle limit is for the full detail level only.

## Document change log

- 2026-12-19 12:55 PST (America/Los_Angeles) - First version, with the gate (Lateralus 19 Dec).
- 2026-12-19 14:10 PST (America/Los_Angeles) - USRU and USRU2 sets packed; their set exemption replaced by a temporary XM30 pieces exemption.
- 2026-12-19 13:47 PST (America/Los_Angeles) - XM30 exemption approved by Lateralus.
- 2026-12-20 12:5x PST (America/Los_Angeles) - Arsenal texture limit of 4x vanilla (Lateralus 20 Dec); tool, build check, FAModels-drawn models cut.
- 2026-12-20 13:3x PST (America/Los_Angeles) - Arsenal limit raised to 7x in memory with DXT1 colour (Lateralus, after the ZTZ-99B2 bolt test); crunch noted as a native build step.
- 2026-12-20 14:1x PST (America/Los_Angeles) - Crunch step (FACrunch.cs, crunch.sh) and memory read from file headers; crunch measured on Vengeance, not yet applied.
- 2026-12-20 17:4x PST (America/Los_Angeles) - Crunch applied to all Arsenal models (FAModels-drawn and native, set 0.2.185); skins rule and scheme check; native fit scripts; check reads the package; stand-in textures in Armory bundles noted as open.
- 2026-12-20 22:3x PST (America/Los_Angeles) - Limit raised to 15x (Lateralus); fit order changed (masks first, normal map only with its colour sheet); ZTZ-99B2 measurements; native set 0.2.186; originals kept apart from the game install.
- 2026-12-27 16:4x PST (America/Los_Angeles) - Battle triangles and textures at most 1.25x the vanilla role median (Lateralus 27 Dec); 22 models over it listed with their numbers.

## No model changes that nobody asked for (30 December 2026)

Osama, after 1.0.1-dev.3: "I don't know why you touched the other vehicles", "they were fine". A pass over 741 relief maps had put black texels into 184 models.

- A model build prints every model whose mesh, sheet or native bundle differs from the base Models & music and stops when one of them is not in `tools/native-models/model-changes.json`. Each entry there names the version, the models and the message that asked for the change.
- A fault found on a model that nobody complained about is reported with pictures. It is changed only on Osama's or Lateralus's word, and after one model was seen in the game.
- Check the end product: open the packed bundle and compare it with the last build. A sheet that is right before the crunch can be wrong after it. `python3 tools/native-models/model_changes.py BASE.bamod NEW.bamod VERSION` prints the same list for two finished packages.
- 2026-12-31 10:1x PST (America/Los_Angeles) - No pairs of parts that aim at each other (Virgil V648); Warrior, Warrior TOW and Marder 1A3 without theirs from the next models build.
- 2026-12-31 10:5x PST (America/Los_Angeles) - The check counts every link that moves nothing, not only pairs, with a number per model (Virgil V651); pairs off in Gepard, IRIS-T SLM, Freccia AMC, Italian HIMARS, Ajax Recce, FV432 Mortar and Stormer HVM v2 from the next models build.

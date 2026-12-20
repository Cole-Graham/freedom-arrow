# Model performance budget

**Every model build checks each native battle model against a budget and stops when one breaks it.** The budget keeps the problems we fixed in December 2026 from coming back. China went from 88.5 to 120.1 FPS in the 162-unit Airbase test (0.9.13c to 0.9.15-dev.16).

The checker is `tools/native-models/perf_gate.py`. The limits and exemptions are in `tools/native-models/perf_budget.json`. `tools/pla-specs/package.py` runs it on every model build.

## What it checks

- **Passenger seats.** No seat placeholders (`UnitSeatAnimation` 2). In 0.9.14 they cost about 1.8 ms per frame in the 162-unit test. Fix: run `native_pack.py`, which removes them.
- **Far level.** The last detail level has at most 2 pieces. `native_pack.py` adds a one-piece far level for every model.
- **Pieces per detail level.** At most 35 separate pieces on each of levels 0, 1 and 2. The 0.9.14 ZBD-05 had 43, and 121 before the detail-level fix. Fix: merge parts in the model, or run `native_pack.py`.
- **Animated parts.** At most 60 wheel, door and gun pivots per model (FAA parts). Unit Animation Pivots moves each one every frame while the unit is on a near detail level.
- **Packed.** The bundle in the build must be the packed copy pinned in `pack_inputs.json`. A new or changed model that did not go through `native_pack.py` fails.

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

## Arsenal texture limit: 7x vanilla, counted in memory

**The textures an Arsenal model draws may take at most 7 times the vanilla texture median of the unit's role in memory.** Lateralus set the limit on 20 December 2026: first "a hard limit of 4x vanilla budget for arsenal", then, after the ZTZ-99B2 bolt test, "Lets go with this as the in-memory limit (7x) but I still want crunch-compression for the download". The rule and the medians are in `tools/native-models/arsenal-budget.json`. The tool is `tools/native-models/arsenal_budget.py`.

- **What counts:** the colour, normal and mask file of every sheet the Arsenal model names, default skin. A `.fat` file is the graphics card's own format, so its size is its size in memory.
- **The medians:** the same vanilla medians the battle budget uses (15 November 2026 audit). Tanks 7.3 MiB, so a tank's Arsenal limit is 51.1 MiB. A vanilla unit draws one texture set in the Arsenal and in battle.
- **Why:** before the limit a ROC or China tank drew 75 to 400 MiB in the Arsenal. A vanilla M1A1 HC draws about 13 MB.
- **Why 7x:** on the ZTZ-99B2 the bolts on the turret front are fairly sharp again when the whole-tank sheet is 6144 px (about 4 mm per texel). With DXT1 colour that model weighs 6.8x. Test files: `work/arsenal-4x-1220/knee`.

Arsenal sheets end as crunched files, in the formats vanilla uses: opaque colour as DXT1 (half the memory per pixel of BC7), and colour that uses its alpha, masks and normal maps as DXT5. Memory is counted in those formats, read from each file's header.

How a model over the limit is sized (`arsenal_budget.py fit`):

1. The normal map and the mask go to half the colour sheet's size, as on the vanilla add-on armour sheets.
2. If the model is still over, the sheet with the most colour pixels per square metre goes one size down. This repeats.
3. A cut sheet goes one size up again where the model still stays within the limit.

The original files stay in the source folders and in `work/arsenal-4x-1220/orig/`. Always fit from the originals.

```
python tools/native-models/arsenal_budget.py audit <stage>/UserData/FAModels ...
python tools/native-models/arsenal_budget.py fit <stage>/UserData/FAModels ... --scope frozen --apply --crunch-list LIST
tools/native-models/crunch.sh LIST
```

**Crunch (download size):** `crunch.sh` sends the listed files to Vengeance, where Unity's own compressor (`Editor/FACrunch.cs`) rewrites each `.fat` with crunched data (TextureFormat 28 or 29), and puts them back. Measured on 20 December 2026 at quality 100: a 4096 colour sheet goes from 22.4 MB to 2.5 MB, a 3072 mask from 12.6 to 1.8 MB, a 3072 normal map from 12.6 to 1.5 MB, in 1 to 3 seconds each. Crunch does not change the size in memory. Unity loads crunched bytes through the same `LoadRawTextureData` call FAModels and the native builder use; this was checked in the editor, not yet in the game.

**State on 20 December 2026:** the Arsenal models of the FAModels-drawn units are cut to the limit with plain DXT1 colour (first version of the tool). The crunch run and the native sets are open.

**Build check:** every model build stops when an Arsenal model that ships as FAModels files is over the limit. Run the `fit` command after a model stage is rebuilt (`stage.py`, `stage_roc.py`), because a rebuild brings the full-size files back.

**Native units (open on 20 December 2026):** their Arsenal models are bundles built on Vengeance. They are cut with `fit --scope all` on the build inputs, together with a rebuild of the native sets. Until then the two models under `native_pending` in the rule file are skipped by the build check, because a native unit uses the same files.

## What the gate does not catch

- New kinds of problems we have not seen yet. The 162-unit Airbase benchmark (`work/fps-1214/phase3/bench1218`, original corner camera, 1080p) is the check for those. Run it on request for large model batches.
- FAModels-built models (`.fam`) and infantry bodies. They have triangle and texture budgets from the 15 Nov battle-weight audit, but no piece or pivot check yet.

## Document change log

- 2026-12-19 12:55 PST (America/Los_Angeles) - First version, with the gate (Lateralus 19 Dec).
- 2026-12-19 14:10 PST (America/Los_Angeles) - USRU and USRU2 sets packed; their set exemption replaced by a temporary XM30 pieces exemption.
- 2026-12-19 13:47 PST (America/Los_Angeles) - XM30 exemption approved by Lateralus.
- 2026-12-20 12:5x PST (America/Los_Angeles) - Arsenal texture limit of 4x vanilla (Lateralus 20 Dec); tool, build check, FAModels-drawn models cut.
- 2026-12-20 13:3x PST (America/Los_Angeles) - Arsenal limit raised to 7x in memory with DXT1 colour (Lateralus, after the ZTZ-99B2 bolt test); crunch noted as a native build step.
- 2026-12-20 14:1x PST (America/Los_Angeles) - Crunch step (FACrunch.cs, crunch.sh) and memory read from file headers; crunch measured on Vengeance, not yet applied.

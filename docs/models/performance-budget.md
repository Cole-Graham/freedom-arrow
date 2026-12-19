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

## What the gate does not catch

- New kinds of problems we have not seen yet. The 162-unit Airbase benchmark (`work/fps-1214/phase3/bench1218`, original corner camera, 1080p) is the check for those. Run it on request for large model batches.
- FAModels-built models (`.fam`) and infantry bodies. They have triangle and texture budgets from the 15 Nov battle-weight audit, but no piece or pivot check yet.

## Document change log

- 2026-12-19 12:55 PST (America/Los_Angeles) - First version, with the gate (Lateralus 19 Dec).
- 2026-12-19 14:10 PST (America/Los_Angeles) - USRU and USRU2 sets packed; their set exemption replaced by a temporary XM30 pieces exemption.
- 2026-12-19 13:47 PST (America/Los_Angeles) - XM30 exemption approved by Lateralus.

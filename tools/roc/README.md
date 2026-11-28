# ROC specialization

**ROC is part of `codex/development` (merged 28 November 2026, Lateralus: "Queue up a merge for the next dev build, I'm okaying it"). Every dev and test build shows it; a public release never contains it. ROC rows keep their own reserved IDs.**

Requested by Osama, 25 November 2026: <https://discord.com/channels/1566969627743879208/1575071006240931931>. Unit details come from Shawn1989 in that thread.

## 📌 Rules

- **Branch:** ROC work goes on `codex/development` like any other dev work. `codex/batch/shawn/roc` is the history up to the merge; it is not built any more.
- **Dev builds only** (Lateralus 28 Nov 2026: "there is absolutely no reason ROC can't be visible in dev builds. We only need it to be hidden from public release"):
  - Gameplay: `tools/pla-specs/roc_hook.py` runs `roc.py` only when the version has a `-` suffix (`0.9.8-dev.11`). A release version (`0.9.8`, `0.9.8b`) skips it.
  - Models & music: a dev model build adds the ROC model add-on in `tools/pla-specs/package.py`: every file of the ROC stage (`work/roc-20261125/stage`, from `models/pipeline/stage_roc.py`, not in git), the `models.json` entries in `models/roc-models.json` and the weapon rules in `models/roc-weapon-rules.json`. A gameplay-only build leaves the paired Models & music as they are, so ROC models arrive with the next model build.
  - Release check: `package.py` refuses a release package with any row in the ROC ID blocks, any `ROC ...` models.json entry or any ROC model file (`roc_hook.release_has_roc`).
- **Files:** ROC data lives in `tools/roc/`. The shared FAModels and runtime changes do nothing when there are no ROC rows.
- **IDs:** the ROC blocks are in `mod/id-reservations.json`: units 5000-5999, options 28000-28999, specializations 60-69, country 9, every other table 2900000-2999999. The build enforces them (`pla_graph.Graph`, `tools/pla-specs/roc_hook.py`).
- **New rows:** make them in `roc.py` with `g.add(table, row_to_copy, fields)`. It takes the next free ROC ID. `roc.py` edits no live rows (`rec['roc']['live_edits']` is empty).
- **Names:** unit `Name` starts with `ROC `; model keys `m_roc_*`; icons `FA_ROC_*`.

## 🔁 Before the merge (history)

- 25 to 28 Nov 2026, ROC test builds `0.9.7-roc4` and `0.9.8-dev.2-roc5` to `roc12` were built from `codex/batch/shawn/roc`, with `-rocN` Models & music versions. Their notes follow.

## Test build 0.9.7-roc4 (build 366), 26 November 2026

**On the dev launcher as a test build: gameplay `0.9.7-roc4` + Models & music `0.2.104-roc4`. Osama approved it and asked for it to be built on his PC (Vengeance) to spare the deck.**

- Gameplay: <https://freedomarrow.app/gameplay/FreedomArrow-0.9.7-roc4.bamod> (sha256 582473dd…, 234 MB). Models & music: file list <https://freedomarrow.app/assets/index/FreedomArrow-Assets-0.2.104-roc4.files.json> (13,716 files, 443 new on R2).
- Contents: 0.9.7 + development (f2f93318) + ROC spec 60 (48 cards, ROC squads and weapons), 21 ROC vehicle and aircraft models, 7 infantry bodies, the T91 rifle, ROC FAModels (reads infantry-bodies-*.json, accepts 5000-5999).
- Checks: 6,449 batch checks; queued changes, multiplayer equipment, battle triangles, slots, fields, swap prices, mounts, squad HP, infantry armour and model carry all pass.
- ROC-branch packager changes: a -rocN build names its models 0.2.104-rocN (never a live number); the version check tolerates the suffix; -rocN sorts just after its base; the DLL version check reads a 10-character version (re.S). The ROC receipt stays out of the shared out/receipts.
- **Build number clash:** the Light Brigade thread also used 366 (0.9.7l-dev.4) while this built; the ROC receipt is kept out of the shared receipts, so they did not see it. Versions are distinct and nothing reads the number for loading; the next ROC build takes a fresh number.
- Built on Vengeance under /home/sam/tars (scratch, kept for the next ROC build): zip and pycryptodome in a scratch venv; inputs copied with rsync at idle priority while Broken Arrow was running.

## Test build 0.9.8-dev.2-roc5 (build 394), 27 November 2026
**On the dev launcher as a test build: gameplay `0.9.8-dev.2-roc5` + Models & music `0.2.109-roc5`. Osama: "Build the Roc dev". The deck was idle, so it was packaged on the deck.**
- Gameplay: <https://freedomarrow.app/gameplay/FreedomArrow-0.9.8-dev.2-roc5.bamod> (sha256 691dcf85…, 252 MB). Models & music: file list <https://freedomarrow.app/assets/index/FreedomArrow-Assets-0.2.109-roc5.files.json> (14,260 files, 388 new on R2).
- Contents: 0.9.8-dev.2 + ROC (cb27b99d): ROC spec 60, 25 ROC model entries (27 Nov weathering/camo, CM-32 v3, EC225 livery v2, CM-33 removed), 7 PBR infantry bodies (atlas v2), T91 and Kestrel rules, paint schemes, ROC FAModels.
- Checks: 7,090 batch checks; queued changes, multiplayer equipment, battle triangles (max 59,682), slots, fields, swap prices, mounts, squad HP and infantry armour pass. The model carry check reports 2 mappings (PLA ZTZ-99A, PLA Catalogue ZTZ-99) that changed in 0.9.8-dev.5, after this build's dev.2 base; the check script was updated for dev.5. Not a ROC change.
- The ROC receipt is kept in out/local-098d2roc5r394, not out/receipts (live packagers would fail to parse a -roc5 Models version).
## Document change log

- 2026-11-25 01:0x PST (America/Los_Angeles) — Branch created: empty `roc.py`, reserved ID blocks, load/unload notes.
- 2026-11-26 04:31 PST (America/Los_Angeles) — Test build 0.9.7-roc4 (build 366) built on Vengeance and published to the dev launcher.
- 2026-11-27 11:03 PST (America/Los_Angeles) — Test build 0.9.8-dev.2-roc5 (build 394) built and published to the dev launcher.
- 2026-11-28 13:4x PST (America/Los_Angeles) — Rule: merge the current development head before every ROC test build (Lateralus, option 1); first merge 39776e94 (development a0d5fb07).
- 2026-11-28 14:1x PST (America/Los_Angeles) — ROC merged into codex/development (Lateralus): shown in dev and test builds, never in a release; ROC model add-on and release check in package.py.

# ROC fighter loadout replacement — 1 December 2026

**20 complete packages for F-16A, F-16V, F-5E and Mirage 2000-5EI replace their separate weapon-pylon selectors. Four F-CK-1 packages are recorded but held pending a weapon-stat decision. Data checks pass; no package or in-game test was made for this change.**

## Source and scope

Tim Gery's PDF: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577317156398301205>.

Replacement instruction: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577318075039096933>.

Mirage 2000-5EI confirmation: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577318273844772877>.

The exact 24 requested inventories are in `aircraft-loadouts-20261201.json`. The loader runs at the end of `roc.apply`, within the existing ROC reserved-ID scope. ROC remains dev/test-only under `roc_hook`.

- F-16A: 6 packages.
- F-16V: 7 packages.
- F-5E (internal key `ROC F-5F`): 5 packages.
- Mirage 2000-5EI (existing card key `ROC Mirage 2000-5`): 2 packages.
- F-CK-1: 4 held packages; its existing choices remain until the decision below.

Each active aircraft gets one Weapon package selector; the first PDF package is default. Each label shows the mission and full store counts. The package replaces only Type 3 modifications. Fixed guns, aircraft base cost/stats, ECM and designation choices stay unchanged. Two-tank packages copy both the original tank mounts and their `MobilityId`, so the fuel effect is represented in data.

Existing game launcher and ammunition rows supply all 20 packages. In particular, generic AGM-65 uses the game's AGM-65H round, AIM-9 uses its current plane round, AGM-154 uses JSOW and AGM-84K uses SLAM-ER. This implements the requested game inventory; it does not establish real-world carriage clearance or a particular missile subvariant.

## Prices — provisional

Prices are sums of integer combinations of existing donor weapon-option prices, rounded to 5 points. This does not apply a new balance rule. The generated receipt lists the source option IDs for each quote. Tank packages add their original tank-option price. ECM/designation option prices are separate.

The source donor is normally the corresponding F-16. Sparrow quotes use the current ROC F-16A, MICA/Magic use the current ROC Mirage, TC-1 uses the F-CK-1, Hydra uses the F/A-18 and SLAM-ER uses the F/A-18D. Mk82 can also use the AV-8B quotes for quantities absent from F-16 choices; CBU-78 quotes use the AV-8B. Prices are ready for team review and are not recorded as Tim-approved.

## Held decision

The PDF requires TC-2C on both F-CK-1 CAP packages and TC-2A on its SEAD/standoff packages. Existing ROC data has TC-2, but neither named variant. Tim has been asked whether TC-2C may provisionally copy the existing TC-2/AMRAAM stats and TC-2A the AGM-88 HARM stats. No equivalent has been selected without that answer. All four F-CK-1 configurations stay held together.

## Verification

Basis: read from generated game data; theoretical, not yet proven in a game.

- Full batch: **8,759 checks passed**, using the existing cached vanilla tables at `work/lateralus-infantry-20261110/vanilla`; no game bundle read or modified.
- Pipeline suites: **36 tests run: 35 passed, 1 skipped**.
- Every active package is expanded from its final option → turret → weapon → per-aircraft ammunition links and checked against the PDF inventory.
- Scope comparison against development `9ed1764a`: differences only in Modifications, Options, TurretUnits and WeaponAmmunitions rows belonging to the four active fighters. No other tables change. F-CK-1 remains identical.
- Original ECM/designation options and base aircraft rows are checked for equality. Exactly one default package exists per active fighter. Mounted turret/weapon coverage passes the full batch guard.
- Raw verification stays in `scratch/roc-loadouts-20261201/` in the BA Codex workspace. No build, install, manifest update or match test was requested by this change.

## Document change log

- 2026-12-01 05:53:59 PST (America/Los_Angeles) — Recorded Tim's replacement and Mirage confirmation; implemented and checked 20 packages, documented provisional donor pricing and four held F-CK-1 packages.

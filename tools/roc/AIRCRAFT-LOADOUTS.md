# ROC fighter loadout replacement — 1 December 2026

**All 24 complete packages for F-16A, F-16V, F-5E, F-CK-1 and Mirage 2000-5EI replace their separate weapon-pylon selectors. TC-2A copies AGM-88 HARM; TC-2C copies AIM-120 with 25% higher maximum speed and acceleration (Tim, 4 December; was 10%). Data checks pass; no package or in-game test was made for this change.**

## Source and scope

Tim Gery's PDF: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577317156398301205>.

Replacement instruction: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577318075039096933>.

Mirage 2000-5EI confirmation: <https://discord.com/channels/1566969627743879208/1576878890939453490/1577318273844772877>.

The exact 24 requested inventories are in `aircraft-loadouts-20261201.json`. The loader runs at the end of `roc.apply`, within the existing ROC reserved-ID scope. ROC remains dev/test-only under `roc_hook`.

- F-16A: 6 packages.
- F-16V: 7 packages.
- F-5E (internal key `ROC F-5F`): 5 packages.
- Mirage 2000-5EI (existing card key `ROC Mirage 2000-5`): 2 packages.
- F-CK-1: 4 packages (two CAP, SEAD, standoff strike).

Each active aircraft gets one Weapon package selector; the first PDF package is default. Each label shows the mission and full store counts. The package replaces only Type 3 modifications. Fixed guns, aircraft base cost/stats, ECM and designation choices stay unchanged. Two-tank packages copy both the original tank mounts and their `MobilityId`, so the fuel effect is represented in data.

Existing game launcher and ammunition rows supply the stores; the two TC-2 variants use new ROC copies of the donors described below. In particular, generic AGM-65 uses the game's AGM-65H round, AIM-9 uses its current plane round, AGM-154 uses JSOW and AGM-84K uses SLAM-ER. This implements the requested game inventory; it does not establish real-world carriage clearance or a particular missile subvariant.

## Prices at China's level — 26 December

Osama, 26 December 19:27 PST: "Do it for ROC planes and load outs too" (after the same for the European planes). The donor prices below were the American planes' option prices; guided and plain bombs, anti-ship and anti-radiation missiles came out at about twice what China's packages charge for the round with the same numbers, the Maverick below. A last pass, `tools/roc/osama_china_prices_1226.py`, now sets each plane package to the sum of the per-weapon table `PRICE` in `tools/pla-specs/euro_packages_1225.py` (shared with the European planes; the China package each price follows is listed there), plus 20 for drop tanks. 24 of 29 packages change, for example F-16V Heavy strike (GBU-56) 225 → 145, Standoff strike (AGM-84K) 205 → 165, Anti-armor (AGM-65) 125 → 180; F-16A Heavy strike (Mk84) 185 → 75; Mirage 2000-5 60 / 85 / 120 → 50 / 70 / 90. The planes' own prices, the MQ-9B and the helicopters (pylons picked one by one) do not change. Comparisons use released planes only.

## Prices — provisional

Prices are sums of integer combinations of existing donor weapon-option prices, rounded to 5 points. Generic quotes with mobility or ability overrides are excluded so a fuel/ECM option carrying default missiles cannot be mistaken for a standalone weapon price. HARM uses the explicit 2x AGM-88 HARM price from option 882 (40 points): its mount fields include the F-16CJ’s baseline missiles, so they must not be interpreted as the number bought by that price. This does not apply a new balance rule. The generated receipt lists the source option IDs for each quote. Tank packages add their original tank-option price. ECM/designation option prices are separate.

The source donor is normally the corresponding F-16. Sparrow quotes use the current ROC F-16A, MICA/Magic use the current ROC Mirage, TC-1 uses the F-CK-1, Hydra uses the F/A-18 and SLAM-ER uses the F/A-18D. Mk82 can also use the AV-8B quotes for quantities absent from F-16 choices; CBU-78 quotes use the AV-8B. Prices are ready for team review and are not recorded as Tim-approved.

## TC-2 variant decision

Tim Gery, 1 December: “TC-2A use AGM-88” and “The TC-2C has a slightly higher speed than the AIM-120.”

TC-2A copies the current AGM-88 HARM launcher and ammunition. TC-2C copies the current AIM-120 launcher and ammunition with MaxSpeed 1150 → 1265 (+10%), explicitly specified by Tim on 1 December at 06:16 PST. This supersedes the earlier provisional +5%. **Superseded 4 December:** Tim asked for the TC-2C to be 25% faster than the AIM-120, so MaxSpeed is now 1150 → 1437.5 (card 2875) and Acceleration 200 → 250, so it reaches its top speed in the same time. **4 December, later:** Tim set the TC-2C range to 7,500 m on the card, so LowAltRange and HighAltRange are now 4000 → 3750 (the card shows twice the stored range). Acceleration, damage, range, guidance and every other ammunition field are copied unchanged except the name. New ROC weapon/turret rows keep all existing AIM-120 and HARM users unchanged.

All four F-CK-1 packages are now active. Their store counts match the PDF, including tanks on both CAP choices and the two TC-2A alongside two Wan Chien on standoff strike.

## Wan Chien equivalent

Tim Gery, 1 December: [“Wan Chien missile like KH59MK2”](https://discord.com/channels/1566969627743879208/1576878890939453490/1577330456297210002). This supersedes the earlier JSOW equivalent. Wan Chien now copies Kh-59MK2 launcher 633 and pylon 868 and uses the existing plane ammunition 477, not UAV ammunition 923. Its in-game projectile model, flight, guidance, targeting and warhead data therefore come from the plane Kh-59MK2. These are game-data equivalents, not independently verified real-world missile performance.

The standoff package remains 2 TC-1 + 2 Wan Chien + 2 TC-2A. Its provisional price is unchanged. Original Kh-59MK2 weapons/ammunition remain unchanged.

## F-CK-1 C and F-CK-1 A MLU packages (4 December)

Tim Gery, 4 December, `load_out_1.pdf` in #roc, after the IDF split into two cards. Basis: read from generated game data; theoretical, not yet proven in a game.

- **F-CK-1 C:** CAP (2 TC-1, 4 TC-2C, 2 drop tanks; the old Heavy CAP, 105 pts) and Super Air Superiority (2 TC-1, 4 TC-3, 2 drop tanks, 165 pts, provisional).
- **F-CK-1 A MLU:** CAP (4 TC-1, 2 TC-2C, 2 drop tanks; the old Light CAP, 95 pts), SEAD (2 TC-1, 4 TC-2A) and Standoff Strike (2 TC-1, 2 Wan Chien, 2 TC-2A), prices unchanged.
- **TC-3:** "like AIM260 but 9000m range, 30% faster than the AIM-120". It copies AIM-260 ammunition 531. Range 5500 → 4500 (9,000 m on the card). MaxSpeed 1150 × 1.3 = 1495 (2,990 on the card). Acceleration 300 × 1.3 = 390, so it reaches top speed in the same 3.8 s of its 5 s burn as the AIM-260. Damage 16 and guidance stay the AIM-260's. It uses the TC-2C single pylon with the AIM-260 launcher flash (2.2) and JATM icon.
- **Price:** Tim gave none. The script uses existing donor option prices: vanilla 2x AIM-260 = 60 pts (F-22, YF-23) in place of the F-16C's 4x AIM-120 = 60 pts, so 105 − 60 + 120 = 165.
- Upgrades (ECM pod, stealth coating), base card, 115 pts and 2 cards a deck stay the same on both. Code: `tools/roc/fck1_loadouts_1205.py`.

## F-5E Strike (5 December)

Tim Gery, 5 December, #roc: "Add a new loadout for the F-5E: Strike, 2x AIM-9, 4x Mk 82 Snakeye". Basis: read from generated game data; theoretical, not yet proven in a game.

- Sixth F-5E package, option 28110: 2 AIM-9 on the wingtips, one Mk82 Snakeye on each of pylons 1-4.
- Price 75 pts, provisional: 2x AIM-9 25 (F-16C) + 4x Snakeye 50 (AV-8B 2x 25 twice; the game's 4x Snakeye price is also 50 on the AV-8B and F/A-18D). Snakeye price quotes now include the AV-8B, as Mk82 already did; the F-16A Low Altitude Strike (12 Snakeye) stays 120.
- Made after every other ROC row (stage `after-aacv-1205`, called from `roc_hook.py`), so no ROC option ID moves.

## Loadout names in the China scheme (24 December)

Osama, 24 December: "proof read the Roc aircraft loadout so they're consistent with China's naming scheme". 32 names on 7 aircraft change; stores, prices and order do not. Code and full old → new list: `tools/roc/osama_loadout_names_1224.py`.

- **Form:** "Role (main weapon)", only the first word with a capital: `Heavy strike (GBU-56)`. AIM-9 / Magic II / TC-1 self-defence missiles and drop tanks are not in the name. No quantities (Osama, 24 December 20:45: "We don't even need the quantities").
- **Roles:** Light CAP, Heavy CAP (the F-16V and Mirage 2000-5 have three loads of one missile, so their middle one is plain CAP), CAS (rockets), Light / Heavy / Standoff strike, Heavy SEAD, Anti-armor. "Super Air Superiority", "Low Altitude Strike", "Missile Strike" and plain "Strike" are no longer used.
- **Exception:** the F-16A Light CAP keeps 6 AIM-9 (Tim, 13 December).
- This supersedes the "mission and full store counts" labels described above. New ROC aircraft loadouts use this form; the check stops on a name with ": " or a quantity.

## Verification

Basis: read from generated game data; theoretical, not yet proven in a game.

- Full batch: **8,865 checks passed**, using the existing cached vanilla tables at `work/lateralus-infantry-20261110/vanilla`; no game bundle read or modified.
- Pipeline suites: **36 tests run: 35 passed, 1 skipped**.
- Every active package is expanded from its final option → turret → weapon → per-aircraft ammunition links and checked against the PDF inventory.
- Scope comparison against development `9ed1764a`: differences in Modifications, Options, TurretUnits and WeaponAmmunitions belong only to the five requested fighters. Weapons, Ammunitions, Turrets and TurretWeapons each add two ROC rows for the TC-2 variants; all existing rows in those tables remain unchanged. No other tables change.
- Original ECM/designation options and base aircraft rows are checked for equality. Exactly one default package exists per active fighter. Mounted turret/weapon coverage passes the full batch guard.
- Raw verification stays in `scratch/roc-loadouts-20261201/` in the BA Codex workspace. No build, install, manifest update or match test was requested by this change.

## Document change log

- 2026-12-01 05:53:59 PST (America/Los_Angeles) — Recorded Tim's replacement and Mirage confirmation; implemented and checked 20 packages, documented provisional donor pricing and four held F-CK-1 packages.

- 2026-12-01 06:08:02 PST (America/Los_Angeles) — Applied Tim’s TC-2A/TC-2C directions, activated all four F-CK-1 packages, recorded the provisional 5% maximum-speed increase and excluded fuel/ECM overrides from standalone price quotes.

- 2026-12-01 06:16:15 PST (America/Los_Angeles) — Applied Tim’s explicit TC-2C maximum-speed increase of 10% over AIM-120 (1150 → 1265), replacing the provisional 5%; all other ammunition stats remain copied unchanged.

- 2026-12-01 06:29:38 PST (America/Los_Angeles) — Replaced Wan Chien’s JSOW equivalent with the plane Kh-59MK2 launcher, pylon and ammunition per Tim; verified the two-missile standoff inventory and preserved existing Kh-59MK2 users.

- 2026-12-01 06:37:21 PST (America/Los_Angeles) — Replaced the remaining AIM-9s with TC-1s on F-CK-1 SEAD and standoff strike per Tim; both CAP packages already used TC-1; quantities unchanged.
- 2026-12-04 20:31:24 PST (America/Los_Angeles) — TC-2C MaxSpeed and Acceleration now 1.25x the AIM-120 (1437.5 / 250), at Tim’s 4 December request; was MaxSpeed +10%.
- 2026-12-04 20:38:59 PST (America/Los_Angeles) — TC-2C range 3750 (7,500 m on the card, was 8,000 m) at Tim’s request.
- 2026-12-04 21:35:52 PST (America/Los_Angeles) — F-CK-1 C and A MLU get separate packages from Tim’s load_out_1.pdf; new TC-3 (AIM-260 copy, 9,000 m card range, 30% faster than the AIM-120); provisional 165-point Super Air Superiority.
- 2026-12-24 20:5x PST (America/Los_Angeles) — Loadout names in the China scheme (Osama): 32 names on 7 aircraft, names only.
- 2026-12-24 20:4x PST (America/Los_Angeles) — Quantities removed from the loadout names (Osama); F-16V and Mirage 2000-5 read Light CAP / CAP / Heavy CAP.

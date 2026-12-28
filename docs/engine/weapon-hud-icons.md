# Weapon and loadout icons (HUDIcon / OptionPicture)

**Infantry icons should face right in both states on both lists.** The earlier rule confused two different buttons. The weapon list mirrors both states. The loadout button rotates both states only for pictures that the game labels `WeaponIcon`.

Keep FA infantry source fills solid pale and facing right. Keep their outlines facing left. `ChinaUi` prepares the sprites once when it populates the cache. The PNGs remain unchanged.

---
**Details (read from files and the runtime source, 8 Dec 2026; MTL-30 icon work, Lateralus UI thread)**
- Vanilla `unitweaponicons` textures: 234x90 or 936x360 (2.6:1), weapon ~96% of the width.
  - Plain: solid (231,248,229) with thin see-through part lines.
  - Outline (INF_SMAW): ~4 px (231,248,229) stroke at 936 width; a dark (24,20,16) band just inside at alpha ~136 fading over ~8 px; interior
    pale at alpha 25; dark drop shadow under the shape.
- **Weapon list.** On Steam build 27085931, the Unit Info Card Weapon List Button prefab rotates Fill Icon and Outline Icon 180° around Y. HUD Weapon Item also rotates the icon. The cache reverses the reviewed fill so both sprites enter the list facing left.
- **Loadout.** Unit Option List Button has no fixed mirror. `UnitOptionButton.Init` (0x5DDB10 in that build) checks the picture's addressable labels. Custom cache entries have no native label. For option 1486 use `FA_PLA_LOADOUT_MTL30`. Its fill stays as drawn and the cache reverses its outline. Weapon 365 still uses `FA_PLA_WP_MTL30`. Both addresses share the same two source files.
- **Review.** See `mod/source/runtime-qa/InfantryIcons.txt` for each custom weapon address and the first 16 hexadecimal characters of the SHA-256 of each alpha channel (fill, outline). Review both states before updating either value. The batch check in `tools/pla-specs/lateralus/weapon_icons_1210.py` also checks assignments, proportions and relative facing. Stock sprites use the game's normal rendering.
- **Evidence.** The 14 December screenshot shows a reversed selected QBZ-192 beside correct outlines. The prefab and initialization code explain the difference. The corrected result is a prediction from offline checks pending an in-game test.
- ON/OFF (10 Dec 2026): the battle unit card shows the FILL while a weapon is on. FA fills before 0.9.13-dev.3 were grey copies of the outline,
  so weapons that were on looked off (Lateralus, Godswords QBZ-191 screenshot). Vanilla: solid pale.
- Registration: `ChinaUi.cs` seeds every embedded resource `FreedomArrow.icons.FA_PLA_*.png` into `IconsLoader._sprites` (plain, `outline\`,
  `small\`), and maps `X_OUTLINE` to `outline\X`. `FA_US_WP_MTL30` (25 Nov) never loaded for this reason.
- Generator for the MTL-30: `tools/icons-src/make_mtl30_fn.py` (photo trace, 8x supersample, smoothing, plain + mirrored outline).
- The 10 Dec conversion of the other 29 FA weapon icons: `tools/icons-src/fix_weapon_icons_1210.py` (solid fill from the old fill's alpha,
  fill mirrored to muzzle right, both padded to 936x360). FA_US_WP_SPEAR_SHORTY renamed FA_PLA_WP_SPEAR_SHORTY: the old name never loaded.

## Eurocorp infantry icons (24 Dec 2026)

26 icons `FA_PLA_WP_EU_*`, generator `tools/icons-src/euro_weapons/icons.py` (needs numpy, scipy, pillow, opencv), sources in `docs/credits/euro-weapon-icons.md`.
Part lines are 5 px gaps between solid parts, as in INF_SMAW; rifles also have 3 px detail lines (gaps in the fill, pale lines in the outline). A launcher on a rifle follows INF_M4A1_M203: rifle at alpha 155 in the fill and 25 in the outline.
The facing check therefore compares only the solid part (alpha above 200). Not seen in a game yet.

## Aircraft and vehicle weapon pictures (not infantry)

**Short answer:** `ChinaUi` prepares only the infantry pairs in `InfantryIcons.txt`. For every other FA picture the files carry the facing. A weapon-list picture has both files nose-left, because the list mirrors both states. A loadout picture has both files nose-right, because the loadout button does not mirror a custom picture. One address cannot serve both lists.

---
**Details (Osama 20 Dec 2026, J-36 Arsenal screenshot: "PL-21 and PL-17 are poiting the wrong way in their icons and even loadout icons")**
- Before: `FA_PLA_PL17`, `FA_PLA_PL21` and `FA_PLA_HJ10` had the fill nose-right and the outline nose-left. The weapon list showed the fill (weapon on) nose-left. The loadout list showed the outline (option not selected) nose-left.
- Now: those three addresses are weapon-list pictures with both files nose-left. `FA_PLA_LOADOUT_PL17` is the loadout picture, both files nose-right; three options use it (J-36 Mixed CAP and Heavy CAP, J-10C Light CAP; `tools/pla-specs/osama_pl_icons_1220.py`).
- `weapon_icons_1210.py` pins both groups (`LIST_LEFT`, `LOADOUT_RIGHT`) by alpha hash and checks that a weapon-list picture is on no option and a loadout picture on no weapon.
- Not changed: `FA_PLA_WP_LSDW_DAZZLER` as the LSDW option picture has the old pair, so its outline faces left in the loadout list.
- Basis: the 20 Dec screenshot and the prefab reading above. The corrected files have not been seen in a game.

## AIM-424 Malice (26 Dec 2026)

- Addresses: `FA_PLA_AIM424` on the weapon (weapon list, both files nose-left) and `FA_PLA_LOADOUT_AIM424` on the F-35C's two bay options (both files nose-right). Both are pinned in `weapon_icons_1210.py`.
- Generator: `tools/icons-src/make_aim424.py`. The shape is drawn to the US Navy's numbers (13.5 ft long, 13.5 in body, 26.2 in span) and to its two photos, not traced: four test rounds on an F/A-18E (DVIDS 9879419) and one round in an F-35C bay beside an AMRAAM on the bay door (DVIDS 9879420).
- Read at: <https://theaviationist.com/2026/08/23/us-navy-reveals-aim-424-malice-lraam/>, <https://www.twz.com/air/aim-424-malice-very-long-range-air-to-air-missile-emerges-from-the-shadows>, <https://breakingdefense.com/2026/08/navy-reveals-new-long-range-air-to-air-missile-dubbed-malice/>. US Navy pictures are public domain.
- Not seen in a game.

## HJ-16, HJ-10 and CH-901 launchers (27 Dec 2026)

- Before: all of them showed the Spike's box launcher (`VEH_SPIKE_LR`), the HJ-10 FNF loadout the infantry Javelin. A first version of the HJ-16 picture showed the missile (814dff0b); Osama asked for the launcher.
- Addresses: `FA_PLA_HJ16` on the HJ-16 weapons (weapon list, both files left); `FA_PLA_LOADOUT_HJ16`, `FA_PLA_LOADOUT_HJ10` and `FA_PLA_LOADOUT_CH901` on 6 + 6 + 4 loadout buttons (both files right). All pinned in `weapon_icons_1210.py`.
- Generator: `tools/icons-src/make_cn_launchers.py`. HJ-16 = the tube and bracket on our VN-17 model, as on the real one (<https://www.globalsecurity.org/military/world/china/vn-17.htm>). HJ-10 = the launcher of our HJ-10 model without its sight mast. CH-901 = the drone and its launch tube after <https://www.popsci.com/china-sells-new-laser-gun/>, at a lower angle.
- Not seen in a game.

## HJ-8E and HJ-8H (27 Dec 2026)

- Before: the HJ-8E showed the Konkurs, the HJ-8H the Kornet (squad and weapon) and the vehicle Konkurs.
- Infantry: `FA_PLA_WP_HJ8E`, `FA_PLA_WP_HJ8H` (pair and facing in `InfantryIcons.txt`). Vehicles (Lynx IFV, ZSD-251): `FA_PLA_HJ8H` in the weapon list, `FA_PLA_LOADOUT_HJ8H` on the loadout button (pinned in `weapon_icons_1210.py`).
- Squad icons (`ThumbnailFileName`): `FA_PLA_INF_WPN_HJ8E`, `FA_PLA_INF_WPN_HJ8H`, in the format of the game's labels: white, muzzle right, `_OUTLINE` = 3 px line with an empty inside, soft shadow.
- Generator and photo sources: `tools/icons-src/make_hj8.py`. The HJ-8H has the light launcher (Red Arrow 8L), with which its maker shows that missile. Not seen in a game.

## QN-202, CH-901 and QN-502 (27 Dec 2026)

- `FA_PLA_WP_QN202` is redrawn: the old trace looked like a Javelin; the real launcher is a thin tube (Osama: "super skinny"). It is on the QN-202 of the Whistling Arrows only.
- The weapons that borrowed it: CH-901 of the Blood Wolves `FA_PLA_WP_CH901` (infantry pair), CH-901 of the Type 100 CSV `FA_PLA_CH901` and QN-502 of the QN-506 `FA_PLA_QN502` (vehicle weapon list, both files left).
- Generator and photo source: `tools/icons-src/make_qn202.py`. Not seen in a game. In battle the soldier still holds the game's Javelin model (`ModelFileName`).

## Document change log
- 2026-12-10 15:5x PST (America/Los_Angeles) — First version (format, facing, FA_PLA_ registration).
- 2026-12-10 16:2x PST (America/Los_Angeles) — Corrected facing (fill as drawn, outline mirrored), solid white fill requirement, build check, Spear Shorty rename (Lateralus).
- 2026-12-14 17:54:38 PST (America/Los_Angeles) — Corrected the December 10 explanation of the two lists and documented the custom infantry sprite checks.
- 2026-12-20 21:4x PST (America/Los_Angeles) — Added the rule for non-infantry pictures and the PL-17 / PL-21 / HJ-10 fix (Osama).
- 2026-12-24 13:27:00 PST (America/Los_Angeles) — Added the Eurocorp infantry icons (Osama).
- 2026-12-26 21:52:00 PST (America/Los_Angeles) — Added the AIM-424 Malice pictures (Osama).
- 2026-12-27 21:45:00 PST (America/Los_Angeles) — Added the HJ-16 pictures (Osama).
- 2026-12-27 22:25:00 PST (America/Los_Angeles) — HJ-16 picture is now the launcher; added the HJ-10 and CH-901 loadout pictures (Osama).
- 2026-12-27 23:15:00 PST (America/Los_Angeles) — Added the HJ-8E and HJ-8H pictures (Osama).
- 2026-12-27 23:25:00 PST (America/Los_Angeles) — QN-202 redrawn; added the CH-901 and QN-502 weapon pictures (Osama).

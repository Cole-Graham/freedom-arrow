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

## Document change log
- 2026-12-10 15:5x PST (America/Los_Angeles) — First version (format, facing, FA_PLA_ registration).
- 2026-12-10 16:2x PST (America/Los_Angeles) — Corrected facing (fill as drawn, outline mirrored), solid white fill requirement, build check, Spear Shorty rename (Lateralus).
- 2026-12-14 17:54:38 PST (America/Los_Angeles) — Corrected the December 10 explanation of the two lists and documented the custom infantry sprite checks.

# Weapon and loadout icons (HUDIcon / OptionPicture)

**Short answer.** A weapon icon is two files. The FILL (`address.png`) is shown when the weapon is ON in battle, or its tab / loadout option is
selected; it must be a solid pale (231,248,229) silhouette and point the muzzle RIGHT. The OUTLINE (`address_OUTLINE.png`) is shown when the
weapon is off or not selected; the game mirrors it, so the file points the muzzle LEFT. Both on the vanilla 936x360 canvas (2.6:1). FA icons
load only if named `FA_PLA_*.png` (+ `FA_PLA_*_OUTLINE.png`). These are design requirements (Lateralus, 10 Dec 2026) and every build checks
them (`tools/pla-specs/lateralus/weapon_icons_1210.py`).

---
**Details (read from files and the runtime source, 8 Dec 2026; MTL-30 icon work, Lateralus UI thread)**
- Vanilla `unitweaponicons` textures: 234x90 or 936x360 (2.6:1), weapon ~96% of the width.
  - Plain: solid (231,248,229) with thin see-through part lines.
  - Outline (INF_SMAW): ~4 px (231,248,229) stroke at 936 width; a dark (24,20,16) band just inside at alpha ~136 fading over ~8 px; interior
    pale at alpha 25; dark drop shadow under the shape.
- Loadout option pictures (`OptionPicture`) use the same addresses and the same stretch; a 3.9:1 FA icon looked squeezed sideways.
- Facing (corrected 10 Dec 2026 from Lateralus's screenshots; the 8 Dec rule "draw FA icons muzzle right" was half wrong): the game draws
  the FILL image as it is and MIRRORS the OUTLINE image. Evidence: MTL-30 with both files muzzle right showed backwards in the Arsenal
  weapon list (tab not selected = outline) and the right way in the loadout list (option selected = fill); QBZ-191 with both files muzzle
  left showed backwards on the battle unit card while ON (fill). The 24 Nov QBU-10 flip (file muzzle right, then backwards in the Arsenal
  list) fits the same rule. Which UI layout carries the mirror is not read from code (it is in the prefabs); not yet seen in game after the
  fix. Extracted vanilla textures face left; how vanilla fills end up pointing right is not known.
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

# Weapon and loadout icons (HUDIcon / OptionPicture)

**Short answer.** A weapon icon is two sprites: the address itself (`HUDIcon`, plain, shown when the row is selected) and `outline\<address>`
(shown otherwise). The game stretches each sprite to the slot, so draw on the vanilla 936x360 canvas (2.6:1). Vanilla textures face left in
the bundle but the Arsenal shows them facing right; FA sprites are shown as drawn, so draw FA icons muzzle right. FA icons load only if the
embedded file is named `FA_PLA_*.png` (+ `FA_PLA_*_OUTLINE.png`).

---
**Details (read from files and the runtime source, 8 Dec 2026; MTL-30 icon work, Lateralus UI thread)**
- Vanilla `unitweaponicons` textures: 234x90 or 936x360 (2.6:1), weapon ~96% of the width.
  - Plain: solid (231,248,229) with thin see-through part lines.
  - Outline (INF_SMAW): ~4 px (231,248,229) stroke at 936 width; a dark (24,20,16) band just inside at alpha ~136 fading over ~8 px; interior
    pale at alpha 25; dark drop shadow under the shape.
- Loadout option pictures (`OptionPicture`) use the same addresses and the same stretch; a 3.9:1 FA icon looked squeezed sideways.
- Facing: extracted vanilla files face left (muzzle left); in Lateralus's 8 Dec Arsenal screenshot every vanilla icon pointed right while the
  muzzle-left FA icon did not flip. Older FA icons drawn muzzle-left (QBZ family) probably show backwards; not changed.
- Registration: `ChinaUi.cs` seeds every embedded resource `FreedomArrow.icons.FA_PLA_*.png` into `IconsLoader._sprites` (plain, `outline\`,
  `small\`), and maps `X_OUTLINE` to `outline\X`. `FA_US_WP_MTL30` (25 Nov) never loaded for this reason.
- Generator for the MTL-30: `tools/icons-src/make_mtl30_fn.py` (photo trace, smoothing, plain + outline).

## Document change log
- 2026-12-10 15:5x PST (America/Los_Angeles) — First version (format, facing, FA_PLA_ registration).

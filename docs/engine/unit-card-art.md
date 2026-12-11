# Battle unit card art (_BASIC / _HOVER)

**Short answer.** The battle unit card (`HUDUnitInfo`) has two images on the same spot: `_unitImageBase` shows `<PortraitFileName>_BASIC`
(the unit cut out, grey, transparent background) and `_unitImageHover` shows `<PortraitFileName>_HOVER` (the colour picture inside a soft
oval) when the mouse is over the card. Vanilla draws both on one 816x548 frame, lined up exactly. Every FA unit needs both. Since
0.9.13-dev.3 the runtime builds them from the unit's card picture and a stored cut-out mask (`CardArt.cs`).

---
**Details (read from the 27085931 il2cpp dump and the unitportraits bundle, 10 Dec 2026; Lateralus thread)**
- Classes: `HUDUnitInfo` fields `_unitImageBase` (0x20), `_unitImageHover` (0x28), `_hoverUiZone` (0x58). Loaders:
  `IconsLoader.LoadUnitBasicPortrait(portrait, Image)` and `LoadUnitHoverPortrait(portrait, Image)`. Whether the swap fades or snaps is in
  the prefab, not read.
- Vanilla files (US FORECON, M3A2_CFV): `<name>.png` card picture, `<name>_BASIC.png` (grey cut-out, light and contrasty; infantry fades out
  at the bottom), `<name>_HOVER.png` (colour, soft oval about 85% x 80% of the frame, ~50 px feather). All 816x548.
- FA before 0.9.13-dev.3: `CardIcons.cs` gave `_BASIC` and `_HOVER` the full rectangular card picture, so the battle card showed a
  rectangle and nothing changed on mouse-over (Lateralus, Godswords screenshot).
- FA now (`CardArt.cs`, called from `CardIcons.Seed`, no new hook): masks `icons/<card>.mask.png` (8-bit, 816x548) made by
  `tools/icons-src/card_art_masks.py` (rembg BiRefNet-general-lite, specks under 0.4% removed). On first request the runtime builds:
  - `_BASIC`: luminance over the unit stretched (2nd..99th percentile -> 35..250, gamma 0.85), alpha = mask; a unit cut by the frame
    bottom or taller than 60% of it fades out over its lowest 22%.
  - `_HOVER`: colour picture, oval around the unit (radii 62%/72% of its box, capped 47%/42% of the frame, at least 34%/30%; 40 px inset,
    ~28 px soft edge), same bottom fade.
  - Built once per card, DXT-compressed, kept for the session. Black Eagle keeps its card picture (its card is a crop of a larger
    screenshot). New FA card pictures need a mask: run the mask script, then copy `<card>.mask.png` into `icons/`.
- Logs: `FREEDOM_ARROW_CARD_ART <address> made (n so far)` for the first 3 and every 25th; `FREEDOM_ARROW_CARD_ART_FAILED` turns it off
  and falls back to the card picture.

## Document change log
- 2026-12-10 17:4x PST (America/Los_Angeles) — First version (Lateralus: transparent battle card art and hover for every FA unit).

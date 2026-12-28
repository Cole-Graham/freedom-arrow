# Zone values on the zone icon ("+4" tab)

**Short answer.** Since 27 Dec 2026 a zone's value is part of the game's own zone icon: a dark tab that comes out of the right side of the ring. It moves, turns,
scales and hides behind hills with the icon. Zone icons also stay bigger when the camera is far away. Basis: game code and prefab (BA build 27569374); not yet
checked in game.

---

**The game's icon**

- Prefab `ObjectiveZoneLabel`: `LabelBody` (7.35 above the ground point) holds SpriteRenderers `Border` (576 px, ring and glow), `Background` (256), `Center`,
  `CaptureWhiteBackground` and `ObjectiveCaptureProgress` (272 px ring), `ZoneIcon` (the letter, 128 px); 100 px = 1 unit, layer 5, orders 0 to 4. `LabelLine` is the pole.
- Letter and progress are turned 180 degrees round y: the group's +z looks at the camera, so without the turn +x is left on the screen.
- Materials `ObjZone_*`: HDRP/Unlit, transparent, depth test LessEqual. `ObjectiveZoneLabel.Awake` makes a copy per zone; `SetColor` writes `Material.color`;
  `SetZoneIcon` sets the sprite and the material's main texture.
- `ObjectiveZoneLabelSystem.Update` (0x52E490) turns each icon to the camera every frame and sets its scale from the distance: `UiConfig.ObjectiveLabelMinScale` (2) at
  `LabelsMinScaleDistance` (50) to `ObjectiveLabelMaxScale` (20) at `LabelsMaxScaleDistance` (2,000), the same after that. Spawn and mission markers use the same two distances.

**Our part** (`mod/source/conquest/ZoneLabels.cs`)

- `ZoneLabels`: three sprites (tab, outline, number) under `LabelBody`, orders 5 to 7, with copies of the letter's material. The outline takes the ring's colour four
  times a second. `View.DrawWeights` calls it while the round banner may show; it hides at the match end.
- Pictures: `icons/zone-values.png` from `tools/zone-values/make_sheet.py` (+1 to +20, Inter ExtraBold). The room right of the number is `RIGHT` in that script. After a
  change of the shape, copy the printed numbers to `TabX` and `NumberX`.
- `ZoneIconScale`: hook on the constructor of `ObjectiveZoneLabelSystem` (once per match). It gives that system its own copy of `UiConfig` that grows along the same line to
  3,550. Calculated for a 1440p screenshot of 20 Dec: 36 px near stays 36, 20 px becomes 34, 14 px becomes 24.
- Logs: `FREEDOM_ARROW_ZONE_LABELS` (first value placed, no icon, no picture), `FREEDOM_ARROW_ZONE_ICON_SCALE` (installed, applied, failed).

**Before** (11 to 27 Dec 2026): TextMeshPro text on a screen overlay. It sat 50 px too low, its gap was measured from the glow, and the font was not found: the game's
fonts are named `Inter-ExtraBold SDF`.

## Document change log
- 2026-12-27 16:54 PST (America/Los_Angeles) — Values are sprites in the game's icon; icons bigger at a distance (Lateralus). Page rewritten.

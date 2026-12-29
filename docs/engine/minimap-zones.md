# Zones on the minimap

**Short answer: each zone has its real size, shape and angle on the minimap, exactly to scale, in the game's own colours** (Lateralus, 28 December 2026). Code: `mod/source/runtime-qa/MinimapZones.cs`. Not seen in a match.

- Rectangles, circles and ovals. There is no minimum size: on Dead Center 2v2 the smallest zones are about 4 px wide at 1440p with the minimap at 100 %.
- An oval outline is also the capture area on the conquest maps (`OvalCapture.cs`).
- Ejected pilots (units 322 to 327) do not count in any zone of the conquest maps: they cannot capture, neutralize, hold or block it (`OvalCapture.cs`, Lateralus 28 December 2026). Not verified in a game.
- It works on every map, the game's own included. If it fails, it turns itself off and the game's markers come back at 1.6 times their size (`MinimapSize.cs`).

---
**Details (game code and data, build 27569374)**
- `MiniMapBehaviour.LoadObjectiveZones` (RVA `0x45E7B0`) puts one 18 x 18 marker per zone at the zone's place (`Minimap_ZoneRect`, `Minimap_ZoneCircle`) and never sizes or turns it.
- `GetMinimapPosition` uses one scale for both axes: `MapImageSize` / longest side of the map.
- `SetObjectiveZoneColor` sets `MiniMapObject.ColorObject.color`. Our outline (`UILineRenderer`, 1.2 units wide) takes that place, so the game colours it. `ZoneBg`, the dark ground, stretches with the marker.
- Size: `ObjectiveZoneData.Scale` X and Z. Checked on a screenshot of Bay of Winds (28 Dec 2026): 7 zones, 28 corners in the 3D view, mean error 1.6 px at 100 % of that size, 6 px at 95 % and 7 px at 105 %.
- Log: `FREEDOM_ARROW_MINIMAP_ZONES` once per match, with the number of zones.

## Document change log
- 2026-12-28 16:29 PST (America/Los_Angeles) — First version (Lateralus).
- 2026-12-28 16:46 PST (America/Los_Angeles) — Pilots do not count in zones (Lateralus).

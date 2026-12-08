# Editor measuring ruler (MeasurementRuler) and an observer ruler

Read from BA 27085931 (GameAssembly + Il2CppDumper, 8 Dec 2026, Lateralus UI thread). Nothing changed by FA yet.

## The editor ruler

- `BrokenArrow.MissionEditor.Tools.MeasurementRuler` (MonoBehaviour, TypeDefIndex 1032). Fields: `_line`, `_circle` (prefab transforms),
  `_dictLineDiv`, `_dictCircleDiv`, `_editorTip` (the text), `_leftCtrl` (`KeyControl`), `_raycaster` (`Raycaster`), `_cameraObjectHandler`.
  `Init(IMissionEditor, CameraObjectHandler)` ties it to the mission editor, so it is not usable outside the editor scene as it is.
- `ProcessRule(Vector3 pos)` (RVA 0x211F30): the number is the straight 3D distance `sqrt(dx² + dy² + dz²)` between the start point and the
  cursor point, in world units, passed to `ToRoundString` and joined with a suffix ("m"). With left Ctrl held it shows the square of that
  distance with another suffix (area). Below a small minimum distance the tip text is cleared. The line and circle transforms are scaled by
  distance / `_dictLineDiv` and / `_dictCircleDiv`.
- `OnRender(GLRender)` (RVA 0x211DA0) draws the circle with `GLRender.DrawCircleLines`.
- So the editor's "m" is world units. The unit card shows **twice** the stored world units for every range (see damage-falloff.md,
  missile-flight.md): editor 500 m = 1,000 card m.

## Pieces an observer ruler can use (not yet tested in game)

- `GLRender` (TypeDefIndex 2411): static `RenderEvent` (`Action<GLRender>`), static `IsEnable`, `Begin`, `DrawLine(in Vector3, in Vector3)`,
  static `DrawCircleLines(render, ref matrix, in color, in center, radius, segments)`. `GLRender.Load` is called from `RootController.Initialize`,
  the game's root start-up, so the renderer exists in every scene, not only in the editor. Whether `IsEnable` is on in a battle is unverified.
- `Raycaster(Camera)` (TypeDefIndex 1458) is a plain class with a terrain mask; a mod can also raycast the terrain layer itself.
- Observer / replay detection already used by FA: the local side is neither Alpha nor Bravo (EnemySurrenderVote.cs), `NetworkRoomService.IsReplay`
  (MatchRecord.cs, ReplayTeams.cs), `SpectatorTeamPanel` (spectator-stats.md).

## FA observer ruler (0.9.12, `ObserverRuler.cs`, Lateralus 8 Dec 2026 "go, queue it")

- Right mouse button down on the map starts, drag measures, release clears: the editor's controls, no key. A click on the HUD does not start it.
- Ground point: `new Raycaster(Camera.main)`, `DoWaterFirstOrTerrainRaycast(null)`, `GetNearHit().point` (the editor's `GetCursorOnMap`).
- Distance: straight 3D line like the editor, shown x2 as card metres, e.g. "1,240 m". Circle round the start point, flat at its height.
- Only when `NetworkRoomService.IsReplay` or the local player is on neither Alpha nor Bravo (checked once a second).
- IMGUI on the local screen; no hook, nothing sent. Logs `FREEDOM_ARROW_OBSERVER_RULER on (replay|spectator)`, the first 3 measurements, and
  the first error (then off). Not yet tested in game; right-drag might also be bound to the spectator camera, which the test will show.

## Document change log

- 2026-12-08 13:4x PST (America/Los_Angeles) — First version: editor ruler maths and the pieces for an observer ruler (Lateralus request).
- 2026-12-08 13:5x PST (America/Los_Angeles) — Added the FA observer ruler as queued (right-drag, 3D, card metres, observers only).

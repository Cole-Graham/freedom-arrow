# Zone alerts

When a zone falls, and the game's own three zone sounds. Read from the game code (27569374), 29 December 2026. The mod does not change them; the Freedom Arrow sounds that replaced them in two dev builds are in `archive/zone-sounds`.

- `ObjectiveZoneSystem.Update` counts the units (`UpdateZoneUnits`, fills `TeamsInside`), then moves each zone's progress between 0 and 1 (`UpdateZones`, 0x210C70) by time / `CaptureTime` (15 s on most of our maps, 5 s on some). Every PC does this itself.
- One team inside: its own zone goes back up to 1; another team's zone goes down to 0 (`LostZone`, neutral), then up to 1 (`CaptureZone`).
- **Two teams inside:** nothing moves, unless the zone has `ForceNeutral` (0xA8). Then the zone falls to neutral although its owner is still in it. Every zone of all 185 scenarios of 1.0.0 has it on (data).
- Nobody inside: treated as if the owner were inside, so the progress recovers.
- Alerts: `Threatened` when the progress leaves exactly 1 on a zone of the local team, `Lost` in `LostZone`, `Captured` in `CaptureZone`, each only if the zone's `alerts` list holds it. `Threatened` is missing on 7 of our layouts (1v1 Below the Mountain, Dead Center, Klaipeda Rift, Mountain; 2v2 Chkalovsk, Highway of Death; 3v3 Chernyakhovsky).
- `AlertsSystem.PlayAlertSound(AlertType)` (0x666290) plays one FMOD event for each type: 11 threatened, 12 lost, 13 captured. Captured is the same sound for both teams.

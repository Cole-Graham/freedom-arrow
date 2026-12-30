# Zone sounds

Five Freedom Arrow sounds for zones, and the game's own three that they replace. Lateralus, 29 December 2026 (thread 1568104480459722894); code: `mod/source/conquest/ZoneSoundRules.cs` (rules), `ZoneSounds.cs` (game side), `mod/source/runtime-qa/ZoneSoundOption.cs` (settings row).

**Not heard in a match yet** (29 December 2026). Rules tested without the game: 19 cases and 109 recorded AI matches.

## What plays

- `zone-own.ogg`: the own team finished a capture. `zone-enemy.ogg`: the enemy finished one.
- `zone-attack-1.ogg`, `-4`, `-6`: a zone of the own team worth 1-3, 4-5, 6 or more starts to fall. Beeps in groups of 2+2, 3+3, 4+4+4; 587, 659, 698 Hz.
- One alert per zone in 30 s. Of several zones attacked at the same time only the most valuable one sounds. Captures of the same kind within 3 s share one sound. One sound at a time; one that would wait longer than 3 s is dropped.
- Volume: the voice commands bus and slider, base level 0.5 (`AlertSounds.ZoneLevel`). Option "Zone sounds" in the Freedom Arrow settings, on by default.
- Spectators, replays, maps without zone values, option off: the game's own sounds, as before.

## How the game does it (27569374, read from the code)

- `ObjectiveZoneSystem.Update` counts the units (`UpdateZoneUnits`, fills `TeamsInside`), then moves each zone's progress between 0 and 1 (`UpdateZones`, 0x210C70) by time / `CaptureTime` (15 s on our maps). Every PC does this itself.
- One team inside: progress goes to that team. Its own zone goes back up to 1; another team's zone goes down to 0 (`LostZone`, neutral), then up to 1 (`CaptureZone`).
- **Two teams inside:** nothing moves, unless the zone has `ForceNeutral` (0xA8). Then the zone falls to neutral although its owner is still in it. The zone data of our maps has it on.
- Nobody inside: treated as if the owner were inside, so the progress recovers.
- Alerts: `Threatened` when the progress leaves exactly 1 on a zone of the local team, `Lost` in `LostZone`, `Captured` in `CaptureZone`, each only if the zone's `alerts` list holds it. `Threatened` is missing on 7 of our layouts (1v1 Below the Mountain, Dead Center, Klaipeda Rift, Mountain; 2v2 Chkalovsk, Highway of Death; 3v3 Chernyakhovsky). Our sounds do not use that list.
- `AlertsSystem.PlayAlertSound(AlertType)` plays one FMOD event per type: 11 threatened, 12 lost, 13 captured. Captured is the same sound for both teams.

## Log lines

`FREEDOM_ARROW_ZONE_SOUNDS installed`, `watching N zones`, the first 12 sounds with the match second, the first 3 game sounds left out, the first error (ours then stop and the game's sounds return).

## The files

Made by `tools/zone-sounds/make.py` (numpy, ffmpeg); no recordings. `python tools/zone-sounds/make.py OUTDIR`.

# Zone sounds (taken out)

Five sounds for captured zones and own zones under attack. Lateralus asked for them on 29 December 2026 and took them out on 30 December 2026 ("I still don't like them much... save the sound if I decide to come back to it later", "just keep the vanilla zone capture/lost sounds"). They were in 1.0.1-dev.2 (build 611) and 1.0.1-dev.3 (build 616), never in a release, and no match with them is in the logs.

- `zone-own.ogg`, `zone-enemy.ogg`: a capture is complete. `zone-attack-1.ogg`, `-4`, `-6`: an own zone worth 1-3, 4-5, 6+ starts to fall.
- `make.py OUTDIR` makes the five files again (numpy, ffmpeg).
- The code is commit `d1b52e5f`; the commit that added this folder took it out. To bring it back: restore `ZoneSoundRules.cs`, `ZoneSounds.cs`, `ZoneSoundOption.cs` and the small changes in `Mod.cs`, `AlertSounds.cs`, `Runtime.cs`, `ZhOptions.cs` from `d1b52e5f`, and put the sounds in `mod/source/UserData/FreedomArrow/audio`.
- **Change this first when it comes back:** load each file once as a sample (as `AlertSounds.Short` does), not as a new stream for each sound. Measured on 30 December 2026 with the game's own `fmodstudio.dll` outside the game: a new stream held the calling thread about 10 ms for each sound, a loaded sample 0.1 ms. Neither way leaked in thousands of sounds; a test that never released its streams grew, as it should.
- How the game's own zone alerts work: `docs/engine/zone-alerts.md`.

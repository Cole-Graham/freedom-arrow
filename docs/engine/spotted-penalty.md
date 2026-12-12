# Spotted penalty and weapon flash

**Short answer.** A ground target is seen out to optics × min(stealth × max(WeaponFlash, SpottedPenalty) / cover, 1.5), and then no further than the observer's spotting cap. The 1.5 is the game's `FogOfWarConfig.MaxAntiVisible` (vanilla, unchanged). The game sets SpottedPenalty to 2.2 (open or building, `detection-config.json`) while the unit is spotted, and WeaponFlash rises by the weapon's `FlashPerShot` per shot (cap 2.2) and falls back to 1.0 once a second. From 0.9.13-dev.4, FA lowers a spotted unit's penalty (1.7; 1.2 from the build after 0.9.13-dev.8) once its WeaponFlash has stayed at or below 1.0 for 10 s (`QuietSpotted.cs`). Read from game code; the FA rule is not yet tested in a game.

*Why the quiet penalty did nothing for vehicles (12 Dec 2026, Lateralus's dev.8 test logs; read from code and calculated, not measured):*
- `CalculateVisionRangeForTarget` (RVA 0x7283A0, BA 27085931) clamps the ground multiplier at `MaxAntiVisible` 1.5 (0x728856). A vehicle (stealth 1.0, raw 1.0) in the open gets min(2.2, 1.5) = 1.5 and min(1.7, 1.5) = 1.5: the same range. The dev.8 log shows `QuietSpotted` did write 1.7 (5 `quiet_spotted` lines).
- The spotting cap then limits the range to 1,075 raw (2,150 m) for every ground optics tier from 550 to 1,950 raw. A raw-1.0 target at 1.5x hits that cap from 717 raw optics up.
- With 1.2 (queued after dev.8, `fb6d4ad2`), a raw-1.0 vehicle gets 1.2x instead of 1.5x. That changes its keep range only against observers with optics 550 raw (825 -> 660) or 800 raw (1,075 capped -> 960). From 1,050 raw optics up the cap gives 1,075 either way.
- Infantry (stealth 2.0, raw 0.5) were affected already at 1.7: 1.1x -> 0.85x (1.2: 0.6x), e.g. 800 raw optics 880 -> 680 (1.2: 480).

*Details:*
- `FogOfWarComponent` (per unit): `AntiVisible` 0xC (raw stealth), `WeaponFlash` 0x10, `SpottedPenalty` 0x14.
- `FogOfWarUnit.CalculateVisionRangeForTarget` takes the larger of `SpottedPenalty` and `WeaponFlash` (see low-altitude-and-air-sight.md 2a).
- `SpottedPenaltySystem` writes `SpottedPenalty` only on spotted-state or loaded-state changes (`OnChanged<FogOfWarVisibleMarker>`, `OnChanged<LoadedComponent>`), from `FogOfWarConfig.SpottedPenalty` / `SpottedPenaltyBuildings`.
- `WeaponFlashSystem` (`_everySecond` timer, `Update` 0x7714D0) lowers `WeaponFlash` by `FogOfWarConfig.FlashReduction`, then raises it to a floor: the unit's `SpottedPenalty` while it is spotted, else 1.0. So a spotted unit's flash equals its penalty without any shot (read from code; seen in Lateralus's 12 Dec dev.9 editor test: Abrams with 0% ammo at flash 2.2).
- `QuietSpotted.cs` (from the build after 0.9.13-dev.9, Lateralus 12 Dec: "tracking the last time it actually fired"): a postfix on `ShootingSystem.WeaponForceFire` (0x8BF7D0) records when each unit (the weapon's `ParentComponent.Root`) last fired. That method is the game's shot and the only game code that adds `FlashPerShot` to `WeaponFlash`, so the rule sees every shot the game's own flash sees. A spotted unit with no shot for 10 s gets 1.2; a shot restores 2.2. Flash is no longer used to detect shots (the floor above made it unreliable; dev.4–dev.9 never held 1.2). While the penalty is 1.2 the noise is max(flash, 1.2), so it still tapers from a shot's flash at 0.15 a second.
- `QuietSpotted.cs` (Lateralus 10 Dec 2026): every 0.25 s game time, remembers when each unit last had `WeaponFlash` > 1.0; a spotted unit quiet for 10 s gets `SpottedPenalty` 1.2 (1.7 until 12 Dec 2026), and the game's value (2.2) is written back as soon as it flashes again. No Harmony hook (same component access as `SupplyStealth.cs`).
- Flash per shot (0.9.13-dev.3 data): infantry Javelin (62) and Javelin LWCLU (659) 1.0, one missile per shot; Delta Force Fletcher (536) 1.0 per rocket, 4 rockets 3 s apart.

## Document change log

- 2026-12-10 18:2x PST (America/Los_Angeles) — New: spotted penalty, weapon flash and the quiet 1.7 rule (Lateralus).
- 2026-12-12 02:00 PST (America/Los_Angeles) — Quiet spotted penalty lowered from 1.7 to 1.2 (Lateralus).
- 2026-12-12 11:40 PST (America/Los_Angeles) — Added the 1.5 MaxAntiVisible clamp and the spotting cap to the formula, and why the quiet penalty did not change vehicle ranges in dev.8 (Lateralus's test).
- 2026-12-12 12:4x PST (America/Los_Angeles) — WeaponFlashSystem's spotted floor and the QuietSpotted shot detection fix (Lateralus's dev.9 test).
- 2026-12-12 12:5x PST (America/Los_Angeles) — Quiet rule now tracks real shots (WeaponForceFire postfix) instead of flash (Lateralus).

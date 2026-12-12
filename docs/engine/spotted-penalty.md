# Spotted penalty and weapon flash

**Short answer.** A target is seen out to optics × stealth × max(WeaponFlash, SpottedPenalty). The game sets SpottedPenalty to 2.2 (open or building, `detection-config.json`) while the unit is spotted, and WeaponFlash rises by the weapon's `FlashPerShot` per shot (cap 2.2) and falls back to 1.0 once a second. From 0.9.13-dev.4, FA lowers a spotted unit's penalty (1.7; 1.2 from the build after 0.9.13-dev.8) once its WeaponFlash has stayed at or below 1.0 for 10 s (`QuietSpotted.cs`). Read from game code; the FA rule is not yet tested in a game.

*Details:*
- `FogOfWarComponent` (per unit): `AntiVisible` 0xC (raw stealth), `WeaponFlash` 0x10, `SpottedPenalty` 0x14.
- `FogOfWarUnit.CalculateVisionRangeForTarget` takes the larger of `SpottedPenalty` and `WeaponFlash` (see low-altitude-and-air-sight.md 2a).
- `SpottedPenaltySystem` writes `SpottedPenalty` only on spotted-state or loaded-state changes (`OnChanged<FogOfWarVisibleMarker>`, `OnChanged<LoadedComponent>`), from `FogOfWarConfig.SpottedPenalty` / `SpottedPenaltyBuildings`.
- `WeaponFlashSystem` (`_everySecond` timer) lowers `WeaponFlash` by `FogOfWarConfig.FlashReduction`.
- `QuietSpotted.cs` (Lateralus 10 Dec 2026): every 0.25 s game time, remembers when each unit last had `WeaponFlash` > 1.0; a spotted unit quiet for 10 s gets `SpottedPenalty` 1.2 (1.7 until 12 Dec 2026), and the game's value (2.2) is written back as soon as it flashes again. No Harmony hook (same component access as `SupplyStealth.cs`).
- Flash per shot (0.9.13-dev.3 data): infantry Javelin (62) and Javelin LWCLU (659) 1.0, one missile per shot; Delta Force Fletcher (536) 1.0 per rocket, 4 rockets 3 s apart.

## Document change log

- 2026-12-10 18:2x PST (America/Los_Angeles) — New: spotted penalty, weapon flash and the quiet 1.7 rule (Lateralus).
- 2026-12-12 02:00 PST (America/Los_Angeles) — Quiet spotted penalty lowered from 1.7 to 1.2 (Lateralus).

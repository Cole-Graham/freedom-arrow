# Do guns lead a moving target? (JRVG-1 question, 5 Dec 2026)

**Short answer:** yes. Direct-fire shells (`TrajectoryType` 10, and 400) aim at a predicted point when the target is a flying shell/missile or is moving faster than 0.01. A standing target gets no lead. The prediction uses the target's current velocity in a straight line, 2 approximation passes, so a target that turns or speeds up after the shot can still be missed. Read from game code; not measured in a match.

*Details (code reads):*

- `BattleSystemHelpers.CalculateTargetShot(weapon, target, ammoID, writeCache)`: 1.2.2.1 RVA `0x7D3ED0`, 27085931 RVA `0x8777E0`. Names resolved with the 1.2.2.1 `script.json`; the 27085931 code has the same branch layout.
- For `TrajectoryType` 10 or 400 it builds a `BallisticDataStruct` from the muzzle speed (`GetShellMuzzleSpeed`) and then:
  1. target `Has<TrajectoryShellComponent>` → `BallisticsCalculationsHelper.CalculateLeadShot(target, pos, data, 2)` (lead);
  2. else target `Has<SpeedComponent>` and `SpeedComponent.Value` > 0.01 → `CalculateLeadShot` (lead);
  3. else `CalculateBallisticsAngle` at the target position plus an up offset (no lead).
- Gravity in the ballistic data: 1.0 normally, 0.001 when the target has `UnitAircraftComponent` (shells fly almost straight at aircraft).
- `CalculateLeadShot`: 1.2.2.1 `0x81CB30`, 27085931 `0x8EBCB0`. Its other caller is `WeaponForceFire` (27085931 `0x8BF7D0`).
- **Not verified:** which of the two components an interceptable SEAD missile carries (it needs one of them to be led), and whether a proximity fuse (`RadioFuseDistance`) triggers on a missile entity or only a direct hit counts.

## Document change log

- 2026-12-05 00:5x PST (America/Los_Angeles) — New: gun lead conditions (Osama: "are we sure the ai is leading?" about the JRVG-1 against SEAD missiles).

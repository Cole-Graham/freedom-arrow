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

## Hit size of an interceptable missile, and gun dispersion (7 Dec 2026)

**Short answer:** every interceptable projectile (SEAD missiles included) is a **10 × 5 × 5** box (raw; 20 × 10 × 10 m on the card scale), the same for every round. A gun's dispersion is an angle: the miss radius at distance d is `DispersionRadius × d ÷ GetDispersionReferenceRange()` (GroundRange, else LowAltRange). For the C-RAM 20 mm (radius 1.6, GroundRange 500) the spread at its 700 low-altitude limit is 2.24 raw, smaller than the box's 5 × 5 face, so dispersion should cost few hits; lead errors should matter more. Read from game code (BA 27085931); theoretical, not yet proven in a game.

*Details:*
- `ProjectileSpawnerHelper..ctor` (0x8AA340) builds one fake `Units` row: Id 9999, Type 128, Length 10, Width 5, Height 5, and one more field 100 (+0x6C). `MakeShellTargetable` (0x8A8BB0) gives each targetable projectile a `UnitComponent` with a clone of it; the sizes are not changed per round.
- `HitDetectionSystem.GetUnitBox` (0x8A4400) uses `Units.Width`, `Height`, `Length` for the box (infantry use the squad size; Type 16 adds a battle setting).
- `ShootingSystem.WeaponForceFire` (0x8BF7D0) → `AddBallisticDeviation` (0x8BD970): radius × stress modifier (÷ a weapon factor in some cases), random disc point, offset = point × radius ÷ effective range. `DispersionMinimal` shortens the effective range at close distance (a floor on the spread).
- Not verified: whether the box sizes are full lengths or half lengths (half would double the box), and whether a blast (`HealthAOERadius`) can damage a missile.

## Document change log

- 2026-12-05 00:5x PST (America/Los_Angeles) — New: gun lead conditions (Osama: "are we sure the ai is leading?" about the JRVG-1 against SEAD missiles).
\n- 2026-12-07 10:2x PST (America/Los_Angeles) — Added the interceptable-projectile hit box (10 × 5 × 5) and how gun dispersion scales with range (Lateralus).\n
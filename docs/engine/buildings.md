# Buildings: health, damage and collapse

**Summary.** Read from the game code of BA 27085931 on 6 Dec 2026. Not measured in a game.

- **Health:** each building segment gets a `HealthComponent` with max health = `BuildingInitializer.Durability`, an integer set on the building prefab in the map (`BuildingService.InitBuildingSegment`). It is not in the unit/ammo tables. `Capacity` on the same prefab is the soldier capacity.
- **Damage to the building per hit** (`ShellHitSystem.DamageBuilding`): `BaseDamage × HealthAOEDamageModifier × DoTModifier`. A normal hit (DoT modifier 1) then loses `BuildingDamageThreshold` (5). Zero or less does nothing. Penetration and armour play no part. At 0 health the building is destroyed (`BuildingService.DestroyBuilding`).
- **Damage to soldiers inside, while it stands:** the shell's `BaseDamage` is a pool. The game picks a random squad inside, takes about one soldier's health (× 1.05, at most the squad's health), and charges the pool `that ÷ armourFactor ÷ D`, repeating until the pool runs out. `armourFactor` = `DamageFormulaHEAT(1, ammo PenetrationAtGroundRange, unit armour)`.
  - `D = m + (1 − m) × IgnoreCover`, with `m = clamp(0.18 + 0.02 × soldiers inside, 0, 1)` (`BuildingsConfig.DamageModifierFloor` 0.18, `DamageModifierPerSoldier` 0.02).
  - So more soldiers inside and more `IgnoreCover` both let more of the pool reach them. Example: 5 soldiers, IgnoreCover 0 → D 0.28; IgnoreCover 0.25 → D 0.46.
- **Collapse:** `DestroyBuilding` → `KillUnitsInsideDestroyingBuilding` → for each squad `UnitUnloadingSystem.UpdateDeadContainerSquad`, the same code as a destroyed transport. Each soldier rolls 0–99 against a survival chance; survivors are put outside, the rest die. **Not settled:** which survival value applies to buildings. The code has three paths (a fixed 100, a config integer, and one computed from container values) and I have not tied the building case to one of them. **Measured (Lateralus, 6 Dec 2026, dev build):** a 13-man squad inside a collapsing building, 3 runs: 3, 5 and 2 survivors (10 of 39, about 26% each). So the "fixed 100" path (everyone survives) is not the building path; the result fits a per-soldier chance near 25%, but 3 runs cannot pin the exact value (roughly 13–41%). Eight more runs the same evening (an enemy squad in the same building so it could be targeted, which costs about 1 friendly soldier per run): 6, 8, 5, 5, 8, 3, 6, 5 survivors. Counting 12 soldiers at risk per run, all 11 runs give 56 of 132, about 42% (roughly 34–51%); the 8 later runs alone give 48%. The spread per run fits a single chance per soldier; the first 3 runs read lower, which may be chance or a different building.

Basis: disassembly of `ShellHitSystem.DamageBuilding` (RVA 0x8B8370), `BuildingService.InitBuildingSegment` (0x884E30), `KillUnitsInsideDestroyingBuilding` (0x8865C0), `UnitUnloadingSystem.UpdateDeadContainerSquad` (0x3813A0); `BuildingsConfig` values from the 3 Nov 2026 config extract (`BuildingDamageThreshold` 5, `DamageModifierFloor` 0.18, `DamageModifierPerSoldier` 0.02, `HitColliderReduction` 1.0), which predates the 1 Dec game update; check them again before relying on them.

## Document change log

- 2026-12-06 19:3x PST (America/Los_Angeles) — New page (Lateralus 6 Dec 19:0x: how a building's health and the damage to soldiers inside are decided).
- 2026-12-06 19:2x PST (America/Los_Angeles) — Added Lateralus's collapse test (3 runs, 10 of 39 survived).
- 2026-12-06 19:3x PST (America/Los_Angeles) — Added Lateralus's 8 further collapse runs (pooled about 42% survival).

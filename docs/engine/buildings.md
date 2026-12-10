# Buildings: health, damage and collapse

**Summary.** Read from the game code of BA 27085931 on 6 Dec 2026. Not measured in a game.

- **Health:** each building segment gets a `HealthComponent` with max health = `BuildingInitializer.Durability`, an integer set on the building prefab in the map (`BuildingService.InitBuildingSegment`). It is not in the unit/ammo tables. `Capacity` on the same prefab is the soldier capacity.
- **Damage to the building per hit** (`ShellHitSystem.DamageBuilding`): `BaseDamage × HealthAOEDamageModifier × DoTModifier`. A normal hit (DoT modifier 1) then loses `BuildingDamageThreshold` (5). Zero or less does nothing. Penetration and armour play no part. At 0 health the building is destroyed (`BuildingService.DestroyBuilding`).
- **FA: building health ×2 — OFF since 9 Dec 2026** (Lateralus, freeze thread 1580361724630929449: removed with IFV supply to rule both out of the teammate-disconnect freeze; `BuildingHealthMultiplier` now 1 = vanilla, no writes; set 2 to restore). Was: (`game-config.json` `BuildingHealthMultiplier` 2, `BuildingHealth.cs`, Lateralus 6 Dec): once per map, when `BuildingService` reports `IsInitialized`, every segment's `_health`, `MaxHealth` and `HalfHealth` are multiplied. No hook. Same as halving building damage after the 5-point threshold; the damage to soldiers inside is not changed. Log: `FREEDOM_ARROW_BUILDING_HEALTH x2: N building segments …`.
- **Damage to soldiers inside, while it stands:** the shell's `BaseDamage` is a pool. The game picks a random squad inside, takes about one soldier's health (× 1.05, at most the squad's health), and charges the pool `that ÷ armourFactor ÷ D`, repeating until the pool runs out. `armourFactor` = `DamageFormulaHEAT(1, ammo PenetrationAtGroundRange, unit armour)`.
  - `D = m + (1 − m) × IgnoreCover`, with `m = clamp(0.18 + 0.02 × soldiers inside, 0, 1)` (`BuildingsConfig.DamageModifierFloor` 0.18, `DamageModifierPerSoldier` 0.02).
  - Those are the vanilla values. **FA sets `DamageModifierFloor` 0.3 and `DamageModifierPerSoldier` 0** (`game-config.json` `BuildingDamageFloor` / `BuildingDamagePerSoldier`, written by `DetectionConfig.WriteBuildings`), so in FA `D = 0.3 + 0.7 × IgnoreCover` whatever the squad size: IgnoreCover 0 → 0.30, 0.25 → 0.475.
- **Collapse (read 6 Dec, second pass):** in `UnitUnloadingSystem.UpdateDeadContainerSquad` a building container takes the branch that reads `GameConfig.OnBuildingDestroyPrecentage` (field +0x178, game spelling). For each soldier the game draws `Random(0, 100)`; if it is below that number the soldier is **killed**. The squad then loses `killed × one soldier's health`; at 0 it is dead. So the setting is a kill chance, the same for every building. FA sets it to **30%** (`game-config.json` `BuildingCollapseKillPercent`, written in `DetectionConfig.BeforePlayers`; Lateralus 6 Dec) and logs `FREEDOM_ARROW_BUILDING_COLLAPSE` with the vanilla value. Transports use `OnTransportDeathCargoKill*Floor/Multiplier` instead (FA sets the ground and low-helicopter floors to 100 in `DetectionConfig.BeforePlayers`).
- **Collapse:** `DestroyBuilding` → `KillUnitsInsideDestroyingBuilding` → for each squad `UnitUnloadingSystem.UpdateDeadContainerSquad`, the same code as a destroyed transport. Each soldier rolls 0–99 against a survival chance; survivors are put outside, the rest die. **Not settled:** which survival value applies to buildings. The code has three paths (a fixed 100, a config integer, and one computed from container values) and I have not tied the building case to one of them. **Measured (Lateralus, 6 Dec 2026, dev build):** a 13-man squad inside a collapsing building, 3 runs: 3, 5 and 2 survivors (10 of 39, about 26% each). So the "fixed 100" path (everyone survives) is not the building path; the result fits a per-soldier chance near 25%, but 3 runs cannot pin the exact value (roughly 13–41%). Eight more runs the same evening (an enemy squad in the same building so it could be targeted, which costs about 1 friendly soldier per run): 6, 8, 5, 5, 8, 3, 6, 5 survivors. Counting 12 soldiers at risk per run, all 11 runs give 56 of 132, about 42% (roughly 34–51%); the 8 later runs alone give 48%. The spread per run fits a single chance per soldier; the first 3 runs read lower, which may be chance or a different building.


## Soldiers inside: the loop, read from code (10 Dec 2026)

**Short answer:** the damage pool only reaches squads inside the **segment** the shell hits, not the whole building. A squad stays in the pick list after it dies, but then each pick costs only 0.001 HP, so almost nothing is wasted. The last partial step does damage.

*Details (disassembly of `ShellHitSystem.DamageBuilding`, BA 27085931 RVA 0x8B8370; not measured in a game):*

- The squad list is `CargoContainerComponent.UnitsInside` of the struck segment entity (`HitDamageInfo.TargetBuildingSegment`). Each segment has its own container, so squads in other segments of a multi-segment building are not in this list.
- Pool = `HitDamageInfo.BaseDamage`. Each step: random index in the list. A squad whose entity is gone (`IsAliveVersion` false) or fails the first component check is removed. If it fails one of two further component checks, the game picks again without removing it.
- Step size = min(one soldier's health × 1.05, max(squad `CurrentHealth`, 0.001)). Cost = step ÷ `DamageFormulaHEAT(1, ammo PenetrationAtGroundRange, armour)` ÷ D, capped at the pool, so the last step is partial. A cost of 0 or less removes the squad; with the 0.001 floor that does not happen, so a dead squad still in the list costs about 0.0016 per pick.
- The step is dealt through `DealUnitDamage` with `BaseDamage` = cost and `BuildingDamageModifier` = D on a copy of the hit, which keeps the original `HealthAOEDamageModifier`. `DealUnitDamage` sets `HealthComponent.CurrentHealth` at once, so the next step sees the new health.
- A segment hit by the blast but not struck (`DealAOEDamage` building list) runs the same loop with the falloff fraction below 1: the pool is charged as for a full step, but the squad takes only step × falloff. A near miss on a building therefore kills fewer soldiers than the same damage on target.

Basis: disassembly of `ShellHitSystem.DamageBuilding` (RVA 0x8B8370), `BuildingService.InitBuildingSegment` (0x884E30), `KillUnitsInsideDestroyingBuilding` (0x8865C0), `UnitUnloadingSystem.UpdateDeadContainerSquad` (0x3813A0); `BuildingsConfig` values from the 3 Nov 2026 config extract (`BuildingDamageThreshold` 5, `DamageModifierFloor` 0.18, `DamageModifierPerSoldier` 0.02, `HitColliderReduction` 1.0), which predates the 1 Dec game update; check them again before relying on them.

## Online: the building loop and the server's health update (10 Dec 2026)

**Short answer:** online, the shooter's PC does not lower an enemy squad's health when it sends a hit; it waits for the server (median about 0.15 s, all within 0.4 s in Lateralus's 0.9.12 log). Two bombs 0.01 s apart therefore both saw the first squad alive: in fight 10115373 squad 1572 (17.15 HP) took 8 picks and 42 damage, squad 1571 (20 HP) 2 picks and 10.5, leaving 2 men. `BuildingLedger.cs` (10 Dec, Lateralus "go code") fixes this on the shooter's PC. Not tested in a game.

*Details (code, BA 27085931):*
- `DealUnitDamage` (0x8B9EC0): the client branch calls `SendUnitGetDamage` (0x6AC370; the message carries the damage, two ids, no position) and never `set_CurrentHealth`. When health minus damage is 0 or less it sets `HealthComponent.PotentialDead` (+0x1) once. `_health` is +0x4.
- The damage sent is `CalculateHitDamage`'s result, FA postfixes included.
- Fix: a native detour on `ShellHitSystem.DamageBuilding` (0x8B8370, `in HitDamageInfo` = pointer; 2 direct callers) lowers each unit this PC damaged from inside the loop to min(health, max(0.5, health at first hit − damage sent)) for the call and restores it after. A `CalculateHitDamage` postfix (last) adds each step to the ledger while the loop runs. Entries end after 2 s; a unit still above the prediction then logs `FREEDOM_ARROW_BUILDING_LEDGER mismatch`. Offline and on the host the game has already lowered health, so nothing changes.
- Test: an online match; in the shooter's shot log the second bomb's picks should go to the living squad.

## Spotting soldiers inside a building: open question (10 Dec 2026)

**Short answer.** Measured by Lateralus while designing the 3.5 building cover: stealth and the building cover do apply to garrisoned
infantry. Treat that as the behaviour. A separate code branch exists whose role is not established; do not describe it as a spotting
exception.

---
- Code (BA 27085931, `FogOfWarUnit.CreateFilterTaskForTarget` 0x728970): a unit or supply target goes to `AddUnitFilterTask` with the range
  from the vision formula (stealth, bonus, cover; FA's `SpottingCap` prefix caps it). A target with `BuildingSegmentComponent` instead loops
  a list held by the segment (0x728A6C-0x728C71) and queues a sight check per enemy entry with the observer's raw ground optics
  (`FogOfWarComponent +0x0`) as budget, no stealth/cover/cap.
- Not established: what that list holds, whether garrisoned squads are also checked as units, and how far the walk to the building gets.
- 10 Dec 2026: a thread reported this branch as "occupants skip stealth and the cap, up to 5000 m". Retracted: it contradicts Lateralus's
  in-game testing. Settle only by an editor test or logging.

## Document change log

- 2026-12-06 19:3x PST (America/Los_Angeles) — New page (Lateralus 6 Dec 19:0x: how a building's health and the damage to soldiers inside are decided).
- 2026-12-06 19:2x PST (America/Los_Angeles) — Added Lateralus's collapse test (3 runs, 10 of 39 survived).
- 2026-12-06 19:3x PST (America/Los_Angeles) — Added Lateralus's 8 further collapse runs (pooled about 42% survival).
- 2026-12-06 19:4x PST (America/Los_Angeles) — Collapse kill chance is GameConfig.OnBuildingDestroyPrecentage (read from code).
- 2026-12-06 19:5x PST (America/Los_Angeles) — FA values for the in-building damage share (floor 0.3, per soldier 0); collapse kill chance 30% queued.
- 2026-12-06 19:5x PST (America/Los_Angeles) — Building health x2 queued (BuildingHealth.cs).
- 2026-12-10 01:1x PST (America/Los_Angeles) — Soldiers-inside loop read from code: per-segment squad list, dead squads cost 0.001 per pick, partial last step, near-miss falloff (Lateralus, 2 survivors after 2 GBU-55s).
- 2026-12-10 11:1x PST (America/Los_Angeles) — Online building loop: shooter PC health lag explained from Lateralus's log; BuildingLedger fix (Lateralus, thread Lateralus4).
- 2026-12-10 11:3x PST (America/Los_Angeles) — Ledger floor 0.5 HP so a bomb on all-dead squads can't loop thousands of picks (review relayed by Lateralus).
- 2026-12-10 15:5x PST (America/Los_Angeles) — Spotting inside buildings: code branch recorded as an open question; the 'skips stealth' claim retracted.

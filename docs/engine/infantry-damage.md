# Separate damage against infantry (infantry launchers)

**Short answer.** An ammunition row has one `Damage` for every target. Freedom Arrow can give a launcher round a second value for infantry. The normal value stays the damage against everything else. The detailed ammo card shows "Infantry Damage" above "Damage", only when the two values differ. Lateralus, 26 December 2026. Not tested in a game when written.

---

## Values

- **Source:** `tools/pla-specs/lateralus/launcher_damage_1226.py`, from Lateralus's sheet. The batch writes `UserData/FreedomArrow/infantry-damage.json`.
- **M72A7:** 4 against infantry, 6.5 against vehicles.
- **C90-CR-AM:** 6 against infantry, 9 against vehicles.
- **SPG-9M PG-9V (squads):** 4 against infantry, 7 against vehicles. The UAZ Kozlik has its own copy of the round with 7 for all targets.
- **SRAW MPV:** 9 against infantry, 15 against vehicles (9 for all targets before).

## Runtime (`mod/source/runtime-qa/InfantryDamage.cs`)

- **Battle:** postfix on `BattleSystemHelpers.CalculateHitDamage`, priority VeryHigh. For a listed round and a target with `InfantryUnitComponent`: `result × infantry damage ÷ Damage`. Falloff, penetration, armour and cover do not change.
- **It also runs when the game scores a shot** (choice of round and target), so an SPG-9 team compares its two rounds with the real values.
- **Soldiers in buildings:** each step of the building loop goes through the same method, so they get the infantry value. The damage to the building itself uses the normal value ([buildings.md](buildings.md)).
- **Stress** from lost health follows the lower damage. The `StressDamage` part does not change.
- **Card:** postfix on `AmmoInfoExpansionPanel.Init` (detailed card only).
- **Log lines:** `FREEDOM_ARROW_INFANTRY_DAMAGE`: two install lines, the first 5 changed results, the first 5 card lines, the first error per part.

## Website tools

- The DPM visualizer, the damage calculator and the Armory use the infantry value from 26 December 2026. `work/team-site/build_data.py` reads `infantry-damage.json` from the package and writes `InfantryDamage` on the round. `bin/ba-site-data` at the release fills it for the live version. Older packages without the file are unchanged.
- `dev-tools/dpm_visualizer` (retired desktop version) reads `Ammunitions.Damage` only.

## Document change log

- 2026-12-26 21:1x PST (America/Los_Angeles) — New page (Lateralus "go", thread 1568104480459722894).
- 2026-12-26 21:4x PST (America/Los_Angeles) — Website tools read the infantry value.

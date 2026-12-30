# SEAD targeting: why SEAD fires at radars nobody has spotted

**Short answer:** a weapon whose ammo has `Seeker` 200 (anti-radar) does not need its target to be visible. The game skips the visibility check for SEAD weapons, both when it searches for targets and when it keeps a target. What limits a SEAD shot is the missile's range and the target's radar being on, not optics (code, BA build 27085931, read 3 Dec 2026 for Lateralus).

---

Read from GameAssembly.dll 27085931 (dump.cs RVAs; disassembly in `work/sead-targeting-1204/`). Not measured in a match.

- **SEAD flag:** `TargetSearchHelper.GetSearchParameters` (RVA `0x8AB730`) walks the weapon's loaded ammo; any ammo with `Seeker == 200` sets the 4th tuple value, the SEAD flag (`0x8AB920`).
- **Search:** `TargetSearchHelper.SearchForTargetsInZone` (`0x8AC560`) stops at once when the unit's list of visible targets (unit data `+0x40`) is empty, unless the SEAD flag is set (`0x8ACE8E`-`0x8ACE95`). A SEAD weapon goes on to the shared candidate lists (TargetSearchHelper statics `_seadProjectiles`, `_otherProjectiles`, `_units`) and `TryAddTargetToCheckList`. The exact filter a SEAD weapon applies to `_units` is not traced yet.
- **Ordered target:** for a prioritised (attack-order) target, a SEAD weapon also requires the target to be in `RadarSystem.ActiveRadars` (radar on) (`0x8ADBCA`-`0x8ADC28`).
- **Keeping the target:** `TargetMaintenanceSystem.LocalTargetUpdate` drops a non-SEAD weapon's target when it is no longer in the unit's visible-target set (reason 7). For SEAD ammo (`0x8C4D27`) that check is skipped.
- **In flight:** a SEAD missile changes its target only when the radar is destroyed (`SeadRetarget.cs`). A radar that is only switched off keeps it (`HarmSeeker.cs`). See "No switch when the radar is only off" below; the 16 Nov 2026 reading said otherwise and was wrong.
- **Optics:** there is no anti-radar optics stat. Most SEAD planes carry "Optics Plane Air Superiority" (ground 0), so they never see ground units themselves; it does not matter for SEAD because of the above.
- **Consequence for tuning:** raising a SEAD missile's range raises the distance at which SEAD engages active radars directly.

## No switch when the radar is only off (BA 27569374, 29 Dec 2026)

- `SeekerSystem.InternalUpdate` (RVA `0x905890`) searches for another radar only for a round without a target that has `CanReaquire` (`SeekerComponent` `+0x14`, checked at `+0x453`). Every SEAD round has it false, in vanilla too, so the game sends such a missile to `SetMissileDead`. The same check is in BA 1.2.2.1.
- With `HarmSeeker.cs` the missile keeps the dark radar until it has moved 18 units (36 m on the card), then flies to the old spot.
- Match logs agree: 1,984 `target_lost` lines and 345 `released` lines, all at 18 to 20 units. A switch to another radar would show as a jump of hundreds of units.
- `SeadRetarget.cs` runs for a dead target. Two switches are logged with angle and distance (23 Nov 2026: 7 and 13 degrees, 1,770 and 877 units).
- **Cone** (`IsTargetWithinSeekerFOV` `0x8E5160`, `ProjectileSpawnerHelper.SpawnMissile`): each of the two angles may be `SeekerAngle` / 2 + `AdditionalSeekerAngle`, where the second is `LoftAngle` minus the elevation to the first target at launch. So 17.5 + 25 = 42.5 degrees to each side for the HARM class, a little more from a high plane; Sidearm 45; Ka-52K Kh-31P 70.
- The angle it returns has a sign (the larger of the two), so "nearest the nose" in `SeadRetarget.cs` is not exact when several radars fit.

## Radar-off target switch: search radius (BA 27085931, read 4 Dec 2026 for Lateralus)

**Corrected 29 Dec 2026: this search never runs for a SEAD round (section above). The radius is still the one `SeadRetarget.cs` uses.**

- `SeekerSystem.InternalUpdate` (RVA `0x8DE0E0`) calls `UnitsPositionsTree.GetNearbyUnits` (`0x3129B0`, call at `0x8DE971`) with `maxDistance = SeekerComponent.MaxRange` (`+0x18`, loaded at `0x8DE950`), centred on the missile, once per unit type in `_checkTypes`.
- Each candidate is then checked again against `MaxRange²` (`0x8DE5FD`, compare at `0x8DEAEA`). For seeker type 200 it must have `RadarAbilityComponent` with `Active` set (`0x8DE9C0`-`0x8DE9FB`) and be on the other side. LOS and the seeker cone are checked afterwards (`CheckTargetsLosInit`, `IsTargetWithinSeekerFOV`).
- `MaxRange` is the round's seeker reach; in the data that is `MaxSeekerDistance` (assumed mapping, not traced). Dev.11 SEAD rounds: AGM-88, Kh-58UShK, LD-8A, TC-2A 4000; Kh-31P 3500 or 1750; YJ-91 3500; AGM-122 2500 or 1500 (stored; ×2 on the card).
- So the vanilla radar-off switch and FA's dead-radar switch (`SeadRetarget.cs`, same `MaxRange`) use the same radius.

## Document change log
- 2026-12-03 22:5x PST (America/Los_Angeles) — Written from the 27085931 disassembly (Lateralus: "SEAD can planes fire at targets that are never spotted ... find out how that actually works").
- 2026-12-04 12:2x PST (America/Los_Angeles) — Added the radar-off switch search radius (SeekerComponent.MaxRange), read for Lateralus.
- 2026-12-29 19:20 PST (America/Los_Angeles) — No switch when the radar is only off; the real cone; the 16 Nov and 4 Dec readings corrected (SEAD guide for the website).

# SEAD targeting: why SEAD fires at radars nobody has spotted

**Short answer:** a weapon whose ammo has `Seeker` 200 (anti-radar) does not need its target to be visible. The game skips the visibility check for SEAD weapons, both when it searches for targets and when it keeps a target. What limits a SEAD shot is the missile's range and the target's radar being on, not optics (code, BA build 27085931, read 3 Dec 2026 for Lateralus).

---

Read from GameAssembly.dll 27085931 (dump.cs RVAs; disassembly in `work/sead-targeting-1204/`). Not measured in a match.

- **SEAD flag:** `TargetSearchHelper.GetSearchParameters` (RVA `0x8AB730`) walks the weapon's loaded ammo; any ammo with `Seeker == 200` sets the 4th tuple value, the SEAD flag (`0x8AB920`).
- **Search:** `TargetSearchHelper.SearchForTargetsInZone` (`0x8AC560`) stops at once when the unit's list of visible targets (unit data `+0x40`) is empty, unless the SEAD flag is set (`0x8ACE8E`-`0x8ACE95`). A SEAD weapon goes on to the shared candidate lists (TargetSearchHelper statics `_seadProjectiles`, `_otherProjectiles`, `_units`) and `TryAddTargetToCheckList`. The exact filter a SEAD weapon applies to `_units` is not traced yet.
- **Ordered target:** for a prioritised (attack-order) target, a SEAD weapon also requires the target to be in `RadarSystem.ActiveRadars` (radar on) (`0x8ADBCA`-`0x8ADC28`).
- **Keeping the target:** `TargetMaintenanceSystem.LocalTargetUpdate` drops a non-SEAD weapon's target when it is no longer in the unit's visible-target set (reason 7). For SEAD ammo (`0x8C4D27`) that check is skipped.
- **In flight:** `SeekerSystem` lets a SEAD missile switch to a nearby unit whose `RadarAbilityComponent.Active` is set; a dead target is dropped (16 Nov 2026 reading, see the SEAD notes in memory/sead-pylon-merge).
- **Optics:** there is no anti-radar optics stat. Most SEAD planes carry "Optics Plane Air Superiority" (ground 0), so they never see ground units themselves; it does not matter for SEAD because of the above.
- **Consequence for tuning:** raising a SEAD missile's range raises the distance at which SEAD engages active radars directly.

## Document change log
- 2026-12-03 22:5x PST (America/Los_Angeles) — Written from the 27085931 disassembly (Lateralus: "SEAD can planes fire at targets that are never spotted ... find out how that actually works").

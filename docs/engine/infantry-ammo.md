# Infantry ammunition: `WeaponAmmunitions.Quantity`, carriers and the card number

**Short answer.** A squad has one ammunition pool for each weapon. The pool is `WeaponAmmunitions.Quantity` × the number of soldiers who carry that weapon. The Arsenal card shows the pool × `Ammunitions.HUDMultiplier`. Read from the 1.2.2.1 code (`work/game-1.2.2.1/GameAssembly.dll`) and checked against one card in the game (below).

---

## Details

- **Data (code).** `LoadUnits.LoadAmmunitions` (`0x285C10`) puts each `WeaponAmmunitions` row (unit + weapon + ammunition) into the weapon's dictionary: `AmmunitionId → Quantity`. There is no multiplier at load time.
- **Battle (code).** `UnitBuilder.InfantryRecalculateAmmo` (`0x343A40`):
  1. For each weapon of the squad, it calculates `Quantity × soldiers carrying that weapon` (`imul` at `0x343D78`). Primary and special weapons both count. It adds the result into one entry per ammunition type (`AmmoAndSoldier`).
  2. It sets the weapon's `AmmunitionContainer` maximum to that total (`OverrideMaxAmmo`). The current amount is the total × the spawn ammo percent when that is below 100 (`OverrideAmmo`).
  3. The amount per soldier is the total ÷ the carriers (`GAInt` division, `0x34412C`). `InfantryDeathHealSystem.RecalculateSoldierWeaponAmmo` (`0x40DA10`) recalculates it when soldiers die or heal.
- **Arsenal card (code).** `UnitInfoCard.SetUnitWeaponList` (`0x561900`) groups the squad's weapons by weapon Id. The group size is the `xN` on the weapon button. `WeaponListButton.Init` (`0x57B450`) adds up `Quantity` over the group, which gives the same `Quantity × carriers`. `AmmoInfoExpansionPanel.Init` (`0x53D400`) shows that × `Ammunitions.HUDMultiplier` (field `+0x30`, `imul` at `0x53D9FC`).
- **HUDMultiplier values (data).** Vanilla: 1 on 527 ammunition rows, 3 on 53 (including MP5SD6 9x19mm, ammo 341), 5 on 14, 10 on 13, and others. The FA QCW-05 ammunition 2013350 copies ammo 341, so it is 3. QBU-191 ammunition 2004001 is 1.
- **Checked in the game (Lateralus, 22 Nov 2026, 0.9.4 card).** Beijing Swords (1187) QCW-05 showed `x2` and `x120`. Calculated: Quantity 20 × 2 carriers × HUDMultiplier 3 = 120.
- **Consequences.**
  - Equal `Quantity` means equal ammo per carrier. Card numbers are equal only when the carrier count and the HUDMultiplier are also equal.
  - Not checked: whether the in-battle HUD also multiplies by `HUDMultiplier`, and how many rounds one ammo unit fires.

## When a carrier dies or is healed

**Short answer.** The squad's pool for a weapon is shared, not split into personal shares. When a carrier dies, the pool's maximum drops to `Quantity × carriers still alive`. Ammunition already in the pool is kept, except that anything above the new maximum is cut off. Read from the 1.2.2.1 code; not measured in a game.

*Details (code):* `InfantryDeathHealSystem.RecalculateSoldierWeaponAmmo` (`0x40DA10`, called when a soldier dies or is healed):

1. It counts the squad's living soldiers who carry the weapon (primary or special list).
2. New maximum = `Quantity × that count` (`imul` at `0x40DCB1`), written to the weapon's ammunition container.
3. If the current amount is above the new maximum it is set to the maximum (`0x40DD10`–`0x40DD21`); otherwise it stays.
4. The rounds loaded in the weapon are then limited to that amount and the magazine size.

Example, Shturmoviki (2 RPG-7V carriers × 10 = 20 OG-7V): one carrier dies with 15 left → the maximum is 10, so 10 are kept and 5 are lost. With 8 left → all 8 are kept. A healed carrier raises the maximum again but adds no rounds; the squad needs resupply for those.

## One pool for two rounds (LGI Mle F1)

**Short answer.** The game counts every round of a unit by itself (`AmmunitionBoxComponent`, one `AmmunitionContainer` for each `Ammunitions.Id`). `mod/source/runtime-qa/SharedAmmo.cs` makes one pool of two rounds. Not tested in a game.

- **Data:** the second round's internal `Name` ends with `[shares N]`, N = the `Id` of the first round. Both have the same `Quantity`. The card shows both numbers; it is one pool, not two.
- **Battle:** ten times a second a change of either count goes to both.
- **Supply (code):** `SupplySystem.InternalUpdate` (27085931 `0x37A360`) skips a round with `SupplyCost` 0 or `ResupplyTime` 0. The second round has both at 0, so a truck fills and is charged for the first round only.
- **Fire missions (code):** `FireMissionCommand.IsValid` (`0x818F70`) reads the trajectory of the weapon's first round (20, 30 or 40) and has no test of the unit type. The mortar round must therefore stay first; the direct round may follow, as on the 2S31 Vena.

## Rate of fire on the card

- **Formula (code).** `WeaponHelper.RateOfFireSecond` (`0x2BCE50`) gives rounds per second. The card shows it × 60. Calculate a cycle time for the minimum values and one for the maximum values, then use the average of the two: `MagazineSize ÷ ShotsPerBurstMax − 1` gaps × `TimeBetweenBursts` + `(MagazineSize − MagazineSize ÷ ShotsPerBurstMax)` × `TimeBetweenShotsInBurst` + `MagazineReloadTime`. The rate is `MagazineSize ÷` that average cycle.
- **Infantry cards (data + card).** Rifles show that rate × the ammunition's `HUDMultiplier`. The MP5SD6 is 15 × 3 = 45, and the QCW-05 card showed the same 45. The FA runtime (`CardLauncherRof`) changes only launcher cards.
- **Examples (calculated).** 5 rounds, 1 per burst, 4 s reload: DXL-4 (bursts 7.375–9.375 s) is 8.0 per minute, OSV-96 (11–12 s) is 6.0. Lateralus 22 Nov: the two swap their burst intervals, so the DXL-4 becomes 6 and the OSV-96 becomes 8 (`infantry_1122b.py`).

## Document change log

- 2026-11-22 17:4x PST (America/Los_Angeles) — New doc (Lateralus asked whether ammo is per soldier or per weapon). Battle pool, card formula and HUDMultiplier, with RVAs.
- 2026-11-22 17:5x PST (America/Los_Angeles) — Added the card rate-of-fire formula (Lateralus: DXL-4 / OSV-96 rate of fire).
- 2026-11-26 15:4x PST (America/Los_Angeles) — Added what happens to the pool when a carrier dies or is healed (Lateralus: are 2-launcher squads' rounds split, and does a death lose them?).
- 2026-12-29 02:0x PST (America/Los_Angeles) — One pool for two rounds: SharedAmmo.cs, the supply test on cost 0, and the first-round test of fire missions (Osama: LGI Mle F1).

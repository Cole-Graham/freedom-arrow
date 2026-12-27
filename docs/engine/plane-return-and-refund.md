# Plane return delay, fuel and refund

Read from GameAssembly of BA 1.5.0 (27569374), 27 Dec 2026. The return delay was checked against a unit card; the rest is from the code, not measured in a match.

**Short answer:** the return delay weighs each missing shot with `Ammunitions.ResupplyTime`. One unit of fuel is one second of normal flight. The refund is 100% of the price, paid evenly over 1 to 5 minutes (`PlaneSale.cs`, below).

## Return to battlegroup delay

- `RefundSystem.GetPurchaseDelay` (RVA 0x7AE770): `60 + TimeModifierRefund (unit + options) + K x (sum of missing shots x ResupplyTime^P)^(1/P)`. FA: K 0.3, P 1.6 (`game-config.json`, `PlaneReturnCurve.cs`); vanilla 1 and 5.
- Destroyed: the "out of ammo" value x 2.5 + `TimeModifierResurrect`.
- Check: F-16CJ with 4 HARM (300) and 4 AMRAAM (120) gives 5:03 and 12:39, as on the card. The plane guns have ResupplyTime 0 or 45.
- `GetAmmoResupplyTime` (0x7AE160) reads a living plane's `AmmunitionContainer` entries: missing = `MaxAmmoQuantity` - `AmmoQuantity`, grouped by round. A dead plane, or a card, counts every round of its turrets.
- The refund code has the same entity, so ammunition and fuel can be read when a plane is sold (`RefundSystem.RefundUnit`, 0x7AEE70).

## Fuel

- `FuelComponent.MaxFuel` = the mobility row's `LoiteringTime` (the number on the card). An option with drop tanks has its own mobility row.
- `FuelSystem.InternalUpdate` (0x36A610) takes 1 a second. With the afterburner on it takes `AfterburnerComponent.AfterburnerFuelMult`, which `UnitEcsBuilder.InitPlaneFly` sets to `LoiteringTime / AfterBurningLoiteringTime` (3 for a 180 tank with 60 s).

## Weapon groups on planes (`WeaponType`)

- Air-to-air: 87 (radar), 88 (IR).
- Air-to-ground: 80, 81 (ATGM), 82 (cruise), 84 (anti-radar), 89 (AGM), 140 (rockets), 160 to 162 (bombs).
- Guns: 110, 114, 115, 116, 141.

## Card tooltip

- `UnitInfoCard.SetUnitStatistic` writes the tooltip. Its lines are `InfoCardLocalization.TextMainRefundTime`, `...Unscathed`, `...NoAmmo` and `...Death`. A postfix can add lines to `TooltipData.TextLocKey`, as `HeliRangeCard.StatsAfter` does.

## Refund time from ammunition and fuel (Lateralus, 27 Dec 2026, for 1.0.0; not seen in a match yet)

**Short answer:** 1 to 5 minutes. Base 1:00 for each weapon type on board, up to 2:00 for weapons used, 1 second for every 3 seconds of fuel used. The limit is 4:00, and rises to 5:00 with the smaller used share of both weapon types.

- Rule: `PlaneRefundRule.cs` (tested in `mod/economy-tests`). Reading a sold plane and the card lines: `PlaneRefundTime.cs`. Values: the `Time` block of `plane-refund.json`; without that block every plane pays over `PayoutSeconds`.
- Shots are weighted with `ResupplyTime`, as in the return delay. Guns, flares and damage do not count.
- Transports (`UnitRole` 163, armed ones too): fixed 4:00. A plane without missiles, rockets or bombs that is not a transport (AC-130 with guns only): base 1:00 and fuel, limit 4:00.
- Log: `plane_sale` has `seconds` and `used` (share of each weapon type, fuel, minutes).
- Sheet with every plane: <https://docs.google.com/spreadsheets/d/1o0VQBZryMMVb8hWlm1ANHAi5nwFd3r8bu07qFFtBaMw>.

## Document change log

- 2026-12-27 15:09 PST (America/Los_Angeles) — Created: return delay, fuel, weapon groups, tooltip and the refund time proposal.
- 2026-12-27 15:59 PST (America/Los_Angeles) — The refund time rule and its code.

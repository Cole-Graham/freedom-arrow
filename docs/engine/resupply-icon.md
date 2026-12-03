# Resupply icon on the unit label

Read from BA 27085931 (GameAssembly + Il2CppDumper, 3 Dec 2026). FA holds the icon on while a unit is supplied (below).

- The green icon: `LabelFacade.ShowResupplyStatus()` (RVA 0x4DB9F0; also `ShowRepairStatus` / `ShowHealStatus`). It starts
  `AnimationCoroutine`: the icon object is set active, a 1.0 s timer runs, the icon is set inactive. One call = one 1 s flash.
- Callers of `ShowResupplyStatus`:
  - `SupplySystem.InternalUpdate` (supply tick every 0.1 s, `RESUPPLY_TICK_INTERVAL`), only when there is no network supply service
    (offline);
  - `NetworkWeaponsService.RemoteUnitAmmoCountPackage` (online: the server sends a new ammo count);
  - `SupplySystem.ResupplyAbilities` and the network ability syncs (smoke, flares, APS).
  So the icon flashes once per whole round added, not while supply flows between rounds.
- Progress between rounds: `ResupplyComponent.AmmoResupplier` (`Dictionary<int ammoId, float>`) on the unit, raised every tick while it is fed;
  a whole round is added when it fills. Abilities: `AbilityResupplySmoke/Flare/APS`.
- Online, `InternalUpdate` runs the tick only when `NetworkSupplyService.IsNeedHandleRemoteSupply(supply)` is true (the client that handles
  that supply source); it reports `SetDiffSupplyToPackage(supply, consumer, diff)` each tick. Other clients see only ammo-count packages.
- The supply rules the tick uses are public: `SupplySystem.IsGroundMoving`, `IsAiming`, `IsStressed` (static).
- The guard: `LabelFacade._isResupplyPlay` (+0x78). `ShowResupplyStatus` returns at once while it is set, and so does
  `SetAmmoEmptyState(bool)` (RVA 0x4D9E20: colour `AmmoIconColorEmpty`, icon active = empty), which `LabelSystem.UpdateWeaponsStatus` calls.
  The flash's end callback (`<ShowResupplyStatus>b__80_0`, 0x2EF060) only clears the guard.
- `SupplySystem.IsUnitResupplyAnimation(entity)` (0x37B700) is `_hudUpdateEntities.Contains(entity)`; not used by FA.

## FA: steady icon while supplied (0.9.11, `mod/source/runtime-qa/ResupplyIconHold.cs`)

Lateralus 3 Dec 2026: "I want the icon to appear as long as the unit is still being supplied ammo". Not hooked; every 0.25 s on every client:

- exact: the unit's `AmmoResupplier` progress sum rose (only where this client runs the supply tick);
- estimate: a supply source (entity with `SupplyDataComponent`, `CanResupply`, points left or `InfinityPoints`; owner from `SupplyComponent`
  or `UnitComponent`; IFV abilities must be `IsEnabled`, not moving unless `CanWorkOnMove`, and `TargetsMask` must include the unit type) of
  the same player, or an ally when `CanHelpAllies`, has the unit inside `SupplyRadius`; the unit has a container below its max and is not
  `IsGroundMoving` / `IsAiming` / `IsStressed`. Infantry, vehicles and ships only: helicopters rely on the exact data.

While held, FA sets the guard and the resupply colour and keeps the icon active, re-applied every frame. When it stops, FA clears the guard
and calls the game's `SetAmmoEmptyState(MainWeaponAmmoIsEmpty)`. Log: `FREEDOM_ARROW_RESUPPLY_ICON on` and the first 3 `holding unit`.
Smoke / flare / APS refills and repair / heal icons are not held. Untested in game.

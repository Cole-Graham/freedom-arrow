# Resupply icon on the unit label

Read from BA 27085931 (GameAssembly + Il2CppDumper, 3 Dec 2026). Not changed by FA yet.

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

# Lua map scripts: dead units and cost

Read from game code (BA build 27085931) and the BrokenArrowAI notes. The guard below is not yet tested in a game.

## Summary
- Map scripts (the PvE AI, vs-AI buying) run in `LuaNode`s. `LuaNode.Frame` runs the script once per frame; the PvE AI plans every 1.0 s (`PLAN_INTERVAL`), which is the 50-120 ms stutter every second against the AI (Lateralus perf-detail log, 10 Dec 2026: 0.7-2 ms of mod code in those frames).
- A script holds `LuaUnit` handles. Every `LuaUnit` query or order reads the unit's `Entity`. On a unit that has died, the call throws a CLR exception that Lua's `pcall` does not catch; the node ends with `CompleteWithError` and the AI stops for the match (BrokenArrowAI notes: `IsIdle`, `GetHealPercentage`, `MoveTo`, `IsAlive`).
- Freedom Arrow `LuaGuard.cs` (0.9.13-dev.5): a prefix on the 24 `LuaUnit` query/order methods skips the call when `Entity.IsAlive` is false and returns an empty result (`IsAlive`/`IsIdle` false, numbers 0, position (0,0,0), unit lists empty, orders do nothing).
- The same file times every `LuaUnit` method and the `UID`/`Name`/`Cost`/`UnitRole` getters, every `LuaMap` method and `LuaNode.Frame`, and logs `FREEDOM_ARROW_LUA_PERF` once a minute, to find what makes the AI's pass expensive.

## Details
- `LuaUnit` (Il2CppBrokenArrow.MissionEditor.LuaBridge): `IsAlive, GetOwnerTeamID, GetOwnerPlayerUID, GetPosition, GetHealPercentage, GetSupplyCargo, GetCargoUnitsCount, IsIdle, CanBeTransport, GetVisibleLuaUnits, StopAllCommands, MoveTo, MoveToFast, TryAttackObject, TryLaseTarget, FireMission, PrecisionStrike, Embark, Unload, UnloadSupplyAtPoint, GetBadConditionsCount, GetAmmoPercentage, ResupplyAtDepot, ReturnToBase`; properties `UID, Name, Cost, UnitRole, SpawnData, HasLaser, Entity`.
- `LuaMap`: `GetObjectives, GetTags, GetClosestTag, GetRandomTag, GetClosestWaypoint, GetRandomWaypoint, ConvertMapObjectToVector3, GetBuildingsInRange, GetNearestSupplyPoint (2), GetSupplyPoints, GetUnits`.
- Unknown: whether a unit can be dead in the game's sense while its `Entity` is still alive, and throw anyway. The guard logs the first 5 blocked calls; an AI that still stops would show it.
- A spread of the AI's unit orders over 6 frames (98c027d9) was reverted (fb0fd86d): it used unit handles up to 6 frames old.

## Document change log

- 2026-12-10 23:0x PST (America/Los_Angeles) — New page: Lua dead-unit guard and Lua call timing (Lateralus "go", thread Lateralus4).

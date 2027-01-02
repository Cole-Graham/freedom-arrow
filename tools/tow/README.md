# FATow.dll — Aurka's Tow 0.4.6-test

In every build since 1.0.0-rc.1, release candidates and releases too: Osama, 29 Dec 2026, 01:02 (thread 1567745029781454889), asked about both: "just add the towing".
Before that it was in dev builds only, his own condition of 9 Dec (bugs thread 1573561286803980289). package.py: `TOW = False` takes it out of every build.

- Source: mod/source/third-party/tow (Aurka's Tow_source_09.12.zip). FA edits: rules in UserData/FreedomArrow/Tow/<folder>/_tow.json
  (shipped as fa/_tow.json from _tow.example.json), player settings in UserData/FreedomArrow/ThirdParty/Tow.cfg.
- Build: dotnet build mod/source/third-party/tow/Tow.csproj -c Release -p:GameDir=<BA 27085931> -p:SkipDeploy=true, copy Tow.dll here as FATow.dll.
  Built 9 Dec 2026 against BA 27085931, 0 errors, 0 warnings. sha256 f49d6c2299464a02d19c7ec1c4da953a966391c9f3a6e0b50e4340ef8ca8a6c6
- 29 Dec 2026: rebuilt against BA 27569374 with Bots.cs, the way in for the bots of the general (Osama 28 Dec 15:09: "let deepseek tow units that are imobilized back to fobs"; CommanderTow.cs calls it by reflection, always on).
  A pair of two bots' units of one side, both moved by this PC, is kept like a player's; no text or sound for it here, and its rope is drawn only while both labels are shown (an enemy bot's rope would give it away in the fog). Towing by players is unchanged.
  sha256 592a37953f741c25061e0663c23d7455b45c67c5beb4710b550a3a40e5efd6dc. No Harmony patch added. Not run in a match.
- 29 Dec 2026, 23:0x: any ally's immobilised vehicle can be towed without its owner allowing it first (Osama 22:57: "by default it is on, you can tow anyones vehicles"): AlliesMayTow defaults to "always". A stored "ask", the old default, becomes "always" once
  (entry AlliesMayTowDefault = 2); who sets "ask" after that keeps it, "never" stays. The leave still comes from the owner's client (crit key 78), so a client without the mod is never towed. sha256 f5c4e7d8253c6235e91606176e6812c78a3d30e809c1bb18b04a0474b8af1e91. No Harmony patch. Not run in a match.
- 1 Jan 2027, 17:2x: no permission of any kind (Osama 17:19: "towing works no permissions", "no needing to request permissions"): the setting AlliesMayTow ("ask", "never") and the button that forbade or allowed a vehicle are out. Everybody on the team can tow
  every immobilised vehicle of the team. Its owner can still unhitch it from an ally's rope; anyone may take it again. The unseen answer of the owner's game (crit key 78) stays, so a client without the mod is never towed. sha256 dd10bb11fad28a688e5eddfedafa9c59dcb980c77c7679b8acfd660124b613ec. No Harmony patch. Not run in a match.
- Not run in game in this version (Aurka's README: players used 0.4.2).

## For the vetting pass (Lateralus)
- Harmony patches: none.
- Writes game memory directly (offsets read from the running game's metadata, each pointer checked): TransformComponent position/rotation
  and their changed marks (towed unit), MaxSpeedComponent IgnoreModifiers/MaxSpeedLimit (tower and towed), TerrainTypeComponent.IsLastCheck,
  AutoRotation/armour flags, popup timer/message. The tow mark travels as crit key 77 through the game's own SendUnitGetCriticalEffect.
- Runs for: only units in a tow (button or key). Every frame it scans vehicles (less often since 0.4.6).
- Logging: layout lines at start ("Raw ECS: ... readable / NOT readable"), file and rules lines, errors (first in full, then counts at 100/1000/...).
  It does not switch itself off after the first error; LogTow (Tow.cfg) logs every towing step.

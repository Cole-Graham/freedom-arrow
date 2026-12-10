# FATow.dll — Aurka's Tow 0.4.6-test (dev builds only)

Osama, 9 Dec 2026 (bugs thread 1573561286803980289): "Add to Dev but warn lateralus that this doesn't go into rc or live without his ok".
package.py ships it only when the version has a '-' suffix (dev builds) and refuses a release or RC that contains it.

- Source: mod/source/third-party/tow (Aurka's Tow_source_09.12.zip). FA edits: rules in UserData/FreedomArrow/Tow/<folder>/_tow.json
  (shipped as fa/_tow.json from _tow.example.json), player settings in UserData/FreedomArrow/ThirdParty/Tow.cfg.
- Build: dotnet build mod/source/third-party/tow/Tow.csproj -c Release -p:GameDir=<BA 27085931> -p:SkipDeploy=true, copy Tow.dll here as FATow.dll.
  Built 9 Dec 2026 against BA 27085931, 0 errors, 0 warnings. sha256 f49d6c2299464a02d19c7ec1c4da953a966391c9f3a6e0b50e4340ef8ca8a6c6
- Not run in game in this version (Aurka's README: players used 0.4.2).

## For the vetting pass (Lateralus)
- Harmony patches: none.
- Writes game memory directly (offsets read from the running game's metadata, each pointer checked): TransformComponent position/rotation
  and their changed marks (towed unit), MaxSpeedComponent IgnoreModifiers/MaxSpeedLimit (tower and towed), TerrainTypeComponent.IsLastCheck,
  AutoRotation/armour flags, popup timer/message. The tow mark travels as crit key 77 through the game's own SendUnitGetCriticalEffect.
- Runs for: only units in a tow (button or key). Every frame it scans vehicles (less often since 0.4.6).
- Logging: layout lines at start ("Raw ECS: ... readable / NOT readable"), file and rules lines, errors (first in full, then counts at 100/1000/...).
  It does not switch itself off after the first error; LogTow (Tow.cfg) logs every towing step.

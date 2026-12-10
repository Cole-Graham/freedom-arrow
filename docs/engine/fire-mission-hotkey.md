# Fire mission hotkey and ammo cycling

Read from game code, BA build 27085931. Not measured in a game.

## Summary
- The fire mission key opens the fire mission panel. If the panel is already open, the same key picks the next ammo type that the selection has.
- Freedom Arrow adds the option **Fire mission key changes ammo** to the Freedom Arrow settings tab. On (default) is the vanilla behaviour. Off: the key only opens the panel; the panel's ammo buttons still work.

## Details
- `HotKeysInputSystem.HandleHotKeysForSelectedUnits` (RVA 0x4561F0) handles `OrderButtonType.OrderFireMission` (8).
  - Panel open (`FireMissionUI.IsActive`): it reads the current ammo (`FireMissionUI._currentSettings`, +0xC0), steps `(current + 1 + i) % AmmoData.Length` for i = 0..2 until `AmmoData[n].HasAmmo`, and calls `FireMissionUI.SetAmmunitionType(n)` (call at 0x456F54) if n differs from the current ammo.
  - Panel closed: `HotKeysInputSystem.SetFireMission` (0x457880) -> `ValidOrdersSystem.FireMissionTurnOn` (0x4CEDC0) -> `FireMissionUI.TryLoadSettingsForUnit` or `SetDefaultFireMission` -> `SetAmmunitionType`.
- Ammo order (`FireMissionAmmoEnum`): Explosion 0, Smoke 1, Guided 2.
- Direct callers of `SetAmmunitionType` (0x4A6C90): the hotkey (0x456F54), `SetDefaultFireMission`, `SetFireMission(FireMissionInfo)`, `TryLoadSettingsForUnit`, `ValidOrdersSystem.FireMissionTurnOn`. The panel's ammo buttons reach it through their click handlers.

## Freedom Arrow option (`mod/source/runtime-qa/FireMissionHotkey.cs`)
- Setting: `[FreedomArrow] FireMissionKeyCyclesAmmo` in `UserData/FreedomArrow/Options.cfg`, default true.
- Off: a prefix on `SetAmmunitionType` skips the call only while `HandleHotKeysForSelectedUnits` runs in the same frame and `FireMissionTurnOn` is not on the stack. So the first press still opens the panel with the saved or default ammo.
- Row: postfix on TeamVoice `SettingsPage.BattleHud`, built with TeamVoice's own `Ext` and `Toggle`, so Apply saves it like the other rows.

## Document change log

- 2026-12-10 12:0x PST (America/Los_Angeles) — New page: fire mission key ammo cycling read from code, and the FA option (Lateralus, thread Lateralus2).

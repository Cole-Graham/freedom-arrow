# The "Freedom Arrow" settings tab (ActualArrow mods)

**Short answer.** The mod settings tab is built by FlatIncomeMod (`FlatIncomeMod.SettingsTab`); TeamVoice adds its own rows plus sections for
ArrowQueue, HudQuick, Steam avatars and AirSalvo (`TeamVoice.SettingsPage`). Labels are English/Russian (`Lang.T`); FA adds Chinese
(`ZhOptions.cs`). FA trims and renames it from its runtime (`ThirdPartyOptions.cs`) without patching the DLLs.

---
**Details (decompiled patched DLLs, 10 Dec 2026, Lateralus UI thread)**
- FlatIncomeMod rows (`SettingsTab.Build`): Camera (extra zoom-out); aircraft/missile warnings (aircraft, ballistic, alarm, volume, style,
  position, visible/fade time); note markers (on, lifetime, sounds, share with team via the game chat); aircraft icon perspective (4 sizes);
  Steam avatars (on, show for, also in menus, animated; from its embedded SteamAvatars); HUD layout editor + reset; score panel (compact
  panel, timer/phase, buttons, size, phase messages, game version); reset all.
- TeamVoice rows (`SettingsPage.Build`): voice (on, push-to-talk, mic, auto gain, mic test, volume, speakers list, size, height, spectator
  listen/talk, after-match voice, hear yourself); `Matchmaking (ArrowQueue)` (Mode, Sounds, HotToasts, CreateOpen); `Battle HUD (HudQuick)`
  (Enabled, EconomyBar, CursorTrap); `Steam avatars: more` (under FlatIncomeMod's tab it skips the 4 basic avatar rows, so nothing is
  doubled); AirSalvo only if loaded. Each row key comes from `Ext(cat, id, def)`; a null key builds no row.
- Voice goes peer to peer over Steam networking (`TeamVoice.Steam`), not through an ActualArrow server.
- Compact score panel: finds the top-right buttons by screen heuristics (small Selectables in the top 10% of the screen); replays change that
  set, so FA leaves it off in replays.
- FA changes (`ThirdPartyOptions.cs`): both [HUD editors](hud-editor.md) off for 1.0.0; rows ArrowQueue Mode and CreateOpen and HudQuick EconomyBar not built; `HudQuick.Economy.Draw` skipped
  and EconomyBar kept off; `CompactScorePanel.Update` skipped in replays (Restore once); `SpeerTab.Rename` -> "Freedom Arrow".
- Settings files: `ThirdPartyCfg.cs` moves these categories to `UserData/FreedomArrow/ThirdParty/`.

## Document change log
- 2026-12-10 15:5x PST (America/Los_Angeles) — First version.
- 2026-12-29 10:23 PST (America/Los_Angeles) — HUD editors off for 1.0.0.

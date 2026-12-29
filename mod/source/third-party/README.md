# Third-party mods shipped with Freedom Arrow 0.6

Unchanged DLLs from ActualArrow 1.1.20, except FlatIncomeMod, which is the build in ActualArrow 1.1.21 (0.6 dev.9). Osama reports (7 November 2026) that the authors agreed to their use in Freedom Arrow, a mod for him and his friends. ActualArrow has no licence file; the permission is as Osama reported it.

- HudQuick 1.4.2 — Aurka. End-of-match stats, score tab at match end, economy bar, HUD menu.
- TeamVoice 0.9.13 — Aurka. Push-to-talk team voice chat, per-player volume, in-game mod settings page.
- FlatIncomeMod 0.9.16 — Speer. Passengers die with their transport, camera zoom-out (+1000 m), aircraft and ballistic-missile warnings, map notes, air-defence target switches, HUD editor (in the settings tab; F10 does nothing, see docs/engine/hud-editor.md), compact scoreboard. This version has no income code. The 1.1.21 build (sha256 9b71a1eb…) kills passengers through the game's health setter instead of writing the raw health field, and no longer reshapes the guided-MLRS arc.

- ArrowQueue 0.10.31 — ActualArrow (0.6 dev.10). The Mod game tab: who is online, mod lobbies, Find a game, groups, and the Search settings page. Freedom Arrow points it at our own matchmaking hub on Sam's deck (`https://cyberdeck.tailf7ad82.ts.net/hubs/game`) while Freedom Arrow runs, and puts the old address back when the game closes, so ActualArrow keeps its own server (`ThirdPartyGuard.cs`). The hub source is in `work/aa-matchmaking-20261107/server` on the deck.

Freedom Arrow switches off one FlatIncomeMod feature: its forest cover (30% less damage to infantry in woods). Freedom Arrow already applies the same rule (`CoverDamage.cs`), and both together would cut it twice. See `ThirdPartyGuard.cs` in `source/runtime-qa`.

## Patched copies for BA build 27034064 (1 Dec 2026)

Osama, 1 Dec 2026 10:04 PST: "we should patch our own copy and start making modules native to our system from now on". The Steam update removed game members that ArrowQueue, TeamVoice and HudQuick call (`NetworkUserService.GetCurrentUserInfo`, `Session.GetService`, `NetworkLobbyService.CreateLobby` / `JoinLobbyByInvite`, `ScenarioDataManager._mapCardsConfig`). `tools/third-party/Patcher` (Mono.Cecil) points those calls at `FreedomArrow.GameCompat` in the runtime; `patched/` holds the results (ArrowQueue 5 calls, TeamVoice 3, HudQuick 2; 0 unresolved game references afterwards). FlatIncomeMod: its embedded SteamAvatars.dll calls `GetCurrentUserInfo` (4 calls; dev.7 logged a MissingMethodException every 0.5 s on Lateralus's PC, 1 Dec); the Patcher now also patches embedded .dll resources, and `patched/FlatIncomeMod.dll` ships from dev.8. Verified on Vengeance 10:10: no errors from any of them, ArrowQueue presence and lobby work. Rebuild after any change to GameCompat.cs or a new upstream DLL.

Lateralus, 2 Dec 2026 ("when restricting to China I can still select any deck" / "Fix this as well"): ArrowQueue's `LobbySides.One` took a single allowed country only when it was RU (1) or US (2), so a China-only or Eurocorp-only team had no deck filter and no "deck not allowed" check before Ready. The Patcher changes that test to "any country but ANY (0)" (two IL opcodes, exact pattern or no write); `patched/ArrowQueue.dll` differs from the 1 Dec copy in 3 bytes.

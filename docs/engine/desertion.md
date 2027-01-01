# A teammate leaves: income and cards

Read from game code, BA build 27085931. Not measured in a game.

## Summary
- Vanilla already splits a leaver's income among the teammates who stay: each one's income is multiplied by team size ÷ teammates still online (or bots). 4v4 with one gone: ×4/3, so 200/min becomes about 267/min.
- Freedom Arrow's flat income divides by that same multiplier, so in FA the bonus is cancelled and nobody gets the leaver's income.
- Card counts are the deck slot's `Count`, read by the shop on the player's own PC. Raising them is a data write on the local deck; no per-card hook is needed.

## Now: one rule for team size, leavers, rejoin and host (Lateralus 28 Dec 2026, thread Lateralus2)
Replaces the income, roster and starting point rules of 10 and 11 December below. Basis: code, and a check of 680 uploaded logs of 26 to 29 December. The new code compiles and its numbers are tested (`mod/economy-tests`); it has not been played.
- **Why:** on "vs AI" maps the room's client list has only the humans, so 48 of 339 hosted matches were uneven and none got the bonus. The game's own multiplier paid the host's enemy bots too (fight 10337735: humans 200 to 300, bots 300 to 450). A player who reconnected got new starting points (3 of 3). Workshop missions got our bonus on top of their own balance.
- **Team size** (`TeamSize.cs`): players of the client list plus, on "vs AI" maps, the bots the host kept in the lobby. Fixed when the battle runs. Used for starting points, income, cards, the destruction score and the general's estimate of the enemy.
- **Income** (`TeamSizeRule.cs`): flat income x larger side / own side x joined / still here. Bots count as here. No upper limit (Lateralus). The whole rate is divided by the game's multiplier, so that one has no effect any more. K/D bonus as before.
- **Where:** maps whose name starts with "[FA]". Every other map keeps the game's own rule, also for cards.
- **Rejoin:** `UserData/FAConquestPrototype/resume-match.json` keeps sizes, bots and points every 3 s. The same fight gives them back, with what sold planes still had to pay. On another PC there is no file: starting points as before.
- **Host leaves** (`HostLeft.cs`, "vs AI" maps with bots): offline for 10 s, then a panel for everybody with a 20 s count, then the PC that has the host role now ends the match. Result as at time up: a 10 % lead wins, else a draw. That another PC may end it is read from code, not seen in a match. If no end comes within 30 s the panel says so.
- **Hooks:** no new one. `OnServerEndGameMessage` (hooked since 0.6) now also notes the fight that has ended.
- **Logs:** `FREEDOM_ARROW_TEAM_SIZE`, `FREEDOM_ARROW_REJOIN`, `FREEDOM_ARROW_HOST_LEFT`.

## Checked in real matches, 29 to 31 December 2026 (Lateralus, thread Lateralus4)
**1,694 uploaded logs, 595 matches with known team sizes, 55 of them uneven (1.0.0 to 1.0.0d).**
- **Works, measured:** sizes (170 matches seen from two or more PCs, no difference), starting points, income (2 against 3: 300 a minute; 4 against 5 with one away: 333) and the extra cards at the start (deck 8, raised to 13, 13 on the field at once).
- **Did not work: extra cards after an abandon.** The server marks the player about 5 minutes after the disconnect, but the hook on `OnClientDeserted` never ran: this game version has that method inside its only caller `InMessage` (0x6EDF60). Now `ConnectionWatch.cs` sees the flag and calls `PlayerAbandoned`. The same holds for `OnClientGetMoney`: `ServerMoney.cs` has never logged anything, so "the server does not overwrite the points" is not proven by it.
- **K/D income** now gets the same factors as the flat income: +30 x larger side / own side x joined / still here (2 against 3: up to +45). `KdIncome.KdScale`.
- **Slow PCs earn less (base game):** the income timer counts the PC's own game time. Where a PC falls far behind, the income does too: 3 of 24 logs with a minute under 90 %, the worst 59 %. The host's PC pays the bots, so they lose with a slow host. Since 31 December players get it back, bots do not (next section).
- The K/D scale and the cards after an abandon are not built and not seen in a match.

## Slow PCs: lost game time (Lateralus, 31 December 2026)
**The game counts at most 0.1 s for a frame. Under 10 frames a second the clock of that PC falls behind for good, and with it the income. Players are now paid for the lost time, bots are not.**
- Measured (447 battles of 31 December, 13,963 minutes): slow minutes in 20 of 230 hosts against the Freedom Arrow AI (246 of 8,817 minutes), DeepSeek 3 of 4,102, PvP 0 of 926. Worst host: a third of the income. Speed falls with the number of units (21 of 22 slow hosts).
- Why not the bots: more bot money is more units, and the host gets slower still. His words: "yeah do it for players only".
- Why not the match clock: the game server counts it, but it stands still after an early ready start, and a player who comes back would be paid for the time away.
- `CutTime` (`TeamSizeRule.cs`) adds up true frame time less counted time while the battle runs. At the income tick each player gets that second's income once more for each lost second; plane refunds of players go on by the same time. One frame counts 5 s at most (in a long freeze the server may share the income with the team). Nothing in a pause, a connection freeze or a replay.
- Log, once a minute: `FREEDOM_ARROW_ECONOMY this PC ran under 10 frames a second and lost N s`. Tests: `mod/economy-tests`. Not built, not seen in a match.

## Income
- `NetworkUserRoomStateHandler.SetIncomeMultiplayer(ClientInfo)` (RVA 0x6CEA80): when the client is on the local player's team, `IncomeMultiplayer` = (team clients) ÷ (team clients with `Online` or `IsBot`; lambda 0x6D8A60). It runs from `NetworkRoomService.OnIncomingClient` (0x6C80AA) and `OnOutgoingClient` (0x6C8EEA), so a disconnect raises it and a reconnect lowers it again.
- `PlayerEconomyService.Update` (0x77CD90) multiplies each player's `PlayerIncome` by that value (0x77D0A0).
- FA `FlatEconomy.EconomyBefore` sets `PlayerIncome = flat ÷ IncomeMultiplayer` (since 0.2, 4 Nov 2026), so the product stays flat and the leaver bonus is lost.
- `ClientInfo` also has `Deserter` (left for good) next to `Online`. `NetworkUserRoomStateHandler.OnClientDeserted` (0x6CE720) reads the client id from the server message and raises `ClientDesertionCallback`.
- Disconnected and abandoned are separate. `OnClientDeserted` sets `ClientInfo.Deserter = true` (0x6CE791) and then calls `ClientDesertionCallback`; the server decides when (Lateralus: about 3-5 minutes after the disconnect). The vanilla multiplier counts `Online` only, so in vanilla the split starts at the disconnect, not at the abandon.
- During the disconnect the leaver keeps earning: `PlayerEconomyService.Update` credits every player in the session.
- `OnClientGetMoney` (0x6CE7C0) sets `PlayerPoints` from a server message; what the server sends it for was not traced.

## Cards
- `DeckSlotModel.Count` / `TransportCount` hold the card count of a deck slot. `ShopCardUI.SetupUnit(slot, …, UnitStatistic.Statistic, ordersCount, …)` (0x3C7DF0) builds a shop card from the slot and the player's units on the field (`UnitStatistic`).
- `PlayerEconomyService.ApplyNewDeck` / `ApplyNewUnitInDeck` exist for changing a deck during a battle.
- Unknown: whether the game server checks purchases against the deck it received (`ClientInfo.ShortDeck`). FA's flat income already changes money on each PC online without a server check.

## Freedom Arrow (Lateralus 10 Dec 2026)
- Income: the vanilla split on disconnect is back. `FlatEconomy.cs` no longer divides the flat income by `IncomeMultiplayer`; the K/D bonus is still divided, so it stays at most +30/min (the K/D bonus ceiling, raised from +20 on 11 Dec 2026). Log `economy_leaver_split` (first 3 times the multiplier is above 1).
- Cards: `DesertionCards.cs`. On abandon (`OnClientDeserted`), the local player's own deck slots get `floor(original x team / (team - abandoned))` for `Count` and `TransportCount`, never lower; the shop reloads its deck. Originals return at `ShopService.Dispose`. Log `FREEDOM_ARROW_DESERTION_CARDS`.
- Not tested in game. Needs an online match where a player stays away until the server marks the abandon.

## Uneven teams and vs-AI (Lateralus 10 Dec 2026, thread Lateralus4)
- A side with fewer players or bots than the other plays as if it had the larger side's size. Roster = every client and bot on Alpha or Bravo in `NetworkRoomState.AllClientsWithBots`; spectators are left out. Abandoned players still count in their side's size.
- Income: `FlatEconomy.cs` multiplies the flat income by larger side ÷ own side (1v2: x2; 1 player vs 2 AI: x2). The vanilla disconnect split (above) handles leavers, so the uneven factor counts a side by who joined, not who is still there: a 2v2 with one gone counts as 2 v 2 (uneven x1) and the vanilla split gives the stayer x2, so x2 in total, not x4. The K/D bonus is not scaled. Log `economy_uneven_teams` (first 3 times).
- Cards: `DesertionCards.cs` now uses larger side ÷ (own side - abandoned), applied when the battle shop gets its deck (`ShopService.ApplyNewDeck`) and again on abandon. Always from the deck's own counts, so the two never multiply. Log `FREEDOM_ARROW_DESERTION_CARDS battle shop` / `abandon`.
- Starting points (Lateralus 11 Dec 2026): `UnevenStart.cs`, same factor as the income (1v2: x2, 1v3: x3). Native start value: `ScenarioController.LoadTeamsAndPlayers` (0x7CBED0, one caller `ScenarioController.Initialize` at 0x7CBE63) reads `GameConfig.DefaultPlayerMoney` (+0x198, at 0x7CC230), replaced by a scenario/lobby option when one is set (0x7CC321-0x7CC330), and writes it to each new `PlayerInfo`'s `Points` (+0x40, 0x7CC3CD) and `TotalMatchPoints` (+0x54, 0x7CC3D5). FA postfix records that value per player and adds start x (factor - 1) to both, once per player per battle; if the roster is not readable yet, `FlatEconomy.EconomyBefore` retries. Basis: code; not tested in game. Log `FREEDOM_ARROW_UNEVEN_START`.
- Not covered: offline Skirmish (no network room, so no roster; factor 1). Not tested in game.

## Document change log

- 2026-12-10 14:3x PST (America/Los_Angeles) — New page: leaver income split and card counts (Lateralus, thread Lateralus2).
- 2026-12-10 14:1x PST (America/Los_Angeles) — Added disconnect vs abandon (Deserter flag) and the leaver earning while disconnected.
- 2026-12-10 14:4x PST (America/Los_Angeles) — Added the FA income and card changes (Lateralus "go", abandon for cards).
- 2026-12-10 16:xx PST (America/Los_Angeles) — Uneven teams and vs-AI: income and cards scale to the larger side (Lateralus, thread Lateralus4).
- 2026-12-11 12:1x PST (America/Los_Angeles) — Uneven teams: starting points scale too (Lateralus, thread Lateralus UI).
- 2026-12-28 21:15 PST (America/Los_Angeles) — One rule for team size, leavers, rejoin and a host who leaves (Lateralus).
- 2026-12-31 22:2x PST (America/Los_Angeles) — Check in real matches; K/D income scales; extra cards after an abandon repaired (Lateralus).
- 2026-12-31 22:5x PST (America/Los_Angeles) — Lost game time of slow PCs is paid to players (Lateralus).

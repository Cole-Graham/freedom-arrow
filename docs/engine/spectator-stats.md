# Observer / replay player stats (SpectatorPlayerInfo)

Read from BA 27085931 (GameAssembly + Il2CppDumper, 2 Dec 2026). Not yet changed by FA.

- Row: `SpectatorPlayerInfo` (one per player in `SpectatorTeamPanel`). Texts: `_capturedZonesText`, `_destroyedUnitsText`, `_lostUnitsText`,
  `_kdText` (+ `_kdStar`), `_incomeText`, `_scoreText`.
- Data: the server message `FightStatisticShort` (`Data`: client id -> `ClientStatisticShort`), handled by `OnReceiveShortStatistic` ->
  `UpdateStats` (RVA 0x6667A0) -> `SetStats(captured, destruction, losses, kd, income, score)` (RVA 0x666370). Replays play the recorded
  messages back.
- `ClientStatisticShort`: `DestructionScore` (+0x10), `LossesScore` (+0x14), `ObjectivesCaptured` (+0x18), `DLRatio` (+0x1C), `Points` (+0x20),
  `Income` (+0x24).
- Columns (icon -> field -> display):
  - flag -> `ObjectivesCaptured` -> integer.
  - explosion -> `DestructionScore` -> integer (points of enemy units destroyed).
  - skull -> `LossesScore` -> integer (points of own units lost).
  - scales -> `DLRatio` -> `ToString(format)`; `DLRatio == -1` shows `_kdStar` and a fixed text instead.
  - coins -> `Income` x 60, rounded (per minute) and `Points` truncated; when both are 0 (or the player is a bot) `SetEmptyEconomicsStats`
    writes the placeholder texts ("-|-" on screen).
- All values are the BA server's. FA's own conquest score (top bar), FA income and FA prices are not in this message.

## FA values (SpectatorStats.cs, 0.9.10-dev.5+, Lateralus 2 Dec 2026)

A prefix on `SetStats` replaces, when a conquest / war-goals mode is known (taken from `OnTimerTick`):
- flag: zones the player's team holds now (`_capturedZones[team].Count`).
- scales: destruction / losses worked out locally; no losses with kills = -1 (the game's star).
- coins: income = the player's `PlayerInfo.PlayerIncome` (per second; the game shows x60); score = the team's `_victoryPoints`.
- explosion / skull: the server's values are kept. `FREEDOM_ARROW_SPECTATOR_STATS destruction server/client` compares each team's server sum with
  the client's `_destructionPoints` once a minute.
- A second income column right of coins: plane-sale points per minute still being paid (`PlaneSale.PerMinute`), with the F-15C map icon in the header.

## Spectators on the result screen of a replay (30 Dec 2026)

- After a replay, and from Replays → OPEN FIGHT RESULT, the Scores tab makes its rows from the statistics in the replay file. The server writes an entry
  for each spectator of the match too, with `TeamId` 0, so a spectator was listed under Friendly forces (Lateralus; log of fight 10359733: 4v4 with 9 entries).
- `ReplayTeams.cs` gives an entry that is on no team list and has no activity at all the team id 100 (spectator). The game then makes no row for it. Nothing
  is written to the file, so old replays are right too. A player who left the match has numbers and keeps the row.
- Log: `FREEDOM_ARROW_REPLAY_TEAMS ... N spectator(s) without a row`. The end screen of a live match takes its rows from the room and never listed spectators.

## Document change log

- 2026-12-30 19:30:03 PST (America/Los_Angeles) — Added: spectators have no row on the result screen of a replay.

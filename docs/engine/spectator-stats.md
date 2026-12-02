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

# Profile screen: rating, rank texts and leaderboard

Short answer: the Profile screen's Elo is `OverviewCard._playerRating`, written by `ProfileUtils.SetFullCustomization`; every BA place/rank text is written by `ProfileUtils.SetRanking`; the Leaderboard tab is `LeaderboardTab`, whose fill (`GetLeaderboardIds`) is inlined into `InitTab`. FA replaces all three inside the Profile screen with FA ranked data (`ProfileRanked.cs`, from 28 Nov 2026). Read from game code (1.2.2.1 dump and disassembly); not yet seen in a game.

---

## Details (1.2.2.1, RVAs from `work/port-1.2.2.1/il2cppdump/dump.cs`)

- `OverviewCard.Init(RestUserInfo, bool)` (0x5875E0) fills a `ProfileCustomizationData` (`Rating` = `_playerRating`) and calls `SetFullCustomization` (0x5965F0). That writes the rating from `RestUserInfo.Rating` and can hide the text for uncalibrated players. The card is used by the own Overview tab and by `ContactOverview` (the profile of a selected friend or leaderboard row).
- `ProfileUtils.SetRanking(RestUserInfo, TextMeshProUGUI, string)` (0x597370) writes place/rank texts: `ContactCard._rank` (from `ContactCard.Init` when the model is a rank model), `LeaderboardTab._clientRank` (own rank line) and the rank line of `LevelProgressBar`.
- `LeaderboardTab.InitTab` (0x2AEE70) reads `_networkUserService` and `_authService` from the service locator, then runs the `GetLeaderboardIds` state machine directly (`MoveNext` 0x2B7670). **Patching `GetLeaderboardIds` does nothing.** The fill awaits `NetworkUserStatistic.GetLeaderboardData()`, makes one `ContactCard` per `RestUserInfo` (`new ContactCardModel(info, true)`, `Init`, `OnSelected += OnContactSelected`, `ShowRankBorder`), then awaits the own `RequestUserInfo` and writes `_clientRank`.
- `NetworkUserService.RequestUserInfos(string[] ids, bool isMarket)` returns BA profiles for Steam IDs (`isMarket = true`), 20 per request.
- `RestUserInfo`: `Id` (BA ID), `Name`, `MarketId`/`SteamId` (Steam ID), `Level`, `Rating`, `Rank`, `RatingGamesCount`, `Customization`.

## What FA does (`mod/source/runtime-qa/ProfileRanked.cs`)

- Postfix `OverviewCard.Init(RestUserInfo, bool)`: rating text = `1v1 <Elo> · Team <Elo>` for that player's Steam ID.
- Postfix `SetRanking`, only inside the Profile screen: card place = FA place on the selected ladder; own line = `Your FA <ladder> rank: …`; other rank text = both FA places.
- Postfix `LeaderboardTab.InitTab`: from then on a tick removes every row the vanilla fill adds and builds the FA rows: a `FA 1v1 | FA Team` switch, then one game `ContactCard` per FA board row, from the BA profiles of those Steam IDs. A row with no BA profile shows its name only; clicking it opens no profile.
- Data: `GetRankedLeaderboard` (1v1, team; top 200) over ArrowQueue's connection, asked every 30 s while a Profile text is on screen.

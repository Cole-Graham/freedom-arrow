# Lobby screen: structure and the FA restyle

Code: `mod/source/runtime-qa/LobbyCards.cs` (partial class `RankedMenu`), run from a menu tick every 0.5 s while in a lobby.
Never add a Harmony patch to `LobbyForcesSettings.Init` (0.9.7-dev.9..15 lobbies hung; see `LobbyFlags.cs`).

## Native structure (1.2.2.1)

- `TeamPanelView`: `_team1Identifier` / `_team2Identifier` (`TeamIdentifier`), `_team1Container` / `_team2Container`.
- Each team column is a `Container` (Team Identifier + Player Cards) inside `Team Left` / `Team Right`, which have a
  `VerticalLayoutGroup` (0.9.9-dev.2 log, 30 Nov 2026). Setting the Container's position directly is undone on the next layout
  rebuild; change the group's `padding` instead.
- `TeamIdentifier`: Block (Layout) -> Background (stretched), Square -> Letter (TMP), Texts -> Title, Country. Fields `_square`,
  `_background`, `_title`, `_country`, `_friendlyColor`, `_enemyColor`.
- Slot = `LobbySlotView` ('Player Slot' prefab, 312 x 64): `_playerInfo` (`TeamPanelPlayerInfo`), `_emptySlot`
  (`TeamPanelEmptySlot`, 316 x 64: MainButton -> Background / Background Locked / Avatar / Text; lock, unlock, bot and invite buttons
  hang outside the slot), `_botSlot`, `TeamSide`, `Index`.
- Allowed forces: `LobbySettings._forcesContainer` holds one `LobbyForcesSettings` per team: `_teamIdentifier` (the big FRIENDLY /
  ENEMY FORCES bar), `_countryButtonsContainer`, `_countryButtons` (button -> flag file name), `_countries` (database rows:
  Id, FlagFileName). Country ids: 0 Random (ANY, the split flag), 1 Russia, 2 USA, 4 China, 5 Eurocorp.
- The lobby keeps a list of allowed countries per team: `LobbyState.Options.AllowedCountries` (`Dictionary<TeamSide, Country[]>`),
  changed with `NetworkLobbyService.ChangeLobbyTeamCountriesFilter(TeamSide, Country[])` (server command 21). Decks are checked with
  `IsAllowedCountry`. The vanilla buttons only ever send one country.

## FA restyle (0.9.9 development)

- Player cards 495 x 105 design units, deck dropdown native (32 tall, 4 under the card), slots 141 apart.
- Every Alpha / Bravo slot is 495 x 105 whatever it holds, so taking a slot does not resize it. Empty slots are laid out like a
  card; their buttons sit inside the right end.
- Columns: left edge of the team banner held at -525 (A) and -7.5 (B) canvas units from the canvas centre (580 / 1270 px on 2560 x 1440).
- Team banner: a 28-unit strip under the game's bar with the same sprite and colour carries the three averages; the letter is
  centred over the whole banner.
- Forces: the big bars are hidden; each flag row gets an A / B square and a label ("ANY", "RU + CN"). The host can allow several
  countries: ANY and single countries go through the game's `OnCountrySelected`, two or more are sent as one list.
  `FREEDOM_ARROW_LOBBY_FORCES` logs what was sent and, 3 s later, what the lobby holds.

## Test results and corrections (0.9.9-dev.3, Lateralus, 30 Nov 2026)

- **Multi-select works:** the server held RU + US as one list (log `[1] -> sent [1+2] as one list`, next click computed from `[1+2]`).
- `Team Right` is `UpperRight`-aligned: its left padding does nothing; move it with the right padding.
- `Block` (the bar) starts 40 units right of the `Team Identifier`: measure the bar, not the identifier.
- ArrowQueue's `ArrowQueue_TeamElo` sits inside the bar, not as a direct child: search the whole banner.
- The forces flags are about 82 x 41 units at scale 1; the forces box is scaled 0.62 from its left edge to fit the 320-unit panel.
- The lobby screen's LOBBY LIST button does not leave the lobby; it opens the game's list while the player keeps the lobby.
- The slot's own `TeamPanelPlayerInfo` exists (hidden) before a player arrives; it is sized in advance.
- Deck dropdown flush under the card; 8 units of padding below it (slots 145 apart).

## Test results and corrections (0.9.9-dev.4, Lateralus, 30 Nov 2026)

- Columns converged on the first pass (A -525, B -8): the alignment-aware padding works.
- Lists of three countries were held too (`[1+2+4]`).
- The game checks decks against the team country only when exactly one is set; with a list any deck passes. Our own deck check
  switches the local player to an allowed deck (`FREEDOM_ARROW_LOBBY_FORCES deck`).
- ArrowQueue's build tag is rich text (`<color=#7CF29A>05M8</color>`).
- The banner sprites ("Lobby Forces Blue/Red Background") are Tiled; drawn Simple they give one gradient.
- The banner square and bar change colour with the player's side (own side always FRIENDLY); copies must follow every pass.
- FA maps are scenario lobbies: `FillDeckDropdown` takes decks from `DeckService.GetAvailableDecksForScenario`, which has no country
  filter (the `Contains` filter is on the non-scenario path). ArrowQueue's `LobbySides.ScenarioDecks` postfix filters to one country
  only. FA adds the same filter for lists of two or more (`RankedMenu.ScenarioDecks`, during `FillDeckDropdown`).

## Test results and corrections (0.9.10-dev.3, Lateralus, 2 Dec 2026)

- ArrowQueue's single-country deck filter (`LobbySides.One`) accepts only RU (1) and US (2); with China (4) alone every deck was listed.
  FA's `ScenarioDecks` filter and deck check now apply to every restriction (one country or several); ANY stays unfiltered.

## Who is online: one renderer (3 Dec 2026, Lateralus)

- `RankedMenu.DrawOnline(body, keep, x, y, w, h, invites)` (RankedPage.cs) draws Who is online for both the Ranked page (full width,
  INVITE on) and the FA Mod Lobbies page (right column, INVITE off). Header: count line, search box, ALL / FRIENDS / RECENTLY PLAYED.
- RECENTLY PLAYED uses the hub's `GetRanked.recentPlayers` (last 30 players met in any started hub lobby, `Ranked.NotePlayed`).
  ArrowQueue 0.10.31's own page has no Recently played button; the list was FA's ranked invite picker.
- The search box is made once in the page's keep layer (Mod Lobbies `Page.Keep`, Ranked `FA_RankedKeep`), so rebuilds keep its focus.
- The Mod Lobbies left column and tabs stay in place on both tabs (before: WHO IS ONLINE dropped the left column and the tabs moved left).

## Player card 3 (17 Dec 2026, Lateralus "queue it")

Basis: code (`LobbyCards.cs` `Style`, `BuildCard`, `Fill`, `CardPill`), mock-up `work/lobby-redesign-1217/card_3d.png`; not yet seen in game.

- Card stays 495 x 105. Avatar 0..105; rank column 105..185 (`FA_RankCol`, a dark panel added as the last child of the patch group so
  the game's epaulet draws above it): the game's `_epaulet` (46 tall, centred; FA rank swaps the sprite as before), the highest rank's
  rating (22 pt) and its source label (BA / FA 1V1 / FA TEAM, gold). `_epauletLevel` (level pip) hidden.
- Main area from 197: `_playerName` (186 wide, ellipsis), `_playerRankName` gold under it, `_playerLevel` right after the rank name;
  spec icons and `_country` flag top-right, FA build tag under the flag; patch art at 35 % alpha.
- Pill row (y 13..33): BA, FA 1v1, FA Team in fixed order; the highest rank's pill is always gold with a bold white number, the others
  grey with grey numbers; text centred in the 20-unit pills. `_readyIndicator` 22 x 22 at the row's right end.
- dev.4 fixes (Lateralus 17 Dec, screenshot): patch art and its group moved to the main area (185..495) with `preserveAspect`, the
  silhouette tinted (0.62 grey, alpha 0.4); rank column opaque dark gold (0.15, 0.13, 0.07) as a card child right after the patch group
  (in dev.4 it sat inside the patch group, under the art); pills 16 tall, 4 padding, label 9 pt, numbers 11.5 pt, gaps 3 / 8; level text
  rewritten "LV n" in one grey (`richText` off; the game writes "lvl n" with a coloured "lvl").
- Cards found by the 0.25 s pass are restyled every frame (`cardList`), because the game refills a card asynchronously
  (`SetPlayerInfo` is a UniTask) and its own parts (level pip, Elo text, "lvl", epaulet) showed for up to 0.25 s after a slot change.
  The build-tag child scan and the deck check stay on the 0.25 s pass. A card's vanilla epaulet and rank name are re-read whenever
  the game writes its own epaulet (a card used to keep the first occupant's).
- dev.5 fixes: the per-frame restyle runs on `Canvas.preWillRenderCanvases` (after all Update / LateUpdate and UniTask continuations,
  before layout and drawing; no game method patched), and the card list takes every `LobbySlotView._playerInfo` (inactive ones too:
  `FindObjectsOfType` skips inactive objects, so the card of the slot a player moved into waited up to 0.25 s) plus the wait list's
  `_players`. Art images are placed in card coordinates (`ArtAt`; `_patchIcon` is not a child of the patch group), and the rank column is
  reordered above both art images and below the epaulet group (`ColumnOrder`). "LV n" digits come from the text without its colour tag.
  Observer build tag: 14 tall, 9 pt, under the rank label. The shared READY panel goes back to the top middle whenever the lobby screen
  is not showing (another menu while in a lobby).
- Observer card O1 (`ObsStyle`, wait list): laid out from the card's own height H: avatar H, rank column 0.66 H (epaulet, highest
  rating 12 pt, source 7 pt), name 14 pt and gold rank name 10 pt, build tag top right, darkened patch art; level, pip, Elo text,
  specs and pills hidden. The game's A / N / B view buttons, crown and kick are untouched.
- Spec emblems 32 x 32 (were 22) left of the flag, top 6; rank row 45 from the top (was 37), level after it; name width ends before the emblems (Lateralus 17 Dec, option A).
- A row wider than the space before the tick logs `FREEDOM_ARROW_LOBBY_CARDS pill row ends at ...` once.

## Layout E (17 Dec 2026, Lateralus "queue it")

Basis: code (`LobbyFrame.cs`, `LobbyCards.cs`), mock-up `work/lobby-redesign-1217/v3_E.png`; not yet seen in game.

- Columns: A at -552, B at +22 (79 units apart, were 22); banner tops 118 under the top edge (Team Left / Right `padding.top`).
- Banner: 40 units (was 68). `TeamIdentifier._title` and `_country` hidden; FA averages centred in the gradient right of the square,
  inside the bar; the banner-to-first-slot gap set to 10 through the Container's `spacing`.
- Slots: `SlotGap` 66 (was 40): cards 171 apart; deck dropdown still flush under the card.
- `LobbyFrame` (every 0.25 s, moves only when more than 1 unit off): `LobbySettings` panel so the map card's left edge is at -940;
  flag rows 12 under the map card (they leave their parent's layout group); `NetworkStatusTopPanel` (READY) under the flags, left with the map;
  chat right edge 940, top 422; wait list right 940, 24 under the chat; LEAVE LOBBY bottom at -530. A piece inside a layout group is not moved
  (logged). Every moved piece is put back when the player leaves the lobby (`RestoreFrame`).
- Kick (game) / ban (ArrowQueue) / mute (TeamVoice): one column on the LEFT of every card (`SideButton`, 6 units off, +34 / 0 / -34 from
  the card's middle): team A's outer edge, team B's inner edge (in the gap; on the right it covered the chat by ~16 units).
- dev.4 fixes: READY panel aligned by its visible box (the union of its drawn children under 800 units wide; its own rect is a
  full-width strip, so dev.4 left the box in the middle); flag rows go under the "Show in Mod Lobbies list" box when it shows
  (`ModLobbyNoGroup.ShownBox`); banner gradient drawn from a smooth 256 x 4 texture with the game's colour and fade (the game's 640 x 20
  sprite fades to alpha 4..13 with compression noise).
- Ranked lobbies: the status panel (`RankedPanel`, 660 x 137 from 10 under the top) stays top centre, so the banners start 159 under the
  top and `SlotGap` is 56 (5 slots still clear LEAVE LOBBY); the gold lock strips (map, nations, Additional settings) are unchanged and
  follow their controls.
- FA version line (`conquest/VersionLabel.cs`) not drawn in a lobby (unless an update notice is showing).
- Logs: `FREEDOM_ARROW_LOBBY_LAYOUT frame ...`, `column ... padding top`, `header gap ...`.

## Full inventory of the lobby screen (17 Dec 2026, for the redesign)

Basis: game classes read from the BA 27085931 dump (field names below), textures from the AssetRipper export
(`work/assetripper-20261107/export-proj/.../Texture2D`, sheet `work/lobby-redesign-1217/vanilla-lobby-textures.png` in BA Codex work),
layout from Lateralus's 0.9.15-dev.2 screenshot. Not yet checked: which LobbySettings toggles show in which lobby type.

- `LobbyScreen`: `_lobbySettings`, `_lobbyListPanel` + `_backToLobbyListButton` (LOBBY LIST: opens the list, keeps the lobby),
  `_chat` (`ChatWindow`), `_dlcButton` (`DLCButton`), `_teamPanel` (`TeamPanelView`), `_teamWaitPanel` (`TeamWaitPanel`),
  `_leaveLobbyButton`, `_votingPopupPrefab`, `_matchFoundPopupPrefab`, `_playTab` (its top panel: Pending / READY UP or LAUNCH /
  Players ready n/n / not-ready warning).
- `LobbySettings` (left column): `_lobbyName`, share (`_shareLinkWindow`), map card (`_customGameMapPreview`,
  `_mapScenarioSelectionButton` gear, `_selectedMapScenario`, `_mapScenarioPlaceholder`, `_mapScenarioDlcRibbon`, `_mapScenarioTooltip`,
  `_scenarioDescription`), `_forcesContainer` (the two `LobbyForcesSettings` flag rows), `_privateLobbyButton`, `_mirrorMatchButton`,
  `_publicOptionsButton` + `_publicOptionsWindow` (ADDITIONAL SETTINGS), `_fightFormatButton`, `_forceMpGameButton`,
  `_difficultyToggleGroup` (AI difficulty), `_standardGamePanel` / `_customGamePanel`.
- `TeamPanelView`: `_team1/2Identifier` (banner), `_team1/2Container` (5 `LobbySlotView` each), `_team1/2DeckPreview`,
  `_standardGameInfoMessage`.
- Player card `TeamPanelPlayerInfo`: name, level, rating, rank name, `_avatar`, `_patch` + `_patchIcon` (the player's cosmetic card
  background, e.g. the weapon silhouette), `_frame`, `_country` flag, `_spec1/2`, `_epaulet` + `_epauletLevel`, `_avatarVideo` /
  `_patchVideo` (animated cosmetics), `_hostIcon` (crown), `_readyIndicator` + `_readyButton`, `_toggleDrawColorButton` (map draw colour),
  `_kickButton`, `_loader` / `_circleLoader` / `_loadingStatus`, `_scenarioWrong`, `_decksDropdown` + tooltip, `_deckPreview`,
  `_fillColor`, and the three observer view buttons (below).
- Empty slot `TeamPanelEmptySlot`: main button, `_inviteButton`, `_lockButton` / `_unlockButton`, `_botButton`, bot block (name, avatar,
  patch, icon), sprites `_plusIcon`, `_switchIcon` (move to this slot), `_spectatorIcon`. Unavailable = the locked state (red art).
- AI slot `TeamPanelBotSlot`: name, rank, level, avatar, patch, frame, country, specs, epaulet, `_botPresetDropdown`, `_kickButton`,
  `_dlcDeck`. Textures `Ai Slot Avatar / Icon / Label / Patch`.
- FA / third-party additions: team averages strip (`FA_TeamAvg`, `FA_BannerBg`), rank pills (`FA_Pill`, `FA_Num`), build pill
  (`FA_BuildPill`, ArrowQueue's build tag), A / B squares and labels on flag rows (`FA_ForceSq`, `FA_ForceLabel`), Eurocorp flag,
  ArrowQueue ban and TeamVoice mute buttons (stacked beside the card), TeamVoice mic, the bottom build line.

### Observers / spectators

- `TeamWaitPanel` (WAIT LIST / OBSERVERS n/10): `_title`, `_container` of observer cards (`_playerInfoPrefab` = the same
  `TeamPanelPlayerInfo` prefab), `_emptySlotSpectatorPrefab` (Free slot with plus), `_enterToWaitListButton`,
  `_inviteFriendToWaitList`, `_hideTeamChatsForSpectatorsButton` (HIDE TEAM CHAT FOR OBSERVERS). Methods `ToggleActiveJoinWaitList`,
  `ChangePlayerSpectatorMode(ClientInfo)`, `OnSpectatorJoinTeamChatsChanged`.
- Team perspective: every observer card has three radio buttons, `_spectatorAButton` (+0x118), `_spectatorNButton` (+0x120),
  `_spectatorBButton` (+0x128), with `_spectatorA/N/BTooltipInactive`. Textures `Alpha_Team_View_Icon`, `Neutral_Team_View_Icon`,
  `Bravo_Team_View_Icon` (64 px "A" / "N" / "B" squares).
  - `SetSpectatorMode(TeamSide)` (0x557350) selects one and deselects the other two.
  - `OnSpectatorButtonClicked` (0x555FF0) reads the current user, `LobbyOwnerId` and `RoomOwnerId`, finds which of the three was
    pressed and calls `NetworkLobbyService.ChangeClientSpectatorMode(clientInfoId, side)` (0x6E4880); the server's answer arrives as
    `OnClientChangeSpectatorMode` (`LobbyScreen` / `TeamWaitPanel.ChangePlayerSpectatorMode`). Who may press them (host only, or the
    observer too) is decided by that owner check; not yet tested.
  - Stored as `ClientInfo.SpectatorMode` / `LobbySlot.SpectatorMode`; in battle `GameSessionContext.CurrentSpectatorMode`.
- Other observer textures: `Spectator Icon` (binoculars), `Switch Refresh Icon`, `Plus 2 Icon`; `Open/Close_OBS_panel_Icon`,
  `OBS_panel_Icon`, `OBS_deck_panel_Icon` belong to the in-battle observer panel, not the lobby.

## Player card: highest rank of BA / FA 1v1 / FA Team

Basis: code (`LobbyCards.cs` `Fill`, hub `Ranked.Level` / `Ranked.Board`), not yet checked in a lobby.

- The three sources are compared by **rank level (1-20), never by Elo**: vanilla BA Elo goes past 3000, FA's scale tops out near 2170+.
- BA level = the number in the epaulet sprite the game itself put on the card (`Epaulet_USA_base_N` and the other sets).
- FA level = the `level` field of the player's row in `GetRankedLeaderboard` (the hub's `Ranked.Level`: 1-18 by Elo band,
  19 = places 2-3 and 20 = place 1 among players at 2170+). Before f86cb5ea the card re-derived it from Elo with no place, so FA
  topped out at 18 on the card. If a row has no `level`, the card falls back to the bands.
- Highest level wins; ties go BA, then FA 1v1, then FA Team. The pill then shows that source's own Elo.

## dev.6 test fixes (17 Dec 2026)

- **Card stayed in the observer style after moving from the wait list to a slot.** The style was chosen from the player's `ClientInfo.TeamSide`, which can still read Spectators when the slot card is filled, so the slot card got O1 and kept it (`Style` never showed the level again, and the rank font check let 10 pt through). The style now follows where the card is: a card under a `LobbySlotView` is a slot card, anything else is O1. A card that leaves O1 gets its level, spec emblems, rank column and pill row back (`UnObs`). `DeckGuard` runs only for players in team A or B.
- **Host moved back to a slot a few seconds after making a lobby (first time only).** Listing the lobby in Mod Lobbies (`ModLobbyNoGroup` → ArrowQueue `Flow.BeginOpenExisting`) starts ArrowQueue's 90 s seating (`Flow.StartSeating`, `Game.Seat` every 1.5 s). `Game.Seat` keeps a player in the wait list only when they chose it after the seating started (`leaveList = ChoseListAt >= _seatSince`). A prefix on `ArrowQueue.Game.Seat` now forces `leaveList` for the host of a non-ranked lobby. Ranked seating is unchanged. Log: `FREEDOM_ARROW_MOD_LOBBY_SEAT`.

## Map cards: author line (20 Dec 2026)

- Lateralus picked proposal A: "by <author>" in grey under the map name, in the card's name bar. English only ("just keep it english").
- Code: `MapLabels.Author` (`mod/source/runtime-qa/MapLabels.cs`), in the existing postfix on ArrowQueue's `Panels.Card`. It covers Create a lobby and the Map Selection grid inside a lobby (same card). Text rows have no author (the grid replaces them).
- Author = the game's `ScenarioSource.MetaFile.Author` (meta.json `author`; FA maps get it from `SPEC['author']` in `maps/scenarios/*/__init__.py`). Empty author: no line, the name stays where it was.
- Card geometry (ArrowQueue 0.10.31, decompiled): card 320 x 222; preview box 320 x 180 with `preserveAspect`, pivot at the top, so the picture hangs from the top and ends at 320 / aspect (the game's map pictures: about 166); name label at y 190, 15 pt.
- Placement: from the picture's bottom edge. FA picture (56 high bar): name at +8.5, author (11 pt) 23.5 lower. Full 16:9 picture (42 high bar): name at +2, author 19.5 lower. The picture's shape comes from the sprite when it is already set, else from the preview file's PNG header, else 180.
- Log: `FREEDOM_ARROW_MAP_LABELS author line` for the first 3 cards; one error line, then author lines switch off (tags keep working).

## Home screen: Mod server card says "Searching ranked" (20 Dec 2026)

Lateralus, thread Lateralus UI: "we don't use the lobby search anymore and removed it from the mod... so maybe this should show how many people are searching ranked instead?", then "A".

**Short answer:** the card's second number now reads `Searching ranked: N`. The number itself did not change, because it already counted only ranked players.

**Details**

- The card is ArrowQueue's copy of the game's "current online" box (`ArrowQueue.ModStatus`). Once per second `ModStatus.Fill` writes the game's own label with our lobby server's count.
- The server marks a player "searching" only while the player is in a ranked queue (1v1 or team; `Ranked.Enqueue` in `mod/matchmaking-server/hub`). The lobby search of ArrowQueue is refused by the server and blocked in the client. Basis: read from the server and ArrowQueue code, not measured with a player in the queue.
- `ModLobbyNoGroup.RankedLabel` is a postfix on `ArrowQueue.ModStatus.Fill`. It takes the number from the label and writes `Searching ranked: N` (Chinese clients: `排位匹配中：N`), with word wrap off so that the longer label stays on one line.
- Log: `FREEDOM_ARROW_MOD_SERVER_CARD installed` (or a warning when the method is not found), the first three rewrites, and `FREEDOM_ARROW_MOD_SERVER_CARD_FAILED` once, after which the hook is off for the session.
- Not seen in a game run yet: check that the longer label does not touch "In lobby".

## Lobby settings box (28 Dec 2026)

Lateralus, thread 1568104480459722894: bot income "should be something obvious in the mod lobby", "I like A", "We never want match time to be changed by users, and starting points should automatically be decided by the income % slider".

**Short answer:** our lobbies have no ADDITIONAL SETTINGS button any more. Player vs. AI lobbies show a BOT INCOME slider under LAUNCH. Match time and starting points cannot be changed.

**Details** (`LobbyOptionsBox.cs`; basis: game code and compile, not seen in a lobby yet)

- Box: 320 wide, left with the map card, 162 under the top of the READY panel. BOT INCOME: 100 to 200 %, five steps, and a line with each bot's income and starting points. Every map has a row for the time of day (all lobbies, PvP too).
- The host changes, all others see. Ranked and DeepSeek lobbies: no box, no button. Workshop maps, and a map of ours with an unknown kind of setting, keep the game's button.
- The list of settings comes from the game's own closed window (`PublicOptionsSelector._options`), the values from the lobby (`LobbyState.Options.ScenarioPublicOptions`, the list that window fills itself from). Do not read `PublicOptionsSelectorItem.CurrentValue`: it does not change on the host's PC, and 1.0.0-rc.2 showed the host the first value for ever. A change is sent with `NetworkLobbyService.ChangeScenarioPublicOption`, the call that window makes.
- Time of day (`maps/scenarios/daytime.py`, Lateralus: "Add it to all maps that have multiple lighting settings"): morning, day, overcast day, evening, night, as far as the terrain has them. The versions come from the game's `EnvironmentService`
  (`daytimes.json`). It starts at the map's own time, and that choice runs no script. It changes light, post-processing, shadows and sound only: no code of the game that decides sight reads it. No Random (Lateralus): the game's block rolls it on each PC, so two players could get a different light.
- Names of the settings are text keys of the game (`ui_lobby_Daytime_Title`, `ui_set_hangar_day`). `LocalizationService.TryResolveSimpleKey` looks a key up (any upper or lower case). `GetLocalizedStringPart` does not: it cuts one language out of a text that holds several. 1.0.0-rc.2 used it and showed the keys.
- Map size is gone from Baltiisk and Dead Center 2v2 (Lateralus): every size had the same zones and play area. The offline Skirmish setup keeps its Size row; there it sets how many bots of the vanilla AI are active.
- A map change puts the game's settings back to their defaults; the host's bot income is sent again after 1 s.
- Offline Skirmish setup (`LocalSkirmish.cs`): no rows for match time, starting points and income on our maps. An autorun test can still set them.
- Log: `FREEDOM_ARROW_LOBBY_OPTIONS`; at the first error the box is off and the game's button is back.

## Deck dropdown on a bot card (Player vs. AI lobby, 1 Jan 2027; seen on dev.11 the same day). Dev builds only: Osama 1 Jan 2027, switch in BotDeckPicks.cs, held by bot_decks_gate.py

- `UiDropDown` (player card `_decksDropdown`, bot card `_botPresetDropdown`): `InitDropdown(list, skipBaseState, refreshValues)` does nothing a second time unless `refreshValues` is true. `CreateDropdownItemButtons` empties the
  container and makes one button for each `DropDownItemContext`: `Label`, `Value`, `Disabled` (the button is not interactable), two tooltip keys. A click sets the text, closes the list and calls `DropdownValueChangedEvent(Value)`, only when the value changed.
- `UiDropDownItem.GetDeckDropdownItem(index, deck, database, uiConfig)` gives the entry of a player's list. Its `InitializationCallback` fills the child `Country` (flag) and its children `Spec 1` and `Spec 2`.
- Every slot carries a hidden `TeamPanelPlayerInfo`, so its `_decksDropdown` can be copied onto a bot card (`BotDecks.cs`). A copy starts empty: its lists and events are not serialized.

## Document change log

- 2026-12-20 12:3x PST (America/Los_Angeles) — Added the map card author line.
- 2026-12-20 15:56 PST (America/Los_Angeles) — Mod server card label "Searching ranked".
- 2026-12-28 22:3x PST (America/Los_Angeles) — Added the lobby settings box.
- 2026-12-28 22:4x PST (America/Los_Angeles) — Time of day on every map, map size removed.
- 2026-12-28 22:5x PST (America/Los_Angeles) — Random time of day removed.
- 2026-12-29 13:22 PST (America/Los_Angeles) — Text keys in the lobby box (Lateralus).
- 2026-12-29 13:32 PST (America/Los_Angeles) — Values come from the lobby, not from the window items (rc.2 log, Lateralus).
- 2027-01-01 14:31 PST (America/Los_Angeles) — The game's deck dropdown and its copy on a bot card (Osama, Virgil V967).
- 2027-01-01 16:03 PST (America/Los_Angeles) — Bot deck dropdown seen in the game; dev builds only (Osama).

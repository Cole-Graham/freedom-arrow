# FA menus: router, pages and checks

Lateralus asked on 2 Dec 2026 to overhaul how FA menus work after the Skirmish lobby screen broke. This is the design that replaced `MultiplayerToModLobbies.cs`. The code is in `mod/source/runtime-qa/MenuNav.cs`, `FaUi.cs` and `ModLobbiesPage.cs`.

## Rules

1. **Act on the button, not the screen.** FA changes what a button does when it is pressed. It never waits for the game to open a screen and then closes it.
   - **Rewired buttons:** the Play tab's Multiplayer card (`Menu Picture Button - Multiplayer`) and the lobby screen's LOBBY LIST button (`LobbyScreen._backToLobbyListButton`).
   - **How:** the button's persistent listeners are switched off, its runtime listeners are removed, and FA's action is added. Everything removed is logged.
   - **ArrowQueue:** `ArrowQueue.ModTab.Open` has a prefix that opens the FA page instead.
2. **Leave the game's own flows alone.** Creating a lobby, joining one and Skirmish all open the game's lobby list on their way to the lobby screen. FA does not touch that list.
   - **The one exception:** if the list opens within 1.5 s of an FA button press, our rewiring missed a listener. That case is logged as a health failure and the list is closed once.
3. **One way to draw: uGUI from the game's font.**
   - **Full pages:** `FaPage` puts a page beside the main menu tabs' content, as the Ranked page does. It deselects the game's tabs, and a game tab click hides it. Only one full page is shown at a time; the Ranked page counts.
   - **Popups:** `FaUi.Overlay` gives a screen-space canvas at the game's 1920x1080 reference, used for the party-size warning.
   - **Small controls:** made beside the game's own controls. The "Show in lobby list" box sits next to the hidden Private button. It starts ticked, except for a lobby made from the Play tab's Player vs. AI card (`ModLobbyNoGroup.NextLobbyUnlisted`, set by `ModLobbiesPage.Create` at every create click; Lateralus 3 Dec and 20 Dec 2026). Until 20 Dec the exception was the lobby the Skirmish button made.
   - **IMGUI:** only the Ranked overlay fallback and in-battle overlays still use it.
4. **ArrowQueue is the data and network layer only.** The FA Mod Lobbies page uses these:
   - **Lobby list:** `Api.Lobbies`
   - **Online players:** `Api.OnlineList` / `Api.Online`
   - **Refresh:** `Api.FetchLobbies` / `FetchOnline`
   - **Actions:** `Ui.JoinLobby`, `Ui.WatchLobby` and `Ui.CreateClicked`
   - **If any member is missing:** the page reports `Ready = false` and ArrowQueue's own MOD GAME window opens instead.
5. **Every hook reports itself.** At start, one `FREEDOM_ARROW_MENU_HEALTH <hook> OK|FAIL` line is logged per hook. Each screen change is logged as `FREEDOM_ARROW_MENU state: ...`, which also goes to the diagnostic log as `menu_state`.

## Menu walk test

Press **Ctrl+Shift+M** in the main menu. FA then clicks through these steps and logs `FREEDOM_ARROW_MENU_WALK PASS|FAIL n/7` for each one:

1. Home
2. Play
3. Multiplayer, which should open the FA Multiplayer page (`ModLobbiesPage`)
4. BACK, which should return to Play
5. ArrowQueue `ModTab.Open`, which should open the FA page
6. A game tab, which should hide the FA page
7. Play

The test never creates or joins a lobby.

## Multiplayer page (until 31 Dec 2026: Mod Lobbies)

Lateralus, 31 Dec 2026: "I want to get rid of the seperate PvP Lobbies and PvE Lobbies tab, and just have one list with filters". The code keeps the name `ModLobbiesPage.cs`.

- **The three kinds:** PvP (red), LLM AI (blue), FREEDOM ARROW AI (orange). Names and colours have one place, `FaUi.Kinds`; `FaUi.Tag` draws the rectangle. The Multiplayer card, the filters, the lobby rows, the create buttons and the lobby invite use it. The DeepSeek and PvE cards have theirs painted in the picture (`menu/deepseek.png`, `menu/playervsai.png`).
- **Left column:**
  - CREATE A LOBBY with + PUBLIC and + PRIVATE per kind. PRIVATE makes the same lobby with "Show in lobby list" off. PvP and FREEDOM ARROW AI open the map picker. LLM AI does what the DeepSeek card does, and is off while you are in a lobby.
  - ONLINE WITH THE MOD, with the count of players on your build
  - BACK TO YOUR LOBBY, shown only while you are in a lobby
  - BACK, which returns to Play
- **Right column:**
  - Two tabs: LOBBIES and WHO IS ONLINE. The update status and REFRESH.
  - SHOW: three tick boxes with the rectangles and the number of lobbies of that kind. Without the tick those lobbies are not in the list. All are on at first; the choice is kept in `Options.cfg` (`LobbyListHidden`). When the filters hide every lobby the list says so and has SHOW ALL.
  - 11 rows per page, with ▲/▼ paging. The rectangle stands behind the name. PLAY / SPECTATE; grey for another build. The kind of a lobby comes from its map name (`KindOf`).
- **WHO IS ONLINE:** INVITE TO LOBBY, see the next section. The Ranked page shows the same list with INVITE TO GROUP.
- **Refresh rate:** the list is fetched every 4 s, and the online list every 20 s.
- **Joining:** joining or creating a lobby hides the page and reselects the Play tab, where the game shows its lobby screen.
- **Language:** text is in Chinese when the game language is Chinese (not WHO IS ONLINE).
- Not seen in the game yet in this form.

## Invite to lobby (31 Dec 2026)

Lateralus: "add "invite to lobby" button to WHO IS ONLINE page, for the multiplayer menu".

- **Sender:** `LobbyInvite.Send` gives the game's own lobby invite (`GetInviteMessage`) to the hub (`InviteToLobby`, `mod/matchmaking-server/hub/LobbyInvites.cs`). Steam's invite is not used, because it reaches friends only. No group is made. No button for players in a battle, on another build or already in your lobby. Without a lobby the button is grey and a click says what to do. Ranked lobbies are closed.
- **Hub:** passes it to that one player as the message `LobbyInvite` and stores nothing. 15 invites a minute, the same player once in 20 s. Test: `ranked-test/li1.py`, 9 checks.
- **Receiver:** a card at the top centre for 60 s with JOIN and DECLINE, in every menu, not in a battle or a ranked lobby. The sound is ArrowQueue's for a group invite, with its option. JOIN ends a search, leaves the lobby you are in and joins as a Steam invite does; it gives up after 45 s.
- **Needs:** a hub with `InviteToLobby`. With an older hub the sender sees "The invite was not sent".
- Log: `FREEDOM_ARROW_LOBBY_INVITE`. No Harmony hook: our handler goes into ArrowQueue's connection (`HubLink._on`). Not seen in the game yet. Open: whether the game gives its invite to a player who is not the host.

## Mod server card with one row per kind of game (31 Dec 2026)

Lateralus: "more detailed showing status for different types of game modes", then "yeah go with C, and gold is good for ranked".

- **The card:** `ModServerModes.cs`. RANKED (gold), PvP, LLM AI, FREEDOM ARROW AI, each with a short state and a button. JOIN (green) when a lobby is open, else PLAY. RANKED opens the Ranked page; PvP and FREEDOM ARROW AI open the Multiplayer page with only that kind listed (not saved as the player's filter); LLM AI opens the DeepSeek pop-up, or the Multiplayer page while in a lobby.
- **Made of:** a panel of 488 x 200 on ArrowQueue's card, whose own parts are switched off. Without a connection it shows the reason. The first error brings the old card back.
- **Numbers:** hub `ModeStatus` every 5 s (`hub/Modes.cs`). "Open" = in the list, a slot free, the player's build, not his own. "Running" comes from what each client reports (`ReportMode`: kind and lobby id); players on an older build count only in the totals at the top.
- **The right column of the Home page** (1080 units high, measured 27 Nov 2026 on Osama's PC): Server Status y 128, News y 280 (405 high), `DLCButton` y 722 (150 high, only for players without the free Baltic DLC). They have no layout group. Up to 1.0.0 the news was pushed down by the card and overlapped the DLC box. Now each frame the news is kept under the panel and the DLC box under the news; the column ends at 1037.
- Test: `ranked-test/ms1.py`, 11 checks. Not seen in the game yet.

## Private lobbies and Steam's Join Game (31 Dec 2026)

Lateralus: "I want to add another checkbox in lobbies for "allow friends to join off steam", which should be greyed out unless the "show in lobby list" is turned OFF. It should be turned on by default as well, even in private lobbies."

- **The two boxes** stand under the map card on the host's screen (`ModLobbyNoGroup.Make`). `ModLobbyNoGroup.ColumnTop` says where the column goes on below them; the DeepSeek panel and the lobby options use it.
- **What the second box does:** the game offers "Join Game" in Steam to the friends of every player in a lobby (`GameMarketService.AllowConnectToLobby` in `OnEnterLobby`, Steam rich presence `connect`; read from the 1.5.0.2 code). With the box off, `SteamTick` empties that presence every 5 s on the host's PC and, through the hub call `PrivateLobby`, on the guests' PCs (within about 6 s). With the box on again it makes the game's own call.
- **Not touched:** Steam invites, INVITE TO LOBBY and the share link. Somebody sends those on purpose.
- **Host leaves:** the next host's lobby keeps both choices. Before, his first box started ticked, and a private lobby went into the list.
- Hub: `PrivateLobbies` in `hub/LobbyInvites.cs`. Test: `ranked-test/pl1.py`, 8 checks. Not seen in the game yet.

## DeepSeek card: create or join (31 Dec 2026)

Lateralus: "when a player clicks on the DeepSeek button in play menu, it should pop up with an option to create new lobby or join existing lobby. If there are no existing public deepseek lobbies, the join existing lobby button should be greyed out ... Make sure it handles race conditions between multiple users trying to join the same existing lobby".

- **Pop-up:** `DeepSeekJoin.cs`. CREATE NEW LOBBY makes a lobby as the card did before. JOIN EXISTING LOBBY shows the number of open lobbies and free slots, asked from the hub every 2 s (`DeepSeekOpen`), and is grey without one. Open = the box "Show in lobby list" is on, same build, a slot free that nobody is on his way to. The Multiplayer page's LLM AI create button makes a lobby at once.
- **One slot, one player:** JOIN asks the hub (`DeepSeekJoin`). In one step under the hub's lock it picks the fullest lobby of any team size (the fewest free slots, then the most players) and reserves a slot, in the same list of players on their way (`Coming`) that the matchmaker uses. Only then the game moves. PLAY in the lobby list and a lobby invite into a DeepSeek lobby go through the same call. Who is too late sees why, with the next open lobby to join.
- **A reservation ends** when the player sits in the lobby, after 60 s, when his game gives up, or when he goes offline. If the host closes the lobby, the joiner is told (after at most about 20 s).
- **Not covered by the hub:** Steam invites and join links go straight to the game. If such a player takes the slot, the host's game removes the one without a slot after 4 s, and the pop-up comes back with the reason.
- Test: `ranked-test/dj1.py`, 26 checks, with 12 players asking at once. Not seen in the game yet. Needs the new hub, as the invite does.

## Replays (FreedomArrowReplay)

The replay mod was renamed from Aurka's ArrowReplay to our fork `FreedomArrowReplay` in 8f8c98cb (`mod/source/freedom-arrow-replay`). The menu router doesn't depend on that name, and the two don't touch the same screens:

- **FreedomArrowReplay** hooks the match room (`OnEnterInInstance`, `Dispose`, `DisposeRoom`, `OnDisconnect`, `OnServerEndGameMessage`), `ReplayService.Play` and `ReplayStorageHelper.LoadAllDownloadedReplays`.
- **The router** rewires the Multiplayer card and the lobby's LOBBY LIST button, and redirects ArrowQueue's `ModTab.Open`.
- **No FA code closes the replay list or its screens.** Starting a replay hides an open FA page only because the menu scene is left.
- **Read by name elsewhere:** only `ReplayLog.cs` and the build-code exclusion list look the replay mod up by name. Both were updated in 8f8c98cb.

## Play tab: five cards and the DeepSeek lobby (24 Dec 2026)

Osama: "so it's Multiplayer PVP, then ranked, then Deepseek (new button), then PVE, then Skirmish"; "Maybe instead of Player vs AI we call it PVE"; "Player vs Deepseek should open to a lobby except there's only 3 people ... the matchmaker puts you into a queue to find another player to fill the party to 3 ... If players want to queue as 1 or 2, they need to lock the slots".

**Short answer:** the row is Multiplayer (until 31 Dec 2026 "Multiplayer PvP"; now with the three coloured kinds under the title, `KindRow`), Ranked, DeepSeek, PvE, Skirmish. The DeepSeek card opens a private game lobby with three slots, on a random 3v3 map with an LLM general. FIND MATCH fills the open slots. It is always three players against three bots: no slot can be locked and nothing else starts (Osama, 26 December 2026: "I should never be able to play anything other than a 3v3").

- **The row:** one list in that order (`RankedMenu.row`, `RankedPlayTab.cs`). The DeepSeek card and its maps are in every build since 0.9.16-rc.2 (before: dev builds only). "Player vs. AI" is "PvE" on the screen; the code keeps the old names.
- **The lobby:** `DeepSeekLobby.cs`. It has the box "Show in lobby list", on by default as in a PvP lobby: it stands in the list with the LLM AI rectangle, without SPECTATE, and is out of the list while players are on their way or the match starts. It has no map choice and no settings (a plain box stands over the map card: "RANDOM 3v3 MAP", and the picture and name of the map once three players are in), and the enemy team has three bots. The PvE map list does not have the maps with the general, so this lobby is the only way to them. Its name is "<host>'s Deepseek Lobby". The panel with FIND MATCH is a child of the game's lobby screen, so it shows only while that is open; on another page it comes back only for a match that is about to start.
- **The matchmaker:** each PC in the lobby calls the hub's `DeepSeekSync` once a second (`mod/matchmaking-server/hub/DeepSeek.cs`). Two searching lobbies of the same build and the same team size are put together when the players of the one fit in the open slots of the other. The smaller party gets the invite of the other lobby, leaves its own and joins; its guests go before its host.
- **The start:** a full team that the matchmaker made starts after 45 s, a team that came complete after 5 s. Two players or fewer never start.
- **Test of the hub:** `mod/matchmaking-server/ranked-test/ds1.py`, 18 checks.

## Play tab: four cards (20 Dec 2026)

Lateralus, thread Lateralus UI: "I want to make it clear to players there is a difference between Skirmish (playing against vanilla AI), and our new custom AI accessed by creating a Player vs. AI lobby", then mock-up A ("go with A", "i like the art you chose").

**Short answer:** the Play tab row is Multiplayer, Player vs. AI, Skirmish, Ranked. Player vs. AI opens the online Player vs. AI lobbies with the Freedom Arrow AI. Skirmish is the offline mode against the vanilla AI and says so.

**Details**

- **Player vs. AI card:** a second copy of the Skirmish card (`RankedMenu.MakeCopy` in `RankedPlayTab.cs`, as the Ranked card), placed before Skirmish. Art `UserData/FreedomArrow/ranked/menu/playervsai.png` (loading screen FA_US_LOADING_38 with the FA badge and a FREEDOM ARROW AI tag). Texts: "Player vs. AI", "Fight the Freedom Arrow AI, solo or co-op" (Chinese when the game is in Chinese).
- **Its click:** `ModLobbiesPage.OpenVsAi` opens the Mod Lobbies page on the PLAYER vs. AI LOBBIES tab and starts the same create flow as CREATE PLAYER vs. AI LOBBY (map picker, then the lobby on the map's vs AI twin). The lobby starts out of the Mod Lobbies list; the host ticks "Show in lobby list" for co-op with strangers.
- **Skirmish card:** description "Offline battles against the vanilla AI". The game's own localization component writes its text at start and at a language change, so `CardTexts` checks the texts at every opening, each frame of the first second and twice a second after that, and writes only a text that differs.
- **Skirmish click:** always the offline setup panel (BA Local Skirmish). Osama's 27 Nov redirect to a private online lobby on the old vs AI map is removed from `LocalSkirmish.cs`; it looked for the 0.1 map name, and the maps are 0.2 since 11 Dec, so the click was already offline (log 20 Dec: "vs AI map '[FA] PvE AI Easy CN Dead Center 0.1' not installed; local setup instead").
- **Layout:** `Place`, `Centre` and `Guard` count four cards. The row is centred from the layout values as before.

**Test (measured, 20 Dec, test copy of 0.9.15-dev.22 on the PC with this runtime DLL and the art, 1080p window)**

- Log: `row placed (4 cards): padding 0 -> 240`, cards at x 390 / 722 / 1054 / 1386 (card 300, spacing 32, parent 1920); two openings, each card flew to its resting x; "row starts at 624 px, centre 624 px".
- Screenshots: the four cards with art and texts; the Player vs. AI click opened the Mod Lobbies page on the PLAYER vs. AI LOBBIES tab with the CREATE A LOBBY map picker (log: "create map list (Player vs. AI): 21 of 99 maps").
- Not tested: making the lobby (no online lobby in tests), so "starts out of the list" is from the code only; the `LocalSkirmish.cs` change (the test copy kept the dev.22 DLL); other resolutions; Chinese.
- Seen in this test: after a click on Multiplayer or Player vs. AI and a return to the Play tab, that card stayed in its hover state until the pointer crossed it. The Multiplayer card did this before this change. See the next section.

### Clicked card stayed enlarged (20 Dec 2026)

Lateralus: "Yes if its an easy fix".

**Short answer:** at every opening of the Play tab, each card is put back on its resting size and its hover bar is hidden.

- **Cause:** the click hides the Play tab under the pointer, so the card's `GalaxyUiBase` gets no pointer exit and its end-of-hover animation (`_onEndHover`: a `Scale` and an `AlphaFade`) never plays.
- **Fix:** `RankedMenu.ResetHover` (in `Centre`, at the opening) sets the `Scale` target to its `_scale` and the `AlphaFade` canvas group to its `_endValue`, from the card's own `_onEndHover`. It leaves the card's own `CanvasGroup` alone, because the opening fade uses it.
- **Log:** `FREEDOM_ARROW_PLAY_TAB <card> card was left in its hover state: reset at the opening (...)` for the first four resets; `FREEDOM_ARROW_PLAY_TAB_HOVER_RESET_FAILED` once, then the reset is off for the session.
- **Basis:** read from the game's classes and the 16:15 hover log (`on [Scale, AlphaFade], end [Scale, AlphaFade]`). Compiled, not yet seen in a game run (the PC was in use).

## Final score after a match (29 Dec 2026)

**Short answer:** the two final scores always show in full (`EndScore.cs`; Lateralus: "the final score is cut off with elipsis sometimes"). Not seen in a game yet.

- The game (`EndMatchReasonPanel`) cuts a number that is wider than its text field: 148 fits, 300 became "3...".
- The numbers may now fill 92 % of the coloured box. Only when one is still too wide do both get the same smaller size. No hook; twice a second while the screen is up. Log: `FREEDOM_ARROW_END_SCORE`.

## Play tab: row off the right side (29 Dec 2026)

**Short answer:** the row is placed again when the width of the menu changes. Not seen in a game yet.

- **Cause:** for a moment after the menu loads its width is the screen in pixels (2560), not in the game's own units (1920). A row placed in that moment is centred for a menu that is too wide. Log of a player on 2560x1440 (1.0.0): `parent 2560`, padding 394, `row starts at 621 px, centre 193 px`; the next menu load in the same session had `parent 1920` and was right.
- **How often:** 2 of 40 first menu loads in the 1.0.0 logs of 29 Dec, both of one player; no later load. Only on screens of more than 1080 lines.
- **Fix:** `RankedMenu.Centre` compares the width each frame (`MenuWidth`). Log: `menu width 2560 -> 1920: row placed again`.
- Never keep a position that was calculated once from the canvas width: use anchors, or watch the width.

## Notice while somebody searches ranked (31 Dec 2026)

- `RankedNotice.cs` (Lateralus): `RANKED · 1v1 1 · TEAM 2` at the top edge of the screen, above the menu tabs, in every menu that shows the tabs. No sound, no names, no search of its own.
- The numbers are `searching` of the hub's `GetRanked`, asked every 10 s while the tabs are on screen. A queue that goes from 0 to 1 is asked again after 5 s and then shown, so the notice comes 5 to 15 s after the search starts. It goes when nobody searches.
- A click opens the Ranked page with that queue. From Home, Arsenal or Editor the Play tab is clicked first; if the game asks something then, the page does not open. In a lobby the notice has no click. A player who searches himself sees it too (Lateralus 1 Jan 2027).
- Option "Ranked search notice" in the matchmaking part of the Freedom Arrow settings, on by default (`Options.cfg` `RankedSearchNotice`).
- Log: `FREEDOM_ARROW_RANKED_NOTICE`. Hook: `TeamVoice.SettingsPage.Matchmaking` (postfix, settings row). The hub is unchanged.
- Not seen in the game yet.

## One Freedom Arrow version in a lobby (1 Jan 2027)

**Short answer:** in a lobby everybody has the version of the host. The host's game removes a player with another version; a guest whose host has another version leaves. Both get a note with the two versions and who has to update. Not seen in the game yet.

- **Why:** a Steam invite, Steam's "Join Game", the join link and a rejoin do not check the version. On 31 Dec 2026 three matches had 1.0.0c and 1.0.0d together. With other unit data a PC throws away the shots and units of the other version.
- **How:** `LobbyVersion.cs`, twice a second while the lobby waits (not in ranked, not while it starts). The hub call `LobbyVersions(ids)` gives version and build of everybody in the lobby who is online there. It is asked only while somebody is not known: 2 s apart, after six tries 15 s apart.
- **Order:** a guest leaves as soon as his game knows both versions. The host's game waits 3 s before it removes him, so that he reads the reason; a 1.0.0 client has no such check and is removed without a note of ours.
- **Who stays:** a player the server does not know (no connection, test server against live server), and a player with the same version and another build (an extra mod).
- **Limit:** a player who is not known yet when the host starts the match gets in. The first answer normally comes within 1 to 3 s.
- **Rejoin after an update:** `resume-score.json` now has the version. When it is another one, a note stays on the screen for 30 s (`HostLeft.cs DrawUpdated`, `Mod.cs TryResume`). He stays in the match.
- **Join link in #looking-for-game:** `bin/ba-lfg-watch` leaves it out for 24 h after a new version is published.
- **Invite card:** it is hidden while the own match loads. The lobby is gone 5 to 10 s before the battle scene comes (8 of 8 launches), and JOIN in that gap would start a second connection.
- Logs: `FREEDOM_ARROW_LOBBY_VERSION`, `FREEDOM_ARROW_REJOIN`. No hook. The hub needs the new call; a hub without it changes nothing in the lobby.

## DLC maps: the host needs the DLC (1 Jan 2027)
**Only the host needs the DLC of a map. Ranked and the DeepSeek lobby now look at it; before, such a match did not start.**
- From the game code: `ScenarioDlcChecker` skips every player who is not the host, and `MapLoaderService.LoadMap` stops a host without the DLC. DLC units in a player's own deck are a separate check.
- **Maps:** the DLC numbers come from each map file and stand in the shipped `maps.json` (`dlc`). 2 Baltic Battalion (free, must be added in Steam): Kadaga 1v1, Oil Rush 4v4. 3 Russian Guard: Coal Mountain 2v2, Mountain and Below the Mountain 1v1, Daugavpils 3v3. 4 War on Air: Kronstadt 4v4.
- **Seen in logs, 30 December to 1 January:** a ranked match on Kadaga and 2 of 37 DeepSeek launches on Daugavpils did nothing; 86 of 86 on two other maps started. Who has which DLC was not logged, so the cause is very likely, not proven.
- **Client** (`MapDlc.cs`): asks the game which DLCs the player has (`UserItemsConfig.TryGetNotOwnedDLC`), logs it (`FREEDOM_ARROW_DLC`) and tells the hub (`SetDlc`). The DeepSeek lobby draws only maps its host can start, also when the host changes.
- **Hub** (`Ranked.cs Draw`): a map of the pool by lot; the first player of the match with its DLC is the host and sits in the first team. A map nobody can host is left out. A player whose game does not tell (1.0.0 and older) counts as without. Needs the new `maps.json` beside the hub, else it works as before.
- Test: `ranked-test/rt18.py`. Not built, not seen in the game.

## Document change log

- 2026-12-20 16:19 PST (America/Los_Angeles) — Added the Play tab's four cards (Player vs. AI card, offline Skirmish text, Skirmish redirect removed) and corrected the "Show in lobby list" exception.
- 2026-12-20 18:21 PST (America/Los_Angeles) — Added the hover reset for a clicked Play tab card.
- 2026-12-24 00:35 PST (America/Los_Angeles) — Added the five-card Play tab, the DeepSeek lobby and its matchmaker.
- 2026-12-26 22:3x PST (America/Los_Angeles) — The DeepSeek card, lobby and maps are in every build, release and rc included (Osama: "That's the main point of the patch").
- 2026-12-26 23:0x PST (America/Los_Angeles) — DeepSeek lobby: always 3v3, no slot locks, no "vs ChatGPT" maps in the PvE list; SEARCHING and the timer in the panel, only CANCEL on the button (Osama).
- 2026-12-27 00:12 PST (America/Los_Angeles) — DeepSeek lobby: the map card with its dead button is covered; RANDOM 3v3 MAP, then the map's picture and name once the team is complete (Osama).
- 2026-12-27 00:32 PST (America/Los_Angeles) — DeepSeek lobby: the FIND MATCH panel is hidden on other menu pages (Osama).
- 2026-12-27 00:4x PST (America/Los_Angeles) — DeepSeek lobbies can be in the Mod Lobbies list, with the same box as a PvP lobby (Osama).
- 2026-12-27 00:4x PST (America/Los_Angeles) — The FIND MATCH panel and the map box are inside the lobby screen, no longer on a layer over the whole menu (Osama).
- 2026-12-29 16:34 PST (America/Los_Angeles) — Final score after a match in full (Lateralus).
- 2026-12-29 16:55 PST (America/Los_Angeles) — Play tab row off the right side: cause and fix (Lateralus).
- 2026-12-31 16:52 PST (America/Los_Angeles) — Notice while somebody searches ranked (Lateralus).
- 2027-01-01 01:25 PST (America/Los_Angeles) — Mod Lobbies is the Multiplayer page: one list with filters, coloured kinds; invite to lobby (Lateralus).
- 2027-01-01 01:34 PST (America/Los_Angeles) — DeepSeek card opens a pop-up to create or join a lobby; the box is called "Show in lobby list" (Lateralus).
- 2027-01-01 01:47 PST (America/Los_Angeles) — PUBLIC and PRIVATE create buttons; box "Allow friends to join off Steam" (Lateralus).
- 2027-01-01 01:56 PST (America/Los_Angeles) — Mod server card with one row per kind of game; news and DLC box under it (Lateralus).
- 2027-01-01 12:58 PST (America/Los_Angeles) — One Freedom Arrow version in a lobby, note after an update in a match, no invite card while a match loads (Lateralus).
- 2027-01-01 14:0x PST (America/Los_Angeles) — DLC maps: the host needs the DLC, ranked and DeepSeek look at it (Lateralus).
- 2027-01-01 18:48 PST (America/Los_Angeles) — The ranked notice also shows for the player who searches (Lateralus).

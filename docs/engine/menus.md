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
   - **Small controls:** made beside the game's own controls. The "Show in Mod Lobbies list" box sits next to the hidden Private button. It starts ticked, except for the 1-player vs AI lobby the Play tab's Skirmish button makes (a prefix on `PlayTabSkirmishButton.OnClick` marks the next lobby within 30 s; Lateralus 3 Dec 2026).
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
3. Multiplayer, which should open the FA Mod Lobbies page
4. BACK, which should return to Play
5. ArrowQueue `ModTab.Open`, which should open the FA page
6. A game tab, which should hide the FA page
7. Play

The test never creates or joins a lobby.

## Mod Lobbies page

- **Left column:**
  - CREATE YOUR OWN LOBBY
  - ONLINE WITH THE MOD, with the count of players on your build
  - BACK TO YOUR LOBBY, shown only while you are in a lobby
  - BACK, which returns to Play
- **Right column:**
  - Two tabs: MOD LOBBIES (PLAY / SPECTATE, grey for another build) and WHO IS ONLINE.
  - The update status and REFRESH.
  - 11 rows per page, with ▲/▼ paging.
- **Refresh rate:** the list is fetched every 4 s, and the online list every 20 s.
- **Joining:** joining or creating a lobby hides the page and reselects the Play tab, where the game shows its lobby screen.
- **Language:** text is in Chinese when the game language is Chinese.

## Replays (FreedomArrowReplay)

The replay mod was renamed from Aurka's ArrowReplay to our fork `FreedomArrowReplay` in 8f8c98cb (`mod/source/freedom-arrow-replay`). The menu router doesn't depend on that name, and the two don't touch the same screens:

- **FreedomArrowReplay** hooks the match room (`OnEnterInInstance`, `Dispose`, `DisposeRoom`, `OnDisconnect`, `OnServerEndGameMessage`), `ReplayService.Play` and `ReplayStorageHelper.LoadAllDownloadedReplays`.
- **The router** rewires the Multiplayer card and the lobby's LOBBY LIST button, and redirects ArrowQueue's `ModTab.Open`.
- **No FA code closes the replay list or its screens.** Starting a replay hides an open FA page only because the menu scene is left.
- **Read by name elsewhere:** only `ReplayLog.cs` and the build-code exclusion list look the replay mod up by name. Both were updated in 8f8c98cb.

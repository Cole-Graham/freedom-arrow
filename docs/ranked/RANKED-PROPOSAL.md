# Freedom Arrow ranked — proposal

Lateralus asked on 22 November 2026 for a proposal for our own ranked system, based on `docs/simple-elo.md`. It uses the vanilla Broken Arrow rank names and epaulet icons, plus a new Chinese Army set. Status: **proposal only; nothing is built.**

## Summary

- **Rating:** `simple-elo.md` exactly as written: start 1000, K 40, divisor 400, floor 600, win bonus below 1500.
- **Ranks:** vanilla has 20 ranks in each epaulet set. Ranks 1–18 are cut into Elo bands from 0 to 2170. Rank 19 is leaderboard places 2–3 and rank 20 is place 1 (players at 2170 or more), which is the `simple-elo.md` top-three rule.
- **Epaulet sets:** US Army, US Marines, Russian Army and Russian VDV use the vanilla icons. A new Chinese Army (PLA) set has 20 icons that we draw in the same style. The set only changes how a rank looks; every set has the same 20 ranks and the same Elo bands.
- **Hosting:** possible on what we already run. The ranked queue goes into FAQueue, our lobby server on the deck. It already has a find-match queue, lobby creation through the host's game, and match-result reports. Games stay on Broken Arrow's own servers, as today. The extra load is small (see Hosting).
- **UI:** a Ranked card on the Play screen (FA patch + menu-art splash), a Ranked menu (find match, your rank, recent results, rank ladder) and a Leaderboard that shows epaulets instead of #1, #2, #3. Mock-ups are in `docs/ranked/`.

---

## 1. Rank ladder

### How the bands are cut

- Rank 1 is 0–1000, so every new player starts there (`simple-elo.md`: Private covers everything through 1000).
- Ranks 2–17 split 1001–2169 into 16 bands. Each band is 12% wider than the one before (27 points at the bottom, 150 at the top), the same idea as the growing grade widths in `simple-elo.md`.
- Rank 18 is 2170 and above.
- Ranks 19 and 20 are not Elo bands. They go to leaderboard places 2–3 and place 1, and only to players at 2170 or above. Everyone else at 2170+ stays rank 18.
- The field average settles near 1500 (`simple-elo.md`), which is rank 12: Major in the US and Russian sets.

### All five sets

US Army and US Marines use the same vanilla names (`ui_rankname_lvlN_eng_base`); only the icons differ. Russian Army and Russian VDV share `ui_rankname_lvlN_rus_base`.

| Rank | Elo | US Army / US Marines | Russian Army / VDV | Chinese Army (new) |
| ---: | --- | --- | --- | --- |
| 1 | 0–1000 | Private | Ryadovoj | 列兵 (Private) |
| 2 | 1001–1027 | Private first class | Efrejtor | 上等兵 (Private first class) |
| 3 | 1028–1058 | Sergeant | Mladshij serzhant | 下士 (Corporal) |
| 4 | 1059–1092 | Staff sergeant | Serzhant | 中士 (Sergeant) |
| 5 | 1093–1131 | Sergeant first class | Starshij Serzhant | 上士 (Staff sergeant) |
| 6 | 1132–1174 | Master sergeant | Starshina | 四级军士长 (Master sergeant 4th class) |
| 7 | 1175–1222 | First sergeant | Praporshhik | 三级军士长 (Master sergeant 3rd class) |
| 8 | 1223–1276 | Sergeant major | Starshij praporshhik | 二级军士长 (Master sergeant 2nd class) |
| 9 | 1277–1336 | Second lieutenant | Mladshij lejtenant | 一级军士长 (Master sergeant 1st class) |
| 10 | 1337–1404 | First lieutenant | Lejtenant | 少尉 (Second lieutenant) |
| 11 | 1405–1480 | Captain | Kapitan | 中尉 (First lieutenant) |
| 12 | 1481–1565 | Major | Major | 上尉 (Captain) |
| 13 | 1566–1660 | Lieutenant colonel | Podpolkovnik | 少校 (Major) |
| 14 | 1661–1766 | Colonel | Polkovnik | 中校 (Lieutenant colonel) |
| 15 | 1767–1886 | Brigadier general | Brigadny`j general | 上校 (Colonel) |
| 16 | 1887–2019 | Major general | General major | 大校 (Senior colonel) |
| 17 | 2020–2169 | Lieutenant general | General lejtenant | 少将 (Major general) |
| 18 | 2170 and above | General | General polkovnik | 中将 (Lieutenant general) |
| 19 | 2170+ and leaderboard place 2–3 | General of the army | General armii | 上将 (General) |
| 20 | 2170+ and leaderboard place 1 | General of the armies | Marshal | 元帅 (Marshal) |

### Notes on the Chinese set

- These are the current PLA ranks: 2 enlisted ranks, 7 NCO ranks (the 2022 names: 下士, 中士, 上士, then 四级 to 一级军士长) and 10 officer ranks from 少尉 to 上将. Rank 20 is 元帅 (Marshal), a historical rank (1955), used like vanilla's Marshal and General of the armies.
- Because the PLA has 9 enlisted/NCO ranks where vanilla has 8, PLA officers start at rank 10 instead of 9. So the average player (rank 12) is 上尉 Captain in this set. The top three ranks line up exactly with `simple-elo.md`: 中将 Lieutenant general at 2170, 上将 General for places 2–3, 元帅 Marshal for place 1.
- Lateralus accepted officers starting at rank 10 (22 Nov).
- **Icons:** 20 new 72×128 sprites in the same flat style as `Epaulet_*_N` (the 2007-pattern PLA shoulder boards: NCO chevrons, officer stripes and stars, general pine branches). They are not drawn yet, and they must be checked against the official insignia before release.

### Vanilla assets used

- Icons: `Epaulet_USA_base_1..20` (US Army), `Epaulet_USA_1..20` (US Marines), `Epaulet_RUS_base_1..20` (Russian Army), `Epaulet_RUS_1..20` (Russian VDV), 72×128 each, from the game's sprite atlas. They were already extracted on the deck (asset ripper export, 7 Nov).
- The game has an `EpauletType` enum: UsaBase 1, UsaUSMC 2, RusBase 50, RusVDV 51, RusVMF 52 (unused). Each `EpauletData` is a sprite plus a rank-name key.
- **Default set (Lateralus: yes):** a player's FA epaulet set starts as the one they chose in vanilla: UsaBase → US Army, UsaUSMC → US Marines, RusBase → Russian Army, RusVDV → Russian VDV, and RusVMF (unused) → Russian Army. The PLA set has no vanilla equivalent, so players pick it themselves. Vanilla unlocks Marines and VDV through campaign missions; in FA ranked all five sets are free.

---

## 2. Rating rules

`simple-elo.md` as written, with these choices for our game:

- **Modes at launch (Lateralus, 22 Nov):** 1v1, 3v3 and 5v5. No 2v2.
- **Ladders (Lateralus: agreed):** a 1v1 ladder and one team ladder shared by 3v3 and 5v5, with a rating per player on each ladder.
- **Queueing as a party (Lateralus, 22 Nov):** players can queue together, using the parties FAQueue already has (the leader's search brings the members along).
  - **Two separate queues (Lateralus, 22 Nov: "1v1 should be a completely different queue"):**
    - **1v1 queue:** solo players only, 1v1 matches only, own 1v1 ladder.
    - **Team queue:** solos and parties. It forms a 3v3 or a 5v5, never a 1v1. A solo in the team queue never gets a 1v1. Parties of 4–5 get only 5v5. The matcher tries 5v5 first, so 10 waiting players make one 5v5 and not a 3v3 with 4 left over.
    - Measured on the test hub, 22 Nov: 2 team solos + 2 1v1 players → only the 1v1 pair is matched; 6 team solos → 3v3; 10 team solos → 5v5; a party of 2 in the 1v1 queue is refused.
  - **Matching:** the matchmaker fills each side with whole parties, never splitting one. It first looks for opponents with similar party sizes (a 5-stack against a 5-stack or a 4+1); after 3 minutes it accepts any mix. The two sides are balanced by average rating.
  - **Party rating:** the party's average rating is used for matching. Each member's own rating changes after the match, using the team averages (as above).
  - **Boost limit:** party members must be within 500 Elo of each other in ranked, so a high player cannot carry a new account up the ladder.
- **Team games:** the `simple-elo.md` "team rating" is the average of the players' ratings. Each player's change is split by their own rating (option C, Lateralus 22 Nov): a winner's share is K × (1 − expected score of their rating against the losers' average), a loser's share is K × (expected score against the winners' average), and each side's shares are scaled so the side's total equals the old same-for-all change × players. Favourites gain less and lose more; underdogs the reverse; the match adds no points. 1v1 is unchanged. A deserter on the winning team loses K × his expected score against the losers' average. The win bonus is computed from each winner's own rating before the match. The bonus is also scaled by the ladder average (full at 1400 or lower, 0 at 1500; `simple-elo.md`, Ladder-average scale).
- **What counts as a result:** the mod already reports each match (players, teams, map, winner, length) to FAQueue (`match-stats.jsonl`). A ranked result counts only when at least one report from each side agrees on the winner and the player list. If they disagree, the match is marked disputed, nothing changes and it is logged for admins.
- **Leavers:** a player who leaves before the end loses their own rating, as a loss. The rest of the match is scored normally.
- **Draws** (Freedom Arrow lead under 10% at time-out; Lateralus 22 Nov): rated as half a win. Each player's change is K × (0.5 − expected score of their rating against the enemy team's average), and each side is then shifted so its total equals the team-average draw change × players, so the match adds no points. A favourite loses a little and an underdog gains a little (1v1 1400 vs 1600: +10.4 / −10.4); equal ratings: no change. No win bonus. A deserter takes his loss. Both sides must report; otherwise unrated.
- **Leave cooldowns (Lateralus, 22 Nov):** leaving or disconnecting from a ranked lobby before the launch phase, not joining it within 90 seconds, or being flagged Deserter by the game at the end counts as an offence. First offence: 5 minutes without ranked; second: 1 hour; third and later: 24 hours. Every player's count returns to 0 at the same time every day (00:00 UTC = 16:00 PST, set by `FAQUEUE_RANKED_RESET_UTC`); a cooldown that is already running keeps running. A group cannot search while any member is cooling down.
- **End screen (Lateralus, 22 Nov):** after a ranked match the end screen shows every player's rating before and after and the change; an unrated match says why (for example a draw).
- **Ranked rules are fixed:** FA conquest 300, 45 min, a ranked map pool per size, and the same FA build on every client. The server checks this before it starts the match. Starting pools are the FA maps played online so far:
  - [1v1] Dead Center, Kadaga, Jelgava, Klaipeda, Chernyakhovsky
  - [3v3] Baltiisk, Bay of Winds, Dam
  - [5v5] Airport, Oil Rush, Cold Harbor
- **Queue size for 5v5:** a 5v5 needs 10 players searching at the same time. With 30–70 players online, the Elo window has to widen faster for 5v5. Proposal: ±150 at first, any rating after 3 minutes, and teams balanced by total rating.
- **Seasons (Lateralus: yes):** each season keeps its final leaderboard and gives every player a badge with their best rank of that season. At the start of the next season everyone goes back to 1000. Length: 2 months (Lateralus, 22 Nov).

---

## 3. Hosting: possible, and cheap

**Recommended: FAQueue on the deck**, the lobby server that runs Mod lobbies today.

- **What it already does:**
  - `FindMatch(mode)` / `CancelFind` queues players.
  - The host's game creates the native lobby (`OpenExistingLobby`), and the others join through the game's own invite (`JoinGameServer`).
  - Parties are supported.
  - Match results already arrive in `match-stats.jsonl`.
  - Players reach it through `freedomarrow.app/hubs/*` (Cloudflare Worker → deck), which also works from mainland China.
- **Measured today:** the FAQueue process uses about 270 MB of memory and about 0.5% of one CPU core on average over 27 hours. That's with 33 players connected right now and a peak of 69.
- **What ranked adds:**
  - A ratings file (SQLite, a few MB for thousands of players).
  - A matching pass about once a second: pick pairs or teams by Elo, widening the window from ±100 to ±400 the longer someone waits.
  - Result checks when a match ends.
  - A leaderboard file written to R2 every 10 minutes. The website and the game read that file, so leaderboard views put no load on the deck.
- **Estimate:** under 20 MB more memory and well under 1% CPU at our numbers. Even 1,000 players searching at once is a small job for one process. The games themselves run on Broken Arrow's servers, as now.
- **Osama's PC (Vengeance):** not recommended as the host. It's off about half the day, and the queue has to be up whenever players are. It could be a cold backup.
- **Cloudflare only:** possible with Durable Objects (paid plan) and a rewrite of the queue. Not needed, because the deck already does this job.
- **Risks:**
  - If the deck is down, ranked is down. That's the same as Mod lobbies today.
  - Back up the ratings file to R2 every hour.

### Security (must have before launch)

- **Identity:** ranked must accept only verified Steam IDs. FAQueue has a keyed hello and an unverified hello today. Ranked needs real verification, for example a Steam ticket check or a one-time link through the website. Without it, someone can play under another player's ID.
- **Trust:** results need agreement from both sides (above). Disputes and odd patterns, such as repeat opponents or very short wins, go to the admin page.

---

## 4. Game client (runtime DLL)

- **Play screen:** a 5th card, "Ranked". It's added the same way we add the website banner and music-pack button today.
  - Art: the FA patch at the top, with the menu-art splash (the flag raising) as the background.
  - Text: "Test your skill against other players".
  - A small season tag. Mock-up: `docs/ranked/mock-1-play-card.jpg`.
- **Ranked menu**, with tabs **Ranked · Leaderboard · Rank ladder**. Mock-up: `mock-2-ranked-menu.jpg`.
  - **Find a ranked match:** mode (1v1 / 3v3 / 5v5), map pool, deck, region, a big FIND MATCH button with the patch, and the number searching.
  - **Your rank:** large epaulet, rank name, Elo, progress bar to the next rank, matches, win rate and best Elo, plus the epaulet set picker (US Army, US Marines, Russian Army, Russian VDV, PLA).
  - **Recent ranked matches:** W/L, map, opponent with their epaulet, Elo change.
  - **Rank ladder strip:** all 20 ranks with the Elo where each starts.
- **Leaderboard**, styled like vanilla. Mock-up: `mock-3-leaderboard.jpg`.
  - The list shows avatar, name and Elo. **The epaulet replaces #1, #2, #3**, in the set that player chose.
  - Your own rank sits in the header.
  - The profile panel shows the big epaulet, rank, Elo, progress, ranked statistics and the last 10 results.
- **Not changed:** the vanilla Elo and level in the top-right profile badge belong to Broken Arrow's own servers and stay as they are.

## 5. Work and order

1. **Server (FAQueue):** ranked queue, ratings store, result checks, leaderboard export, verified identity. About 2 days plus testing with 2 PCs.
2. **Client:** Ranked card, ranked menu, leaderboard. About 3–5 days, including in-game checks on Vengeance.
3. **PLA epaulet icons:** 20 sprites, about half a day, plus an insignia check.
4. **Website:** leaderboard page on freedomarrow.app (it reads the same R2 file). About half a day.
5. **Closed test:** team members only, ratings reset before public launch.

## 0.9.6: team queue 2v2 / 3v3 / 4v4 and map sizes from data (Lateralus, 23 November 2026)

**Summary:** the team queue makes 2v2, 3v3 or 4v4 (no more 5v5); the [5v5] maps are now [4v4]; every map's size and ranked pool comes from one list, `maps/maps.json`, not from the [NvN] tag in its name. This supersedes the 3v3 / 5v5 lines above. Queued for 0.9.6; tested on a local hub only.

---

- **Why a list:** every FA map file has 5 slots per team and no size field (read from the dev.35 package), so the file itself cannot say which size a map is. Lateralus: "its super important the game can clearly keep track of which version belongs to which game size (e.g. we could eventually have a size for every map, e.g. Dam 1v1, Dam 2v2, Dam 3v3, and Dam 4v4)".
- **One home:** `maps/maps.json` has one entry per map folder (size, base name, ranked). `make_scenario.py` fails the build if a map is missing from it, a name tag or base does not match it, or a ranked size has no map, and writes the shipped `UserData/FreedomArrow/maps.json` (exact names, GUIDs, size, ranked) from it. A new size version of a map is a new folder and a new entry.
- **Readers:** lobby slots (`LobbySlotDefaults`), Create a lobby tabs (`LobbyMapTabs`, tab "4v4/5v5"), the oversized-team warning (`PartySizeWarning`), the ranked host's map pick and the pool text (`RankedMenu`, `RankedPage`, through `MapSizes.cs`), and the hub (`Ranked.LoadMaps`: pools, `scenarioName` in MatchFound/GetRanked, the size check at start).
- **Queue:** one team queue; the hub tries 4v4, then 3v3, then 2v2, and a 2v2 or 3v3 forms only after the longest-waiting entry has searched 20 s (`GatherSec`). Groups of up to 4; a group fits a format with room for it (4 → 4v4 only, 3 → 3v3 or 4v4). Rating window ±100 (2v2, 3v3) and ±150 (4v4), widening, any rating after 180 s. One shared team ladder.
- **Pools (Lateralus: "the three pools are right"):** 2v2 Dead Center, Chkalovsk Airbase, Highway of Death; 3v3 Baltiisk, Bay of Winds, Dam; 4v4 Airport, Oil Rush, Cold Harbor; 1v1 unchanged.
- **[4v4] maps:** same layout, script and zone values ("Yes the renamed 4v4 maps should keep their current zone values"); mod lobbies open 5 slots per team ("the default number of slots open should be 10 for these maps"); the [5v5] 0.2 names are retired by GUID in `Runtime.cs`.
- **Tests (local hub, 23 Nov):** `ranked-test/rt14.py` all pass: 8 solos → 4v4 at once; 4 solos → nothing at 5 s, 2v2 after the gather; 6 solos → 3v3; 2v2 on the [4v4] Airport map → unrated `map_wrong_size`; 3v3 on its own map → rated; party of 5 refused; party of 4 + 4 solos → 4v4. rt10, rt12 and rt13 still pass.
- **Release day:** copy the release's `UserData/FreedomArrow/maps.json` to the live hub's `ranked/maps.json` (or set `FAQUEUE_MAPS`) and restart the hub with the 0.9.6 build. Without the file the hub keeps its built-in pools and the name rule. Players on 0.9.5b only meet each other (same-build matching); their [5v5] maps count as 4v4.

## Decisions (Lateralus, 22 November 2026)

- Modes at launch: 1v1, 3v3 and 5v5.
- Rank seasons: yes.
- PLA officers start at rank 10: accepted.
- The FA epaulet set defaults to the player's vanilla choice.

- Season length: 2 months. Season Alpha is longer: its last day is 21 February 2027, 23:59 PST (Lateralus, 29 December 2026).
- Season end in the menu (Lateralus, 29 December 2026): top right "SEASON ALPHA · 52 DAYS LEFT" with the end in the player's own time and the prize pool, on the Ranked and
  Leaderboard tabs; a season bar under the rank ladder. Hours (orange) in the last two days, then ENDED. The test server text is at the bottom left.
  - The dates live in the hub's `ranked/config.json`: `starts`, `ends` (ISO with time zone), `prizeUsd`. The hub reads them again within a minute. No `ends` = nothing is shown.
  - From `ends` on the hub refuses new ranked searches and stops the running ones; matches found before it are played and rated. FIND MATCH is grey with the reason.
  - The next season is started by hand: new `season` number and dates in `config.json`, then a restart of the hub. The badge is not built.
  - Code: `Ranked.LoadSeasonTime` (hub), `SeasonClock.cs`, `RankedPage.SeasonTop` / `SeasonBar` (mod). Tests: `ranked-test/rt16.py`, `rt17.py`.
- One shared team ladder for 3v3 and 5v5.
- Players can queue as a party; a party of 5 always plays 5v5.
- 1v1 is its own solo queue; the team queue only makes 3v3 or 5v5.

## Still open

- Nothing in the rules. Next step on your word: build the server side (FAQueue ranked queue) first, then the in-game menus.

## Ranked match flow (Lateralus 22 Nov: "go")

1. **Default deck.** Chosen in the ranked menu. The game reports to the lobby server whether it is a complete, valid deck. FIND MATCH is disabled (with the reason) until every group member has one; the group slots show a warning on members without one. Only the group leader can start the search; the server checks the decks too.
2. **Match found.** The normal Mod game flow: the host's game creates a private Scenario lobby with the server's map, everyone joins, and each player is moved to their team.
3. **Map revealed** in the lobby.
4. **Deck pick, 60 s** (server clock). Each player's default deck is selected at the start. Enemy deck info is hidden in the lobby. At the end, a player with no deck gets their default deck and is set ready.
5. **Reveal, 5 s**, then the host's game launches the match with the vanilla start call (`ChangeLobbyStatus(Launching)`) once everyone is ready.
- If not everyone has joined the game lobby within 90 s, the match is cancelled with no rating change.
- 1v1 works the same with one player per side.

## Release checklist (queued for the next patch, Lateralus 22 Nov 2026)

1. `RankedMenu.TestHub` (runtime-qa/RankedMenu.cs) is `true` in dev builds: it points ArrowQueue at the ranked TEST hub (freedomarrow.app/hubs/test). Set it to `false` in the release build, or players search on the test hub.
2. Deploy the ranked hub to the live FAQueue (`sh ba-dev/faqueue/deploy-ranked.sh`, staged in `app-next`). A restart drops connected players for a few seconds; it needs Osama or Lateralus's OK at release time.
3. The quick test mode (1 min deployment, 3 min match) is only in packages made with `work/ranked-20261122/quick.py`; normal builds are not changed.
4. Ranked art (`UserData/FreedomArrow/ranked/**/*.png`: card, patch, 80 epaulets, Play menu art) is copied into the gameplay package by `package.py` (added 22 Nov); check it is there at the first build.

## Document change log

- 2026-11-22 07:56 PST (America/Los_Angeles) — Proposal written for Lateralus: rank ladder (5 sets, 18 Elo bands + top 3), rating rules, hosting on FAQueue with measured load, client UI, mock-ups, work plan.
- 2026-11-22 08:01 PST (America/Los_Angeles) — Lateralus decisions: launch 1v1/3v3/5v5, seasons yes, PLA officers at rank 10, default set = vanilla epaulet. Map pools, 5v5 queue widening, season rules added.
- 2026-11-22 08:06 PST (America/Los_Angeles) — Lateralus: seasons 2 months, one team ladder for 3v3+5v5, party queueing (party size decides modes; 5-stack = 5v5; whole parties per side; 500 Elo boost limit).
- 2026-11-22 08:38 PST (America/Los_Angeles) — Lateralus: 1v1 is a separate solo queue; the team queue (solo or party) only makes 3v3/5v5. Test hub at freedomarrow.app/hubs/test.
- 2026-11-22 13:0x PST (America/Los_Angeles) — Lateralus: ranked match flow (default deck, 60 s hidden deck pick, reveal, automatic launch) added and built.
- 2026-11-22 13:4x PST (America/Los_Angeles) — Lateralus: win bonus scaled by the ladder average, so the ladder settles at 1500.
- 2026-11-22 14:0x PST (America/Los_Angeles) — Lateralus: option C per-player split for team games built (test hub).
- 2026-11-22 15:3x PST (America/Los_Angeles) — Lateralus test 22 Nov: leave cooldowns (5 min / 1 h / 24 h, daily reset), end-screen Elo per player; lobby: enemy flag hidden, Launch/Ready automatic.
- 2026-11-22 15:5x PST (America/Los_Angeles) — Lateralus: draw rule (half a win, per player, zero-sum shift); default deck selected on joining the lobby.
- 2026-11-22 16:2x PST (America/Los_Angeles) — Lateralus: ranked system and Play menu queued for the next patch (merged into codex/development); release checklist added.
- 2026-11-23 12:5x PST (America/Los_Angeles) — 0.9.6 team queue 2v2/3v3/4v4, [5v5] → [4v4], map sizes from maps/maps.json (Lateralus); rt14 tests.
- 2026-12-29 10:44 PST (America/Los_Angeles) — Season end in the ranked menu; Season Alpha ends 19 February 2027 (Lateralus).
- 2026-12-29 11:24 PST (America/Los_Angeles) — Season Alpha lasts until 21 February; the hub closes the ranked search at the end (Lateralus).

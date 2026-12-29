# Deployment ready button and beeps

Code: `mod/source/conquest/DeployReady.cs`, hub `GameHub.DeployReady` (`mod/matchmaking-server/hub/Program.cs`), beep `AlertSounds.Beep`
(`UserData/FreedomArrow/audio/deploy-beep.ogg`, 1 kHz, 0.13 s). Lateralus, 2 Dec 2026.

- The online deployment pause is local to each client (scenario `pauseGame` + FA's hold in `NativeUi.cs`); the server simulation runs.
  Ending deployment early = every client unpausing at the same moment.
- Match key: `RoomState.HostId-Seed`. Humans: `Teams[Alpha/Bravo].Slots` with `Status == Occupied` (10), not bots. Observers poll but never
  count or ready.
- Clients call `DeployReady(key, ready, need)` every 0.5 s during deployment. The hub keeps one room per key: ready set, need (max reported),
  `goAt`. All ready -> `goAt = now + 10 s`; an un-ready before `goAt` cancels it; after `goAt` nothing changes. Answers carry the hub's `now`,
  which each client uses to convert `goAt` to its own clock.
- At `goAt`: `ReadyEnded`, the hold ends, `GameSession.IsPaused = false`; the script's own unpause at 3:00 does nothing.
- Conquest clock: the ledger takes the native remaining time minus the seconds saved (`ReadyEarly`), so the clock and rounds start at the real
  start; FA's own online time-up end (`ModeControls`, 5 s early) follows the ledger.
- Beeps on the alarm bus and volume: normal timer, double beep at 0:30 and one per second from 0:10; ready countdown, one per second from 10.
- Replays: the recording's early unpause ends the replay banner (paused state checked). The replay's conquest clock does not know the saved
  seconds yet.
- No hub connection: no button; the full 3:00 runs.

## dev.5 test fixes (Lateralus, 2 Dec 2026)

- The countdown flickered (started, cancelled, started): every poll re-sent the ready state. `DeployReady2(key, state, need)`: polls send
  -1 (read only); a click sends 1/0 until the hub's `mine` shows it. Start/cancel are logged once each.
- Replays: the recording replays the script's pause node (3:00), not the early start. `MatchRecord.cs` saves the real deployment length and
  the final FA score per fight (`UserData/FreedomArrow/match-records/<fight>.json`, and `freedom-arrow/match.json` inside the replay .zip once
  ArrowReplay has written it). A replay lets go of the pause at the recorded length and shifts its conquest clock the same way.
- Replays show the ready status (Lateralus 2 Dec 19:5x). During the match each change of the ready count and each countdown start / cancel is
  saved in the match record (`ready`: t = seconds since the deployment started, n / need, c = 1 start, -1 cancel, 0 count). The replay reads
  them on its own deployment clock (speed, pause and seek follow): a read-only `READY n / need` box in the button's place, the
  `ALL READY · N` banner and the countdown beeps, which replace the timer beeps as in the match. Replays recorded before this have no events
  and keep the plain 3:00 banner.
- Replays no longer resume the live match's saved score (same fight id; the ledger stopped with "Clock moved backwards").
- Result screen: after a surrender the server's statistics are 0 : 0; FA's final score is written into `TeamMatchPoints` and, when every player
  has 0, each player's `VictoryPoints` (= team score). Replays (OPEN FIGHT RESULT) take it from the match record.

## PvE (checked 2 Dec 2026, Lateralus: "look into how AI prepares in deployment and when it is considered ready")

- The AI has no ready state. Its opening force is a minute-0 wave on real-time delays (`igGmSp True`), so it spawns in the first seconds of the
  deployment pause. AI bot slots (`OccupiedByBot`) do not count toward READY; only the humans do.
- Later waves wait on game-time delays (`igGmSp False`) and the Lua AI's buying and wallet use `loopTime`, which `LuaNode.Frame` (RVA 0x628050)
  advances by `GameTimeDelta`. The pause freezes game time, so all of them count from the real start: an early ready start shifts nothing.

## dev.6 test fixes (Lateralus vs AI, 2 Dec 2026)

- Clock: the seconds saved come off the native remaining time before the cap at the ledger duration. dev.6 capped first, so the clock
  stood at 42:59 for 2 min (and scoring started 2 min late) until the native time fell below 45:00.
- Replays: ArrowReplay's `ScenarioPause` keeps a "held" flag from the script's pause node and re-pauses on every `UpdateReplayGameTime` until the
  node's own unpause. The release now calls `ArrowReplay.ScenarioPause.Reset()` and then `NetworkRoomService.UpdateReplayGameTime()`.

## Clock after an early start (dev.10 test, 2 Dec 20:1x)

- Measured (Lateralus's dev.10 log, fight 10020274): the native GameMode countdown stays at the full time (2700 FA seconds) until the whole 3:00
  deployment has passed, also after an early ready start. dev.6/dev.10 took "native - saved seconds", which stood still at 42:59 / 42:23.
- Now FA counts the battle itself after an early start: live = wall time since the pause was released (`readyGoAt`), replay = replay clock since
  the recorded release (`ReplayDeployElapsed() - deploySeconds`). FA ends the match from its own clock (ModeControls), so the battle lasts 45:00.
- Replay ready events are read against `ReplayDeployElapsed()` (seconds since the replay's deployment began), not `3:00 - left`, because the
  replay's `left` counts down from the recorded length.

## After the early start: freeze check (3 Dec 2026)
- Report: JayWT-10 on 0.9.10, solo PvE, "about 10 seconds in ... everything freezes, but i can still click on units". His logs show three solo
  PvE games left 26-110 s after an early start, no error; Lateralus's own solo early starts the same day ran normally. Not reproduced.
- `FREEDOM_ARROW_READY_WATCH` (DeployReady.cs, logging only): for 60 s after the go, every 5 s the session pause, `Time.timeScale` and how far
  game time moved against real time (`(STOPPED)` when under 10%), and a warning at once on any frame where the pause or speed changes.

## Deployment HUD panel (3 Dec 2026, Lateralus: design C with design A's circles and the FA patch)

- `mod/source/conquest/DeployPanel.cs` replaces the IMGUI DEPLOYMENT banner and READY button of an online deployment (offline
  setup and round banners stay IMGUI). Bottom centre, 700 x 84 design units at 1080p, cut corners.
- Left: DEPLOYMENT + timer (cyan); BATTLE STARTS + countdown (amber) once everyone is ready. Middle: PLAYERS READY n / N and one
  circle per human player, team Alpha (blue) then Bravo (red), filled when ready. Right: READY with the FA patch (ranked/patch.png),
  green with a check while this player is ready; hidden for observers and in replays.
- Parent: the root canvas of the game's UnitInfoCard (found once per battle), as its first child, so the HUD and the buy-menu card
  draw over it. If that canvas is hidden, the panel moves to its own canvas (`FREEDOM_ARROW_DEPLOY_PANEL ... own canvas`).
- Hub `DeployReady3(match, state, need, team)` = DeployReady2 + this player's team, answers `readyA` / `readyB`. They are -1 while
  the hub does not know the team of a ready player; the panel then fills the circles in order from the total.
- The 71f1b38a step-aside check (FindObjectsOfType 4 times a second) is removed.

## PLAYERS READY 3 / 3 with one circle filled (28 Dec 2026, Lateralus)

- Seen on 0.9.16c in a 3-player DeepSeek match (2026-12-28 18:05 PST: cause fixed on development, not seen in a match). It is not a DeepSeek fault: ranked and PvE use the same panel.
- Cause: 4 unanswered `DeployReady3` polls (about 2 s) counted as "a hub without DeployReady3", and the client used `DeployReady2` until the game was
  restarted. A short loss of the hub connection did that. `DeployReady2` carries no team, so the hub counted the player in the total and in no team.
- Logs of 28 December (UTC): 50 of 101 sessions of 0.9.16c with a deployment ready line made that switch, 48 of them within 10 s of a new hub connection.
- Client: only `DeployReady3`, no switch. Hub: `readyA` = `readyB` = -1 while a ready player has no team; clients back to 0.9.16c then fill from the total.

## Ready sounds (28 Dec 2026, Lateralus)

Sound "B" (radio click, two rising tones; falling for not ready): `audio/ready-on.ogg`, `ready-off.ogg`, on the alarm bus at the alarm volume, like the beep.
2026-12-28 18:16 PST: on development, not heard in a match.
- Who hears it: the player's own team, the player who clicked included. Not the enemy, not observers, not replays.
- Limit per player: 4 sounds. The count starts at the first sound and resets 10 s later. A 5th change inside those 10 s makes no sound and mutes that
  player's sounds for 15 s; changes in the mute do not make it longer. After it the count starts at 0. The ready state itself is never limited.
- Hub (`DeployRoom.Sound`): it decides on each real change of a player's state and counts "ready" and "not ready" sounds per team. `DeployReady3` answers
  the two numbers of the caller's team (`soundUp`, `soundDown`) and which came last (`soundLastUp`). A repeated message is no change; a client cannot go
  around the limit. The last player of both teams to get ready makes no ready sound, because the countdown beeps start at that moment.
- Clients back to 0.9.16c that went to `DeployReady2` send no team and make no sound.
- Entire enemy team ready: a ping (`enemy-ready.ogg`, sound "G"), at most once every 15 s, for the whole own team. Not when the own team is all ready too
  (countdown), not without human enemies (AI). The client finds it from the team counts; nothing on the hub.

### Lights on the panel (2026-12-28 18:35 PST, Lateralus)
Each sound lights up the part of the panel it comes from, a bit longer than the sound (`DeployPanel.Pulses`): ready = the circle that filled flashes and a ring
grows out of it (1.2 s); not ready = a ring closes on the circle that emptied (1.2 s); enemy team ready = a frame around the enemy circles and two rings (2 s);
beeps = the clock flashes (0.4 s). Each circle has its own light, and a light ends at once when its circle no longer shows that state. No sound, no light.

### Bad connections and quick clicks (`ReadySounds.cs`, no game types)
- Every answer carries the whole state, so a lost one costs nothing: the next poll is 0.5 s later. Answers of another match and older answers are dropped.
- `ReadyClick`: the player's last click wins. It is sent with every poll until an answer to a poll after that click shows it, and again when the hub lost it.
- On and off between two answers: both sounds in their order, 0.4 s apart, on the same circle; the last one is the real state.
- After more than 1.5 s without answers only the difference makes a sound. First answer of a match: silent. Hub restart: silent for 3 s.
- Answers arrive on a network thread, which only stores them; sounds and lights start on the main thread.
- Checked with 3,000 simulated 2v2 matches: 20 % of messages lost each way, late and out of order, connections gone for up to 6 s, hub restarts, fast clicking.

### Game types
- Ranked, other online matches, vs AI and Play vs DeepSeek use this panel with the hub. Bots have no circle; a player alone against AI starts the countdown with
  his own click.
- Skirmish on this PC (vanilla AI) has the same panel, button, countdown, beeps and lights since 2026-12-28 18:35 PST (`OfflineReadyFrame`), without the hub. Before, it had the
  old text banner and no ready button.
- Replays show the recorded ready count, countdown and beeps, without ready sounds.

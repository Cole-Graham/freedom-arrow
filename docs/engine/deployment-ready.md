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

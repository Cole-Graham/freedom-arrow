# ArrowReplay 0.7.4-test (Aurka)

Records scenario-lobby matches with the game's own recorder; the records play in Profile → Replays. Sent by Osama on 2 Dec 2026
(thread 1573418243715113213, ArrowReplay-0.7.4-for-FreedomArrow.zip, sha256 f8e8de97…0439a). Osama: "add it to the next dev build".

- `ArrowReplay.dll` sha256 c47ed1120f28396df5fd9ef044c5117a6a2e32b5e4e02380485bca710ad07882, unchanged from the zip.
- `ArrowReplay-0.7.4-source.zip` is the author's source from the same zip. No network or process code; it deletes only its own old records (KeepLast 30).
- Built for BA 1.3.0 Steam build 27085931 (2 Dec hotfix). Hooks by method name.
- `tools/pla-specs/package.py` puts it in `Mods/` of dev builds only and pins it in payload-manifest.json; a release or RC leaves it out.
- `ThirdPartyGuard.cs` lists it as cosmetic, so it does not change the ArrowQueue build code.
- `ReplayLog.cs` logs every scenario pause (FREEDOM_ARROW_REPLAY_PAUSE). ArrowReplay's Pause.cs takes over a scenario Pause node when
  TimeSpeedSystem._replayService is set; FA's deployment pause is such a node. "LIVE PAUSE TAKEN" in a live match means it took the deployment pause.
- Log lines to read after a test (MelonLoader/Latest.log, uploaded with the game log):
  - FA: `FREEDOM_ARROW_REPLAY_LOG installed`, `FREEDOM_ARROW_REPLAY_MOD` (version, dll hash, settings), `FREEDOM_ARROW_REPLAY_PAUSE` (each scenario pause),
    `FREEDOM_ARROW_REPLAY_PLAY` (file, size, aa/own.bin and replay_model.json present).
  - ArrowReplay's own: `Loaded 0.7.4-test (N of 7 hooks …)`, `Recording:`, `Recording ended:`, `Saved`, `Record check:`, `Not recorded:`, `Own units:`.

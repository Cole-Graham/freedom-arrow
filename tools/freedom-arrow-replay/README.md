# FreedomArrowReplay 0.7.4-fa.1

Freedom Arrow's fork of Aurka's ArrowReplay 0.7.4-test (source `tools/arrow-replay/ArrowReplay-0.7.4-source.zip`, sent by Osama for
Freedom Arrow on 2 Dec 2026). Renamed at Lateralus's request (2 Dec 2026: "since our version of ArrowReplay is being adapted to our mod,
can we rename it to FreedomArrowReplay").

- Source: `mod/source/freedom-arrow-replay` (Aurka's code; FA changes are marked in comments). Build:
  `dotnet build -c Release -p:GameDir=<game> -p:SkipDeploy=true`, then copy `bin/Release/net6.0/FreedomArrowReplay.dll` here.
- Renamed: assembly `FreedomArrowReplay.dll`, mod name, namespace, settings `UserData/FreedomArrowReplay.cfg` (section `[FreedomArrowReplay]`;
  old `[ArrowReplay]` settings are not carried over, the defaults are the same).
- Kept: the recorder tag in replay files (`"aaRecorder":"ArrowReplay"`) and the replay file names, so earlier records stay recognised.
- If Aurka's `Mods/ArrowReplay.dll` is also installed, FreedomArrowReplay logs an error and stays off (no double hooks).
- `tools/pla-specs/package.py`: dev builds ship `Mods/FreedomArrowReplay.dll` (pinned in the payload manifest) and drop `Mods/ArrowReplay.dll`.
- Rebuilt 29 Dec 2026: the DLL here was still the build of 16 Dec, without the source changes of 18 Dec (`5049e5f1`: the mute of a rewind is always undone); it has them now, and the hint in the rewind window is Russian only in a
  Russian game. After a source change, rebuild and copy the DLL in the same commit.

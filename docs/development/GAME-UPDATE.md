# When Broken Arrow updates: the standard check

**After every game update, small or large, do all the steps below before a build is given to anyone.** Lateralus, 26 December 2026: "we should make it standard to check everything whenever the vanilla game updates, especially in major updates like 1.5". A build stops until step 3 is done for the new game version.

*Why: the 1.5.0 update (16 December 2026) compiled one small game method into its caller. Our hook on it still installed without an error, but never ran. The plane-sale line and the K/D "+N" were missing for 10 days before a player noticed.*

## Steps

1. **Get the new game files** in their own folder (GameAssembly.dll, global-metadata.dat, data.unity3d, the regenerated Il2CppAssemblies). Keep the older folders; the comparison needs them.
2. **Update the pins and rebuild every DLL** against the new files: three `compatibility.json` (the one in `UserData/FreedomArrow` also has `game_version` and `steam_build`: the menu message and the launcher tell a player with an older game to update in Steam by these two), `InterceptLead.GameHash`, the camera zoom addresses. Compare the 24 data tables, and list each vanilla change next to our own value (`steam-27387233.md` shows how).
3. **Sweep the hooks.** Make a `dump.cs` of the new build with Il2CppDumper (it must read metadata version 39), then:
   ```
   python tools/game-update/hook_sweep.py sweep --old OLD_GAME OLD_DUMP --new NEW_GAME NEW_DUMP --package LAST_GAMEPLAY.bamod --ilspy ILSPYCMD
   ```
   It reads our source and the third-party DLLs, and reports hooked methods that are gone, that nothing calls any more, or that fewer places call. Write a verdict for each in `tools/game-update/hook-sweep.json`. Fix the dead ones that matter. Before you call something broken, look at the game version on which the feature was tested too: a call can come and go between versions.
4. **Read the changed methods.** The same command lists hooked methods whose code changed. Read the ones with a low number that affect a battle.
5. **Read the patch notes** for features that overlap ours (HUD, saves, replays, balance), and look at every screen we add something to.
6. **Test in a game:** menu, Arsenal, deck editor, an offline Skirmish, a replay, a save. Look at the HUD lines we add: plane sale "+N", K/D "+N", card rows, LoS tool.
7. **Compare the logs** when players have used the new build for a day:
   ```
   python tools/game-update/log_compare.py --before OLD_FA --after NEW_FA LOG_FOLDER
   ```
   It lists our log lines that stopped appearing.
8. **Tell Osama and Lateralus** what was checked, what was not, and what is open.

## What the code enforces

`package.py` runs `hook_sweep.py gate` for every build, dev and release. It stops when `hook-sweep.json` is not for the pinned game version, or when a finding has no verdict. The other steps are not enforced by code.

## What the sweep cannot see

- Methods the game reaches only through a table, delegate or interface (no direct caller in either build).
- Changed UI prefabs: a hook can run and still draw in the wrong place.
- Changed meaning: the method is called, but does something else now.

Steps 4 to 7 are for these.

## Results by game version

- **27569374 (1.5.0.2), compared with 27085931 (last build before 1.5.0), done 26 December 2026:** 567 method names, 12 findings. Dead: `MainShopButtonUI.GameUpdate` (fixed, `ShopHud.cs`) and `SpecializationFilterButton.Release` (no visible effect). Checked and left alone: `OverkillScoringSystem.IsTargetOverkilled` is compiled into `WeaponOverkillParametersUpdate`, so the overkill flag stored on a weapon is set without our AA rules. It was the same in October and November 2026, when Lateralus tested and approved those rules; only the two builds of 1 to 16 December called it. Live logs, 140 battle sessions of 0.9.13c against 45 of 0.9.14 and 0.9.14b: no other feature stopped. Steps 4 to 6 were not repeated on that day.

## Document change log

- 2026-12-26 18:05 PST (America/Los_Angeles) — First version: the standard check after a game update, the build gate and the 1.5.0 result (Lateralus).
- 2026-12-26 18:09 PST (America/Los_Angeles) — Corrected the overkill finding: same as on the versions on which the rules were tested, no change needed.

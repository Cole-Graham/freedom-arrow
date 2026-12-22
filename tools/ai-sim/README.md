# Testing the FA Commander (vs AI bots)

Three steps, fastest first. Do not report an AI change as working before step 3 shows it.

1. **Buying rules, seconds:** `dotnet run -c Release -- TABLES SPAAG_JSON [matches]`. Every bot deck, 20 minutes each, against the merged tables of a
   built package (`merge.py`) and `mod/source/UserData/FreedomArrow/spaag-weapons.json`. Exit code 1 when one of Lateralus's buying rules fails.
2. **Ground logic, seconds:** `dotnet run -c Release -- ground [matches] [-v]`. Battle groups (`AiOps.cs`) against the old "every unit straight to a
   zone" behaviour on a plain map. It finds logic faults (never attacks, hops between zones). It says nothing about balance.
3. **A real match without players:** the online vs AI map, started offline on Vengeance (`match/run.sh NAME "MAP TEXT" MINUTES`). It needs the flag file
   `UserData/FACommander-offline-test.flag`, which `match/ai.py` puts in a copy of the game; the installed game is swapped back afterwards. The bigger
   team leaves its extra bot idle, so both sides have the same number of bots. The uneven-team bonus reads the online room and is not active offline.
   - `match/ba-ai-rules LOG`: PASS / FAIL for each thing Lateralus asked for. It also reads the log of a real online match.
   - `match/track.py`: follows the match from the 5 s unit snapshots, the shots and `ai-track-*.jsonl` (each unit's order and its group's reason): how
     units died, what they were doing, zones over time, group decisions, and map pictures every 30 s.
   - `match/follow.py`: the life of single squads or vehicles.

Not covered offline: the network layer (server money, orders sent to the server) and a human opponent.

# PvE AI bench (MoonSharp)

PvE AI plan Part 0.1 / 0.2 (Lateralus, 12 Dec 2026). It runs the **shipping** PvE AI Lua (`maps/scenarios/pve.py` `ai_code()`) in
**MoonSharp 2.0**, the interpreter the game uses. The battle is the BrokenArrowAI toolkit's simulator (`sim_world.lua`). The brain
commands Bravo (team 1) against the toolkit's charge-the-nearest baseline. seaborndan gave permission to sample the toolkit (12 Dec 2026).

**What it gives**
- Per-frame cost of `AiTick` at 60 fps:
  - the worst frame;
  - p50, p90 and p99 of the frames that did work;
  - the number of frames over 2, 8 and 16 ms;
  - the total per simulated minute;
  - head frames (census, field, team plan) and slice frames (unit decisions) counted separately.
- `--orders FILE`: every order the AI gave (time, unit, order, position). The same seed always gives the same file. Compare two
  versions of the Lua to see whether a speed change also changed decisions.
- `make_chunk.py --profile`: exclusive and inclusive ms per function, counted only inside `AiTick` (not in the simulator).

**Run**
```
DN=$(ls -d /nix/store/*-dotnet-sdk-8.0.4*/bin | head -1)
A=<BrokenArrowAI checkout>/ai
python make_chunk.py Airport /tmp/ai.lua            # add --profile for the function table
$DN/dotnet build -c Release
$DN/dotnet bin/Release/net8.0/PveAiBench.dll /tmp/ai.lua $A/sim_world.lua bench.lua --units 40 --seconds 120 --orders /tmp/o.txt
```
Edit `FA_FRAME_UNITS` in the chunk to compare settings (0 = the whole pass in one frame, as before Part 1).

**Limits**
- The bench is not the game. Calls into the game are cheap Lua functions here, and this PC is faster than the game's IL2CPP build.
  The dev.6 logs had 2.9–5.7 s per minute in game, against about 0.7 s per minute here for 39 units. Use the bench to rank and compare
  versions, and confirm with `FREEDOM_ARROW_LUA_PERF` lines in a game.
- The toolkit simulator's own bare `local x` lines get `= nil` on load. MoonSharp 2.0 left a stale table in one of them (see pve.py
  `nil_locals`).

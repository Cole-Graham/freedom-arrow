# Testing the FA Commander (vs AI bots)

Three steps, fastest first. Do not report an AI change as working before step 3 shows it.

1. **Buying rules, seconds:** `dotnet run -c Release -- TABLES SPAAG_JSON [matches]`. Every bot deck, 20 minutes each, against the merged tables of a
   built package (`merge.py`) and `mod/source/UserData/FreedomArrow/spaag-weapons.json`. Exit code 1 when one of Lateralus's buying rules fails.
2. **Ground logic, seconds:** `dotnet run -c Release -- ground [matches] [-v]`. Battle groups (`AiOps.cs`) against the old "every unit straight to a
   zone" behaviour on a plain map. It finds logic faults (never attacks, hops between zones). It says nothing about balance.
   **Deployment plan, seconds:** `dotnet run -c Release -- marks zones.json [-v]`. Which zones the bots mark on every map with 1 to 4 players (`AiMarks.cs`).
   **Decks of the general by nation, seconds:** `dotnet run -c Release -- TABLES SPAAG_JSON nation-decks [-v]`. What 400 decks each of Russia, the US and China hold, and his deck text.
   **Nation buttons, seconds:** `dotnet run -c Release -- nations`. Which nation each lobby bot plays (`BotNations.cs`).
   **Against an earlier version, 2 minutes:** `duel/duel.sh [GIT_REF]`. The new battle groups against the old ones on all 22 maps. Look at the spread too: groups that
   clump on one zone win more of these, but it is not what Lateralus wants to see (22 Dec 2026).
3. **A real match without players:** the online vs AI map, started offline on Vengeance (`match/run.sh NAME "MAP TEXT" MINUTES`). It needs the flag file
   `UserData/FACommander-offline-test.flag`, which `match/ai.py` puts in a copy of the game; the installed game is swapped back afterwards. The bigger
   team leaves its extra bot idle, so both sides have the same number of bots. The uneven-team bonus reads the online room and is not active offline.
   - `MARKS=1` before `run.sh`: the watching player counts as a team mate, so the bots of that team mark their zones in the deployment phase.
   - `../ai-general/check_match.py RUN_DIR`: OK / LOST for each thing Osama asked of the LLM's team (infantry count, rides behind buildings, cover, fighters, altitude). Run it after every match; add a line with every new feature.
   - `match/ba-ai-rules LOG`: PASS / FAIL for each thing Lateralus asked for. It also reads the log of a real online match.
   - `match/track.py`: follows the match from the 5 s unit snapshots, the shots and `ai-track-*.jsonl` (each unit's order and its group's reason): how
     units died, what they were doing, zones over time, group decisions, and map pictures every 30 s.
   - `match/follow.py`: the life of single squads or vehicles.

**How the game reads a purchase line of the general:** `ai-sim TABLES SPAAG reads IN.jsonl OUT.jsonl` (`ReadsCheck.cs`). It calls the game's own `AiBuy.Found`, `Match`, `UsedUp` and `Choose` for recorded lines, with the deck of that
bot and what was used up, and compares the deck text with the one the game had sent. Whatever reads his lines on the server (`arty.py` `reads`) is checked against this, with the tag and the tables of each public build (Virgil V932).

**The opening purchases again:** `ai-sim TABLES SPAAG opening IN.jsonl OUT.jsonl`: the opening purchases of recorded matches, bought again by the real AiBuy, for one or more orders of his list (OpeningCheck.cs). It agreed with the recorded matches on "short-range AA by 30 s" in 176 of 194 openings (2 Jan 2027).

**Live and offline are read the same way** (Lateralus, 22 Dec 2026): `match/ba-ai-match`. The host of a Player vs. AI match records the same files as an offline
test (unit snapshots, orders with their reasons every 5 s, shots and hits) and uploads them with its game log. `ba-ai-match list` shows the live matches,
`ba-ai-match DAY/STEAMID/SESSION` or `ba-ai-match RUNDIR` runs every check on one match, `ba-ai-match all --runs DIR ...` puts the rules per version side by side.
Live matches on 0.9.15 and older have snapshots and counters, but no orders and shots.

Not covered offline: the network layer (server money, orders sent to the server) and a human opponent.

## ChatGPT general (test branch, 23 Dec 2026)

- `general/general.sh N MAPS general|script|one PAR SEED -v`: the general with up to four groups per bot (AiForces.cs) against the plain groups. `script` and `one` need no model: the same dumb orders with split armies and with one army.
- `python3 tools/ai-sim/rules.py`: the behaviours that only the ordinary bots or only the LLM's team have (`mod/source/runtime-qa/AiRules.cs`). A new behaviour gets its line there, for both teams unless there is a reason. `package.py` stops a build when code asks the old switch `Plus` for a behaviour.
- `ai-sim TABLES SPAAG smoke-range`: how far the smoke shells of the mortars go, seven of them by name (`SmokeReach`, CommanderBarrage.cs).
- `ai-sim missiles`: what an enemy missile squad is worth to guns and mortars (`missile_worth`, AiMissiles.cs), and that 0 chooses exactly as the code before it did.
- `ai-sim hit-smoke`: when a tank or IFV that an anti-tank missile has hit gets smoke, and what stands in the way (`smoke_hit`, AiHitSmoke.cs).
- `ai-sim botdecks`: the host's deck choice for the bots works in dev builds only; with an rc or release version a stored pick gives null (BotDeckPicks.cs, `tools/pla-specs/bot_decks_gate.py --test` for the packer).
- `ai-sim guns`: where the launchers and howitzers stand, when one changes its place, one gun at a dump; with every number 0 two million cases against the rule of before (`gun_apart`, `gun_salvos`, `gun_missions`, `gun_dump`, AiGuns.cs).
- `guns/fuzz.sh COURSES [SEED] [show]`: the same guns with the real code of the Commander (cut out by extract.py) in random courses of a match, against a rule written down apart from the code: nobody is sent where its zone is out of its shortest or longest range, no target is lost, no two guns at one place, no empty gun waits more than 90 s, an order that fired nothing moves no gun, no loaded gun stands 150 s where it reaches nothing while a legal place exists, and no gun that fired with the code of before stands silent for the whole course (each course runs a second time with the numbers at 0). `TRACE="COURSE GUN"` prints every look of one gun. `FROM=13907eeaf` (TARS #920) and `FROM=37f140516` (TARS #923) must fail; `GUNS="300 2 6 1"` = other values of the four numbers.
- `ai-sim look`: which scout drives to a zone nobody has looked at, and when its trip is over (`look_zone`, AiLook.cs).
- `ai-sim regular`: rules of the ordinary bots of 28 Dec 2026 (supply vehicles, two bots that push to a deeper zone, buying in attack and defence).
- `STANCE=1 ai-sim TABLES SPAAG 20` (-1 = defence): the buying rules while an ordinary bot only attacks or only defends; compare the money split.
- `PLUS=2 ai-sim TABLES SPAAG 20`: a request for a random unit every minute; every buying rule must still hold.
- `PLUS=3 ai-sim TABLES SPAAG 20`: a list that is never empty (match g38); the supply truck, the SAM's escort and the first short-range AA must still come in the first 3 minutes, no supply in the first one, and the money split is printed.
- `ai-sim TABLES SPAAG opener MAP COUNTRY SEED` (`PORT` = a running `tools/ai-general/bridge.py`): the opening purchase and groups with real decks, and what each bot then really buys.

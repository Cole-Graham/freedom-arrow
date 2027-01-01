# Freedom Arrow 0.8 — maps and conquest settings

**Map sources and zone values for 0.8 live here. `tools/pla-specs/package.py` rebuilds every map from them on each 0.8 build.**

- `scenarios/`: one package per map (layout, script changes, zone values), moved from the frozen `codex/0.7-development` at 0.7.0-dev.58 on 13 November 2026. `make_scenario.py` builds them all. The 16 maps that already existed build byte-identical to the 0.8.0-dev.31 package.
- `source/UserData/FAConquestPrototype/settings.json`: the conquest settings shipped in 0.8, including `MapZoneWeights`. The packager copies it and updates its hash pin in `compatibility.json`.
- A new map needs a package in `scenarios/`, a line in `make_scenario.py`, an entry in `maps.json` (its size and whether it is in the ranked pool), and its zone values in `settings.json`.
- `maps.json` is the one place a map's size is set (Lateralus 23 Nov 2026). The build checks every map against it and ships it as `UserData/FreedomArrow/maps.json`; the game and the ranked hub read sizes from that file, not from the [NvN] tag.

## ✅ Adding a map: what "add this map to the mod" means

**When Lateralus or Osama says "add this map to the mod", do every step below without being reminded. The build stops if a map breaks one of the checked rules** (Lateralus 23 Nov 2026: "Is it possible to automatically make sure all maps I ask you to add, always check all these things").

**What you do**

1. Put the editor export in `scenarios/<map>_<size>/` as `layout.bascr` and `meta.json`, with an `__init__.py` modelled on `coal_mountain_2v2` (the newest example).
2. Remove editor test units and waypoints with `C.remove_units_and_waypoints(objects, units=N, waypoints=N)` (exact counts, so a changed upload stops the build).
3. Remove the editor's Neutral and Spectators teams (`C.strip_editor_teams`).
4. Name the zones by letter and give them the requested values (`C.letter_zones`, plus `MapZoneWeights` in `source/UserData/FAConquestPrototype/settings.json` for both the online and the Skirmish name).
5. Turn only the spawns that face more than 45° away from the zones (`C.face_spawn_outliers`); keep the author's other facings, and say which spawns were turned.
6. Add one start camera per team (`C.add_team_cameras`).
   - A terrain we do not use yet needs its lighting versions in `scenarios/daytimes.json` (the time of day setting, `daytime.py`; the build adds it to every map and starts at the time saved in the map).
7. Add the module to `make_scenario.py` and the map to `maps.json` (size, base name, ranked).
8. Build with `make_scenario.py`, read the built online and Skirmish files back, and report what was changed, what was kept, and anything odd (for example uneven spawn counts or a DLC requirement).
9. A change too small for a new version (Lateralus 1 Jan 2027, plane spawns): keep the name and the version, and raise the map's internal `rev` letter in `maps.json` (b, c, ...). Players never see it; the game log lists it.
   For a new version of an existing map (remove its `rev`): bump the version in the name, move its `MapZoneWeights` to the new names, and retire the old names by GUID in `mod/source/runtime-qa/Runtime.cs` (`RetiredScenarios`). The PvE copies in `pve.py` take their base map's zone values.
10. Add the change to the patch-notes draft with exact old → new values.

**Bots on every map (Lateralus 22 Dec 2026: "make sure all the mod's maps have versions for our custom AI and the vanilla AI")**

- Every map is built three times: online, `vs AI` (the FA Commander, our own AI, in Player vs. AI lobbies) and `Skirmish` (offline, the vanilla Skirmish AI).
- The vanilla AI is a script inside vanilla's own Skirmish maps, not part of the engine. `scenarios/vanilla_ai.py` puts one copy of it (Dam_Skirmish) into each of our Skirmish maps and links it to our zones, spawns and players. The build stops when a Skirmish map has no AI.
- **A new or moved map needs its AI points:** build the maps once, then `tools/ai-sim/match/vsdump.py DUMPS BUILT`, then `scenarios/vanilla_ai_points.py DUMPS NAVIGATION NGLIB` (Navigation = the game's `StreamingAssets/Navigation`, NGLIB = `BrokenArrowAI/tools`), and commit `vanilla_ai_points.json`. The points are lanes, raid targets and patrol points, placed as on the 22 vanilla maps and moved to ground that vehicles can reach.
- The Skirmish setup panel has a deck per bot ("Same as player" by default) and a Size option: Small = two active players per side (default on 1v1 and 2v2 maps), Large = five.

**What the build checks on every flavor of every PvP map** (`common.check_layout` and `write_flavor`, `make_scenario.registry`)

- Every zone neutralizes when contested (`forceNeutral`) and captures in 15 s (`CAPTURE_SECONDS`): both are set by the build.
- Every zone has a value, and no value is left for a zone that is gone.
- Each zone icon matches its letter (Alpha = A = 1).
- Zones are capturable by Alpha and Bravo only, and lie inside the active play area.
- No units and no waypoints on the map.
- One start camera per team.
- Each team's spawns are on its own side of the map; ground spawns are inside the play area.
- Spawns face within 45° of the centre of the zones.
  - A map whose zones lie on a long line is listed in `common.py` `SPAWN_FACING_BY_ZONE` (Kronstadt). Its spawns must each face within 45° of at least one zone.
- Every plane spawn is 5,500 map units (11 km on the cards) from the middle of its map, whatever the map's length (`plane_spawns.py`, Lateralus 1 Jan 2027). The middle is the centre of the play area; on the two Mountain maps it is the centre of the zones. On maps whose teams start in the corners a plane may start inside the red line, but at least 1,000 units behind its team's ground spawns. A new map needs its entry there. A map he asks to leave alone is listed in `plane_spawns.AS_AUTHORED` (Kronstadt) and keeps its authored plane spawns.
- 5 open slots per team, the score limit of 300 in the description, native victory goals out of reach.
- The map is in `maps.json`, its [NvN] tag matches its size, and every size has a ranked map.
- Online maps that share a set of zone IDs have the same values (a joining client identifies its map by the zone IDs).

Maps that shipped before these checks and break one are listed by name in `common.py` (`SPAWN_FACING_KEPT`, `ZONE_ICON_KEPT`, `WAYPOINTS_KEPT`). Do not add a new map to those lists; fix the map instead.

## ✈️ The aircraft inspection scenario (dev builds only)

`scenarios/test_aircraft.py` makes "FA TEST Aircraft in flight" from the tables of the build itself (Osama 31 Dec 2026): every aircraft of `tools/native-models/gear-lists/dev.json` as a card in the plane panel, 99 of each, nobody shoots. `package.py` adds it to dev builds and leaves it out of releases and RCs. To play it: scenario editor, group "Content from other sources", Play scenario. It is not in `maps.json` and not in any lobby list.

## 🗺️ Map overviews on the website

**The FA maps page (<https://freedomarrow.app/tools/maps.html>) draws every map's play area, zones with their values, and spawns with their facing over the game's own map image.** It is rebuilt from the released package by `bin/ba-site-data` at each release, so a new map appears there when it ships.

- Layout: `team-site/build_maps.py` reads each online scenario's `.bascr` from the package (play area, zones, spawns).
- Background: `team-site/map_scenes.json` names one image per game scene: the tactical minimap from the scene's `mapsettings_assets_*.bundle`, or the lobby preview when the tactical one is not in the bundle (Coal Mountain, from the DLC 3 bundle). Each image covers the whole map (`MapSize` in the map settings): world X 0 to size left to right, Z 0 to size bottom to top. This was checked on 23 Nov 2026 by overlaying the Highway of Death and Dam zones.
- A map on a new game scene needs its image added to `map_scenes.json` (extraction scripts: `work/map-overviews-20261123`). Read only the map-settings objects from a bundle; never load `data.unity3d`.

## Document change log

- 2026-11-13 02:46:43 PST (America/Los_Angeles) — Created: map sources moved from 0.7 dev.58, plus [5v5] Cold Harbor 0.1 (Lateralus).
- 2026-11-13 23:53:44 PST (America/Los_Angeles) — Lateralus batch: [5v5] Oil Rush, Airport and Cold Harbor 0.2 (new values; new Airport zones; Cold Harbor without Charlie). The 0.1 folders are retired by GUID.
- 2026-11-23 12:5x PST (America/Los_Angeles) — [5v5] Airport, Oil Rush, Cold Harbor renamed [4v4]; maps.json map list added (Lateralus).
- 2026-11-23 21:3x PST (America/Los_Angeles) — [2v2] Coal Mountain 0.1 added; [2v2] Highway of Death 0.3 and [1v1] Dead Center 0.3 (new zone values); "Adding a map" checklist and the build checks behind it (Lateralus).
- 2026-11-23 21:2x PST (America/Los_Angeles) — Map overviews on the website: where the layout and background images come from.
- 2026-11-27 06:5x PST (America/Los_Angeles) — [1v1] Below the Mountain 0.1 added (End's Workshop map 3846746484, all zones +1); `C.add_team_cameras(ground=True)` puts a camera between a team's ground spawns (End).
- 2026-11-27 07:4x PST (America/Los_Angeles) — [1v1] Mountain 0.1 added (End's Workshop map 3846746372); End's +1 maps share `C.end_occ_spec`; ground-spawn cameras use spawn type 1 only.
- 2026-11-27 10:4x PST (America/Los_Angeles) — Lateralus: Mountain A-E 2, Below the Mountain A C E 2 / B D 4 (`end_occ_spec` takes per-map values); Mountain air spawns at the map edges.
- 2026-11-27 12:3x PST (America/Los_Angeles) — [2v2] Jelgavas Pils 0.1 added (Lateralus; A B 2 / C D 4; not in the ranked pool).
- 2026-11-28 09:5x PST (America/Los_Angeles) — [1v1] Jelgavas Pils 0.1 replaces [1v1] Jelgava (Lateralus; his 2v2 layout with a 5000 m wide playable zone; A B 2 / C D 4; ranked). Runtime.cs retires the installed Jelgava copies by GUID. The PvE Jelgava maps keep the old layout, so `jelgava_1v1` stays as their base and is no longer built on its own.
- 2026-11-28 10:1x PST (America/Los_Angeles) — The Russia PvE maps (PvE 1P RU and the four PvE AI RU) move from the old Jelgava layout to [1v1] Jelgavas Pils (Lateralus): same waves and AI cards, zones A B 2 / C D 4, names "RU Jelgavas Pils"; Runtime.cs retires the six old RU Jelgava copies by GUID. `jelgava_1v1` is no longer used by any build.
- 2026-11-28 10:2x PST (America/Los_Angeles) — `scenarios/jelgava_1v1` deleted (Lateralus: "yes delete the old source"); its spawn-facing exception in `common.py` removed with it.
- 2026-11-28 11:4x PST (America/Los_Angeles) — [1v1] Kadaga Military Base 0.1 replaces [1v1] Kadaga (Lateralus: new design, ranked, A B 3 / C D 4; DLC 2 as before). Runtime.cs retires the installed Kadaga copies by GUID. `kadaga_1v1` is no longer built.
- 2026-11-28 11:5x PST (America/Los_Angeles) — `scenarios/kadaga_1v1` deleted (Lateralus: "yes delete the old source folder").
- 2026-11-28 16:3x PST (America/Los_Angeles) — vs AI commander (pve.py): a lone AI bot now works several zones at once (it worked one zone for the whole match), and Hard / Challenge rank the human's zones like or above free zones with a smaller distance loss (AGGRESSION; Osama). Not yet run in a game.
- 2026-11-28 16:4x PST (America/Los_Angeles) — PvE AI goes for the middle zones first (Osama "preprogram each map AI to target the middle zones"): each PvE map bakes both sides' ground-spawn centres (FA_SIDES); a zone halfway between them gets up to +30 (MIDDLE_BONUS). Chkalovsk test: start targets Bravo + Alpha (was Echo, on the AI's side). Not yet run in a game.
- 2026-11-28 16:5x PST (America/Los_Angeles) — vs AI / PvE commander (pve.py, Osama: laggy, infantry not dropped): per-unit decisions split over 3 planning passes, unit name/role/cost read once per unit, transports also drop their squad at the staging point (and again 30 s later). Offline self-play on Airbase: pass 4.3 → 2.9 ms average, worst 31.7 → 8.7 ms, drops 6 → 9. Not yet run in a game.
- 2026-11-28 19:3x PST (America/Los_Angeles) — [1v1] Klaipeda Rift 0.1 replaces [1v1] Klaipeda (Lateralus: new design, ranked, A 2 / B C 4 / D E 6; no DLC). Runtime.cs retires the installed Klaipeda copies by GUID. `klaipeda_1v1` is no longer built as a 1v1; its source stays because the PvE US Klaipeda maps (1P and the four PvE AI) are built from it.
- 2026-11-28 20:4x PST (America/Los_Angeles) — The USA PvE maps (PvE 1P US and the four PvE AI US, online and Skirmish) move from the old Klaipeda layout to [1v1] Klaipeda Rift (Lateralus): same waves and AI cards, zones A 2 / B C 4 / D E 6, names "US Klaipeda Rift"; Runtime.cs retires the ten old US Klaipeda copies by GUID. `klaipeda_1v1` is no longer used by any build.
- 2026-12-06 18:4x PST (America/Los_Angeles) — [3v3] Daugavpils 0.1 added (Lateralus: A B C D 2, E F G H 4, I J 8; I J keep 5 s capture). common.write_flavor takes per-zone capture exceptions from the map spec (cap_seconds). Ranked (Lateralus 18:2x "it should be in ranked pool"). Not checked in game.
- 2026-12-07 12:5x PST (America/Los_Angeles) — [4v4] Ruda Forest 0.1 added for 0.9.11-rc.3 (Lateralus: A B C D E 2, F G 4, H I 3, J K L M 4, N O 8; ranked). 11 test units removed, spawns 1/4/7 turned to face the zones (build check 45 degrees), 15 s capture on all zones. 4v4 ranked pool: Airport, Cold Harbor, Oil Rush, Ruda Forest. Not checked in game.
- 2026-12-07 15:2x PST (America/Los_Angeles) — PvE 3P RU Daugavpils (Airport vs Russia waves and cards) and PvE 4P CN Ruda Forest (Dam vs China waves and cards, the first 4-player PvE), each with Skirmish and the four PvE AI difficulties (Lateralus). Terrain files pve_terrain/ba_terrain_{Daugavpils,Ruda}.lua baked with BrokenArrowAI tools/bake_terrain.py (Airport re-bake byte-identical to the committed one). Not checked in game.
- 2026-12-11 20:5x PST (America/Los_Angeles) — Zone values on 13 maps, each version-bumped (Lateralus, thread Lateralus3): [2v2] Chkalovsk Airbase 0.3 (D E 4, F G 6), Dead Center 0.3 (C D 4, G H 6, A B 8), Highway of Death 0.4 (B C 4), Coal Mountain 0.2 (D E F G 5), Jelgavas Pils 0.3 (A B 3, C D 5); [3v3] Baltiisk 0.3 (D E 4), Bay of Winds 0.2 (E F I J 4, G H K L 6); [4v4] Airport 0.3 (A D 4), Cold Harbor 0.3 (A B 5), Oil Rush 0.3 (B C H J K 4, G I 3, E F 5); [1v1] Chernyakhovsky 0.2 (D E 4, C F 5), Dead Center 0.4 (C 3, D E 5), Jelgavas Pils 0.3 (A B 3, C D 5). The 9 PvE titles built on them move up one revision with their parent's values. 100 old names retired by GUID. Chkalovsk and Dead Center 1v1 descriptions now come from their zone values (`C.describe`). Not checked in game.
- 2026-12-20 01:2x PST (America/Los_Angeles) — [3v3] Chernyakhovsky 0.1 added: Osama's editor map "Cherny" ("can you add our scenario on it? it's a 3v3 map"; values "G I J H are 2 pts, A C E B D F are 4"). His ten unnamed zones get letters (A C E Alpha's side, B D F Bravo's side, G H flanks, I J middle); a whole-terrain play area is added (the map had none); plane lanes by the 16 Dec rule (approach 2,086); 15 s capture (was 5 s); no spawn turned; not ranked. Not checked in game.
- 2026-12-20 14:4x PST (America/Los_Angeles) — [4v4] Kronstadt 0.1 added (Lateralus: A B C 3, D E F 2, G H I J 4; "Don't touch the air spawns for this one"). DLC 4 terrain. No spawn moved or turned: plane spawns as authored (`plane_spawns.AS_AUTHORED`), and the spawn facings are checked against the zones themselves (`SPAWN_FACING_BY_ZONE`), because the zones lie on an 8 km line. One start camera per team over its ground spawn. Not ranked. Not checked in game.
- 2026-12-22 13:4x PST (America/Los_Angeles) — All 22 Skirmish maps have the vanilla Skirmish AI (`vanilla_ai.py`, `vanilla_ai_points.py`; Lateralus). Before, their bots had no script and did nothing. Played offline on Vengeance: Daugavpils and Dead Center 2v2; the other maps only passed the build checks when this was written.
- 2026-12-28 17:25 PST (America/Los_Angeles) — [1v1] Kadaga Military Base 0.2 is back in the ranked pool (Lateralus, thread Lateralus4). The map itself is unchanged.
- 2027-01-01 00:37 PST (America/Los_Angeles) — Plane spawns on 21 maps: 11 km from the middle instead of 2,000 units outside the play area (11 to 17 km) (Lateralus, thread 1568104480459722894: "B"). Mountain and Below the Mountain measured from the centre of the zones, both teams equal and turned to it. Kronstadt unchanged. The PvE maps follow their base map. Checked by the map build, not seen in a match.
- 2027-01-01 00:41 PST (America/Los_Angeles) — Internal map revisions (`rev` in `maps.json`), b for the 21 maps with the new plane spawns; names and versions unchanged (Lateralus).
- 2027-01-01 15:35 PST (America/Los_Angeles) — [1v1] Meandering River 0.1 added (Lateralus: A B 2, C D 5, E F G H 4; not ranked). First map on the River terrain (no DLC; lighting versions in daytimes.json). 9 test units and 3 waypoints removed; Spawn point 8 (Bravo, west) turned to the zones (was 70 degrees off); plane spawns at 11 km; vanilla AI points added. No DeepSeek version. Not checked in game.

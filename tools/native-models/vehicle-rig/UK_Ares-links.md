# UK Ares: what to link in the prefabs

Not opened in Unity yet. Positions are Unity metres; every bone has rotation 0. The vanilla example to keep open beside it is `US_AMPV`.

## Hull prefab (`Models/UK_Ares.fbx`; Armory: `UK_Ares_armory.fbx`)

- Children of `Chassis`, as in vanilla: `BaseArmor`, `Armored`, `L_Track`, `R_Track`. `Armored` starts switched off.
- LOD Group 0.1 / 0.04 / 0.005 / 0.0015 with `*_LOD0`, `*_LOD1`, `*_LOD2`, `LOD3`. The Armory hull has one level.
- `UnitPrefabRoot`: root = `root`, body = `root/body`, all renderers.
- `AnimationManager` wheels, left: LR000, LR001, LR002, LR003, LR004, LR005, LR006, LR007, LR008, LR009, LR010, LR011. Right: RR000, RR001, RR002, RR003, RR004, RR005, RR006, RR007, RR008, RR009, RR010, RR011. Tracks: `L_Track`, `R_Track` (level 0). `TracksSpeed` -1.5 (vanilla -2 with 4.08 repeats per metre; our sheet has 2.94). WheelSpeed 70 as the AMPV; compare in motion.
- Suspension, `_maxStroke` 0.2:

| Bone | Side | Axis | DefaultPosition |
|---|---|---|---|
| L001 | 1 | 1 | (-1.0900, 0.3920, 2.5267) |
| L002 | 1 | 2 | (-1.0900, 0.3920, 1.8054) |
| L003 | 1 | 3 | (-1.0900, 0.3920, 1.0844) |
| L004 | 1 | 4 | (-1.0900, 0.3920, 0.3628) |
| L005 | 1 | 5 | (-1.0900, 0.3918, -0.3585) |
| L006 | 1 | 6 | (-1.0900, 0.3920, -1.0798) |
| L007 | 1 | 7 | (-1.0900, 0.3920, -1.8011) |
| R001 | 2 | 1 | (1.0900, 0.3920, 2.5267) |
| R002 | 2 | 2 | (1.0900, 0.3921, 1.8054) |
| R003 | 2 | 3 | (1.0900, 0.3920, 1.0841) |
| R004 | 2 | 4 | (1.0900, 0.3920, 0.3628) |
| R005 | 2 | 5 | (1.0900, 0.3920, -0.3585) |
| R006 | 2 | 6 | (1.0900, 0.3920, -1.0798) |
| R007 | 2 | 7 | (1.0900, 0.3920, -1.8011) |

- `AnimationHub`: `MathConnect` antenna_0, antenna_1 (root `body`); `DustVFX` dust_point_left, dust_point_right; `ShowVFX` exhaust; `SpawnVFX` death; `ModelReplace` -> `Destroyed_Ares`; `AnimatorConnect` EmbarkStart, EmbarkEnd, Unload, UnloadEnd.
- Animator: `Animation/UK_Ares.controller` (rear door, 1 s, 105 degrees). In the Armory the game plays the same triggers.
- `Entrances` with a Box Collider: `Entrance_door`. Four seats.

## Station prefab (`Models/UK_Ares_station.fbx`; Armory: `UK_Ares_station_armory.fbx`)

- `UnitPrefabTurretInfo` on `turret_0`: weapon `weapon_0`, shell point `weapon_0/shell_spawn_0`. Box Collider on `turret_0`.
- LOD Group 0.1 / 0.04 / 0.001.
- `AnimationHub` `_demoState`: `AxisRandom` on `turret_0` and `weapon_0`, so that it moves in the Armory.

## Wreck (`Models/Destroyed_Ares.fbx`)

- LOD Group with `Destroyed_Ares_LOD0` to `_LOD2`.

## Materials

`UK_Ares_battle` (4 paints), `UK_Ares_Track` (repeats, scrolls), `UK_Ares_Body`, `UK_Ares_Kits`, `UK_Ares_Running` (Armory), `UK_Ares_wreck`, `UK_Ares_wreck_track`. Mask: metal R, shade G, shine A. Normal maps: import as Normal map.

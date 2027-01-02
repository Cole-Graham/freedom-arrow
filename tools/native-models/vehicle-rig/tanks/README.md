# Way A: a tank with its own rig, as the base game's Abrams is made (order V1066)

One prefab: hull, two tracks and turret, one skeleton, own levels, own wreck. Nothing borrowed but the game's components, whose links go to our joints by name.
Folder: the work folder tanks-0101/rig, these scripts are its copy. Settings: settings/<tank>.json (there rig/tanks/<tank>.json). Done with it on the deck, near level and level 1 passed by Virgil (V1160, 2 January 2027): M1E3, Abrams X, K2, M48A5K, Type 10, Type 90, Type 16, Challenger 2, Leopard 2A6, Leopard 2A7, Leclerc.

## Before you start
1. Inputs: the files the game uses today, from his PC `~/ba-native/in/usru*` (`tar chf`, read only) into `tanks-0101/in`: `<armory>.fam`, `<battle>.fam`, `_l1`, `_l2`, `_tex*.fat`, `.matflat.json`.
2. Look at the pieces: `python pic.py <armory>.fam <groups> OUT.png 190` and `python pieces.py 45 <armory>.fam` (python = `work/puma-mells/cvpy`).
3. Write `rig/tanks/<tank>.json`. Copy `m1e3.json` (track of single links) or `abramsx.json` (track is a belt with its own sheet).
   - `hull`: groups of the .fam that are hull; all others are turret. A one-part .fam needs a height rule: see "one group" below.
   - `rules`: piece by the middle of its box, first rule that fits wins. Joints: L_Track, R_Track, recoil_0_0 (tube), weapon_0_1_2 (mantlet, coax), turret_0_0 (roof station), turret_0_0__weapon_0 (what rises on it), scope, antenna_0, antenna_1. Everything else is body or turret_0. Wheels are found by shape.
   - `joints`, `points`: metres, x right, y up, z forward. Ring centre, pivot of the gun, muzzle (2 to 3 cm before the end of the barrel), exhaust, dust.
   - `links` {tris, x}: one piece per track link that stands on the path. `levels` {l1, l2: [triangles, smallest piece in metres]}: only when today's levels 1 and 2 are torn. `wheels_l2` (number of sides): at level 2 (250 to 900 units from the camera) the road wheels become plain round discs, for a tank whose wheels are splinters there (M1E3). `scale`: the model is not at 1 (M48A5K 0.85); everything in the settings is then in the scaled metres. `hull` may be a list of groups or, when the groups are not hull and turret, a dict: height `y`, boxes `hull_boxes` / `turret_boxes`, groups `hull_g` / `turret_g`, sheets `hull_tex` / `turret_tex`. `wheeled`: a vehicle on tires, no belt, no sprockets. `links.max_step`: how far two links may be apart. `wheel_dmin`, `wheel_dxmin`, `wheel_g`: which pieces are wheels. (All of this by HAL, 2 January 2027.) `track_sheet_only`: the track has a sheet no other part uses. `trackSpeed` = -0.4895 x repeats of the sheet per metre when v falls toward the front on the ground, plus when it rises.

## On the deck, one command
`bash deck.sh <tank>` runs png, parts, label, levels, belt, build_battle, build_armory, wreck, look. From one step on: `bash deck.sh <tank> build_battle`. Expected last line: `DECK DONE <tank>`; `STOP at ...` names the log.
Look at the pictures before you go on:
- `<tank>/parts.png`: every wheel one colour, the two tracks whole, nothing of the turret on the hull and the other way round. `parts.log` PART lines: the same wheels left and right.
- `<tank>/look.png`: levels 1, 2 and the last one without holes, the last one in the colour of the tank.
- `label.log`: no line NOT THERE for a wheel, turret or gun. "lies on several parts" over 0.8 m is worth a look.

## Unity (only BA Codex, only with an open order)
`python3 mkrun.py runN <tank> [<tank> ..]`, then `bash pc.sh runN 1`. Expected: `built rc=0`, three lines `PUT BACK`. In the log: no `FAVEHICLE ... which we do not have`.
Pictures from the BUILT files: `sheet.py pull-runN <tank>` (rigging-prep/.venv), Blender `v445/fview17.py -- <tank>/built/job.json`, `mont.py <tank>`: S1.jpg, S2.jpg.
CHECK lines: box today = box own within 2 cm; barrel end 2 to 3 cm behind the muzzle point; triangles of the Armory equal (doubles left out); last level 1 draw.

## The last step for every tank: whole plates, nothing loose, triangles (HAL #958 to #966; Virgil V1132, V1160)
`deck.sh` ends with `check_plates.py`. It compares level by level with the Armory model and stops when the near level or level 1 fails:
- plates: every outside skirt and hull or turret plate has 97 % of its area within 2 cm, and no corner is more than 3 cm off;
- triangles: not more than the battle model of today, or than `ceilings` in the settings;
- contact: a mast, antenna, sight or gun that hangs more than 3 cm farther from its neighbour than in the Armory is listed. This does not stop, small clips behind skirts are normal. Read the list, and mend what stands against the sky.
- video memory: the sheets of all battle levels with the own track sheet, at most 9.13 MiB, or `mem_max` in the settings (Type 16 13.37 by its role, Challenger 2 17.0 as today). This stops.
Level 2 is shown only. All tanks at once: `bash checkall.sh`, about two minutes, one after the other.
A number is not a look: still see BOTH sides of the tank. The Leclerc went through Unity with two torn plates a side, because one side had been looked at.
Near level in battle = the Armory look: lens, antennas, muzzle end, side by side before a run.
Settings that mend a fault: `protect_plates`, `protect_levels`, `keep_boxes`, `bone_min_r`, `wheels_l1`, `tube_outline`, `wreck_drop_boxes`, `bone_shift` (levels.py, wheels.py, wreck.py, build.py).

## Video memory of the battle sheets
A battle level made from the Armory model must not wear the Armory sheets: M1E3 101 MiB, Leopard 2A7 109, Leclerc 107 (found on 2 January 2027, before the run; the limit for a tank is 9.1).
- Same layout as the old battle sheets (`uvsame.py TANK`, colour 0.87 or more): `"battle_sheets": "m_x_lo_static"`.
- Another layout (M1E3, 0.04 to 0.12): `"battle_sheets": "m_x_own"` and `battle_sheets_made`, then `battle_sheets.py TANK`.
- `mem.py RUN` prints every tank. A track sheet of its own adds 1 MiB.

## One run for everything
`python3 mkone.py runN` puts all tanks, wrecks and the Z-20KA glass into one folder (`glass=A` or `glass=B` adds the trucks). It stops when a tank has no good check. `python3 ready.py runN` says whether every file is there.

## Faults we hit
- Skirt plates are square and look like wheels: wheels must be over 10 cm wide and have their middle at 0.3-0.5 or 0.75-1.05 m.
- weapon_0 and shell_spawn_0 stand under two stations: in Blender PARENT__NAME, BuildVehicle.cs takes the part before __ away and finds the right one by its parents.
- The biggest face gave the last level the wrong colour: now the spot nearest to the average colour.
- Levels 1 and 2 of the Abrams X had been torn since they were made (also in the public game): `levels` makes them anew from level 0, welded first.
- A barrel full of holes does not reduce: `tube`.
- A belt with faces as long as the whole run cannot follow the wheels: cut at every wheel (build.py cut).

## Not proven by any of this
No own-rig vehicle has been in a match yet. Movement of tracks and wheels, the flying turret, smoke, dust, selecting, and the Armory pair (OwnRig.cs) are from the code and the files only.

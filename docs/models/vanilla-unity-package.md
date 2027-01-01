# Making a vehicle the vanilla way: a Unity package

**A vehicle model is made in Unity the way Steel Balalaika makes theirs: a hull prefab and a turret prefab, each complete with its own skinned meshes, bones, detail levels and game components. Nothing is moved, attached or swapped by our code when the game runs.** (Lateralus, 30 December 2026: "When I say native I mean exactly the way its done by Steel Balalaika in vanilla BA. Osama needs to learn how to make model files in proper Unity packages, no more scripts or other hacks.")

**One difference is allowed: a separate, more detailed model for the Armory.** (Lateralus, 30 December 2026: "The only difference I'm ok with is the fact that we have different models for Armory and Battle, because it allows us to have nicer looking textures and overall better looking models in the armory.")

**Every Freedom Arrow unit gets its own rig and its own Unity files, old units too.** (Lateralus, 30 December 2026: "everything else just causes technical debt and performance issues, I want Osama to start giving all our units their own rigging and proper unity files and stop "borrowing" from other units in the game.")

This is the target for all units. `adding-a-unit.md` describes the older `.fam` path, which does not meet it. The first vehicle is the UK Ares. Its Blender part (steps 1 to 3, wreck, door animation) is done and checked in Blender on 30 December 2026. Unity and the game have not seen it yet, so steps 4 to 10 are not proven.

---

## How vanilla does it

Measured on 30 December 2026 in the exported prefabs of the DLC3 (Baltic) vehicles: 39 hulls and aircraft, 51 turrets and pylons.

- **Two prefabs.** The hull and the turret are separate files. The unit row names the hull, the turret row names the turret, and the game puts the turret on the hull.
- **Each prefab carries its own meshes.** All 39 hulls and all 51 turrets hold skinned meshes. The turret mesh is in the turret prefab, never in the hull.
- **Skinned to bones.** The mesh follows the bones through its skin weights. Small parts such as a roof gun can be a plain mesh placed under a bone.
- **Its own detail levels.** Every hull has a LOD Group, and so do 46 of the 51 turrets. A usual ground hull switches at 0.1, 0.04, 0.005 and 0.0015 of the screen height; the last level is one simple mesh. A usual turret switches at 0.1, 0.04 and 0.001.
- **One model for the Armory and the battle.** None of the 550 vanilla units has a second Armory model. The Armory uses the same prefab. This is the one point where we differ on purpose.
- **The links are set in the prefab.** Wheels, suspension, tracks, weapons and shell points are references in the game's components, not names looked up later.

### Example: the T-72A turret (`DLC3_T72A.prefab`)

```
DLC3_T72A                 LOD Group, AnimationHub and the other game components
  root / body / turret_0  bone; UnitPrefabTurretInfo, Box Collider
    turret_0_0            bone of the commander's gun; its own UnitPrefabTurretInfo
      weapon_0            Kord mesh (plain mesh), shell_spawn_0
    weapon_0              bone of the main gun: fire_z, shell_spawn_0, recoil_0
    weapon_1              bone of the coaxial gun: shell_spawn_0
  BaseArmor               skinned mesh, 3 levels
  AV_hull                 skinned mesh, 3 levels
  K1                      skinned mesh, 3 levels (armour option)
```

## What our native sets do instead

Set 0.2.200 has 384 battle models of vehicles and aircraft. All 384 use the old layout:

- A copy of a vanilla prefab with its meshes removed. Our meshes come from `.fam` files and sit under `FAM_holder` or are put onto bones by name.
- Plain meshes, no skin weights (some armour kits excepted). Wheels and suspension do not move our mesh.
- A second model for the Armory (`<address>_armory`). Having it is allowed. How it gets there is not vanilla: FANative puts its parts into the battle model when the menu shows the unit.
- FANative attaches gun parts at spawn when the turret is a separate prefab.

**Why nine turrets do not follow their gun:** Ajax v2, Ajax Recce, Ares, Ares Recce, Scimitar, Stormer v2, Boxer MIV, GTK Boxer v2 and Skyranger v2 have the turret mesh in the hull prefab. Example: the turret prefab of the Ares contains no mesh at all. From the files and the log, not seen in a match.

## What each unit borrows today

`borrow-list.csv` has one line per model of set 0.2.200 (384 lines): the base-game unit it is built on, the base-game wreck in its file, and the base-game turrets and weapons its data names. Units that ship come first, dev-only units after them. Write the date in `done` when a unit has its own package.

- 384 models are built on 118 base-game units. The Bradley (`US_M2A3`) alone carries 16.
- 183 of the 276 ground units name at least one base-game turret in their data. Eleven UK and Boxer units get stripped copies of those turrets in the native set.
- 182 models carry the wreck of a base-game vehicle.
- 269 of the 384 can ship in a release, 115 are dev-only.
- Not in the list: infantry, and the 17 models that still load through FAModels (`tools/native-models/famodels-frozen.json`).

## What "own" means

- **Own:** skeleton, bone positions, skin weights, meshes, materials, detail levels, turret prefab, wreck, wheel, suspension and track links.
- **Shared weapon models are fine when it is the same real weapon,** for example the AIM-120 on the Typhoon (Lateralus, 30 December 2026: "Yeah sure, of course"). Vanilla planes share them too. A different weapon gets its own model: a J-20 does not carry the model of the Russian R-77.
- **Same as vanilla on purpose:** bone names, the order of parents, and the rest rotation of turret, gun and steering bones. The game's code expects these. They are the format, not a borrowed rig.

## Movement in the Armory

Our units must move in the Armory as vanilla units do: turrets turn, weapons deploy, doors open (Lateralus, 30 December 2026). The game does this itself when the prefab has the parts for it. No code of ours is needed.

- **Idle turret and gun:** `AnimationHub` has a list `_demoState`, separate from the battle list `_gameState`. `AxisRandom` in it turns a bone a little to each side; `PositionRandom` moves one. `HideMesh` hides a part. 45 of the 90 DLC3 prefabs use the list.
- **Doors, deploy, radar, reload:** an Animator with clips, and `AnimatorConnect` in `AnimationHub`, which names the trigger for each event (load, unload, radar on, aim, move, reload). In the Armory the game plays these triggers by itself (`TriggerRandomAnimationInHangar`). Three fields control it: `_hangarExcludedTriggers`, `_hangarOrderedTriggers` and `_hangarAnimationSpeed`.
- **Examples to open:** `DLC3_BPM97` (doors), `DLC3_S400` (launcher and radar), `DLC3_2S43_Malva` (deploy, with its own `Hangar` clip).

So the Armory prefab needs the same skeleton, Animator, clips and `AnimationHub` as the battle prefab. Make them once and use them in both.

## Our own shader

**Goal: a Freedom Arrow vehicle shader, built in our Unity project and shipped with the models, so that FANative no longer changes shaders.** Not made yet.

- **What vanilla uses:** of 73 materials on the DLC3 vehicles and aircraft, 32 use `UnitV4_Camo`, 23 `UnitV3`, 15 `HDRP/Lit`, 3 an infantry shader. The first two are Shader Graphs made by Steel Balalaika.
- **What we know:** all their inputs, from the exported project: colour, normal and mask sheets, metal, smoothness, shadow strength from the vertex colours, camouflage sheet with tiling, emission, fine detail, and dirt (`_DirtProgress`). The export has no graph inside, only compiled code. We have to build the graph ourselves and match it by eye beside a vanilla tank.
- **Why FANative changes the shader today:** our project builds HDRP/Lit without an HDRP settings asset, so only one variant comes out. The exported project holds the game's settings (`HDRenderPipelineAsset`, plus medium and low). With the same settings our own shader should get every variant it needs.
- **Keep the game's input names,** above all `_DirtProgress`, so that the game's dirt can work on our vehicles.
- **First use:** the Ares test (Lateralus, 30 December 2026: OK). If it does not match well enough, the Ares keeps the present shader for now.
- **Test:** one vehicle beside a vanilla one, in the Armory and in a match: day, night, fog, low and high settings, frame time.

## How to make one

Unity 6000.3.24f1, HDRP 17.3, Addressables 2.9.1: the project `~/ba-native/fa-native`. Keep a vanilla vehicle of the same kind open beside yours and compare the Inspector, component by component.

1. **Blender.** Make your own skeleton for this vehicle. Follow the vanilla bone names, parents and rest rotations, and place every bone where your model needs it: put `turret_0` in the centre of the turret ring and `weapon_0` on the gun's pivot. The game overwrites the rotation of turret and gun bones, so a changed rest rotation is lost.
2. **Skin the hull** to the body, wheel and suspension bones. **Skin the turret** to `turret_0`, `weapon_0` and `recoil_0`. Make three detail levels, and one very simple mesh for the last hull level.
3. **Export two FBX files:** hull and turret. No `.fam`.
4. **Import into Unity.** Make HDRP/Lit materials with the colour, normal and mask textures.
5. **Hull prefab.** Skinned meshes, LOD Group, and the components of the vanilla hull. Set every link by hand to your own bones: `UnitPrefabRoot` (root, body, renderers), `AnimationManager` (wheels, suspension, tracks), `AnimationHub`. `DefaultPosition` of each suspension bone must be the position of your bone, or the game pulls it back to the old place.
6. **Turret prefab.** Skinned meshes, LOD Group, Box Collider, and `UnitPrefabTurretInfo` with the gun bone and shell point of each weapon.
7. **Wreck.** Make a destroyed version of this vehicle as its own prefab and link it in `AnimationHub`. Not the wreck of another vehicle.
8. **Armory model.** Make it the same way: its own hull prefab and its own turret prefab, with the same bone names and positions as the battle pair, better meshes and larger textures. One detail level is enough. The limit is the Arsenal texture limit in `performance-budget.md`.
9. **Addresses.** Give every prefab an Addressables address; the Armory prefab has the battle address plus `_armory`. Put the hull address in the unit row and the turret address in the turret row.
10. **Hand over a `.unitypackage`** with the FBX files, textures, materials and prefabs, so that someone else can open and change it.

### Worked example: the Ares

Scripts: `tools/native-models/vehicle-rig` (`run.sh` runs them in order; paths point to the deck's work folder). What to link in Unity: `UK_Ares-links.md` there.

- **Look for loose pieces before you cut.** The wheel arms, return rollers and rear door were joined in the seller's file only by name. Splitting by loose parts gave them all.
- **Bones as in the AMPV:** `root/body`, one arm bone `L001`.. per road wheel under `root` with its wheel `LR001`.. below it, drive wheel, idler and rollers under `body`. Every bone has rotation 0 in Unity. `check_fbx.py` reads that back from the FBX.
- **FBX from Blender:** keep the mesh data in FBX axes under an armature turned 90 degrees, export with `FBX_SCALE_ALL`, bones Y and X, no leaf bones. Then no node has a rotation or a scale.
- **Tracks are a belt,** 82 segments with a small repeating sheet baked from the real links. The lower run follows the arm bones. In the old model both tracks together took 17,180 of 40,091 triangles near and 8,871 of 15,063 far; the belts take 1,312 and 144. The Armory keeps the modelled links.
- **Triangles with base armour, old to new:** 43,204 to 27,336 near, 22,361 to 12,038 middle, 15,411 to 6,684 far. Not measured in the game yet.
- **Not solved:** the bar armour still has 5,808 triangles at the far level; the vanilla AMPV's armour has 1,244.

### Second worked example: the Ajax v2, with a turret, through Unity

Built on 31 December 2026 (Osama: "Can we test his unity native method on the Ajax (it has a turret)"). Hull, two turret files, wreck and Armory pair came out of Unity and were drawn from the built files. **Not seen in the game yet.** Scripts and settings: `tools/native-models/vehicle-rig/uk-ajax-v2`; the Unity part is `tools/native-models/Editor/BuildVehicle.cs`.

- **The game's components are taken over, the links are set by name.** `BuildVehicle` opens a base-game vehicle of the same kind (the Bradley), keeps its components with their numbers, sets every link to our bone of the same name and throws the rest away. A link that finds nothing stops the build. The log lists all links (`FAVEHICLE ... link`).
- **It checks that nothing is borrowed.** After saving it reads what the prefab needs from the project; a file of another vehicle stops the build.
- **Rig type of the FBX: Generic.** With None, Unity drops the skin weights and there are no skinned meshes at all.
- **Only the bones a mesh uses.** Blender's exporter links every mesh to every bone (45 for an armour kit that needs one). `only_used_bones()` in `common.py` stops that.
- **Turret file:** `root/body/turret_0/weapon_0_1_2`, the body bone at the same place as in the hull file. `UnitPrefabTurretInfo` sits on `turret_0`. Meshes at the top of the prefab, root bone `body`, as in `US_M2A3_ERA`.
- **Lower levels of an armour choice are children of that choice,** so that they go off with it.
- **Decal layer 513 on every renderer,** as the game's vehicles have it: roads and craters are not painted onto the vehicle.
- **No passenger seats in the prefab:** each hidden seat costs time in a match, and `native_pack.py` takes them out of our models anyway.
- **One Unity run takes about 30 seconds** (three hulls, four turret files), the package export another 30.

### It is right when

- The turret prefab, opened alone, shows the whole turret. The hull prefab, opened alone, shows no turret.
- In the Armory it moves as a vanilla unit of its kind does.
- Turning `turret_0` by hand in the editor turns the turret and its guns, and nothing else.
- Nothing in the package comes from another vehicle: no stand-in body, turret, track or wreck.
- There is no object named `FAM_*`, `FAO_*` or `FA_LOD*`.
- The armour options are child objects with the names the armour rows use.
- All of this is true for the Armory pair as well.
- The battle pair meets the battle budget and the Armory pair meets the Arsenal limit (`performance-budget.md`).

## Still done by FANative

A package does not remove these today:

- **Effects.** The exported project has only placeholders for the game's effects, so FANative fills in muzzle, smoke and death effects by name. All our models together use 26 different ones; they could be made as our own VFX Graph effects later.
- **Shaders.** The game ships several copies of HDRP/Lit; FANative gives our materials the copy that has the right programs. Ends with our own shader (above).

- **Picking the Armory model (written 1 January 2027, not seen in the game yet).** `mod/native-loader/OwnRig.cs`: in the menu each part of the battle model takes the mesh, the sheets and the joint order of the part with the same name in `<address>_armory`. Nothing is made, moved or taken away, no game method is hooked, and the game animates the model as before. So both prefabs need the same part names and the same joints; the main part of a turret file is named like the file (`BuildVehicle.cs` does that). When a part has no partner or a joint is missing, the battle model stays and the log says why ("FANATIVE Armory own rig"). Models of the old layout go the old way.

## Document change log

- 2026-12-30 18:15 PST (America/Los_Angeles) — New page: Lateralus's definition of native, the vanilla layout measured on DLC3, how ours differs, and the steps for a Unity package.
- 2026-12-30 18:1x PST (America/Los_Angeles) — All units get their own rig and Unity files, old ones too (Lateralus); added `borrow-list.csv` and what "own" means.
- 2026-12-30 18:2x PST (America/Los_Angeles) — Movement in the Armory (`_demoState`, `AnimatorConnect`) and the plan for our own shader (Lateralus).
- 2026-12-30 18:12 PST (America/Los_Angeles) — Shared weapon models allowed for the same real weapon; our own shader is part of the Ares test (Lateralus).
- 2026-12-30 18:4x PST (America/Los_Angeles) — First worked example, UK Ares: skeleton, skinning, track belts, wreck and door animation in Blender; scripts in `tools/native-models/vehicle-rig`.
- 2026-12-31 08:1x PST (America/Los_Angeles) — Second worked example, Ajax v2: turret files, Unity build script, what Unity needed; not seen in the game yet.
- 2027-01-01 02:0x PST (America/Los_Angeles) — The Armory model of a vehicle with its own rig: how FANative picks it (Virgil V856); not seen in the game yet.

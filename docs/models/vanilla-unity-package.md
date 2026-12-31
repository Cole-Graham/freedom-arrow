# Making a vehicle the vanilla way: a Unity package

**A vehicle model is made in Unity the way Steel Balalaika makes theirs: a hull prefab and a turret prefab, each complete with its own skinned meshes, bones, detail levels and game components. Nothing is moved, attached or swapped by our code when the game runs.** (Lateralus, 30 December 2026: "When I say native I mean exactly the way its done by Steel Balalaika in vanilla BA. Osama needs to learn how to make model files in proper Unity packages, no more scripts or other hacks.")

**One difference is allowed: a separate, more detailed model for the Armory.** (Lateralus, 30 December 2026: "The only difference I'm ok with is the fact that we have different models for Armory and Battle, because it allows us to have nicer looking textures and overall better looking models in the armory.")

**Every Freedom Arrow unit gets its own rig and its own Unity files, old units too.** (Lateralus, 30 December 2026: "everything else just causes technical debt and performance issues, I want Osama to start giving all our units their own rigging and proper unity files and stop "borrowing" from other units in the game.")

This is the target for all units. `adding-a-unit.md` describes the older `.fam` path, which does not meet it. No Freedom Arrow vehicle has been made this way yet, so the steps under "How to make one" are not yet proven in the game.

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
- **Same as vanilla on purpose:** bone names, the order of parents, and the rest rotation of turret, gun and steering bones. The game's code expects these. They are the format, not a borrowed rig.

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

### It is right when

- The turret prefab, opened alone, shows the whole turret. The hull prefab, opened alone, shows no turret.
- Turning `turret_0` by hand in the editor turns the turret and its guns, and nothing else.
- Nothing in the package comes from another vehicle: no stand-in body, turret, track or wreck.
- There is no object named `FAM_*`, `FAO_*` or `FA_LOD*`.
- The armour options are child objects with the names the armour rows use.
- All of this is true for the Armory pair as well.
- The battle pair meets the battle budget and the Armory pair meets the Arsenal limit (`performance-budget.md`).

## Still done by FANative

A package does not remove these today:

- **Effects.** The exported project has only placeholders for the game's effects, so FANative fills in muzzle, smoke and death effects by name.
- **Shaders.** The game ships several copies of HDRP/Lit; FANative gives our materials the copy that has the right programs.

- **Picking the Armory model.** The game knows one model per unit, so some code has to choose the Armory one. With complete prefabs it only has to choose; it must not move or attach parts. Not written yet: today's swap works on the `FAM_holder` layout only, and it does not cover turret prefabs.

## Document change log

- 2026-12-30 18:15 PST (America/Los_Angeles) — New page: Lateralus's definition of native, the vanilla layout measured on DLC3, how ours differs, and the steps for a Unity package.
- 2026-12-30 18:1x PST (America/Los_Angeles) — All units get their own rig and Unity files, old ones too (Lateralus); added `borrow-list.csv` and what "own" means.

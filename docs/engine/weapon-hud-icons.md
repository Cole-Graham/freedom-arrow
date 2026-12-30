# Weapon and loadout icons (HUDIcon / OptionPicture)

## The standard for every weapon icon (Lateralus, 28 December 2026)

**Short answer: cut the outline out of a real reference photo, straight from the side, and leave the inside almost empty, like the game's own `INF_M4_MOD2` (M4A1 Mod. II).** Lateralus: "Lets go with A and this should be the standard for designing weapon icons from now on."

- **Examples:** `FA_PLA_WP_QBZ191`, `_SPEAR_SHORTY`, `_QBU10`, `_QJB201`. All drawings are in `photo_icons.py`.
- **Source:** always a photo of the real weapon. Use the photos that Osama gave first. Never use our 3D models: icons drawn from them "lose the realistic appearance".
- **Outline:** the photo's own, soft, with every small bump. Do not draw it from straight blocks and do not snap it to pixels. Line width 0.95 px.
- **View:** straight from the side. Level a photo taken at an angle, and redraw from the side each part that it shows in perspective (bipod legs, pouches, scope ends).
- **Proportions:** each part has the size it has on the photo. Do not draw the gun smaller to fit a long suppressor; shorten the suppressor.
- **Inside:** small cut-outs only: magazine windows, handguard slots, ejection port, sight dots. No lines between parts, no texture on grips, no line close beside an edge.
- **Scope on a side mount** (Lateralus, QLZ-87): draw the scope and its bracket as parts in front of the gun, with their own complete outline over the body (`front` in `photo_cut.py`).
- **Sights** (Lateralus): modern infantry has sights on its rifles and machine guns. Look up the sight that the army uses with the weapon and draw it at its real size. Show the lens body, the mount feet and the gap under the scope, not one block. Sights to use again: `specter`, `compm5`, `compm2`, `magnifier`, `night_clip`, `acog338` in `euro_icons.py`.
- **Level photos only:** a photo that is turned away from the camera gives a crooked icon (TRG-42). Find another photo.
- **Launch tubes** (Lateralus, PF-98): a tube without details looks empty. Draw its bands, end caps and sight bracket.
- **Vent holes:** the real size is more important than the number. Draw thick ovals. Holes on a face that turns away can be thinner.
- **Rail teeth:** even spacing.
- **Two sizes, one drawing:** 234 x 90 and the same drawing at 117 x 45 (`_SMALL`). Details may blur when the game shrinks them.
- **Tool:** `tools/icons-src/weapon_grid/` (`photo_cut.py` the look, `photo_icons.py` the weapons, `cuts/` the cut-outs, `build.py` writes the four files and prints the `InfantryIcons.txt` line).
- **Approval:** show Lateralus each batch beside its photos and at game size before it goes in.

---
**Details (measured in the game's files, 28 Dec 2026)**
- 854 of the game's 895 weapon pictures are 232-235 x 88-90 px. Only 39 are 936 px, and `INF_SMAW`, our earlier model, is one of them. None has mip levels.
- The weapon list draws them about 112 px wide at 1440p, the loadout button 208 px. A 936 px picture without mip levels loses most of its line pixels there, so its lines look dotted.
- `ChinaUi` loads the `_SMALL` picture as mip level 1 (level bias -0.2). At 1440p the weapon list then shows the small drawing and the loadout button the large one. If a small drawing cannot be loaded, the log has `FA_SMALL_ICONS off` and the game shrinks the large one.
- The build check (`weapon_icons_1210.py`) wants this format for every picture that is not on its `OLD` list. Take a name off that list when it is redrawn. Never add one.
- The effect was calculated with the game's sampling, and it has not been seen in a game.

## Boxes in the game (read from the UI prefabs, 28 Dec 2026)

- Weapon list: 84 x 32 units in a row of 72. It keeps the picture's proportions. The 12-unit count line above it is empty for a single weapon.
- Loadout button: 156 x 60. It stretches the picture to the box.
- Battle panel: 104 x 40 at the top edge of the panel. It stretches the picture to the box.
- Unit card: 104 x 54. It keeps the proportions, so a cropped picture is drawn larger than the game's own 416 x 216 ones. The price is in the upper right corner (x 232-400, y 16-80 on that canvas).

## Tripod weapons may be higher (Lateralus, 28 December 2026)

**Short answer: 234 x 108 (small drawing 117 x 54), launcher 192 px wide or less, legs drawn low.** PF-98 (tripod), FHJ-02, HJ-8E and HJ-8H use it.

- The low legs leave the height to the launcher. The game's own tripod icons do the same.
- Size to compare: the launcher is about as wide as the game's `INF_METIS`. A first version at 234 x 126 was "a little TOO big".
- `TallIcons.cs` gives the picture its room: in the weapon list the box grows upward to 1.2 times and the name stays in place. The battle panel has no room above the icon, so the picture is drawn narrower there.
- Add a new tripod icon to `TALL` in `weapon_icons_1210.py`. Drawings: `photo_icons.py` (`h=108`), to the same standard as the other icons since 28 December 2026. The FHJ-02 keeps its front quarter view, because the side view does not show its seven muzzles.
- Not seen in a game.

## Unit icons of weapon teams (Lateralus, 28 December 2026)

**Short answer: 416 x 216 canvas, never cropped. Solid white with the main part lines. Nothing under the price.** `FA_PLA_INF_WPN_HJ8E`, `_HJ8H`, `_FHJ02` and `_QLU11` are the examples. For a long gun, `unit_icons.py` makes the picture from the weapon icon (`GUNS`).

- Size: launcher about 290 px wide, feet at y 214. Keep x 328-400, y 0-70 empty: the price stands there.
- Keep the detail. An empty outline version was rejected; the complaint was the size only.
- Each picture has a half-size `_SMALL` one (208 x 108), which `ChinaUi` loads as mip level 1.
- Tool: `tools/icons-src/weapon_grid/unit_icons.py`. The build check tests canvas, price area and the small picture.
- Why: the unit card fits the whole picture into 104 x 54 units. The first HJ-8 pictures were cropped to 324 x 174, so they came out 1.24 times too large. Not seen in a game.

## Facing

**Infantry icons should face right in both states on both lists.** The earlier rule confused two different buttons. The weapon list mirrors both states. The loadout button rotates both states only for pictures that the game labels `WeaponIcon`.

Keep FA infantry source fills solid pale and facing right. Keep their outlines facing left. `ChinaUi` prepares the sprites once when it populates the cache. The PNGs remain unchanged.

---
**Details (read from files and the runtime source, 8 Dec 2026; MTL-30 icon work, Lateralus UI thread)**
- Vanilla `unitweaponicons` textures: 2.6:1, weapon ~96% of the width (sizes: see the standard above).
  - Plain: solid (231,248,229) with thin see-through part lines.
  - Outline (INF_SMAW): ~4 px (231,248,229) stroke at 936 width; a dark (24,20,16) band just inside at alpha ~136 fading over ~8 px; interior
    pale at alpha 25; dark drop shadow under the shape.
- **Weapon list.** On Steam build 27085931, the Unit Info Card Weapon List Button prefab rotates Fill Icon and Outline Icon 180° around Y. HUD Weapon Item also rotates the icon. The cache reverses the reviewed fill so both sprites enter the list facing left.
- **Loadout.** Unit Option List Button has no fixed mirror. `UnitOptionButton.Init` (0x5DDB10 in that build) checks the picture's addressable labels. Custom cache entries have no native label. For option 1486 use `FA_PLA_LOADOUT_MTL30`. Its fill stays as drawn and the cache reverses its outline. Weapon 365 still uses `FA_PLA_WP_MTL30`. Both addresses share the same two source files.
- **Review.** See `mod/source/runtime-qa/InfantryIcons.txt` for each custom weapon address and the first 16 hexadecimal characters of the SHA-256 of each alpha channel (fill, outline). Review both states before updating either value. The batch check in `tools/pla-specs/lateralus/weapon_icons_1210.py` also checks assignments, proportions and relative facing. Stock sprites use the game's normal rendering.
- **Evidence.** The 14 December screenshot shows a reversed selected QBZ-192 beside correct outlines. The prefab and initialization code explain the difference. The corrected result is a prediction from offline checks pending an in-game test.
- ON/OFF (10 Dec 2026): the battle unit card shows the FILL while a weapon is on. FA fills before 0.9.13-dev.3 were grey copies of the outline,
  so weapons that were on looked off (Lateralus, Godswords QBZ-191 screenshot). Vanilla: solid pale.
- Registration: `ChinaUi.cs` seeds every embedded resource `FreedomArrow.icons.FA_PLA_*.png` into `IconsLoader._sprites` (plain, `outline\`,
  `small\`), and maps `X_OUTLINE` to `outline\X`. `FA_US_WP_MTL30` (25 Nov) never loaded for this reason.
- Generator for the MTL-30: `tools/icons-src/make_mtl30_fn.py` (photo trace, 8x supersample, smoothing, plain + mirrored outline).
- The 10 Dec conversion of the other 29 FA weapon icons: `tools/icons-src/fix_weapon_icons_1210.py` (solid fill from the old fill's alpha,
  fill mirrored to muzzle right, both padded to 936x360). FA_US_WP_SPEAR_SHORTY renamed FA_PLA_WP_SPEAR_SHORTY: the old name never loaded.

## Eurocorp weapon icons (redrawn 28 Dec 2026, Osama)

**Short answer: all 34 `FA_PLA_WP_EU_*` icons follow the standard above.** Osama: "I want the guns of all of our new guns to look like that. Notice the details are more bold and noticeable."

- Drawings: `tools/icons-src/weapon_grid/euro_icons.py`, cut-outs `cuts/EU_*.png`, places on the grid `euro_fit.json`. Photo sources: `docs/credits/euro-weapon-icons.md`.
- 16 rifles, sniper rifles, machine guns and the shotgun, 3 launchers on a rifle, 15 launchers and other weapons.
- **Launcher on a rifle** (`Under`): as the game's `INF_M4_MOD2_M320`. The rifle stands behind at 60 % in both pictures, the launcher is solid.
- **234 x 108 pictures** (`TALL`): GMW, MG3 on its mount, Akeron MP, Mistral 3, LGI.
- **T-148/B:** the old picture had the hose on the muzzle. The igniter and the slotted shroud are now in front and the hose is at the rear, as on the photo.
- Redrawn from the side, because no level photo was found: Enforcer (whole), Akeron tripod, Mistral mast (shorter than the real one) and front control arm only, Starstreak grip (a hand covers it), LGI base plate.
- Not seen in a game.

## Aircraft and vehicle weapon pictures (not infantry)

**Drawing (Lateralus, 28 December 2026): the same standard, in `tools/icons-src/weapon_grid/gear_icons.py`.** It draws all pictures of `LIST_LEFT` and `LOADOUT_RIGHT`. The older generators named below (`make_aim424.py`, `make_aargmer.py`, `make_cn_launchers.py`, `make_qn202.py`, `make_abrams_variants.py`, and `make_hj8.py` for the vehicles) are history: do not copy their files.
- The photos show these weapons under a wing, on a stand or on a vehicle, so they cannot be cut out. Measure the parts on the photo, take the perspective out, and draw them at those sizes. Photos: `docs/credits/weapon-icon-photos.md`.
- `build.py` writes the facing: `LIST` both files left, `LOADOUT` both files right.
- **Missiles of planes: one missile, no rack** (Lateralus, Brimstone 3). The game does the same. Only its helicopter weapons hang on a launcher (`HELLFIRE_X4`, `KOKON_x4_PYLON`).
- A launcher box shows its front corner, as the game's `TOW_x2`, because its side is empty (QN-502).
- Not from a photo: PL-21 (none is public; layout of the older icon), length of the HJ-16 tube, mount of the HJ-8H on vehicles, outline of the AbramsX (side view of the unit card; lines from photos).
- `FA_PLA_WP_LSDW_DAZZLER` keeps its older picture: Lateralus rejected a redraw from a photo of the back of the device. It is the only name left on `OLD`.
- Not seen in a game.

**Short answer:** `ChinaUi` prepares only the infantry pairs in `InfantryIcons.txt`. For every other FA picture the files carry the facing. A weapon-list picture has both files nose-left, because the list mirrors both states. A loadout picture has both files nose-right, because the loadout button does not mirror a custom picture. One address cannot serve both lists.

---
**Details (Osama 20 Dec 2026, J-36 Arsenal screenshot: "PL-21 and PL-17 are poiting the wrong way in their icons and even loadout icons")**
- Before: `FA_PLA_PL17`, `FA_PLA_PL21` and `FA_PLA_HJ10` had the fill nose-right and the outline nose-left. The weapon list showed the fill (weapon on) nose-left. The loadout list showed the outline (option not selected) nose-left.
- Now: those three addresses are weapon-list pictures with both files nose-left. `FA_PLA_LOADOUT_PL17` is the loadout picture, both files nose-right; three options use it (J-36 Mixed CAP and Heavy CAP, J-10C Light CAP; `tools/pla-specs/osama_pl_icons_1220.py`).
- `weapon_icons_1210.py` pins both groups (`LIST_LEFT`, `LOADOUT_RIGHT`) by alpha hash and checks that a weapon-list picture is on no option and a loadout picture on no weapon.
- Not changed: `FA_PLA_WP_LSDW_DAZZLER` as the LSDW option picture has the old pair, so its outline faces left in the loadout list.
- Basis: the 20 Dec screenshot and the prefab reading above. The corrected files have not been seen in a game.

## AIM-424 Malice (26 Dec 2026)

- Addresses: `FA_PLA_AIM424` on the weapon (weapon list, both files nose-left) and `FA_PLA_LOADOUT_AIM424` on the F-35C's two bay options (both files nose-right). Both are pinned in `weapon_icons_1210.py`.
- Generator: `tools/icons-src/make_aim424.py`. The shape is drawn to the US Navy's numbers (13.5 ft long, 13.5 in body, 26.2 in span) and to its two photos, not traced: four test rounds on an F/A-18E (DVIDS 9879419) and one round in an F-35C bay beside an AMRAAM on the bay door (DVIDS 9879420).
- Read at: <https://theaviationist.com/2026/08/23/us-navy-reveals-aim-424-malice-lraam/>, <https://www.twz.com/air/aim-424-malice-very-long-range-air-to-air-missile-emerges-from-the-shadows>, <https://breakingdefense.com/2026/08/navy-reveals-new-long-range-air-to-air-missile-dubbed-malice/>. US Navy pictures are public domain.
- Not seen in a game.

## HJ-16, HJ-10 and CH-901 launchers (27 Dec 2026)

- Before: all of them showed the Spike's box launcher (`VEH_SPIKE_LR`), the HJ-10 FNF loadout the infantry Javelin. A first version of the HJ-16 picture showed the missile (814dff0b); Osama asked for the launcher.
- Addresses: `FA_PLA_HJ16` on the HJ-16 weapons (weapon list, both files left); `FA_PLA_LOADOUT_HJ16`, `FA_PLA_LOADOUT_HJ10` and `FA_PLA_LOADOUT_CH901` on 6 + 6 + 4 loadout buttons (both files right). All pinned in `weapon_icons_1210.py`.
- Generator: `tools/icons-src/make_cn_launchers.py`. HJ-16 = the tube and bracket on our VN-17 model, as on the real one (<https://www.globalsecurity.org/military/world/china/vn-17.htm>). HJ-10 = the launcher of our HJ-10 model without its sight mast. CH-901 = the drone and its launch tube after <https://www.popsci.com/china-sells-new-laser-gun/>, at a lower angle.
- Not seen in a game.

## HJ-8E and HJ-8H (27 Dec 2026)

- Before: the HJ-8E showed the Konkurs, the HJ-8H the Kornet (squad and weapon) and the vehicle Konkurs.
- Infantry: `FA_PLA_WP_HJ8E`, `FA_PLA_WP_HJ8H` (pair and facing in `InfantryIcons.txt`). Vehicles (Lynx IFV, ZSD-251): `FA_PLA_HJ8H` in the weapon list, `FA_PLA_LOADOUT_HJ8H` on the loadout button (pinned in `weapon_icons_1210.py`).
- Squad icons (`ThumbnailFileName`): `FA_PLA_INF_WPN_HJ8E`, `FA_PLA_INF_WPN_HJ8H`, in the format of the game's labels: white, muzzle right, `_OUTLINE` = 3 px line with an empty inside, soft shadow.
- Generator and photo sources: `tools/icons-src/make_hj8.py`. The HJ-8H has the light launcher (Red Arrow 8L), with which its maker shows that missile. Not seen in a game.

## QN-202, CH-901 and QN-502 (27 Dec 2026)

- `FA_PLA_WP_QN202` is redrawn: the old trace looked like a Javelin; the real launcher is a thin tube (Osama: "super skinny"). It is on the QN-202 of the Whistling Arrows only.
- The weapons that borrowed it: CH-901 of the Blood Wolves `FA_PLA_WP_CH901` (infantry pair), CH-901 of the Type 100 CSV `FA_PLA_CH901` and QN-502 of the QN-506 `FA_PLA_QN502` (vehicle weapon list, both files left).
- Generator and photo source: `tools/icons-src/make_qn202.py`. Not seen in a game. In battle the soldier still holds the game's Javelin model (`ModelFileName`).

## HJ-73 and HJ-73D (30 Dec 2026)

**Short answer: every HJ-73 now has its own picture, and the build stops on a picture name that does not exist.** Osama, with a screenshot of the ZBL-08: "we need a icon for the malyutka on the zbl-08, we want to cover all the weapon icons".

- Before: four buttons pointed at `MALYUTKA`. The game has no such picture, so the Arsenal drew a white box. The other HJ-73D buttons showed a Konkurs or a Javelin.
- Vehicles: `FA_PLA_HJ73`, `FA_PLA_HJ73D` in the weapon list, `FA_PLA_LOADOUT_HJ73`, `FA_PLA_LOADOUT_HJ73D` on the buttons. Infantry: `FA_PLA_WP_HJ73D` (234 x 108). Unit icon of the HJ-73D Team: `FA_PLA_INF_WPN_HJ73D`.
- Check (`weapon_icons_1210.py`): each `HUDIcon` and `OptionPicture` must be a name that the game's own rows use, or one of our files.
- Data: `tools/pla-specs/osama_hj73_icons_1230.py`. Drawings: `gear_icons.py`, `unit_icons.py`. Not seen in a game.

## How our pictures get into the game's picture cache (29 Dec 2026)

**Short answer:** all our icons are written once into the game's cache (`IconsLoader._sprites`), and again only after the game empties it.

- The game takes no single picture out of the cache. `IconsLoader.ClearCache` (called at the end of a battle by `SceneGameplayAssets.ReleaseGameplay`) and `Dispose` empty the whole cache (read from game code).
- So each picture load only checks one of our pictures and the picture asked for (`ChinaUi.SeedFor`, `CardIcons.Seed`). If one is gone, all are written again. The log then says `PLA_CHINA_UI ... pictures written to the game's picture cache (N)`.
- Up to 1.0.0-rc.2 all 729 pictures were written at four addresses each on every load. In an editor test with about 258 units the game asked for 1,050 pictures a second, and this took 33 s of one minute (measured, Lateralus's log of 29 Dec 2026). The new way compiles; it has not been measured in the game yet.

## Document change log
- 2026-12-10 15:5x PST (America/Los_Angeles) — First version (format, facing, FA_PLA_ registration).
- 2026-12-10 16:2x PST (America/Los_Angeles) — Corrected facing (fill as drawn, outline mirrored), solid white fill requirement, build check, Spear Shorty rename (Lateralus).
- 2026-12-14 17:54:38 PST (America/Los_Angeles) — Corrected the December 10 explanation of the two lists and documented the custom infantry sprite checks.
- 2026-12-20 21:4x PST (America/Los_Angeles) — Added the rule for non-infantry pictures and the PL-17 / PL-21 / HJ-10 fix (Osama).
- 2026-12-24 13:27:00 PST (America/Los_Angeles) — Added the Eurocorp infantry icons (Osama).
- 2026-12-26 21:52:00 PST (America/Los_Angeles) — Added the AIM-424 Malice pictures (Osama).
- 2026-12-27 21:45:00 PST (America/Los_Angeles) — Added the HJ-16 pictures (Osama).
- 2026-12-27 22:25:00 PST (America/Los_Angeles) — HJ-16 picture is now the launcher; added the HJ-10 and CH-901 loadout pictures (Osama).
- 2026-12-27 23:15:00 PST (America/Los_Angeles) — Added the HJ-8E and HJ-8H pictures (Osama).
- 2026-12-27 23:25:00 PST (America/Los_Angeles) — QN-202 redrawn; added the CH-901 and QN-502 weapon pictures (Osama).
- 2026-12-28 10:21:41 PST (America/Los_Angeles) — New standard on the 234 x 90 grid with a small drawing, MTL-30 as the benchmark, box sizes read from the prefabs, tall pictures for tripod weapons (Lateralus).
- 2026-12-28 10:43:57 PST (America/Los_Angeles) — Tripod standard 234 x 108; PF-98 (tripod), FHJ-02, HJ-8E and HJ-8H weapon icons redrawn (Lateralus).
- 2026-12-28 11:05:12 PST (America/Los_Angeles) — Unit icon standard; HJ-8E, HJ-8H and FHJ-02 Team unit icons (Lateralus).
- 2026-12-28 12:32:39 PST (America/Los_Angeles) — New standard: photo cut-outs with an almost empty inside, as INF_M4_MOD2 (replaces the MTL-30 benchmark); QBZ-191, SPEAR Shorty, QBU-10 and QJB-201 redrawn (Lateralus).
- 2026-12-28 13:13:56 PST (America/Los_Angeles) — 18 more infantry icons redrawn to the standard; rules for scopes on side mounts and launch tubes (Lateralus).
- 2026-12-28 13:19:30 PST (America/Los_Angeles) — QLZ-87, QLU-11, QTS-11 and PF-98 redrawn and approved (Lateralus).
- 2026-12-28 13:31:00 PST (America/Los_Angeles) — All 34 Eurocorp weapon icons redrawn to the standard (Osama).
- 2026-12-28 13:39:29 PST (America/Los_Angeles) — MTL-30, PF-98 (tripod), HJ-8E, HJ-8H and FHJ-02 redrawn to the standard; new QLU-11 unit icon; a faint line at the top edge of the unit icons removed (Lateralus).
- 2026-12-28 13:58:10 PST (America/Los_Angeles) — Sights on 7 Eurocorp rifles, launchers and rifle grenades; more scope detail on L129A1, L85A3 and L123A3; TRG-42 from a level photo; GLX160 at its real place (Lateralus).
- 2026-12-28 14:55:29 PST (America/Los_Angeles) — Missiles, vehicle launchers and the two Abrams buttons redrawn to the standard (`gear_icons.py`); sights on RM338 and both Evolys (Lateralus).
- 2026-12-28 15:00:38 PST (America/Los_Angeles) — Brimstone 3 gets its own picture; plane missiles are drawn without a rack (Lateralus).
- 2026-12-29 13:58 PST (America/Los_Angeles) — Our pictures are written to the game's cache once, not on every load (Lateralus).
- 2026-12-30 14:05:00 PST (America/Los_Angeles) — HJ-73 and HJ-73D pictures; check for picture names that do not exist (Osama).

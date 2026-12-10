Tow — towing mod for Broken Arrow (MelonLoader 0.7, IL2CPP)
Source of 0.4.6-test, for game 1.3.0. 09.12.2026

A tank pulls an own or allied vehicle that has a red mobility crit: the Tow button in the order panel
(or a key), then a left click on the vehicle to tow.

State
- Builds without errors against game 1.3.0.
- This exact version has not been run in game yet. Our players use 0.4.2: the same towing,
  before the 1.3.0 port and before the vehicle scan was made less frequent.

Build
  dotnet build Tow/Tow.csproj -c Release -p:GameDir="<game folder>" -p:SkipDeploy=true
- Needs the .NET SDK, MelonLoader 0.7 and a game started once with MelonLoader
  (so that MelonLoader/Il2CppAssemblies exists).
- Without SkipDeploy the built Tow.dll is copied into the game's Mods folder.
- icons/*.png and models/chain.obj are built into the dll.

Install
- Tow.dll into Mods.
- Tow/_tow.example.json as UserData/MLDatabaseMod/<any folder>/_tow.json. Without this file the mod is off.

What you will likely change
- Where the rules file is looked for: Mod.cs, Root and Files. FA has no UserData/MLDatabaseMod folder.
- Who may tow and how fast: _tow.json. TowerRoles are Units.Role (11 = tank); weights come from the database.
  No unit ids are hard-coded.
- Texts: Mod.cs. Labels over units are in the Texts table (English, Russian with PopupText = ru);
  button hints are the _lookText lines.
- Player settings (key, cable or chain, messages, towing by allies) are in UserData/Tow.cfg,
  created by the mod.

Files
- Mod.cs — rules, the button and key, hitching and towing.
- Trailer.cs — how the towed unit follows the tower.
- Chain.cs — the cable / chain model and its physics.
- View.cs — chain icons on unit labels, the rope line from far away.
- Hud.cs — the button in the order panel, the cursor.
- Repair.cs — no repair from a supply while being pulled.
- Team.cs — own, allied or enemy unit.
- Raw.cs — reads game data straight from memory.
- BaCompat/ — finds game services in 1.3.0.
- models/chain.blend and art/make_chain_blender.py — the cable and chain model (Blender).

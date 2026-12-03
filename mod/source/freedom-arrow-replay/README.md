# ArrowReplay 0.7.4-test

Records matches in scenario (custom) lobbies with the game's own recorder and saves them in the game's own replay
format. The records show up in Profile → Replays and play in the game's own replay player. The mod has no UI of its own.

- Game: Broken Arrow 1.3.0, Steam build 27085931 (the Dec 2 hotfix)
- Loader: MelonLoader 0.7.x (IL2CPP)

## Install
Put `ArrowReplay.dll` into `<game folder>/Mods`.

## What it does
- Records scenario lobbies only. Ranked, skirmish and matchmaking matches are never recorded.
- Saves to the game's replay folder under the name the game looks for: `fight_<id>.replay.zip` on the live servers,
  `<env>_fight_<id>.replay.zip` on other environments. Adds the `replay_model.json` that the 1.3.0 player needs.
- Records without a fight id and second copies of a fight go to `Replays/extra` (`AA_` names).
- In a replay:
  - clicking the timeline, or the previous / next buttons, moves through the record. Going back restarts from 0 and
    fast-forwards under the game's «Rewinding» window; click to stop it;
  - the speed buttons go up to x16 (setting `MaxSpeed`);
  - a scenario Pause node does not stop the replay.

## Settings
`UserData/MelonPreferences.cfg`, section `[ArrowReplay]`:

| Setting | Default | Meaning |
|---|---|---|
| `Record` | `true` | record scenario-lobby matches |
| `KeepLast` | `30` | how many of the newest records to keep (0 = all) |
| `OwnUnits` | `true` | include your own units' actions |
| `Seek` | `true` | moving through records on the timeline |
| `SeekStepSec` | `10` | seconds between timeline points (5–120) |
| `MaxSpeed` | `16` | top replay speed: 8, 16 or 32 |

## Build
- .NET SDK 6 or newer.
- A game folder where the game has started once with MelonLoader 0.7. That run creates `MelonLoader/Il2CppAssemblies`.

```
dotnet build ArrowReplay.csproj -c Release -p:GameDir="<game folder>" -p:SkipDeploy=true
```

Without `-p:SkipDeploy=true` the dll is copied into `<game folder>/Mods`.

## Files
- `Mod.cs`: recording, saving and record names.
- `Model.cs`: `replay_model.json` from the game's types.
- `Own.cs`: your own units' actions in the record.
- `Seek.cs`: moving through a replay.
- `Speeds.cs`: speeds above x4.
- `Pause.cs`: scenario pause in replays.
- `BaCompat/`: game 1.3.0 services (VContainer).

`Speeds.cs` also hides FlatIncomeMod's map-notes button during replays. It does nothing when that mod is not installed.

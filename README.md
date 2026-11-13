# Multiplayer

Play Survival Log with friends. One player hosts, and friends join that world over Steam, each with their own character.

**Multiplayer is early in development. Version 0.5.0 can't connect to anyone yet and does nothing in game.** It holds the groundwork: the messages the games will send each other, and how the host's save gets to a friend who joins.

## How it will work

- The host plays like normal, and the host's game runs the world: time, weather, zombies, loot, and the result of everything anyone does.
- A friend who joins gets a copy of the host's save, then sees what the host's game sends: where everyone is and what they are doing.
- When a friend does something, their game asks the host's game to do it for them, so everyone sees the same world.
- Everyone needs the same version of Multiplayer and of the game. A friend on a different version is told which one the host has.
- A trip takes everyone along.

## Requirements

- Survival Log 1.1.21271. Built for this version; a game update can break it until the mod is updated.
- The [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12), the BepInEx 6 (IL2CPP) build for the game.
- [Exiled's Toolkit](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit) 0.21.0 or newer. Multiplayer does not load without it.

## Install

1. Install the [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12) (if no other mods were installed before, start the game once so BepInEx finishes setup, then quit).
2. Install Exiled's Toolkit. Download `ExiledToolkit-x.y.z.zip` from [its latest release](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit/releases/latest) or from [Nexus Mods](https://www.nexusmods.com/survivallog/mods/61), and extract it into the game folder (the folder with `SurvivalLog.exe`).
3. Download `Multiplayer-x.y.z.zip` from the [latest release](https://github.com/AnExiledDev/SurvivalLog-Multiplayer/releases/latest).
4. Extract the zip into the game folder (the folder with `SurvivalLog.exe`). It holds a `BepInEx` folder, so the DLL lands in the right place. When asked, merge the folders. The result should be:
   `C:\Program Files (x86)\Steam\steamapps\common\Survival Log\BepInEx\plugins\Multiplayer.dll`

## Uninstall

Delete `Multiplayer.dll` from the `BepInEx\plugins` folder. This version adds nothing to your save.

## Build

This is a BepInEx 6 IL2CPP plugin. It compiles against BepInEx and the game's IL2CPP interop assemblies, so a game install with BepInEx set up and started once is required. Those assemblies are not part of this repo. The .NET 8 SDK is required.

```
dotnet build src/Multiplayer -c Release -p:GameDir="C:\path\to\Survival Log" -p:ToolkitDll="C:\path\to\ExiledToolkit.dll"
```

`GameDir` is the game folder. The default in the project file is a local path you will almost certainly need to override. The output DLL is at `src\Multiplayer\bin\Release\Multiplayer.dll`.

The unit tests cover the messages, joining, and how characters move between updates from the host, and need nothing from the game:

```
dotnet test tests/Multiplayer.Tests
```

## License

MIT. Copyright (c) 2026 AnExiledDev. See [LICENSE](LICENSE).

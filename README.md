# Multiplayer

Play Survival Log with friends. One player hosts, and friends join that world, each with their own character.

**Multiplayer is early in development.** Version 0.7.1 connects over the local network: two PCs on the same home network, or two copies of the game on one PC. Joining over Steam comes later. A lot doesn't work yet (see below), so keep a backup of the save you host.

## How to play

1. The host loads a run, opens the pause menu and presses **Host on local network**. A message shows the address and port friends join at.
2. The friend sets `Address` in Multiplayer's settings to that address, and `Port` to the same port. The defaults, `127.0.0.1` and `27960`, are right for a second copy on the host's PC.
3. The friend presses **Join by IP** on the title screen. Their game gets the host's save and opens it, and they play a new character that starts next to the host's.
4. To stop, the host presses **Stop hosting** in the pause menu, and a friend presses **Leave multiplayer**. A friend who left quits to the title to play their own saves again.

How it works:

- The host's game runs the world: time, weather, zombies, loot, and the result of everything anyone does.
- The friend's game shows where everyone is and what they're doing, and sends the friend's clicks to the host's game, which does them.
- The friend plays a copy of the host's save, kept apart from their own saves. It never shows in their save list or replaces their Continue, and it's deleted once they're back at the title.
- Everyone needs the same version of Multiplayer and of the game. A friend on a different version is told which one the host has.
- A friend who joins again with the same `Name` gets the same character back, as long as the host is still in that run.
- Only one player can use a piece of furniture at a time. A player who goes to use furniture someone else is using gets a message, and their character waits until it's free.
- Anyone can use the speed buttons and the pause key, and the speed changes for everyone. The host can turn this off with `FriendsChangeSpeed`.
- The end of day log shows for everyone. Only the host can close it.

## Two copies on one PC

To try it by yourself, run a second copy of the game next to the Steam one:

1. Copy the whole game folder (the folder with `SurvivalLog.exe`) somewhere else, for example `D:\SurvivalLog-2`.
2. In the copy, next to `SurvivalLog.exe`, make a text file named `steam_appid.txt` that holds just `4164790`.
3. Start the copy's `SurvivalLog.exe` directly, not through Steam. Steam has to be running. The copy has its own BepInEx folder, so its mods, settings and logs are separate from the first copy's.
4. Host in one copy, then press **Join by IP** in the other.

Both copies use the same saves. Use the second copy only for joining, not for runs of your own, and close it when you're done. When you update Multiplayer, put the new `Multiplayer.dll` in the second copy's `BepInEx\plugins` folder too, since both copies need the same version.

Windows may ask whether to let the game through the firewall. Either answer works on one PC. Between two PCs, allow it on private networks.

## What doesn't work yet

- Trips, and loading another save, end hosting.
- Apart from zombies, a friend doesn't see anything that appears in the host's world after they joined.
- A zombie that runs off stays on a friend's screen for a few seconds, then fades out.
- On a friend's screen, the list of queued actions stays empty and their bag doesn't change.
- Furniture screens, like storage and the oven, only open for the host. A friend who uses one gets a message, and their character moves on to the next thing in their queue.
- A few screens still open on the host's game when a friend uses them, and the friend's character gets stuck: the workbench drawer, a vehicle's trunk, the pawn shop, the live stream and a few others.
- When a friend changes map, the host's screen can fade to black for a moment.
- Story popups and the screens after the end of day log only show for the host.
- A friend's character stays in the host's run after they leave, and isn't kept in the host's save.
- Joining over Steam.

## Requirements

- Survival Log 1.1.21271. Built for this version; a game update can break it until the mod is updated.
- The [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12), the BepInEx 6 (IL2CPP) build for the game.
- [Exiled's Toolkit](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit) 0.22.0 or newer. Multiplayer does not load without it.

## Install

1. Install the [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12) (if no other mods were installed before, start the game once so BepInEx finishes setup, then quit).
2. Install Exiled's Toolkit. Download `ExiledToolkit-x.y.z.zip` from [its latest release](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit/releases/latest) or from [Nexus Mods](https://www.nexusmods.com/survivallog/mods/61), and extract it into the game folder (the folder with `SurvivalLog.exe`).
3. Download `Multiplayer-x.y.z.zip` from the [latest release](https://github.com/AnExiledDev/SurvivalLog-Multiplayer/releases/latest).
4. Extract the zip into the game folder (the folder with `SurvivalLog.exe`). It holds a `BepInEx` folder, so the DLL lands in the right place. When asked, merge the folders. The result should be:
   `C:\Program Files (x86)\Steam\steamapps\common\Survival Log\BepInEx\plugins\Multiplayer.dll`

## Uninstall

Delete `Multiplayer.dll` from the `BepInEx\plugins` folder. This version adds nothing to your save: friends' characters are left out of it.

## Build

This is a BepInEx 6 IL2CPP plugin. It compiles against BepInEx and the game's IL2CPP interop assemblies, so a game install with BepInEx set up and started once is required. Those assemblies are not part of this repo. The .NET 8 SDK is required.

```
dotnet build src/Multiplayer -c Release -p:GameDir="C:\path\to\Survival Log" -p:ToolkitDll="C:\path\to\ExiledToolkit.dll"
```

`GameDir` is the game folder. The default in the project file is a local path you will almost certainly need to override. The output DLL is at `src\Multiplayer\bin\Release\Multiplayer.dll`.

The unit tests cover the messages, the local network connection, joining, how characters move between updates from the host, and taking turns at furniture:

```
dotnet test tests/Multiplayer.Tests
```

The tests marked `GameBuild` also check the mod's list of furniture screens against the game's `HotUpdate.dll`. They look for it in a `game-ref\BepInEx\interop` folder above the repo, a copy of the game's `BepInEx\interop` folder. Without one, leave them out with `--filter Category!=GameBuild`.

## License

MIT. Copyright (c) 2026 AnExiledDev. See [LICENSE](LICENSE).

# Multiplayer

Play Survival Log with friends. One player hosts, and friends join that world, each with their own character.

**Multiplayer is an alpha.** Friends join over Steam, over the local network, or at the host's internet address. Joining over Steam is new and hasn't been tested much yet. A lot doesn't work yet (see below), so keep a backup of the save you host.

## How to play

Everything happens in the **Multiplayer** window. Open it with the **Multiplayer** button on the title screen or in the pause menu. The `WindowKey` setting can open it too, once you give it a key.

To host:

1. Load a run, open the Multiplayer window and press **Start hosting** on the **Host** tab.
2. The Host tab shows the addresses friends join at. Press **Copy** next to one and send it to your friend. A friend on your home network uses the local network address. A friend somewhere else uses your internet address, and needs the port forwarded on your router. Your internet address stays hidden until you press **Show internet address**, so it never shows on stream by accident.
3. With Steam running, Steam friends don't need an address or a port. You show up in their Join tab, they can press **Join Game** on your Steam profile, and **Invite friends** sends them a Steam invite.
4. Set a **Password** to keep out anyone you didn't send it to. When it's empty, your Steam friends and anyone who has your address can join.
5. When you're done, press **Stop hosting** at the bottom of the window, then press it again to make sure.

To join:

1. On the title screen, open the Multiplayer window and go to the **Join** tab.
2. Type the host's address, like `192.168.1.20:27960`, and their password if they set one, then press **Join**. A Steam friend who is hosting shows up in the list next to it, and hosts you joined before show under **Recent**. Press **Join** on either one.
3. Your game gets the host's save and opens it, and you play a new character that starts next to the host's.
4. To stop, press **Leave game** at the bottom of the window, then quit to the title to play your own saves again.

The **Players** tab shows everyone in the game, where they are and their ping. It also shows how the host's mods differ from each friend's. Click that line to see which ones. The host can press **Kick** on a friend, then press it again to make sure. There are no bans: a kicked friend can join again, so change the password to keep them out.

The host can get items back from a friend's bag on the **Bags** tab, for example when they left with the loot. It lists every friend who played in this world, even ones who aren't playing now. Pick a friend, pick where the items go (your bag or a box at home), then click an item to take it, or press **Take all**. In a full bag, search for the item by name. A friend who is playing sees what you took right away. Anyone else sees a list of it the next time they join. Like anything else in a run, it only sticks once you save.

On the **Skin** tab you pick how everyone sees your character. There are 16 people from the game to pick from, like the Veteran or the Police Officer, and **Default** keeps the look your character has. The tab opens by itself the first time you join a friend after starting the game. Pick one, or close the window to keep your look. Your pick is saved in the `Skin` setting, and setting it to `Default` stops the tab from opening by itself. A skin only shows while you host or play in a friend's world. You pick a whole character, so clothes and hair can't be changed on their own.

How it works:

- The host's game runs the world: time, weather, zombies, loot, and the result of everything anyone does.
- The friend's game shows where everyone is and what they're doing, and sends the friend's clicks to the host's game, which does them.
- The friend plays a copy of the host's save, kept apart from their own saves. It never shows in their save list or replaces their Continue, and it's deleted once they're back at the title.
- Everyone needs the same version of Multiplayer and of the game. A friend on a different version is told which one the host has. Other mods can differ, and the Players tab shows which ones do.
- A friend who joins again with the same name gets the same character back, with their bag, even after the host loads the save again. Capital letters don't matter. Going back to an earlier day gives friends their characters and bags as they were that day. Two friends in one game can't use the same name. The host knows a friend only by their name, so anyone with your password who joins under a friend's name gets that friend's character and bag. Give the password only to people you trust. You set the name on the Join tab. Leave it blank to use your Steam name, or your Windows user name without Steam.
- When the connection to the host drops, the friend's game joins again by itself for up to a minute. The `Rejoin` setting turns this off.
- Screens, storage and furniture work for friends the way they do for the host. A screen shows only on the PC of the player using it. The `ShareScreens` setting turns this off.
- Each player has their own bag, but everyone shares the host's gold. Anyone's loan, reward or purchase changes it, and everyone sees the same number. The vehicle's trunk is shared too, so anyone can put things in or take them out.
- Friends see the host's furniture at work, like cooking bars, plant growth and the icons over a stove or a bed.
- Everyone hears the sounds of each other's actions, louder the closer they are.
- A plate over each other player's character shows their name, their Satiety, Morale, Stamina and Life, how many items are in their bag, and their ping. Satiety, Morale, Stamina or Life turns red at 20% or less. The ping turns yellow at 120 ms and red at 250 ms. Over the host, the ping is your own ping to the host. The plates update once a second. `NamePlates` turns them off and `NamePlateSize` changes their size.
- When the host's game unlocks something, like the map or power, it unlocks for everyone.
- A talent a friend picks goes to their own character. Survival plan buffs, morale from a wave's kills, and insomnia from a raid on the house or from the loan shark reach every player.
- Toasts from other mods that use Exiled's Toolkit show on the screen of the player whose action made them.
- Anyone can start a trip or head home, and everyone goes. Before the disaster, everyone moves between home and the stores together, without joining again. A friend who is crafting or cooking comes when it's done. When a trip loads a new run, or the host loads another save, friends go back to the title and join again by themselves once it has loaded.
- When a friend's character dies, they're told, and a few seconds later the character leaves the world on every screen. Joining again starts them with a new character.
- Only one player can use a piece of furniture at a time. A player who goes to use furniture someone else is using gets a message, and their character waits until it's free.
- Anyone can use the speed buttons and the pause key, and the speed changes for everyone. The host can turn this off with `FriendsChangeSpeed`.
- The Daily Log shows for everyone. Only the host can close it.

## Two copies on one PC

To try it by yourself, run a second copy of the game next to the Steam one:

1. Copy the whole game folder (the folder with `SurvivalLog.exe`) somewhere else, for example `D:\SurvivalLog-2`.
2. In the copy, next to `SurvivalLog.exe`, make a text file named `steam_appid.txt` that holds just `4164790`.
3. Start the copy's `SurvivalLog.exe` directly, not through Steam. Steam has to be running. The copy has its own BepInEx folder, so its mods, settings and logs are separate from the first copy's.
4. Host in one copy. In the other, join `127.0.0.1` from the Join tab.

Both copies use the same saves. Use the second copy only for joining, not for runs of your own, and close it when you're done. When you update Multiplayer, put the new `Multiplayer.dll` in the second copy's `BepInEx\plugins` folder too, since both copies need the same version.

Windows may ask whether to let the game through the firewall. Either answer works on one PC. Between two PCs, allow it on private networks.

## What doesn't work yet

- A zombie that runs off stays on a friend's screen for a few seconds, then fades out.
- The screens after the Daily Log, like Survival Planning, only show for the host.
- The first time a friend opens a robot's screen, a few numbers on it can come from their copy of the world.
- A friend's character stays in the host's world while they're away.
- A friend who lost their connection and joins again by hand may have to wait a moment before their name is free. `Rejoin` waits for it by itself.
- On a workbench, making several of an item at once stops after the first one for friends, and the button to craft the same thing again does nothing for them. They can start each craft by hand.
- With `ShareScreens` off, a friend who uses furniture with a screen gets a message and their character moves on. A few screens still open on the host's game then, and the friend's character gets stuck: the workbench drawer, a vehicle's trunk, the pawn shop, the live stream and a few others.
- With `ShareScreens` off on the host or the friend, the friend doesn't see the host's furniture at work, like cooking bars and plant growth, and doesn't hear the sounds of other players' actions.
- With `ShareScreens` off on the host, toasts from other mods for a friend's action show on the host's screen.
- A Steam invite or Join Game only works when it starts the game. If your game is already running, it does nothing. Join from the Join tab instead.
- Only one player can aim at a time, for a throw, a robot or a gun. If a second player starts aiming, the first one's aim is lost.
- The day's survival points come only from the host's morale.
- The defense experience for killing a zombie that wanders up between waves uses the host's talents, whoever killed it.

Works in English, Chinese, Korean, Japanese, Russian, French and Spanish. Korean, Japanese, Russian, French and Spanish are machine translations. The game has no French pack, so to get French, pick it in the Toolkit's `Language` setting.

## Requirements

- Survival Log 1.3.26018. A game update can break it until the mod is updated.
- The [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12), the BepInEx 6 (IL2CPP) build for the game.
- [Exiled's Toolkit](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit) 0.51.0 or newer. Multiplayer does not load without it.
- Optional: [Mod Manager](https://www.nexusmods.com/survivallog/mods/73). With it, you can change every setting in game on its Mods screen and see what each one does. Without it, edit the config file.

## Install

1. Install the [BepInEx Pack for Survival Log](https://www.nexusmods.com/survivallog/mods/12) (if no other mods were installed before, start the game once so BepInEx finishes setup, then quit).
2. Install Exiled's Toolkit. Download `ExiledToolkit-x.y.z.zip` from [its latest release](https://github.com/AnExiledDev/SurvivalLog-ExiledToolkit/releases/latest) or from [Nexus Mods](https://www.nexusmods.com/survivallog/mods/61), and extract it into the game folder (the folder with `SurvivalLog.exe`).
3. Download `Multiplayer-x.y.z.zip` from the [latest release](https://github.com/AnExiledDev/SurvivalLog-Multiplayer/releases/latest) or from [Nexus Mods](https://www.nexusmods.com/survivallog/mods/173).
4. Extract the zip into the game folder (the folder with `SurvivalLog.exe`). It holds a `BepInEx` folder, so the DLL lands in the right place. When asked, merge the folders. The result should be:
   `C:\Program Files (x86)\Steam\steamapps\common\Survival Log\BepInEx\plugins\Multiplayer.dll`

## Uninstall

Delete `Multiplayer.dll` from the `BepInEx\plugins` folder. Your save stays as it is. Friends' characters and their bags are kept in a file next to the save, with the same name plus `.friends`. The game doesn't read it, so you can delete it or leave it. A file ending in `.bad` is a copy the mod kept of a file it couldn't read, and you can delete it too. A file with the save's name plus `.taken` lists what you took from friends' bags while they were away, so they can be told when they join. You can delete that one as well. The hosts you joined lately are in `BepInEx\config\multiplayer-recent.txt`, which you can delete too.

## For mod makers

Your mod can work in a shared game through Exiled's Toolkit 0.23.0 or newer. Its `OtherPlayers` class is the whole API, and the Toolkit's README has an example. Multiplayer connects it like this:

- `SendToHost`, `SendTo` and `SendToEveryone` go over Multiplayer's connection, in order, up to 64 KB a message, with a channel name of up to 256 characters. The host can send to a friend once that friend has the whole save. A friend can send once their copy is playing. Messages that reach a friend while their copy is still loading wait until it has loaded.
- `Joined` fires on the host once a friend has the whole save. `Left` fires when they leave. When the host stops hosting, or the world closes for a trip or another save, your mod hears every friend leave, then join again once they're back in.
- `ActingFor` is the friend's character while the host's game does that friend's action, runs a screen for them, or runs your `RunFor`. While `RunFor` runs, the game treats that friend's character as the player. With `ShareScreens` off on the host, it's set only while the host's game takes in a friend's order and while your `RunFor` runs, so it's `null` while the action itself happens.
- `HostIdOf` and `LocalIdOf` know characters, furniture, robots, zombies and items on the ground. Items in a bag or in storage get new ids on a friend's copy and aren't paired, so for those they return `null`. The items a friend's screens list already have the host's ids.
- Each player can run a different version of your mod. If that matters, put a version number in your messages.

## Build

This is a BepInEx 6 IL2CPP plugin. It compiles against BepInEx and the game's IL2CPP interop assemblies, so a game install with BepInEx set up and started once is required. Those assemblies are not part of this repo. The .NET 8 SDK is required.

```
dotnet build src/Multiplayer -c Release -p:GameDir="C:\path\to\Survival Log" -p:ToolkitDll="C:\path\to\ExiledToolkit.dll"
```

`GameDir` is the game folder, and `ToolkitDll` is the path to `ExiledToolkit.dll`. The defaults in the project file are local paths you will almost certainly need to override. The output DLL is at `src\Multiplayer\bin\Release\Multiplayer.dll`.

The unit tests cover the messages, the local network connection, joining, addresses and passwords, rejoining, items taken from bags, how characters move between updates from the host, taking turns at furniture, and which player each screen and sound goes to:

```
dotnet test tests/Multiplayer.Tests
```

The tests marked `GameBuild` also check the mod's list of furniture screens against the game's `HotUpdate.dll`. They look for it in a `game-ref\BepInEx\interop` folder above the repo, a copy of the game's `BepInEx\interop` folder. Without one, leave them out with `--filter Category!=GameBuild`.

## Feedback and bug reports

Found a bug or have an idea? Come say hi in the [unofficial modding Discord for Survival Log](https://discord.gg/pDrQtqbZgb). You can also post in the Posts tab of the mod's [Nexus Mods page](https://www.nexusmods.com/survivallog/mods/173). When reporting a bug, attach `LogOutput.log` and `multiplayer.log` from the `BepInEx` folder.

To reach me directly, message `exiled.dev` on Discord. You can find me in the [unofficial modding Discord](https://discord.gg/pDrQtqbZgb) and the [official Survival Log Discord](https://discord.gg/MZGg4gQAUe). I'm also on X as [@AnExiledDev](https://x.com/AnExiledDev).

## License

MIT. Copyright (c) 2026 AnExiledDev. See [LICENSE](LICENSE).

The icons on the plates over each player are from Microsoft's [Fluent Emoji](https://github.com/microsoft/fluentui-emoji), under the MIT license. See [src/Multiplayer/Icons/source/LICENSE](src/Multiplayer/Icons/source/LICENSE).

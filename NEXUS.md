Name: Multiplayer
Summary: Play Survival Log with friends. One player hosts, friends join over Steam with their own character, and everyone lives through the same days, weather and zombies. Trips take everyone along. It is early in development: this version can't connect to anyone yet and does nothing in game. Everyone will need the same version of the mod and the game.

Description (BBCode):
Play Survival Log with friends. One player hosts, and friends join that world over Steam, each with their own character.

[b]Multiplayer is early in development.[/b] Version 0.5.0 can't connect to anyone yet and does nothing in game. It holds the groundwork: the messages the games will send each other, and how the host's save gets to a friend who joins.

[size=5]How it will work[/size]
[list]
[*][b]The host runs the world[/b]: the host plays like normal, and the host's game decides time, weather, zombies, loot, and the result of everything anyone does.[/*]
[*][b]Friends join the host's save[/b]: a friend who joins gets a copy of the host's save, then sees what the host's game sends: where everyone is and what they are doing.[/*]
[*][b]Everyone sees the same world[/b]: when a friend does something, their game asks the host's game to do it for them.[/*]
[*][b]Trips take everyone along[/b]: when the host goes on a trip, everyone goes.[/*]
[*][b]Same version for everyone[/b]: everyone needs the same version of Multiplayer and of the game. A friend on a different version is told which one the host has.[/*]
[/list]

[size=5]Requirements[/size]
[list]
[*]Survival Log 1.1.21271. A game update can break it until the mod is updated.[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/12]BepInEx for Survival Log[/url]. Install it first.[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/61]Exiled's Toolkit[/url] 0.21.0 or newer. Multiplayer does not load without it.[/*]
[/list]

[size=5]Installation[/size]
[list=1]
[*]Install [url=https://www.nexusmods.com/survivallog/mods/12]BepInEx[/url] [i](if no other mods were installed before, start the game once so BepInEx finishes setup, then quit)[/i].[/*]
[*]Install Exiled's Toolkit the same way. Download its zip and extract it into the game folder.[/*]
[*]Download the zip from the Files tab.[/*]
[*]Extract it into the game folder (the folder with [font=Courier New]SurvivalLog.exe[/font]). The zip holds a BepInEx folder, so the DLL lands in the right place. When asked, merge the folders. The result should be:
[code]C:\Program Files (x86)\Steam\steamapps\common\Survival Log\BepInEx\plugins\Multiplayer.dll[/code][/*]
[/list]

[size=5]Uninstall[/size]
Delete [font=Courier New]Multiplayer.dll[/font] from the [font=Courier New]BepInEx\plugins[/font] folder. This version adds nothing to your save.

[size=5]Configuration[/size]
This version has no settings yet.

[size=5]Feedback[/size]
Found a bug or have an idea? Come say hi on the [url=https://discord.gg/trTsyxUFqg]Core Directive Discord[/url], or post in this page's Posts tab. For bugs, please include [font=Courier New]BepInEx\LogOutput.log[/font].
To reach me directly, message [b]exiled.dev[/b] on Discord. You can find me in the [url=https://discord.gg/MZGg4gQAUe]official Survival Log Discord[/url]. I'm also on X as [url=https://x.com/AnExiledDev]@AnExiledDev[/url].

[size=5]Source and license[/size]
Open source under MIT.

[line]
[size=5]简体中文[/size]

和朋友一起玩《Survival Log》。由一名玩家开主机，朋友们通过 Steam 加入这个世界，每人操控自己的角色。

[b]多人联机目前处于开发早期。[/b]0.5.0 版还不能连接任何人，在游戏里也没有任何作用。这个版本只打好了基础：各个玩家的游戏之间要互相发送的消息，以及朋友加入时如何把主机的存档发给他。

[size=5]以后会怎样运作[/size]
[list]
[*][b]主机掌管整个世界[/b]：主机像平常一样玩，时间、天气、丧尸、战利品，以及每个人所做事情的结果，都由主机的游戏决定。[/*]
[*][b]朋友加入主机的存档[/b]：朋友加入时会收到一份主机存档的副本，然后看到主机的游戏发来的内容：每个人在哪里、在做什么。[/*]
[*][b]大家看到的是同一个世界[/b]：朋友做一件事时，他的游戏会请主机的游戏替他去做。[/*]
[*][b]探索时大家一起去[/b]：主机出发探索时，所有人都会一起去。[/*]
[*][b]所有人用同一个版本[/b]：每个人的多人联机模组和游戏版本都必须相同。版本不同的朋友会被告知主机用的是哪个版本。[/*]
[/list]

[size=5]需求[/size]
[list]
[*]《Survival Log》1.1.21271。游戏更新后，在模组更新之前可能无法使用。[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/12]BepInEx for Survival Log[/url]，请先安装它。[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/61]Exiled's Toolkit[/url] 0.21.0 或更新版本。没有它本模组不会加载。[/*]
[/list]

[size=5]安装[/size]
[list=1]
[*]安装 [url=https://www.nexusmods.com/survivallog/mods/12]BepInEx[/url] [i]（如果之前没有装过其他模组，先启动一次游戏，让 BepInEx 完成初始化，然后退出）[/i]。[/*]
[*]用同样的方式安装 Exiled's Toolkit，下载它的压缩包并解压到游戏目录。[/*]
[*]在「文件」页下载压缩包。[/*]
[*]把压缩包解压到游戏目录（[font=Courier New]SurvivalLog.exe[/font] 所在的文件夹）。压缩包里带有 BepInEx 文件夹，DLL 会自动放到正确位置。如果提示合并文件夹，选择合并。解压后应为：
[code]C:\Program Files (x86)\Steam\steamapps\common\Survival Log\BepInEx\plugins\Multiplayer.dll[/code][/*]
[/list]

[size=5]卸载[/size]
从 [font=Courier New]BepInEx\plugins[/font] 文件夹中删除 [font=Courier New]Multiplayer.dll[/font]。这个版本不会往你的存档里添加任何东西。

[size=5]配置[/size]
这个版本还没有任何设置。

[size=5]反馈[/size]
发现 bug 或有好点子？欢迎来 [url=https://discord.gg/trTsyxUFqg]Core Directive Discord[/url] 打个招呼，或在本页的「Posts」标签里发帖。报告 bug 时，请附上 [font=Courier New]BepInEx\LogOutput.log[/font]。
想直接联系我，可以在 Discord 上给 [b]exiled.dev[/b] 发消息，我在 [url=https://discord.gg/MZGg4gQAUe]Survival Log 官方 Discord[/url] 里。也可以在 X 上找我：[url=https://x.com/AnExiledDev]@AnExiledDev[/url]。

[size=5]源代码与许可[/size]
基于 MIT 许可开源。

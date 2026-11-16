Name: Multiplayer
Summary: Play Survival Log with friends over the local network. One player hosts, friends join by IP from the title screen and each plays their own character in the host's world, with their own bag, gold and screens, a shared trunk, and trips everyone goes on together. Early in development, so keep a backup of the save. Steam joining comes later.

Description (BBCode):
Play Survival Log with friends. One player hosts, and friends join that world, each with their own character.

[b]Multiplayer is early in development.[/b] Version 0.9.0 connects over the local network: two PCs on the same home network, or two copies of the game on one PC. Joining over Steam comes later. A lot doesn't work yet (see below), so keep a backup of the save you host.

[size=5]How to play[/size]
[list=1]
[*]The host loads a run, opens the pause menu and presses [b]Host on local network[/b]. A message shows the address and port friends join at.[/*]
[*]The friend sets [font=Courier New]Address[/font] in Multiplayer's settings to that address, and [font=Courier New]Port[/font] to the same port. The defaults, [font=Courier New]127.0.0.1[/font] and [font=Courier New]27960[/font], are right for a second copy on the host's PC.[/*]
[*]The friend presses [b]Join by IP[/b] on the title screen. Their game gets the host's save and opens it, and they play a new character that starts next to the host's.[/*]
[*]To stop, the host presses [b]Stop hosting[/b] in the pause menu, and a friend presses [b]Leave multiplayer[/b]. A friend who left quits to the title to play their own saves again.[/*]
[/list]

[size=5]How it works[/size]
[list]
[*][b]The host runs the world[/b]: the host's game decides time, weather, zombies, loot, and the result of everything anyone does.[/*]
[*][b]Friends see the same world[/b]: a friend's game shows where everyone is and what they're doing, and sends the friend's clicks to the host's game, which does them.[/*]
[*][b]Your saves stay yours[/b]: a friend plays a copy of the host's save, kept apart from their own saves. It never shows in their save list or replaces their Continue.[/*]
[*][b]Same version for everyone[/b]: everyone needs the same version of Multiplayer and of the game. A friend on a different version is told which one the host has.[/*]
[*][b]Taking turns[/b]: only one player can use a piece of furniture at a time. A player who goes to use furniture someone else is using gets a message, and their character waits until it's free.[/*]
[*][b]Shared speed[/b]: anyone can use the speed buttons and the pause key, and the speed changes for everyone. The host can turn this off with [b]FriendsChangeSpeed[/b].[/*]
[*][b]Shared end of day log[/b]: the end of day log shows for everyone. Only the host can close it.[/*]
[*][b]Your own screens[/b]: screens, storage and furniture work for friends the way they do for the host. A screen shows only on the PC of the player using it. Turn this off with [b]ShareScreens[/b].[/*]
[*][b]Your own bag and gold[/b]: each player has their own bag and gold. The vehicle's trunk is shared, so anyone can put things in or take them out.[/*]
[*][b]One house[/b]: friends see the host's furniture at work, like cooking bars, plant growth and the icons over a stove or a bed, and everyone hears the sounds of each other's actions.[/*]
[*][b]Shared unlocks[/b]: when the host's game unlocks something, like the map or power, it unlocks for everyone.[/*]
[*][b]Your own toasts[/b]: toasts from other mods that use Exiled's Toolkit show on the screen of the player whose action made them.[/*]
[*][b]Trips together[/b]: anyone can start a trip or head home, and everyone goes. When the host's run closes for a trip, the way home or another save, friends go back to the title and join again by themselves once the new run has loaded.[/*]
[*][b]Characters kept[/b]: a friend who joins again with the same [b]Name[/b] gets their character and bag back, even after the host loads the save again. A friend whose character dies is told, and joining again starts them with a new character.[/*]
[/list]

[size=5]Two copies on one PC[/size]
To try it by yourself, run a second copy of the game next to the Steam one:
[list=1]
[*]Copy the whole game folder somewhere else, for example [font=Courier New]D:\SurvivalLog-2[/font].[/*]
[*]In the copy, next to [font=Courier New]SurvivalLog.exe[/font], make a text file named [font=Courier New]steam_appid.txt[/font] that holds just [font=Courier New]4164790[/font].[/*]
[*]Start the copy's [font=Courier New]SurvivalLog.exe[/font] directly, not through Steam. Steam has to be running.[/*]
[*]Host in one copy, then press [b]Join by IP[/b] in the other.[/*]
[/list]
Both copies use the same saves. Use the second copy only for joining, not for runs of your own, and close it when you're done. When you update Multiplayer, put the new [font=Courier New]Multiplayer.dll[/font] in the second copy's [font=Courier New]BepInEx\plugins[/font] folder too, since both copies need the same version.
Windows may ask whether to let the game through the firewall. Either answer works on one PC. Between two PCs, allow it on private networks.

[size=5]What doesn't work yet[/size]
[list]
[*]A zombie that runs off stays on a friend's screen for a few seconds, then fades out.[/*]
[*]The screens after the end of day log, like picking a plan, only show for the host.[/*]
[*]The first time a friend opens a robot's screen, a few numbers on it can come from their copy of the world.[/*]
[*]A friend's character stays in the host's world while they're away.[/*]
[*]A friend who lost their connection has to wait a moment before joining again with the same name.[/*]
[*]With [b]ShareScreens[/b] off, a friend who uses furniture with a screen gets a message and their character moves on. A few screens still open on the host's game then, and the friend's character gets stuck: the workbench drawer, a vehicle's trunk, the pawn shop, the live stream and a few others.[/*]
[*]Joining over Steam.[/*]
[/list]

[size=5]Requirements[/size]
[list]
[*]Survival Log 1.1.21271. A game update can break it until the mod is updated.[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/12]BepInEx for Survival Log[/url]. Install it first.[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/61]Exiled's Toolkit[/url] 0.23.0 or newer. Multiplayer does not load without it.[/*]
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
Delete [font=Courier New]Multiplayer.dll[/font] from the [font=Courier New]BepInEx\plugins[/font] folder. Your save stays as it is. Friends' characters and their bags are kept in a file next to the save, with the same name plus [font=Courier New].friends[/font]. The game doesn't read it, so you can delete it or leave it.

[size=5]Configuration[/size]
To change settings, edit [font=Courier New]BepInEx\config\com.dev.survivallog.multiplayer.cfg[/font] while the game is closed, or do it in game on the Mod Manager's Mods screen.
[list]
[*][b]Address[/b] (default [font=Courier New]127.0.0.1[/font]): the IP address of the host to join.[/*]
[*][b]Port[/b] (default [font=Courier New]27960[/font]): the port the host listens on and Join by IP connects to. Both players need the same number.[/*]
[*][b]Name[/b] (default blank, your Windows user name): the name the host sees for you. Joining again with the same name gets the same character back.[/*]
[*][b]MostFriends[/b] (default [font=Courier New]3[/font]): how many friends can be in your game at once, from 1 to 7.[/*]
[*][b]FriendsChangeSpeed[/b] (default on): lets friends use the speed buttons and the pause key in your game. When it's off, only you can change the speed.[/*]
[*][b]ShareScreens[/b] (default on): lets you use screens, storage and furniture in the host's game the way the host does, with each screen on your PC. When it's off on either side, a friend's screens stay closed and they get a message.[/*]
[/list]

[size=5]Feedback[/size]
Found a bug or have an idea? Come say hi on the [url=https://discord.gg/trTsyxUFqg]Core Directive Discord[/url], or post in this page's Posts tab. For bugs, please include [font=Courier New]BepInEx\LogOutput.log[/font].
To reach me directly, message [b]exiled.dev[/b] on Discord. You can find me in the [url=https://discord.gg/MZGg4gQAUe]official Survival Log Discord[/url]. I'm also on X as [url=https://x.com/AnExiledDev]@AnExiledDev[/url].

[size=5]Source and license[/size]
Open source under MIT.

[line]
[size=5]简体中文[/size]

和朋友一起玩《Survival Log》。由一名玩家开主机，朋友们加入这个世界，每人操控自己的角色。

[b]多人联机目前处于开发早期。[/b]0.9.0 版通过局域网连接：同一个家庭网络里的两台电脑，或者同一台电脑上的两个游戏。通过 Steam 加入以后再做。很多功能还不能用（见下文），所以请备份你开主机用的存档。

[size=5]怎么玩[/size]
[list=1]
[*]主机载入一局游戏，打开暂停菜单，点「在局域网开主机」。消息会显示朋友加入用的地址和端口。[/*]
[*]朋友在多人联机的设置里把 [font=Courier New]Address[/font] 填成这个地址，把 [font=Courier New]Port[/font] 填成同一个端口。默认值 [font=Courier New]127.0.0.1[/font] 和 [font=Courier New]27960[/font] 适用于主机电脑上的第二个游戏。[/*]
[*]朋友在标题画面点「通过 IP 加入」。他的游戏会收到主机的存档并打开，他操控一个新角色，出现在主机的角色旁边。[/*]
[*]要结束时，主机在暂停菜单点「停止开主机」，朋友点「离开联机」。离开后的朋友退回标题画面，就能再玩自己的存档。[/*]
[/list]

[size=5]运作方式[/size]
[list]
[*][b]主机掌管整个世界[/b]：时间、天气、丧尸、战利品，以及每个人所做事情的结果，都由主机的游戏决定。[/*]
[*][b]大家看到同一个世界[/b]：朋友的游戏显示每个人在哪里、在做什么，并把朋友的点击发给主机的游戏，由主机的游戏去做。[/*]
[*][b]你的存档不受影响[/b]：朋友玩的是主机存档的副本，和他自己的存档分开保存，不会出现在他的存档列表里，也不会替换他的「继续游戏」。[/*]
[*][b]所有人用同一个版本[/b]：每个人的多人联机模组和游戏版本都必须相同。版本不同的朋友会被告知主机用的是哪个版本。[/*]
[*][b]轮流使用[/b]：同一件家具一次只能由一名玩家使用。玩家去用别人正在用的家具时会收到提示，他的角色会等到家具空出来再用。[/*]
[*][b]共享速度[/b]：每个人都可以使用速度按钮和暂停键，速度会对所有人一起改变。主机可以用 [b]FriendsChangeSpeed[/b] 关掉这个功能。[/*]
[*][b]共享每日记录[/b]：一天结束时的每日记录会显示给所有人，只有主机可以关闭它。[/*]
[*][b]各自的界面[/b]：朋友可以像主机一样使用界面、储物和家具。界面只显示在正在使用它的玩家的电脑上。可以用 [b]ShareScreens[/b] 关掉这个功能。[/*]
[*][b]各自的背包和钱[/b]：每个玩家都有自己的背包和钱。车的后备箱是大家共用的，谁都可以往里放东西或拿东西。[/*]
[*][b]同一个家[/b]：朋友能看到主机家里的家具在做什么，比如烹饪进度条、植物生长，以及炉子或床上方的图标。每个人也都能听到彼此做事的声音。[/*]
[*][b]共享解锁[/b]：主机的游戏解锁了某样东西（比如地图或电力）时，所有人都会一起解锁。[/*]
[*][b]各自的通知[/b]：其他使用 Exiled's Toolkit 的模组发出的通知，会显示在做出那个动作的玩家的屏幕上。[/*]
[*][b]一起出行[/b]：任何人都可以开始探索或回家，所有人一起走。主机的这局游戏因为探索、回家或读取其他存档而关闭时，朋友会回到标题画面，等新的一局读取完后自动重新加入。[/*]
[*][b]保留角色[/b]：朋友用同一个 [b]Name[/b] 再次加入，会拿回自己的角色和背包，即使主机重新读取了存档也一样。朋友的角色死亡时会收到通知，再次加入会用一个新角色开始。[/*]
[/list]

[size=5]一台电脑上的两个游戏[/size]
想自己试一试，可以在 Steam 版旁边再运行一个游戏：
[list=1]
[*]把整个游戏目录复制到别的地方，例如 [font=Courier New]D:\SurvivalLog-2[/font]。[/*]
[*]在复制出来的目录里，[font=Courier New]SurvivalLog.exe[/font] 旁边新建一个名为 [font=Courier New]steam_appid.txt[/font] 的文本文件，内容只写 [font=Courier New]4164790[/font]。[/*]
[*]直接运行复制目录里的 [font=Courier New]SurvivalLog.exe[/font]，不要通过 Steam 启动。Steam 需要保持运行。[/*]
[*]在一个游戏里开主机，然后在另一个游戏里点「通过 IP 加入」。[/*]
[/list]
两个游戏共用同一份存档。第二个游戏只用来加入，不要用它玩自己的存档，用完就关掉。更新多人联机后，也要把新的 [font=Courier New]Multiplayer.dll[/font] 放进第二个游戏的 [font=Courier New]BepInEx\plugins[/font] 文件夹，因为两个游戏需要同一个版本。
Windows 可能会询问是否允许游戏通过防火墙。在同一台电脑上怎么选都可以；两台电脑之间请允许专用网络。

[size=5]还不能用的功能[/size]
[list]
[*]跑走的丧尸会在朋友的画面上多留几秒，然后才淡出。[/*]
[*]每日记录之后的界面（比如选择计划）只会显示给主机。[/*]
[*]朋友第一次打开某个机器人的界面时，上面少数几个数字可能来自他自己那份世界副本。[/*]
[*]朋友不在的时候，他的角色会留在主机的世界里。[/*]
[*]断线的朋友要等一会儿，才能用同一个名字重新加入。[/*]
[*]关闭 [b]ShareScreens[/b] 后，朋友使用带界面的家具时会收到提示，他的角色会接着做下一件事。这时还有少数几个界面会在主机的游戏里打开，朋友的角色会卡住：工作台抽屉、后备箱、当铺、直播间等。[/*]
[*]通过 Steam 加入。[/*]
[/list]

[size=5]需求[/size]
[list]
[*]《Survival Log》1.1.21271。游戏更新后，在模组更新之前可能无法使用。[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/12]BepInEx for Survival Log[/url]，请先安装它。[/*]
[*][url=https://www.nexusmods.com/survivallog/mods/61]Exiled's Toolkit[/url] 0.23.0 或更新版本。没有它本模组不会加载。[/*]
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
从 [font=Courier New]BepInEx\plugins[/font] 文件夹中删除 [font=Courier New]Multiplayer.dll[/font]。你的存档保持原样。朋友的角色和背包保存在存档旁边的一个文件里，文件名是存档名加上 [font=Courier New].friends[/font]。游戏不会读取它，删掉或留着都可以。

[size=5]配置[/size]
要修改设置，可以在关闭游戏后编辑 [font=Courier New]BepInEx\config\com.dev.survivallog.multiplayer.cfg[/font]，也可以在游戏里的 Mod Manager「模组」页面修改。
[list]
[*][b]Address[/b]（默认 [font=Courier New]127.0.0.1[/font]）：要加入的主机的 IP 地址。[/*]
[*][b]Port[/b]（默认 [font=Courier New]27960[/font]）：主机监听、「通过 IP 加入」连接的端口。双方需要填同一个数字。[/*]
[*][b]Name[/b]（默认留空，即 Windows 用户名）：主机看到的你的名字。用同一个名字再次加入会拿回同一个角色。[/*]
[*][b]MostFriends[/b]（默认 [font=Courier New]3[/font]）：最多可以同时进入你游戏的朋友数量，1 到 7。[/*]
[*][b]FriendsChangeSpeed[/b]（默认开启）：允许朋友在你的游戏里使用速度按钮和暂停键。关闭后只有你可以调整速度。[/*]
[*][b]ShareScreens[/b]（默认开启）：让你像主机一样使用主机游戏里的界面、储物和家具，界面显示在你自己的电脑上。任何一方关闭后，朋友的界面不会打开，改为显示一条提示。[/*]
[/list]

[size=5]反馈[/size]
发现 bug 或有好点子？欢迎来 [url=https://discord.gg/trTsyxUFqg]Core Directive Discord[/url] 打个招呼，或在本页的「Posts」标签里发帖。报告 bug 时，请附上 [font=Courier New]BepInEx\LogOutput.log[/font]。
想直接联系我，可以在 Discord 上给 [b]exiled.dev[/b] 发消息，我在 [url=https://discord.gg/MZGg4gQAUe]Survival Log 官方 Discord[/url] 里。也可以在 X 上找我：[url=https://x.com/AnExiledDev]@AnExiledDev[/url]。

[size=5]源代码与许可[/size]
基于 MIT 许可开源。

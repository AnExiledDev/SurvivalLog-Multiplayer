Title: Multiplayer (BepInEx mod)
Preview: images/multiplayer-steam.png
Required items: Exiled's Toolkit (3857695440) and Mod Manager (3857707463).

Description (Steam BBCode):
[url=https://steamcommunity.com/sharedfiles/filedetails/?id=3857711972][img]https://sldb.core-directive.com/media/steam/needs-bepinex.png?v=2[/img][/url]
[img]https://sldb.core-directive.com/media/steam/save/1-save-safe.png?v=2[/img]
[img]https://sldb.core-directive.com/media/steam/languages-6.png?v=1[/img]
[img]https://sldb.core-directive.com/media/steam/alpha.png?v=2[/img]
[url=https://sldb.core-directive.com/mods/multiplayer/]This mod's page and the install guide in your language / 中文模组页面和安装教程 / 한국어 모드 페이지와 설치 가이드 / 日本語のMODページと導入ガイド / Страница мода и гайд по установке на русском / Page du mod et guide d'installation en français[/url]

[h2]Before you subscribe[/h2]
[list]
[*]This is a BepInEx mod. Install BepInEx 6 first with [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3857711972]this guide[/url]. The game's mod menu can't load it.[/*]
[*]It also needs [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3857695440]Exiled's Toolkit[/url] 0.38.0 or later and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3857707463]Mod Manager[/url] 0.22.1 or later.[/*]
[*]BepInEx mods can do anything on your PC, and nobody checks them. Only install mods from authors you trust.[/*]
[*]Mod Manager installs this mod when you subscribe and removes it when you unsubscribe.[/*]
[*]Everyone who plays needs this mod, in the same version, and the same version of the game. Other mods can differ.[/*]
[*]Made for Survival Log 1.2.25264. A game update can break it until the mod is updated.[/*]
[/list]

Play Survival Log with friends. One player hosts, and up to 3 friends join that world, each with their own character. A setting raises that to 7.

[b]This is an alpha, and a lot doesn't work yet.[/b] Back up the save you host. The mod's page (link at the top) lists what doesn't work. This is a big mod and it's still being built. Bug reports help a lot. If something breaks, tell me what you were doing and how many of you were playing, in the comments or on Discord.

[h2]How to play[/h2]
Press Multiplayer on the title screen or in the pause menu.
[list]
[*][b]Host:[/b] Load a run and press Start hosting. Set a password to keep strangers out.[/*]
[*][b]Join:[/b] On the title screen, open the Join tab and pick a Steam friend who is hosting, or type the host's address. Over the internet, joining by address needs a port forwarded on the host's router. Steam doesn't.[/*]
[/list]

[h2]Features[/h2]
[list]
[*][b]One world:[/b] Time, weather, zombies and loot are the same for everyone.[/*]
[*][b]Your own character:[/b] Everyone has their own bag and screens. Gold is shared.[/*]
[*][b]Trips together:[/b] Anyone can start a trip, and everyone goes.[/*]
[*][b]Come back any time:[/b] Join again with the same name to get your character and bag back.[/*]
[*][b]Skins:[/b] Look like one of 16 people from the game.[/*]
[*][b]Six languages:[/b] English, Chinese, Korean, Japanese, Russian and French. Korean, Japanese, Russian and French are machine translations and need Exiled's Toolkit 0.47.0 or later. The game has no French pack, so pick French in Exiled's Toolkit's Language setting.[/*]
[/list]

[h2]What it touches[/h2]
It connects your game to your friends' games over Steam, or over your network or the internet on port 27960 (you can change it). Joining sends you a copy of the host's save, kept apart from your own saves. If you press Show internet address, it asks api.ipify.org for it. Friends' characters, and what you took from their bags, are kept in files next to the host's save. The hosts you joined, with their address or Steam id, are listed in BepInEx\config\multiplayer-recent.txt. If two copies of the game run on one PC, the second gets its own web cache folder next to the game's, in AppData\LocalLow. The password is saved as plain text, so don't reuse one.

[h2]Uninstall[/h2]
Unsubscribe, or delete Multiplayer.dll from BepInEx\plugins. Your save stays as it is. You can also delete the .friends, .taken and .bad files next to it, and BepInEx\config\multiplayer-recent.txt.

[h2]Links[/h2]
[url=https://github.com/AnExiledDev/SurvivalLog-Multiplayer]Source code (MIT)[/url] | [url=https://discord.gg/pDrQtqbZgb]Modding Discord[/url]
For bugs, send LogOutput.log and multiplayer.log from the BepInEx folder.

[hr][/hr]
[h2]简体中文[/h2]
[list]
[*]这是一个 BepInEx 模组。请先按[url=https://sldb.core-directive.com/zh/mods/install/]这篇教程[/url]安装 BepInEx 6。游戏的模组菜单无法加载它。[/*]
[*]还需要 Exiled's Toolkit 0.38.0 或更高版本和 Mod Manager 0.22.1 或更高版本。[/*]
[*]BepInEx 模组能在你的电脑上做任何事，且无人审核。只安装你信任的作者的模组。[/*]
[*]Mod Manager 会在你订阅时自动安装本模组，取消订阅时自动移除。[/*]
[*]每个人都要装本模组，模组版本和游戏版本都必须相同。其他模组可以不同。[/*]
[*]适用于 Survival Log 1.2.25264。游戏更新后模组可能暂时失效，直到模组更新为止。[/*]
[/list]

和朋友一起玩《Survival Log》。一名玩家开主机，最多 3 个朋友加入这个世界，每人操控自己的角色。在设置里最多可以改到 7 个。

[b]这是早期测试版，很多功能还不能用。[/b]请备份你开主机用的存档。还不能用的功能列在模组页面上（链接在最上方）。这个模组很大，还在制作中，你的 bug 反馈很有帮助。遇到问题时，请在评论区或 Discord 告诉我你们当时在做什么、有几个人在玩。

[h2]怎么玩[/h2]
点标题画面或暂停菜单里的「多人联机」。
[list]
[*][b]开主机：[/b]载入一局游戏，点「开主机」。设置密码可以挡住陌生人。[/*]
[*][b]加入：[/b]在标题画面打开「加入」页，选择正在开主机的 Steam 好友，或输入主机的地址。通过外网地址加入时，主机要在路由器上转发端口，通过 Steam 则不用。[/*]
[/list]

[h2]主要功能[/h2]
[list]
[*][b]同一个世界：[/b]时间、天气、丧尸和战利品对所有人都一样。[/*]
[*][b]自己的角色：[/b]每人有自己的背包和界面，钱是共用的。[/*]
[*][b]一起出行：[/b]任何人都可以开始探索，所有人一起走。[/*]
[*][b]随时回来：[/b]用同一个名字再次加入，会拿回自己的角色和背包。[/*]
[*][b]外观：[/b]可以选择游戏里 16 个人的外观。[/*]
[*][b]六种语言：[/b]英文、中文、韩文、日文、俄文和法文。后四种是机器翻译，需要 Exiled's Toolkit 0.47.0 或更高版本。游戏没有法语翻译包，请在 Exiled's Toolkit 的「Language」设置中选择法语。[/*]
[/list]

[h2]会用到什么[/h2]
通过 Steam 连接你和朋友的游戏，或者通过局域网或外网，使用端口 27960（可以修改）。加入时会收到主机存档的副本，和你自己的存档分开保存。点「显示外网地址」时会向 api.ipify.org 查询。朋友的角色，以及你从他们背包里取走的东西，保存在主机存档旁边的文件里。加入过的主机和它们的地址或 Steam ID 记在 BepInEx\config\multiplayer-recent.txt 里。同一台电脑上运行两个游戏时，第二个会在 AppData\LocalLow 里游戏原来的网页缓存文件夹旁边使用自己的缓存文件夹。密码以明文保存，请不要用你在别处用的密码。

[h2]卸载[/h2]
取消订阅，或从 BepInEx\plugins 中删除 Multiplayer.dll。你的存档保持原样。存档旁边的 .friends、.taken 和 .bad 文件，以及 BepInEx\config\multiplayer-recent.txt 也可以删掉。

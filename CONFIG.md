# Multiplayer settings

Settings live in `BepInEx\config\com.dev.survivallog.multiplayer.cfg`, created the first time the game starts with the mod. Change them in game on the Mod Manager's Mods screen, or edit the file while the game is closed. Delete the file to get the defaults back. The Multiplayer window changes some of them too: `Name`, `Port` and `Password` when you type in its boxes, `Address` when you join, and `Skin` when you pick one on the Skin tab.

## Local network

| Setting | Default | What it does |
| --- | --- | --- |
| `Address` | `127.0.0.1` | The last address you joined from the Join tab, which the tab shows the next time. It takes an IP address, a computer name, or either with `:port` on the end. `127.0.0.1` is this PC, for a second copy of the game on the same PC. |
| `Port` | `27960` | The port you host on, and the port a join uses when the address has none. A change while hosting applies the next time you host. Any value from `1024` to `65535`. |

## Player

| Setting | Default | What it does |
| --- | --- | --- |
| `Name` | blank | The name the host sees for you. Blank uses your Steam name, or your Windows user name without Steam. The host keeps your character under this name, so joining again with the same name gets the same character back. Up to 32 letters. |
| `ShareScreens` | `true` | Lets you use screens, storage and furniture in the host's game the way the host does, with each screen showing on your PC. The host has the setting too: when it's off on either side, a friend's screens stay closed and they get a message instead. A change applies right away. |
| `Rejoin` | `true` | When the connection to the host drops while you play, your game joins again by itself for up to a minute. Leaving, a kick or the host closing their game never rejoins. A change applies right away. |
| `NamePlates` | `true` | Shows a plate over each other player's character with their name, their Satiety, Morale, Stamina and Life, how many items are in their bag, and their ping. Satiety, Morale, Stamina or Life turns red at 20% or less. The ping turns yellow at 120 ms and red at 250 ms. A change applies right away. |
| `NamePlateSize` | `100` | How big the plates over other players' characters are, in percent of the normal size. A change applies right away. Any value from `50` to `200`. |
| `Skin` | `Ask` | How everyone sees your character while you host or play in a friend's world. `Default` keeps the look your character has. `Ask` keeps it too, and opens the Skin tab of the Multiplayer window the first time you join a friend after starting the game. The other values are the 16 people on the Skin tab, like `Veteran` or `PoliceOfficer`. Picking one on the Skin tab changes this setting. A change applies right away. |

## Hosting

| Setting | Default | What it does |
| --- | --- | --- |
| `MostFriends` | `3` | How many friends can be in your game at once. A change while hosting applies to the next friend who joins. Any value from `1` to `7`. |
| `FriendsChangeSpeed` | `true` | Lets friends use the speed buttons and the pause key in your game, and the speed changes for everyone. When this is off, only you can change the speed, and a friend who tries gets a message. A change while hosting applies at once. |
| `Password` | blank | The password friends type to join your game. Blank lets in your Steam friends and anyone who has your address. A change applies to the next friend who joins. It's kept in the settings file as plain text, so don't use one you use anywhere else. Up to 64 letters. |

## Controls

| Setting | Default | What it does |
| --- | --- | --- |
| `WindowKey` | `None` | The key that opens and closes the Multiplayer window, like the Multiplayer button on the title screen and in the pause menu. It does nothing while you type. `None` leaves it without a key. |

# 多人联机设置

设置保存在 `BepInEx\config\com.dev.survivallog.multiplayer.cfg`，第一次带着本模组启动游戏时生成。可以在游戏里的 Mod Manager「模组」页面修改，也可以在关闭游戏后编辑这个文件。删除这个文件即可恢复默认值。多人联机窗口也会修改其中几项：在输入框里填写时修改 `Name`、`Port` 和 `Password`，加入时修改 `Address`，在「外观」页选择外观时修改 `Skin`。

## 局域网

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `Address` | `127.0.0.1` | 你最后在「加入」页加入的地址，下次打开时会显示在那里。可以填 IP 地址、电脑名，或在后面加上 `:端口`。`127.0.0.1` 是这台电脑，用于同一台电脑上的第二个游戏。 |
| `Port` | `27960` | 你开主机使用的端口，也是地址里没有写端口时加入使用的端口。开主机时修改，会在下次开主机时生效。可以是 `1024` 到 `65535` 之间的任意值。 |

## 玩家

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `Name` | 空 | 主机看到的你的名字。留空则使用 Steam 名字，没有 Steam 时使用 Windows 用户名。主机按这个名字保留你的角色，用同一个名字再次加入会拿回同一个角色。最多 32 个字。 |
| `ShareScreens` | `true` | 让你像主机一样使用主机游戏里的界面、储物和家具，界面显示在你自己的电脑上。主机也有这个设置：任何一方关闭后，朋友的界面不会打开，改为显示一条提示。修改会立刻生效。 |
| `Rejoin` | `true` | 游戏中与主机的连接断开后，在一分钟内自动重新加入。自己离开、被踢出或主机关闭游戏时不会重新加入。修改会立刻生效。 |
| `NamePlates` | `true` | 在其他玩家的角色头顶显示一块名牌，上面有名字、「饱腹」「心态」「精力」「生命」、背包里的物品数量和延迟。这四项降到 20% 或更低时会变红。延迟到 120 毫秒变黄，到 250 毫秒变红。修改会立刻生效。 |
| `NamePlateSize` | `100` | 其他玩家头顶名牌的大小，为正常大小的百分比。修改会立刻生效。可以是 `50` 到 `200` 之间的任意值。 |
| `Skin` | `Ask` | 你开主机或在朋友的世界里玩时，所有人看到的你的角色外观。`Default` 保持角色原来的外观。`Ask` 也保持原来的外观，并在启动游戏后第一次加入朋友时打开多人联机窗口的「外观」页。其他值是「外观」页上的 16 个人，例如 `Veteran` 或 `PoliceOfficer`。在「外观」页里选择会修改这个设置。修改会立刻生效。 |

## 开主机

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `MostFriends` | `3` | 最多可以同时进入你的游戏的朋友数量。开主机时修改，会对下一个加入的朋友生效。可以是 `1` 到 `7` 之间的任意值。 |
| `FriendsChangeSpeed` | `true` | 允许朋友在你的游戏里使用速度按钮和暂停键，速度会对所有人一起改变。关闭后只有你可以调整速度，朋友尝试时会收到提示。开主机时修改会立刻生效。 |
| `Password` | 空 | 朋友加入你的游戏时需要输入的密码。留空则你的 Steam 好友和任何知道你地址的人都可以加入。修改后对下一个加入的朋友生效。密码以明文保存在设置文件里，请不要使用你在别处用的密码。最多 64 个字。 |

## 按键

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `WindowKey` | `None` | 打开和关闭多人联机窗口的按键，与标题画面和暂停菜单里的「多人联机」按钮相同。正在输入文字时不起作用。`None` 表示不绑定按键。 |

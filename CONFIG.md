# Multiplayer settings

Settings live in `BepInEx\config\com.dev.survivallog.multiplayer.cfg`, created the first time the game starts with the mod. Change them in game on the Mod Manager's Mods screen, or edit the file while the game is closed. Delete the file to get the defaults back.

## Local network

| Setting | Default | What it does |
| --- | --- | --- |
| `Address` | `127.0.0.1` | The IP address of the host to join. `127.0.0.1` is this PC, for a second copy of the game on the same PC. For a friend on your home network, use the address the host's "Hosting" message shows. Read each time you press Join by IP. |
| `Port` | `27960` | The port the host listens on, and the port Join by IP connects to. Both players need the same number. A change while hosting applies the next time you host. Any value from `1024` to `65535`. |

## Player

| Setting | Default | What it does |
| --- | --- | --- |
| `Name` | blank | The name the host sees for you. Blank uses your Windows user name. The host keeps your character under this name, so joining again with the same name gets the same character back. Up to 32 letters. Read each time you press Join by IP. |
| `ShareScreens` | `true` | Lets you use screens, storage and furniture in the host's game the way the host does, with each screen showing on your PC. The host has the setting too: when it's off on either side, a friend's screens stay closed and they get a message instead. A change applies right away. |

## Hosting

| Setting | Default | What it does |
| --- | --- | --- |
| `MostFriends` | `3` | How many friends can be in your game at once. A change while hosting applies at once to the next friend who joins. Any value from `1` to `7`. |
| `FriendsChangeSpeed` | `true` | Lets friends use the speed buttons and the pause key in your game, and the speed changes for everyone. When this is off, only you can change the speed, and a friend who tries gets a message. A change while hosting applies at once. |

# 多人联机设置

设置保存在 `BepInEx\config\com.dev.survivallog.multiplayer.cfg`，第一次带着本模组启动游戏时生成。可以在游戏里的 Mod Manager「模组」页面修改，也可以在关闭游戏后编辑这个文件。删除这个文件即可恢复默认值。

## 局域网

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `Address` | `127.0.0.1` | 要加入的主机的 IP 地址。`127.0.0.1` 是这台电脑，用于同一台电脑上的第二个游戏。要加入同一个家庭网络里的朋友，请填主机的「正在开主机」消息里显示的地址。每次按「通过 IP 加入」时读取。 |
| `Port` | `27960` | 主机监听的端口，也是「通过 IP 加入」连接的端口。双方需要填同一个数字。开主机时修改，会在下次开主机时生效。可以是 `1024` 到 `65535` 之间的任意值。 |

## 玩家

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `Name` | 空 | 主机看到的你的名字。留空则使用 Windows 用户名。主机按这个名字保留你的角色，用同一个名字再次加入会拿回同一个角色。最多 32 个字。每次按「通过 IP 加入」时读取。 |
| `ShareScreens` | `true` | 让你像主机一样使用主机游戏里的界面、储物和家具，界面显示在你自己的电脑上。主机也有这个设置：任何一方关闭后，朋友的界面不会打开，改为显示一条提示。修改会立刻生效。 |

## 开主机

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `MostFriends` | `3` | 最多可以同时进入你的游戏的朋友数量。开主机时修改，会立刻对下一个加入的朋友生效。可以是 `1` 到 `7` 之间的任意值。 |
| `FriendsChangeSpeed` | `true` | 允许朋友在你的游戏里使用速度按钮和暂停键，速度会对所有人一起改变。关闭后只有你可以调整速度，朋友尝试时会收到提示。开主机时修改会立刻生效。 |

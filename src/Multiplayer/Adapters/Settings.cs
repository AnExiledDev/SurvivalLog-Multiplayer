using System.Linq;
using BepInEx.Configuration;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>The mod's settings. Each one is read when it is used, so a change applies the next time it matters.</summary>
internal sealed class Settings
{
    private Settings(ConfigFile config)
    {
        Address = config.Bind("Local network", "Address", "127.0.0.1",
            "The last address you joined from the Join tab, which the tab shows the next time. It takes an IP address, a computer name, or either with :port on the end. 127.0.0.1 is this PC, for a second copy of the game on the same PC.\n" +
            "你最后在「加入」页加入的地址，下次打开时会显示在那里。可以填 IP 地址、电脑名，或在后面加上 :端口。127.0.0.1 是这台电脑，用于同一台电脑上的第二个游戏。");
        Port = config.Bind("Local network", "Port", 27960, new ConfigDescription(
            "The port you host on, and the port a join uses when the address has none. A change while hosting applies the next time you host.\n" +
            "你开主机使用的端口，也是地址里没有写端口时加入使用的端口。开主机时修改，会在下次开主机时生效。",
            new AcceptableValueRange<int>(1024, 65535)));
        Name = config.Bind("Player", "Name", "",
            "The name the host sees for you. Empty uses your Steam name, or your Windows user name without Steam. The host keeps your character under this name, so joining again with the same name gets the same character back.\n" +
            "主机看到的你的名字。留空则使用 Steam 名字，没有 Steam 时使用 Windows 用户名。主机按这个名字保留你的角色，用同一个名字再次加入会拿回同一个角色。");
        ShareScreens = config.Bind("Player", "ShareScreens", true,
            "Lets friends open screens, boxes and furniture in the host's game the way the host does, each on their PC. When this is off for the host or the friend, the friend's screens stay closed and they get a message instead. Applies right away.\n" +
            "让朋友像主机一样在主机的游戏里打开界面、箱子和家具，各自显示在自己的电脑上。主机或朋友任何一方关闭后，朋友的界面不会打开，改为显示一条提示。立即生效。");
        Rejoin = config.Bind("Player", "Rejoin", true,
            "When the connection to the host drops while you play, your game joins again by itself for up to a minute. Leaving, a kick or the host closing their game never rejoins. Applies right away.\n" +
            "游戏中与主机的连接断开后，在一分钟内自动重新加入。自己离开、被踢出或主机关闭游戏时不会重新加入。立即生效。");
        NamePlates = config.Bind("Player", "NamePlates", true,
            "Shows a plate over each other player's character with their name, their Satiety, Morale, Stamina and Life, how many items are in their bag, and their ping. Satiety, Morale, Stamina or Life turns red when it is low, and the ping turns yellow at 120 ms and red at 250 ms. Applies right away.\n" +
            "在其他玩家的角色头顶显示一块名牌，上面有名字、「饱腹」「心态」「精力」「生命」、背包里的物品数量和延迟。这四项偏低时会变红；延迟到 120 毫秒变黄，到 250 毫秒变红。立即生效。");
        NamePlateSize = config.Bind("Player", "NamePlateSize", 100, new ConfigDescription(
            "How big the plates over other players' characters are, in percent of the normal size. Applies right away.\n" +
            "其他玩家头顶名牌的大小，为正常大小的百分比。立即生效。",
            new AcceptableValueRange<int>(50, 200)));
        Skin = config.Bind("Player", "Skin", Skins.AskKey, new ConfigDescription(
            "How your character looks in a multiplayer game, to everyone in it. Default keeps the look your character has. Ask opens the Skin tab of the Multiplayer window the first time you join a friend after starting the game, and keeps your look until you pick one. You can also pick one on the Skin tab. Applies right away.\n" +
            "你的角色在多人联机游戏中的外观，所有人都能看到。Default 保持角色原来的外观。Ask 会在每次启动游戏后第一次加入朋友时打开多人联机窗口的「外观」页，选好之前保持原来的外观。也可以在「外观」页里选择。立即生效。",
            new AcceptableValueList<string>(Skins.SettingValues.ToArray())));
        MostFriends = config.Bind("Hosting", "MostFriends", 3, new ConfigDescription(
            "How many friends can be in your game at once.\n最多可以同时进入你的游戏的朋友数量。",
            new AcceptableValueRange<int>(1, 7)));
        FriendsChangeSpeed = config.Bind("Hosting", "FriendsChangeSpeed", true,
            "Lets friends use the speed buttons and the pause key in your game. When this is off, only you can change the speed.\n" +
            "允许朋友在你的游戏里使用速度按钮和暂停键。关闭后只有你可以调整速度。");
        Password = config.Bind("Hosting", "Password", "",
            "The password friends type to join your game. Empty lets in your Steam friends and anyone who has your address. A change applies to the next friend who joins. It is kept in this file as plain text, so don't use one you use anywhere else.\n" +
            "朋友加入你的游戏时需要输入的密码。留空则你的 Steam 好友和任何知道你地址的人都可以加入。修改后对下一个加入的朋友生效。密码以明文保存在这个文件里，请不要使用你在别处用的密码。");
        WindowKey = config.Bind("Controls", "WindowKey", KeyCode.None,
            "The key that opens and closes the Multiplayer window, like the Multiplayer button on the title screen and in the pause menu. It does nothing while you type. None leaves it without a key.\n" +
            "打开和关闭多人联机窗口的按键，与标题画面和暂停菜单里的「多人联机」按钮相同。正在输入文字时不起作用。None 表示不绑定按键。");
    }

    public ConfigEntry<string> Address { get; }

    public ConfigEntry<int> Port { get; }

    public ConfigEntry<string> Name { get; }

    public ConfigEntry<bool> ShareScreens { get; }

    public ConfigEntry<bool> Rejoin { get; }

    public ConfigEntry<bool> NamePlates { get; }

    public ConfigEntry<int> NamePlateSize { get; }

    /// <summary>A key of <see cref="Skins.All"/>, <see cref="Skins.DefaultKey"/> or <see cref="Skins.AskKey"/>.</summary>
    public ConfigEntry<string> Skin { get; }

    public ConfigEntry<int> MostFriends { get; }

    public ConfigEntry<bool> FriendsChangeSpeed { get; }

    public ConfigEntry<string> Password { get; }

    public ConfigEntry<KeyCode> WindowKey { get; }

    public static Settings Bind(ConfigFile config) => new(config);
}

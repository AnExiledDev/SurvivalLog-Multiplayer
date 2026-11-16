using BepInEx.Configuration;

namespace Multiplayer.Adapters;

/// <summary>The mod's settings. Each one is read when it is used, so a change applies the next time it matters.</summary>
internal sealed class Settings
{
    private Settings(ConfigEntry<string> address, ConfigEntry<int> port, ConfigEntry<string> name, ConfigEntry<int> mostFriends, ConfigEntry<bool> friendsChangeSpeed,
        ConfigEntry<bool> shareScreens)
    {
        Address = address;
        Port = port;
        Name = name;
        MostFriends = mostFriends;
        FriendsChangeSpeed = friendsChangeSpeed;
        ShareScreens = shareScreens;
    }

    public ConfigEntry<string> Address { get; }

    public ConfigEntry<int> Port { get; }

    public ConfigEntry<string> Name { get; }

    public ConfigEntry<int> MostFriends { get; }

    public ConfigEntry<bool> FriendsChangeSpeed { get; }

    public ConfigEntry<bool> ShareScreens { get; }

    public static Settings Bind(ConfigFile config) => new(
        config.Bind("Local network", "Address", "127.0.0.1",
            "The IP address of the host to join. 127.0.0.1 is this PC, for a second copy of the game on the same PC.\n要加入的主机的 IP 地址。127.0.0.1 是这台电脑，用于同一台电脑上的第二个游戏。"),
        config.Bind("Local network", "Port", 27960, new ConfigDescription(
            "The port the host listens on, and the port Join connects to. Both players need the same number. A change while hosting applies the next time you host.\n主机监听的端口，也是加入时连接的端口。双方需要填同一个数字。开主机时修改，会在下次开主机时生效。",
            new AcceptableValueRange<int>(1024, 65535))),
        config.Bind("Player", "Name", "",
            "The name the host sees for you. Empty uses your Windows user name. The host keeps your character under this name, so joining again with the same name gets the same character back.\n主机看到的你的名字。留空则使用 Windows 用户名。主机按这个名字保留你的角色，用同一个名字再次加入会拿回同一个角色。"),
        config.Bind("Hosting", "MostFriends", 3, new ConfigDescription(
            "How many friends can be in your game at once.\n最多可以同时进入你的游戏的朋友数量。",
            new AcceptableValueRange<int>(1, 7))),
        config.Bind("Hosting", "FriendsChangeSpeed", true,
            "Lets friends use the speed buttons and the pause key in your game. When this is off, only you can change the speed.\n允许朋友在你的游戏里使用速度按钮和暂停键。关闭后只有你可以调整速度。"),
        config.Bind("Player", "ShareScreens", true,
            "Lets friends open screens, boxes and furniture in the host's game the way the host does, each on their PC. When this is off for the host or the friend, the friend's screens stay closed and they get a message instead. Applies right away.\n让朋友像主机一样在主机的游戏里打开界面、箱子和家具，各自显示在自己的电脑上。主机或朋友任何一方关闭后，朋友的界面不会打开，改为显示一条提示。立即生效。"));
}

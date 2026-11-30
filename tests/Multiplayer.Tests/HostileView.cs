using Multiplayer.Core;

namespace Multiplayer.Tests;

/// <summary>
/// Window views with <see cref="Text"/> in every field a player or another mod can fill: Steam names, typed names and
/// addresses, mod names and versions, item names. The window must show it as text and never run it.
/// </summary>
internal static class HostileView
{
    /// <summary>
    /// Closes the script tag the view goes into and opens a tag of its own. The quotes break out of an attribute, and
    /// U+2028 ends a line of JavaScript in older engines.
    /// </summary>
    public const string Text = "a\"b'c</script><x-evil onerror=alert(1)>\u2028\u2029&amp;";

    private const ulong Friend = 76561198000000001;

    public static WindowView Of(WindowTab tab, WindowRole role, JoinProgress? progress = null) => new(
        tab,
        role,
        IsChinese: false,
        Hotkey: "F7",
        new HostPanel(true, Text, 27960, new[] { Text }, new PublicAddress.Found(Text), Text, HasSteam: true, Friends: 1, MostFriends: 3),
        new JoinPanel(
            Text,
            Text,
            new[] { new RecentHost(Text, Text), RecentHost.Steam(Friend, Text) },
            HasSteam: true,
            new[] { new SteamHostRow(Friend, Text, null, IsSameVersion: false, Text) },
            progress,
            Text),
        new[]
        {
            new PlayerRow(Friend, Text, IsHost: false, IsMe: false, PingMs: 48, Text, PlayerState.Playing, 1, null, Mods()),
            new PlayerRow(Friend + 1, Text, IsHost: false, IsMe: false, PingMs: null, Text, PlayerState.Joining, 0.5f, null, null),
        },
        new BagsPanel(
            new[] { new BagFriendRow(Text, BagFriendState.Saved, 2) },
            new OpenBag(Text, BagFriendState.Saved, new[] { new BagItemRow(new BagItem.Kept(1), 1001, Text, 2, null) }),
            new[] { new BagTarget(-1, Text, IsMe: true), new BagTarget(42, Text, IsMe: false) }),
        new SkinPanel(Skins.Normal, IsAsking: true, new[] { new SkinOption(1003, Text), new SkinOption(1004, Text) }));

    private static ModDiff Mods() => new(
        new[] { new ModEntry("mine", Text, Text) },
        new[] { new ModEntry("theirs", Text, Text) },
        new[] { new VersionGap(new ModEntry("both", Text, Text), new ModEntry("both", Text, Text + "2")) });
}

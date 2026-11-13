using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostsTests
{
    private const uint ThisGame = 1000;
    private const uint OtherGame = 730;

    [Fact]
    public void Only_friends_in_this_game_who_are_hosting_can_be_joined()
    {
        var friends = new[]
        {
            new SteamFriend(1, "Hosting here", ThisGame, "0.3.0"),
            new SteamFriend(2, "Playing here", ThisGame, ""),
            new SteamFriend(3, "Hosting elsewhere", OtherGame, "0.3.0"),
            new SteamFriend(4, "Offline", 0, ""),
        };

        Assert.Equal(new[] { 1UL }, Hosts.Joinable(friends, ThisGame).Select(f => f.Player));
    }

    [Fact]
    public void Hosts_are_listed_by_name_whatever_the_case()
    {
        var friends = new[]
        {
            new SteamFriend(1, "zed", ThisGame, "0.3.0"),
            new SteamFriend(2, "Amy", ThisGame, "0.3.0"),
            new SteamFriend(3, "bob", ThisGame, "0.3.0"),
        };

        Assert.Equal(new[] { "Amy", "bob", "zed" }, Hosts.Joinable(friends, ThisGame).Select(f => f.Name));
    }

    [Fact]
    public void A_host_on_another_mod_version_is_still_listed_so_the_friend_hears_why_it_refuses()
    {
        var friends = new[] { new SteamFriend(1, "Old", ThisGame, "0.1.0") };

        Assert.Single(Hosts.Joinable(friends, ThisGame));
    }

    [Fact]
    public void Everyone_in_this_game_might_join_whether_or_not_they_host()
    {
        var friends = new[]
        {
            new SteamFriend(1, "Hosting here", ThisGame, "0.3.0"),
            new SteamFriend(2, "Playing here", ThisGame, ""),
            new SteamFriend(3, "Elsewhere", OtherGame, ""),
        };

        Assert.Equal(new[] { 1UL, 2UL }, Hosts.MightJoin(friends, ThisGame));
    }
}

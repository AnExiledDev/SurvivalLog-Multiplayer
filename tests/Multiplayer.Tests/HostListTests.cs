using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostListTests
{
    private readonly FakeSteam _steam = new();

    private void Hosting(ulong player, string name, string modVersion = "0.5.0") => _steam.SteamFriends.Add(new SteamFriend(player, name, _steam.App, modVersion));

    [Fact]
    public void The_first_frame_lists_the_hosts_and_says_the_list_changed()
    {
        Hosting(1, "Ann");
        _steam.SteamFriends.Add(new SteamFriend(2, "Bob", _steam.App, ""));

        var list = new HostList(_steam, now: 0);

        Assert.True(list.Frame(0));
        Assert.Equal(new[] { 1UL }, list.Joinable.Select(h => h.Player));
    }

    [Fact]
    public void Steam_is_read_again_every_five_seconds_not_every_frame()
    {
        var list = new HostList(_steam, now: 0);

        for (var tenth = 0; tenth < 10 * HostList.ReadSeconds; tenth++) list.Frame(tenth / 10.0);

        Assert.Equal(1, _steam.FriendReads);

        list.Frame(HostList.ReadSeconds);

        Assert.Equal(2, _steam.FriendReads);
    }

    [Fact]
    public void A_read_that_fails_waits_five_seconds_like_one_that_works()
    {
        var list = new HostList(_steam, now: 0);
        _steam.FriendsFail = new InvalidOperationException("Steam broke");

        Assert.Throws<InvalidOperationException>(() => list.Frame(0));

        for (var tenth = 1; tenth < 10 * HostList.ReadSeconds; tenth++) list.Frame(tenth / 10.0);

        Assert.Equal(1, _steam.FriendReads);

        _steam.FriendsFail = null;
        Hosting(1, "Ann");

        Assert.True(list.Frame(HostList.ReadSeconds));
        Assert.Single(list.Joinable);
    }

    [Fact]
    public void A_friend_who_starts_hosting_shows_up_on_the_next_read()
    {
        var list = new HostList(_steam, now: 0);

        list.Frame(0);
        Hosting(1, "Ann");

        Assert.False(list.Frame(1));
        Assert.Empty(list.Joinable);

        Assert.True(list.Frame(HostList.ReadSeconds));
        Assert.Single(list.Joinable);
    }

    [Fact]
    public void A_read_that_finds_the_same_hosts_says_nothing_changed()
    {
        Hosting(1, "Ann");

        var list = new HostList(_steam, now: 0);

        list.Frame(0);

        Assert.False(list.Frame(HostList.ReadSeconds));
    }

    [Fact]
    public void A_host_who_stops_or_changes_version_changes_the_list()
    {
        Hosting(1, "Ann");
        Hosting(2, "Bob");

        var list = new HostList(_steam, now: 0);

        list.Frame(0);
        _steam.SteamFriends.RemoveAll(f => f.Player == 2);

        Assert.True(list.Frame(HostList.ReadSeconds));
        Assert.Equal(new[] { "Ann" }, list.Joinable.Select(h => h.Name));

        _steam.SteamFriends[0] = _steam.SteamFriends[0] with { Hosting = "0.6.0" };

        Assert.True(list.Frame(2 * HostList.ReadSeconds));
        Assert.Equal("0.6.0", Assert.Single(list.Joinable).Hosting);
    }
}

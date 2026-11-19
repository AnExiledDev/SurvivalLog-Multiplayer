using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostingTests
{
    private const string ModVersion = "0.4.0";
    private const string GameBuild = "1.1.21271";
    private const ulong Ann = 76561198000000001;
    private const ulong Bob = 76561198000000002;

    private readonly FakeHostLink _link = new();
    private readonly FakeHostGame _game = new();

    private Hosting Host(double now = 0) => new(_link, new HostSession(_link, _game, ModVersion, GameBuild, mostFriends: 3, now), ModVersion, now);

    private void InGame(ulong player, string name) => _link.SteamFriends.Add(new SteamFriend(player, name, _link.App, ""));

    private static Hello HelloFrom(string name) => new(ModVersion, GameBuild, name);

    /// <summary>Runs frames 1/60 of a second apart from <paramref name="from"/> up to <paramref name="to"/>.</summary>
    private static void Frames(Hosting host, double from, double to)
    {
        for (var now = from; now <= to; now += 1.0 / 60) host.Frame(now);
    }

    [Fact]
    public void Hosting_shows_the_mod_version_to_friends_and_stopping_clears_it()
    {
        var host = Host();

        Assert.Equal(ModVersion, _link.Hosting);

        host.Stop();

        Assert.Equal("", _link.Hosting);
    }

    [Fact]
    public void A_friend_in_this_game_is_let_in_and_welcomed_the_frame_their_hello_arrives()
    {
        InGame(Ann, "Ann");
        var host = Host();
        _link.Arrive(Ann, HelloFrom("Ann"));

        host.Frame(0);

        Assert.Single(_link.Out.To<Welcome>(Ann));
    }

    [Fact]
    public void A_friend_who_writes_after_hosting_started_is_let_in_within_a_second()
    {
        InGame(Ann, "Ann");
        var host = Host();
        Frames(host, 0, 2);

        _link.Arrive(Ann, HelloFrom("Ann"));
        Frames(host, 2.01, 3.01);

        Assert.Single(_link.Out.To<Welcome>(Ann));
    }

    [Fact]
    public void Someone_not_in_this_game_is_never_let_in()
    {
        _link.SteamFriends.Add(new SteamFriend(Bob, "Bob", 730, ""));
        var host = Host();
        _link.Arrive(Bob, HelloFrom("Bob"));

        Frames(host, 0, 3);

        Assert.Empty(_link.Out.To<Welcome>(Bob));
        Assert.Empty(host.Session.Friends);
    }

    [Fact]
    public void The_friends_list_is_read_every_five_seconds_not_every_frame()
    {
        var host = Host();

        Frames(host, 0, 4.9);
        Assert.Equal(1, _link.FriendReads);

        Frames(host, 5, 5.1);
        Assert.Equal(2, _link.FriendReads);
    }

    [Fact]
    public void A_friends_read_that_fails_waits_five_seconds_and_friends_are_still_let_in_meanwhile()
    {
        InGame(Ann, "Ann");
        var host = Host();
        host.Frame(0);

        _link.FriendsFail = new InvalidOperationException("Steam broke");
        Assert.Throws<InvalidOperationException>(() => host.Frame(5));

        _link.Arrive(Ann, HelloFrom("Ann"));
        Frames(host, 5.01, 6.5);

        Assert.Equal(2, _link.FriendReads);
        Assert.Single(_link.Out.To<Welcome>(Ann));
    }

    [Fact]
    public void A_friend_who_starts_the_game_after_hosting_started_can_still_join()
    {
        var host = Host();
        Frames(host, 0, 1);

        InGame(Ann, "Ann");
        _link.Arrive(Ann, HelloFrom("Ann"));
        Frames(host, 1.01, 6.5);

        Assert.Single(_link.Out.To<Welcome>(Ann));
    }

    [Fact]
    public void A_long_frame_does_not_drop_a_friend_whose_ping_arrived_in_it()
    {
        InGame(Ann, "Ann");
        var host = Host();
        _link.Arrive(Ann, HelloFrom("Ann"));
        host.Frame(0);

        _link.Arrive(Ann, new Ping(1));
        host.Frame(HostSession.SilentSeconds + 10);

        Assert.Single(host.Session.Friends);
    }

    [Fact]
    public void Stopping_says_goodbye_to_every_friend()
    {
        InGame(Ann, "Ann");
        var host = Host();
        _link.Arrive(Ann, HelloFrom("Ann"));
        host.Frame(0);

        host.Stop();

        Assert.Single(_link.Out.To<Bye>(Ann));
    }
}

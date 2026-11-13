using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A host and a friend talking through fake links, the way two games would over Steam.</summary>
public class JoinFlowTests
{
    private const ulong HostId = 76561198000000009;
    private const ulong AnnId = 76561198000000001;

    private readonly FakeLink _toFriend = new();
    private readonly FakeLink _toHost = new();
    private readonly FakeHostGame _hostGame = new();
    private readonly FakeFriendGame _friendGame = new();

    /// <summary>Hands over everything each side sent, then ticks both, until neither has anything left to say.</summary>
    private static void Pump(HostSession host, FriendSession friend, FakeLink toFriend, FakeLink toHost, double now)
    {
        for (var round = 0; round < 100; round++)
        {
            var forHost = toHost.Take();
            var forFriend = toFriend.Take();

            if (forHost.Count == 0 && forFriend.Count == 0 && round > 0) return;

            foreach (var sent in forHost) host.Heard(AnnId, sent.Bytes, now);
            foreach (var sent in forFriend) friend.Heard(HostId, sent.Bytes, now);

            host.Tick(now);
            friend.Tick(now);
        }

        throw new InvalidOperationException("the two sides never went quiet");
    }

    [Fact]
    public void A_friend_joins_gets_the_hosts_save_and_sees_the_hosts_characters_move()
    {
        var host = new HostSession(_toFriend, _hostGame, "0.2.0", "1.1.21271", mostFriends: 3, now: 1000);
        var friend = new FriendSession(_toHost, _friendGame, HostId, new Hello("0.2.0", "1.1.21271", "Ann"), now: 1000);
        _friendGame.OnLoad = friend.Loaded;

        Pump(host, friend, _toFriend, _toHost, now: 1000);
        var pose = new Pose(4, 0, 9, 0, 0, 0, 1);
        host.ToEveryone(new Poses(host.HostMs(1000.5), new[] { new AgentPose(42, 0, pose) }), isReliable: false);
        Pump(host, friend, _toFriend, _toHost, now: 1000.5);

        Assert.Equal(FriendState.Playing, friend.State);
        Assert.Equal(_hostGame.SaveBytes, Assert.Single(_friendGame.Loads).Save);
        Assert.Equal(_hostGame.Bodies[AnnId], friend.Body);
        Assert.Equal(new Placed(0, pose), friend.World.Track(42)?.At(0.5));
    }

    [Fact]
    public void A_friend_on_another_version_is_told_why_and_the_host_keeps_no_trace_of_them()
    {
        var host = new HostSession(_toFriend, _hostGame, "0.2.0", "1.1.21271", mostFriends: 3, now: 1000);
        var friend = new FriendSession(_toHost, _friendGame, HostId, new Hello("0.1.0", "1.1.21271", "Ann"), now: 1000);

        Pump(host, friend, _toFriend, _toHost, now: 1000);

        Assert.Equal(EndReason.Refused, friend.Ended);
        Assert.Equal(new Refuse(RefuseReason.DifferentModVersion, "0.2.0"), friend.Refusal);
        Assert.Empty(host.Friends);
    }

    [Fact]
    public void A_friend_quitting_frees_their_character_on_the_host()
    {
        var host = new HostSession(_toFriend, _hostGame, "0.2.0", "1.1.21271", mostFriends: 3, now: 1000);
        var friend = new FriendSession(_toHost, _friendGame, HostId, new Hello("0.2.0", "1.1.21271", "Ann"), now: 1000);
        _friendGame.OnLoad = friend.Loaded;
        Pump(host, friend, _toFriend, _toHost, now: 1000);

        friend.Quit();
        Pump(host, friend, _toFriend, _toHost, now: 1001);

        Assert.Empty(host.Friends);
        Assert.Equal(new[] { _hostGame.Bodies[AnnId] }, _hostGame.LeftBodies);
    }
}

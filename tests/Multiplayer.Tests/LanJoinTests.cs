using System.Diagnostics;
using System.Net;
using Multiplayer.Adapters;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A whole join over a real local connection: what two copies of the game on one PC do.</summary>
public sealed class LanJoinTests : IDisposable
{
    private const string ModVersion = "0.6.0";
    private const string GameBuild = "1.1.21271";

    private readonly FakeHostGame _hostGame = new();
    private readonly FakeFriendGame _friendGame = new();
    private readonly LanHost _hostLink = LanHost.Open(0, out _)!;
    private readonly LanFriend _friendLink;
    private readonly DirectHosting _host;
    private readonly Visiting _friend;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public LanJoinTests()
    {
        _friendLink = new LanFriend(IPAddress.Loopback, _hostLink.Port);
        _host = new DirectHosting(_hostLink, new HostSession(_hostLink, _hostGame, ModVersion, GameBuild, mostFriends: 3, Now()));
        _friend = new Visiting(_friendLink, new FriendSession(_friendLink, _friendGame, LanFriend.Host, new Hello(ModVersion, GameBuild, "Ann"), Now()));
    }

    public void Dispose()
    {
        _friendLink.Dispose();
        _hostLink.Dispose();
    }

    private double Now() => _clock.Elapsed.TotalSeconds;

    private void FramesUntil(Func<bool> isDone)
    {
        var started = Now();

        while (!isDone())
        {
            Assert.True(Now() - started < 5, "the join didn't finish in time");

            _host.Frame(Now());
            _friend.Frame(Now());
            Thread.Sleep(2);
        }
    }

    [Fact]
    public void A_friend_joins_gets_the_whole_save_and_their_character_then_their_orders_reach_the_host()
    {
        var walk = new QueueAction(1, -1, new Pose(2, 0, 3, 0, 0, 0, 1));

        FramesUntil(() => _friendGame.Loads.Count == 1);
        _friend.Session.Loaded();
        FramesUntil(() => _friend.Session.World.TakeNewBodies() is { Count: > 0 });
        _friend.Session.SendOrders(new Order[] { walk, new StartQueued() });
        FramesUntil(() => _hostGame.Ordered.Count == 2);

        var body = _hostGame.Bodies[1];
        Assert.Equal(_hostGame.SaveBytes, _friendGame.Loads[0].Save);
        Assert.Equal(body, _friendGame.Loads[0].Body);
        Assert.Equal(new (long, Order)[] { (body, walk), (body, new StartQueued()) }, _hostGame.Ordered);
    }

    [Fact]
    public void Stopping_hosting_ends_the_friends_session_as_the_host_leaving()
    {
        FramesUntil(() => _friendGame.Loads.Count == 1);
        _host.Stop();
        _hostLink.Dispose();
        FramesUntil(() => _friend.Session.State == FriendState.Ended);

        Assert.Equal(EndReason.HostLeft, _friend.Session.Ended);
    }

    [Fact]
    public void A_friend_quitting_is_removed_from_the_host()
    {
        FramesUntil(() => _friendGame.Loads.Count == 1);
        _friend.Session.Quit();
        _friendLink.Dispose();
        FramesUntil(() => _host.Session.Friends.Count == 0);

        Assert.Equal(new[] { _hostGame.Bodies[1] }, _hostGame.LeftBodies);
    }
}

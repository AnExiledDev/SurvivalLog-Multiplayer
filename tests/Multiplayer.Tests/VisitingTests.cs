using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class VisitingTests
{
    private const ulong HostId = 76561198000000009;
    private const long Body = 101;

    private static readonly Hello Hello = new("0.5.0", "1.1.21271", "Ann");
    private static readonly byte[] SaveBytes = Enumerable.Range(0, 70_000).Select(i => (byte)(i * 5)).ToArray();

    private readonly FakeSteam _steam = new();
    private readonly FakeFriendGame _game = new();

    private Visiting Visit(double now = 0) => new(_steam, new FriendSession(_steam, _game, HostId, Hello, now));

    private void HostSendsTheSave()
    {
        _steam.Arrive(HostId, new Welcome(Body, SaveBytes.Length, Joining.Hash(SaveBytes)));

        foreach (var chunk in Joining.Split(SaveBytes)) _steam.Arrive(HostId, chunk);
    }

    [Fact]
    public void What_the_host_sends_reaches_the_session_and_the_save_reaches_the_game()
    {
        var visit = Visit();

        HostSendsTheSave();
        visit.Frame(0.1);

        var load = Assert.Single(_game.Loads);
        Assert.Equal(SaveBytes, load.Save);
        Assert.Equal(Body, load.Body);
        Assert.Equal(FriendState.Loading, visit.Session.State);
    }

    [Fact]
    public void A_long_frame_does_not_make_a_host_whose_messages_wait_look_silent()
    {
        var visit = Visit();

        HostSendsTheSave();
        visit.Frame(0.1);

        // Loading the save held the game up past the silent limit, and the host's pong came in meanwhile.
        _steam.Arrive(HostId, new Pong(0));
        visit.Frame(0.1 + FriendSession.SilentSeconds + 5);

        Assert.NotEqual(FriendState.Ended, visit.Session.State);
    }

    [Fact]
    public void A_host_that_really_went_quiet_ends_the_visit()
    {
        var visit = Visit();

        visit.Frame(FriendSession.SilentSeconds + 1);

        Assert.Equal(EndReason.HostSilent, visit.Session.Ended);
    }

    [Fact]
    public void What_the_last_host_left_waiting_does_not_end_the_next_join()
    {
        // The last host kicked the player and said goodbye after the player had already left that join.
        _steam.Arrive(HostId, new Kick());
        _steam.Arrive(HostId, new Bye());

        var dropped = Visiting.DropWaiting(_steam);
        var visit = Visit(1);

        visit.Frame(1.1);

        Assert.Equal(2, dropped);
        Assert.Null(visit.Session.Ended);
        Assert.NotEqual(FriendState.Ended, visit.Session.State);
    }

    [Fact]
    public void Without_dropping_them_the_old_messages_end_the_next_join()
    {
        // Shows what the drop guards against, so the test above can't pass for some other reason.
        _steam.Arrive(HostId, new Kick());

        var visit = Visit(1);

        visit.Frame(1.1);

        Assert.Equal(FriendState.Ended, visit.Session.State);
    }

    [Fact]
    public void Each_frame_pings_the_host_once_a_second()
    {
        var visit = Visit();

        _steam.Out.Take();

        for (var tenth = 0; tenth <= 30; tenth++) visit.Frame(tenth / 10.0);

        Assert.Equal(3, _steam.Out.To<Ping>(HostId).Count);
    }
}

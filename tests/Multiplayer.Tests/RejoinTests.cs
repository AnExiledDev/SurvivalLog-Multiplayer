using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class RejoinTests
{
    [Fact]
    public void A_silent_host_while_playing_is_a_drop()
    {
        Assert.True(Rejoin.IsDrop(EndReason.HostSilent, wasPlaying: true, isCutOff: false));
    }

    [Fact]
    public void A_broken_connection_while_playing_is_a_drop()
    {
        Assert.True(Rejoin.IsDrop(EndReason.HostLeft, wasPlaying: true, isCutOff: true));
    }

    [Fact]
    public void A_host_that_said_goodbye_is_not_a_drop()
    {
        Assert.False(Rejoin.IsDrop(EndReason.HostLeft, wasPlaying: true, isCutOff: false));
    }

    [Theory]
    [InlineData(EndReason.Kicked)]
    [InlineData(EndReason.Quit)]
    [InlineData(EndReason.Refused)]
    [InlineData(EndReason.HostMoved)]
    public void Being_sent_away_or_leaving_is_not_a_drop(EndReason ended)
    {
        Assert.False(Rejoin.IsDrop(ended, wasPlaying: true, isCutOff: true));
    }

    [Fact]
    public void Losing_a_host_before_playing_is_not_a_drop()
    {
        Assert.False(Rejoin.IsDrop(EndReason.HostSilent, wasPlaying: false, isCutOff: true));
    }

    [Fact]
    public void A_name_still_taken_by_the_dropped_friend_is_tried_again()
    {
        Assert.True(Rejoin.IsWorthAnother(EndReason.Refused, RefuseReason.NameTaken, gotAnswer: true));
    }

    [Theory]
    [InlineData(RefuseReason.WrongPassword)]
    [InlineData(RefuseReason.Full)]
    [InlineData(RefuseReason.DifferentModVersion)]
    public void Being_turned_away_for_good_stops_the_tries(RefuseReason reason)
    {
        Assert.False(Rejoin.IsWorthAnother(EndReason.Refused, reason, gotAnswer: true));
    }

    [Fact]
    public void A_host_that_never_answered_is_tried_again()
    {
        Assert.True(Rejoin.IsWorthAnother(EndReason.HostLeft, null, gotAnswer: false));
        Assert.True(Rejoin.IsWorthAnother(EndReason.HostSilent, null, gotAnswer: false));
    }

    [Fact]
    public void A_host_that_answered_then_left_is_not_tried_again()
    {
        Assert.False(Rejoin.IsWorthAnother(EndReason.HostLeft, null, gotAnswer: true));
        Assert.False(Rejoin.IsWorthAnother(EndReason.Kicked, null, gotAnswer: true));
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TalentTargetsTests
{
    private const long Host = 1;
    private const long Anker = 2;

    [Fact]
    public void A_talent_a_friend_buys_while_seated_goes_to_the_friend()
    {
        Assert.Equal(Anker, TalentTargets.For(heard: Host, seat: Anker, isSeatFriend: true));
    }

    [Fact]
    public void A_talent_the_host_buys_stays_with_the_host()
    {
        Assert.Null(TalentTargets.For(heard: Host, seat: Host, isSeatFriend: false));
    }

    [Fact]
    public void With_nobody_in_the_seat_the_character_that_heard_it_keeps_it()
    {
        Assert.Null(TalentTargets.For(heard: Host, seat: 0, isSeatFriend: false));
    }

    [Fact]
    public void A_friend_character_hearing_a_change_while_the_host_is_seated_keeps_it()
    {
        Assert.Null(TalentTargets.For(heard: Anker, seat: Host, isSeatFriend: false));
    }

    [Fact]
    public void The_friend_character_itself_takes_the_change_once_it_is_sent_there()
    {
        Assert.Null(TalentTargets.For(heard: Anker, seat: Anker, isSeatFriend: true));
    }
}

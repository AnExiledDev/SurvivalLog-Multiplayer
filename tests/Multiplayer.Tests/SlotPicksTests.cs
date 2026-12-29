using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class SlotPicksTests
{
    [Fact]
    public void A_square_a_friend_sent_twice_is_bought_once()
    {
        Assert.Equal(new[] { "Tower_R1_03", "Tower_R2_11" }, SlotPicks.ToBuy(new[] { "Tower_R1_03", "Tower_R2_11", "Tower_R1_03" }));
    }

    [Fact]
    public void The_host_keeps_every_pick_nobody_bought()
    {
        var open = new HashSet<string> { "Tower_R1_03" };

        Assert.Equal(new[] { "Tower_R1_04" }, SlotPicks.StillPicked(new[] { "Tower_R1_03", "Tower_R1_04" }, open.Contains));
    }

    [Fact]
    public void A_buy_that_opened_nothing_leaves_the_hosts_picks_alone()
    {
        Assert.Equal(new[] { "Tower_R1_03", "Tower_R1_04" }, SlotPicks.StillPicked(new[] { "Tower_R1_03", "Tower_R1_04" }, _ => false));
    }
}

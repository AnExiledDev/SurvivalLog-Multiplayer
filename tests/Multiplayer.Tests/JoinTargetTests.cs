using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class JoinTargetTests
{
    [Fact]
    public void A_recent_Steam_host_joins_over_Steam()
    {
        var target = JoinTarget.From(RecentHost.Steam(76561198000000001, "Ann"), 27960);

        Assert.Equal(new JoinTarget.Steam(76561198000000001, "Ann"), target);
    }

    [Fact]
    public void A_recent_address_joins_by_address()
    {
        var target = JoinTarget.From(new RecentHost("10.0.0.5:30000", "Ann"), 27960);

        Assert.Equal(new JoinTarget.Lan(new HostAddress("10.0.0.5", 30000)), target);
    }

    [Fact]
    public void A_recent_address_that_no_longer_reads_is_skipped()
    {
        Assert.Null(JoinTarget.From(new RecentHost("not an address at all", "Ann"), 27960));
    }

    [Fact]
    public void A_host_reached_by_address_goes_back_on_the_list_the_same_way()
    {
        var target = new JoinTarget.Lan(new HostAddress("10.0.0.5", 30000));

        Assert.Equal(target, JoinTarget.From(target.Recent("Ann"), 27960));
    }

    [Fact]
    public void A_Steam_host_keeps_its_Steam_name_when_the_game_gave_none()
    {
        var target = new JoinTarget.Steam(76561198000000001, "Ann");

        Assert.Equal("Ann", target.Recent("").Name);
        Assert.Equal("Ann", target.Where);
    }
}

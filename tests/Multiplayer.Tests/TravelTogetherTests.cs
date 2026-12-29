using System;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TravelTogetherTests
{
    private const int Home = 1;
    private const int Upstairs = 101;
    private const int Market = 2;
    private const long Ann = 21;
    private const long Ben = 22;

    private static TravelTogether Travel() => new((a, b) => a == b || (a is Home or Upstairs && b is Home or Upstairs));

    [Fact]
    public void A_friend_who_goes_to_a_store_takes_everyone_along()
    {
        var travel = Travel();

        Assert.True(travel.Asked(Market, hostMap: Home, isHostAlive: true));
        Assert.Equal(Market, travel.TakeAsked());
        Assert.Null(travel.TakeAsked());
    }

    [Fact]
    public void A_friend_who_goes_home_takes_the_host_home_from_the_store()
    {
        var travel = Travel();

        Assert.True(travel.Asked(Home, hostMap: Market, isHostAlive: true));
        Assert.Equal(Home, travel.TakeAsked());
    }

    [Theory]
    [InlineData(Market, Market)]
    [InlineData(Home, Upstairs)]
    public void A_friend_who_goes_where_the_host_already_is_goes_alone(int map, int hostMap)
    {
        var travel = Travel();

        Assert.False(travel.Asked(map, hostMap, isHostAlive: true));
        Assert.Null(travel.TakeAsked());
    }

    [Fact]
    public void A_friend_can_still_travel_when_the_host_is_dead()
    {
        var travel = Travel();

        Assert.False(travel.Asked(Market, hostMap: Home, isHostAlive: false));
        Assert.Null(travel.TakeAsked());
    }

    [Fact]
    public void Everyone_playing_follows_the_host_until_each_one_is_there()
    {
        var travel = Travel();

        travel.HostArrived([Ann, Ben]);
        travel.Settled(Ann);

        Assert.Equal([Ben], travel.Behind);
    }

    [Fact]
    public void A_second_trip_before_a_friend_caught_up_brings_them_once()
    {
        var travel = Travel();

        travel.HostArrived([Ann]);
        travel.HostArrived([Ann]);

        Assert.Equal([Ann], travel.Behind);

        travel.Settled(Ann);

        Assert.Empty(travel.Behind);
    }
}

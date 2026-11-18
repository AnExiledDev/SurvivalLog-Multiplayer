using System.Collections.Generic;
using System.Linq;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class PlatesTests
{
    private static readonly PlayerStats Fed = new(new StatBar(87, 100), new StatBar(64, 95), new StatBar(120, 120), new StatBar(250, 250), 17);

    private static readonly RosterEntry Host = new(0, "Ann", IsHost: true, -1, 3, Body: 500, Fed);
    private static readonly RosterEntry Bo = new(76561198000000001, "Bo", IsHost: false, 48, 3, Body: 600, Fed);
    private static readonly RosterEntry Cy = new(76561198000000002, "Cy", IsHost: false, 210, 3, Body: 700, null);

    [Fact]
    public void The_host_sees_a_plate_over_each_friend_but_not_over_their_own_character()
    {
        var plates = Plates.ForHost(new[] { Host, Bo, Cy });

        Assert.Equal(new[] { (600L, "Bo", (int?)48), (700L, "Cy", (int?)210) }, plates.Select(p => (p.Body, p.Name, p.PingMs)));
        Assert.Same(Fed, plates[0].Stats);
        Assert.Null(plates[1].Stats);
    }

    [Fact]
    public void A_friend_with_no_character_yet_gets_no_plate()
    {
        var plates = Plates.ForHost(new[] { Host, Bo with { Body = 0 } });

        Assert.Empty(plates);
    }

    [Fact]
    public void A_ping_the_host_has_not_measured_yet_shows_no_number()
    {
        var plates = Plates.ForHost(new[] { Host, Bo with { PingMs = -1 } });

        Assert.Null(Assert.Single(plates).PingMs);
    }

    [Fact]
    public void A_friend_sees_the_host_and_the_other_friends_by_their_own_ids_but_not_themselves()
    {
        var ids = new Dictionary<long, long> { [500] = 9500, [600] = 9600, [700] = 9700 };

        var plates = Plates.ForFriend(new[] { Host, Bo, Cy }, myBody: 600, myPingMs: 35, Local(ids));

        Assert.Equal(new[] { (9500L, "Ann"), (9700L, "Cy") }, plates.Select(p => (p.Body, p.Name)));
    }

    [Fact]
    public void Over_the_host_a_friend_sees_their_own_ping_and_over_another_friend_the_host_s_ping_to_them()
    {
        var ids = new Dictionary<long, long> { [500] = 500, [600] = 600, [700] = 700 };

        var plates = Plates.ForFriend(new[] { Host, Bo, Cy }, myBody: 600, myPingMs: 35, Local(ids));

        Assert.Equal(new int?[] { 35, 210 }, plates.Select(p => p.PingMs));
    }

    [Fact]
    public void A_character_this_copy_has_not_matched_yet_gets_no_plate()
    {
        var ids = new Dictionary<long, long> { [500] = 500 };

        var plates = Plates.ForFriend(new[] { Host, Bo, Cy }, myBody: 600, myPingMs: null, Local(ids));

        Assert.Equal(new[] { "Ann" }, plates.Select(p => p.Name));
        Assert.Null(plates[0].PingMs);
    }

    [Fact]
    public void Before_a_friend_knows_their_own_character_every_other_player_still_gets_a_plate()
    {
        var ids = new Dictionary<long, long> { [500] = 500, [600] = 600, [700] = 700 };

        var plates = Plates.ForFriend(new[] { Host, Bo, Cy }, myBody: null, myPingMs: null, Local(ids));

        Assert.Equal(3, plates.Count);
    }

    [Theory]
    [InlineData(87, 100, "87/100")]
    [InlineData(0, 95, "0/95")]
    [InlineData(250, 250, "250/250")]
    public void A_bar_reads_now_over_the_most(int now, int max, string text)
    {
        Assert.Equal(text, Plates.BarText(new StatBar(now, max)));
    }

    [Theory]
    [InlineData(20, 100, true)]
    [InlineData(21, 100, false)]
    [InlineData(0, 95, true)]
    [InlineData(19, 95, true)]
    [InlineData(20, 95, false)]
    [InlineData(0, 0, false)]
    public void A_bar_is_low_at_a_fifth_of_its_most_or_under(int now, int max, bool isLow)
    {
        Assert.Equal(isLow, Plates.IsLow(new StatBar(now, max)));
    }

    [Theory]
    [InlineData(0, PingLevel.Good)]
    [InlineData(119, PingLevel.Good)]
    [InlineData(120, PingLevel.Fair)]
    [InlineData(249, PingLevel.Fair)]
    [InlineData(250, PingLevel.Poor)]
    [InlineData(1500, PingLevel.Poor)]
    public void Ping_levels_split_at_120_and_250_ms(int ms, PingLevel level)
    {
        Assert.Equal(level, Plates.LevelOf(ms));
    }

    [Fact]
    public void Ping_reads_in_milliseconds()
    {
        Assert.Equal("48 ms", Plates.PingText(48));
    }

    private static System.Func<long, long?> Local(Dictionary<long, long> ids) => host => ids.TryGetValue(host, out var local) ? local : null;
}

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

    [Fact]
    public void A_plate_comes_off_a_character_that_is_no_longer_listed()
    {
        var shown = new Dictionary<long, string> { [500] = "Ann", [600] = "Bo", [700] = "Cy" };
        var gone = new List<long> { 999 };

        Plates.Gone(Plates.ForHost(new[] { Host, Bo }), shown, gone);

        Assert.Equal(new[] { 500L, 700L }, gone.OrderBy(body => body));
    }

    [Fact]
    public void Every_plate_comes_off_when_nobody_is_listed()
    {
        var shown = new Dictionary<long, string> { [600] = "Bo" };
        var gone = new List<long>();

        Plates.Gone(new List<Plate>(), shown, gone);

        Assert.Equal(new[] { 600L }, gone);
    }

    [Theory]
    [InlineData(true, 100, 100, false)]
    [InlineData(false, 100, 100, true)]
    [InlineData(true, 100, 150, true)]
    public void A_plate_is_built_again_on_a_new_head_bar_or_a_new_size(bool isOnHeadBar, int builtSize, int size, bool needsNew)
    {
        Assert.Equal(needsNew, Plates.NeedsNewView(isOnHeadBar, builtSize, size));
    }

    [Fact]
    public void A_plate_without_stats_or_ping_shows_only_the_name()
    {
        var parts = Plates.PartsOf(new Plate(600, "Bo", null, null));

        Assert.Equal((false, false, false), (parts.HasBars, parts.HasPing, parts.HasExtras));
    }

    [Fact]
    public void A_plate_with_only_a_ping_shows_the_ping_row_without_bars()
    {
        var parts = Plates.PartsOf(new Plate(600, "Bo", null, 48));

        Assert.Equal((false, true, true), (parts.HasBars, parts.HasPing, parts.HasExtras));
    }

    [Fact]
    public void A_plate_with_stats_shows_the_bars_and_the_bag_row_before_the_ping_is_known()
    {
        var parts = Plates.PartsOf(new Plate(600, "Bo", Fed, null));

        Assert.Equal((true, false, true), (parts.HasBars, parts.HasPing, parts.HasExtras));
    }

    [Theory]
    [InlineData(86.2f, 87)]
    [InlineData(87f, 87)]
    [InlineData(0.1f, 1)]
    [InlineData(0f, 0)]
    public void A_bar_rounds_up_like_the_HUD_so_a_sliver_left_never_reads_as_zero(float now, int shown)
    {
        Assert.Equal(new StatBar(shown, 100), Plates.BarOf(now, 100));
    }

    [Fact]
    public void Stats_go_on_the_plate_only_when_all_four_bars_are_there()
    {
        var bar = new StatBar(5, 10);

        Assert.Equal(new PlayerStats(bar, bar, bar, bar, 3), Plates.StatsOf(bar, bar, bar, bar, 3));
        Assert.Null(Plates.StatsOf(bar, null, bar, bar, 3));
        Assert.Null(Plates.StatsOf(bar, bar, bar, null, 3));
    }

    private static System.Func<long, long?> Local(Dictionary<long, long> ids) => host => ids.TryGetValue(host, out var local) ? local : null;
}

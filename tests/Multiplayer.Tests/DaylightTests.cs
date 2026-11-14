using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class DaylightTests
{
    private const int Hour = 3600;
    private const int Midday = 1;
    private const int Dusk = 2;
    private const int Night = 3;
    private const int Morning = 4;

    /// <summary>The game's table: morning from 5, midday from 10, dusk from 15, night from 20.</summary>
    private static Daylight GameTable() => new(new Dictionary<int, int> { [5] = Morning, [10] = Midday, [15] = Dusk, [20] = Night });

    [Fact]
    public void The_first_time_gives_the_light_for_that_hour()
    {
        Assert.Equal(Midday, GameTable().Change(12 * Hour));
    }

    [Fact]
    public void After_midnight_it_is_still_the_night_that_started_the_evening_before()
    {
        Assert.Equal(Night, GameTable().Change(3 * Hour));
    }

    [Fact]
    public void A_light_starts_on_its_hour_and_not_a_second_before()
    {
        var daylight = GameTable();

        Assert.Equal(Night, daylight.Change(5 * Hour - 1));
        Assert.Equal(Morning, daylight.Change(5 * Hour));
    }

    [Fact]
    public void Only_a_change_of_light_is_given()
    {
        var daylight = GameTable();

        Assert.Equal(Midday, daylight.Change(11 * Hour));
        Assert.Null(daylight.Change(12 * Hour));
        Assert.Null(daylight.Change(15 * Hour - 1));
        Assert.Equal(Dusk, daylight.Change(15 * Hour));
    }

    [Fact]
    public void Jumping_past_several_lights_gives_the_one_at_the_new_time()
    {
        var daylight = GameTable();

        Assert.Equal(Morning, daylight.Change(9 * Hour));
        Assert.Equal(Night, daylight.Change(21 * Hour));
    }

    [Fact]
    public void An_empty_table_never_changes_the_light()
    {
        var daylight = new Daylight(new Dictionary<int, int>());

        Assert.Null(daylight.Change(12 * Hour));
    }
}

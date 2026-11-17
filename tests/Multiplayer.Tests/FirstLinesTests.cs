using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>The game can log the same warning every frame, so only new lines go to the mod's log, and only so many.</summary>
public class FirstLinesTests
{
    [Fact]
    public void A_new_line_goes_through()
    {
        Assert.Equal("bag 5 has no size", new FirstLines(3).Pass("bag 5 has no size"));
    }

    [Fact]
    public void A_line_seen_before_is_held_back()
    {
        var first = new FirstLines(3);

        first.Pass("bag 5 has no size");

        Assert.Null(first.Pass("bag 5 has no size"));
        Assert.Equal("bag 6 has no size", first.Pass("bag 6 has no size"));
    }

    [Fact]
    public void The_last_line_allowed_says_later_ones_are_held_back()
    {
        var first = new FirstLines(2);

        first.Pass("one");

        Assert.Equal("two (the game's later messages aren't logged)", first.Pass("two"));
        Assert.Null(first.Pass("three"));
    }
}

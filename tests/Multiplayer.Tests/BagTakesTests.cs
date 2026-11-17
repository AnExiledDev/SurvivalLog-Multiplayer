using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BagTakesTests
{
    [Fact]
    public void An_item_is_taken_once()
    {
        var takes = new BagTakes();

        Assert.True(takes.Take("Ann", 2));
        Assert.False(takes.Take("Ann", 2));
        Assert.True(takes.IsTaken("Ann", 2));
    }

    [Fact]
    public void Takes_from_one_friend_leave_the_others_alone()
    {
        var takes = new BagTakes();

        takes.Take("Ann", 2);

        Assert.False(takes.IsTaken("Bo", 2));
        Assert.Empty(takes.Taken("Bo"));
    }
}

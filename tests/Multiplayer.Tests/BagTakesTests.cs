using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BagTakesTests
{
    [Fact]
    public void A_whole_take_leaves_nothing_of_that_item()
    {
        var takes = new BagTakes();

        takes.Take("Ann", 2, 10);

        Assert.Equal(0, takes.Left("Ann", 2, 10));
        Assert.True(takes.HasTaken("Ann"));
    }

    [Fact]
    public void A_part_take_leaves_the_rest_to_take_later()
    {
        var takes = new BagTakes();

        takes.Take("Ann", 2, 5);

        Assert.Equal(5, takes.Left("Ann", 2, 10));

        takes.Take("Ann", 2, 5);

        Assert.Equal(0, takes.Left("Ann", 2, 10));
    }

    [Fact]
    public void Takes_from_one_friend_leave_the_others_alone()
    {
        var takes = new BagTakes();

        takes.Take("Ann", 2, 10);

        Assert.Equal(10, takes.Left("Bo", 2, 10));
        Assert.Equal(10, takes.Left("Ann", 3, 10));
        Assert.False(takes.HasTaken("Bo"));
    }

    [Fact]
    public void Taking_nothing_marks_nothing()
    {
        var takes = new BagTakes();

        takes.Take("Ann", 2, 0);

        Assert.False(takes.HasTaken("Ann"));
    }

    // 10 rope go to a box with a rope stack at 15 of 20 and no free spot. The game tops that stack up by 5, then says
    // nothing was added. Those 5 are in the box, so 5 must count as taken, or the friend gets them back too.
    [Fact]
    public void A_refused_add_that_topped_up_a_stack_counts_what_it_put_in()
    {
        Assert.Equal(5, BagTakes.Landed(isAdded: false, before: 15, after: 20, moving: 10));
    }

    [Fact]
    public void A_refused_add_that_changed_nothing_moved_nothing()
    {
        Assert.Equal(0, BagTakes.Landed(isAdded: false, before: 15, after: 15, moving: 10));
    }

    [Fact]
    public void An_add_the_game_took_moved_all_of_it()
    {
        Assert.Equal(10, BagTakes.Landed(isAdded: true, before: 15, after: 25, moving: 10));
    }

    // The place's count can only grow by what was added; anything else changing it at the same time is not this take.
    [Fact]
    public void What_landed_is_never_more_than_was_moved_or_less_than_none()
    {
        Assert.Equal(10, BagTakes.Landed(isAdded: false, before: 0, after: 30, moving: 10));
        Assert.Equal(0, BagTakes.Landed(isAdded: false, before: 20, after: 12, moving: 10));
    }
}

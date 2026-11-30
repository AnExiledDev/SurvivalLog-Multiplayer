using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BagMoveTests
{
    [Fact]
    public void A_live_stack_moved_whole_is_all_of_it()
    {
        Assert.Equal(new BagMove.All(10), BagMove.OutOf(before: 10, left: 0));
    }

    // The game can move some of a stack and still say no, so what is left behind decides.
    [Fact]
    public void A_live_stack_with_some_left_behind_is_part_of_it()
    {
        Assert.Equal(new BagMove.Part(4, 10), BagMove.OutOf(before: 10, left: 6));
    }

    [Fact]
    public void A_live_stack_left_whole_is_none_of_it()
    {
        Assert.IsType<BagMove.None>(BagMove.OutOf(before: 10, left: 10));
    }

    // A stack that grew while it was moved, or a count that went wrong, never counts as more moved than there was.
    [Fact]
    public void A_live_stack_never_counts_less_than_none_or_more_than_it_had()
    {
        Assert.IsType<BagMove.None>(BagMove.OutOf(before: 10, left: 12));
        Assert.Equal(new BagMove.All(10), BagMove.OutOf(before: 10, left: -3));
    }

    [Fact]
    public void A_kept_item_the_game_took_whole_is_all_of_it()
    {
        Assert.Equal(new BagMove.All(10), BagMove.Into(isAdded: true, before: 15, after: 25, wanted: 10));
    }

    // The game topped up a stack with 5 and found no spot for the other 5, then said nothing went in. Those 5 are in
    // the host's bag now, so they must count as taken, or the friend gets them back too.
    [Fact]
    public void A_kept_item_the_game_said_no_to_but_partly_took_is_part_of_it()
    {
        Assert.Equal(new BagMove.Part(5, 10), BagMove.Into(isAdded: false, before: 15, after: 20, wanted: 10));
    }

    [Fact]
    public void A_kept_item_the_game_said_no_to_and_didnt_take_is_none_of_it()
    {
        Assert.IsType<BagMove.None>(BagMove.Into(isAdded: false, before: 15, after: 15, wanted: 10));
    }
}

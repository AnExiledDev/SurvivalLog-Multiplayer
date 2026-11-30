using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class GroundDiffTests
{
    private readonly GroundDiff _diff = new();

    private static GroundItem Apple(long drop = 40, int count = 2, float x = 1f) =>
        new(drop, 102, x, 0f, 5f, 90f, IsWaveLoot: false, IsNewLoot: true, 1001, count, new byte[] { 7 });

    [Fact]
    public void The_first_look_sends_every_item()
    {
        var changes = Assert.Single(_diff.Since(new[] { Apple(40), Apple(41) }));

        Assert.False(changes.IsAll);
        Assert.Equal(new[] { 40L, 41L }, changes.Lying.Select(i => i.Drop));
        Assert.Empty(changes.Gone);
    }

    [Fact]
    public void Nothing_is_sent_when_the_ground_is_the_same()
    {
        _diff.Since(new[] { Apple(40) });

        Assert.Empty(_diff.Since(new[] { Apple(40) }));
    }

    [Fact]
    public void A_new_saved_copy_of_the_same_item_is_not_a_change()
    {
        // The saved bytes hold how long until the item rots, which changes all the time.
        _diff.Since(new[] { Apple(40) });

        Assert.Empty(_diff.Since(new[] { Apple(40) with { Item = new byte[] { 8, 9 } } }));
    }

    [Fact]
    public void A_partly_picked_up_item_is_sent_with_its_new_count()
    {
        _diff.Since(new[] { Apple(40, count: 3), Apple(41) });

        var changes = Assert.Single(_diff.Since(new[] { Apple(40, count: 1), Apple(41) }));

        Assert.Equal(1, Assert.Single(changes.Lying).Count);
        Assert.Empty(changes.Gone);
    }

    [Fact]
    public void A_moved_item_is_sent_again()
    {
        _diff.Since(new[] { Apple(40, x: 1f) });

        var changes = Assert.Single(_diff.Since(new[] { Apple(40, x: 2f) }));

        Assert.Equal(2f, Assert.Single(changes.Lying).X);
    }

    [Fact]
    public void A_picked_up_item_is_sent_as_gone_once()
    {
        _diff.Since(new[] { Apple(40), Apple(41) });

        var changes = Assert.Single(_diff.Since(new[] { Apple(41) }));

        Assert.Empty(changes.Lying);
        Assert.Equal(new[] { 40L }, changes.Gone);
        Assert.Empty(_diff.Since(new[] { Apple(41) }));
    }

    [Fact]
    public void An_item_dropped_again_with_the_same_id_is_sent_again()
    {
        _diff.Since(new[] { Apple(40) });
        _diff.Since(Array.Empty<GroundItem>());

        var changes = Assert.Single(_diff.Since(new[] { Apple(40) }));

        Assert.Equal(40, Assert.Single(changes.Lying).Drop);
    }

    [Fact]
    public void After_clearing_every_item_is_sent_again()
    {
        _diff.Since(new[] { Apple(40) });
        _diff.Clear();

        Assert.Equal(40, Assert.Single(Assert.Single(_diff.Since(new[] { Apple(40) })).Lying).Drop);
    }

    [Fact]
    public void Everything_for_a_new_friend_leaves_the_changes_for_the_others_alone()
    {
        _diff.Since(new[] { Apple(40) });

        var all = Assert.Single(GroundDiff.All(new[] { Apple(40), Apple(41) }));
        var changes = Assert.Single(_diff.Since(new[] { Apple(40), Apple(41) }));

        Assert.True(all.IsAll);
        Assert.Equal(2, all.Lying.Count);
        Assert.Equal(41, Assert.Single(changes.Lying).Drop);
    }

    [Fact]
    public void An_empty_ground_still_tells_a_new_friend_there_is_nothing()
    {
        var all = Assert.Single(GroundDiff.All(Array.Empty<GroundItem>()));

        Assert.True(all.IsAll);
        Assert.Empty(all.Lying);
    }

    [Fact]
    public void A_long_list_is_split_into_messages_with_the_gone_ids_in_the_first()
    {
        var many = Enumerable.Range(1, GroundDiff.MostPerMessage + 1).Select(i => Apple(i)).ToArray();

        _diff.Since(new[] { Apple(9_000) });

        var changes = _diff.Since(many);

        Assert.Equal(2, changes.Count);
        Assert.Equal(GroundDiff.MostPerMessage, changes[0].Lying.Count);
        Assert.Equal(GroundDiff.MostPerMessage + 1, changes[1].Lying.Single().Drop);
        Assert.Equal(new[] { 9_000L }, changes[0].Gone);
        Assert.Empty(changes[1].Gone);
    }

    [Fact]
    public void Every_message_for_a_new_friend_says_it_lists_every_item()
    {
        var many = Enumerable.Range(1, GroundDiff.MostPerMessage * 2).Select(i => Apple(i)).ToArray();

        Assert.All(GroundDiff.All(many), message => Assert.True(message.IsAll));
    }

    [Fact]
    public void A_look_at_one_picked_up_item_does_not_call_the_rest_gone()
    {
        // The host reads only the item a pickup named. Every other item is still there, just not read this time.
        _diff.Since(new[] { Apple(40), Apple(41), Apple(42) });

        var changes = Assert.Single(_diff.SinceNamed(new[] { 41L }, Array.Empty<GroundItem>()));

        Assert.Equal(new[] { 41L }, changes.Gone);
        Assert.Empty(changes.Lying);
    }

    [Fact]
    public void A_look_at_one_partly_picked_up_item_sends_its_new_count()
    {
        _diff.Since(new[] { Apple(40), Apple(41, count: 5) });

        var changes = Assert.Single(_diff.SinceNamed(new[] { 41L }, new[] { Apple(41, count: 4) }));

        Assert.Equal(4, Assert.Single(changes.Lying).Count);
        Assert.Empty(changes.Gone);
    }

    [Fact]
    public void A_look_at_a_new_item_sends_it()
    {
        _diff.Since(new[] { Apple(40) });

        var changes = Assert.Single(_diff.SinceNamed(new[] { 41L }, new[] { Apple(41) }));

        Assert.Equal(41, Assert.Single(changes.Lying).Drop);
    }

    [Fact]
    public void A_named_item_that_came_and_went_between_looks_is_not_sent()
    {
        // Friends never had it, so telling them it is gone is a wasted message.
        _diff.Since(new[] { Apple(40) });

        Assert.Empty(_diff.SinceNamed(new[] { 41L }, Array.Empty<GroundItem>()));
    }

    [Fact]
    public void After_a_named_look_the_whole_ground_still_agrees_with_it()
    {
        // A later look at every item must not send again what a named look already sent.
        _diff.Since(new[] { Apple(40), Apple(41, count: 5) });
        _diff.SinceNamed(new[] { 40L, 41L }, new[] { Apple(41, count: 4) });

        Assert.Empty(_diff.Since(new[] { Apple(41, count: 4) }));
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public sealed class WorldChangesTests
{
    private readonly WorldChanges _changes = new();

    [Fact]
    public void Something_made_and_taken_away_before_it_went_out_is_never_sent()
    {
        _changes.Make(5, MadeKind.Package);
        _changes.TakeAway(5);

        Assert.True(_changes.IsEmpty);
    }

    [Fact]
    public void Something_taken_away_that_friends_already_have_goes_out()
    {
        _changes.TakeAway(5);

        Assert.Equal(new long[] { 5 }, _changes.GoneThings);
        Assert.Empty(_changes.MadeThings);
    }

    [Fact]
    public void Taking_one_thing_away_leaves_the_others_made_with_it()
    {
        _changes.Make(5, MadeKind.Package);
        _changes.Make(6, MadeKind.Furniture);
        _changes.TakeAway(5);

        Assert.Equal(new[] { new Made(6, MadeKind.Furniture) }, _changes.MadeThings);
        Assert.Empty(_changes.GoneThings);
    }

    [Fact]
    public void Things_made_go_out_in_the_order_they_were_made()
    {
        _changes.Make(9, MadeKind.Robot);
        _changes.Make(3, MadeKind.Furniture);

        Assert.Equal(new[] { new Made(9, MadeKind.Robot), new Made(3, MadeKind.Furniture) }, _changes.MadeThings);
    }

    [Fact]
    public void A_system_unlocked_and_locked_again_in_one_frame_goes_out_once_as_it_ended()
    {
        _changes.Switch(7, isOpen: true);
        _changes.Switch(3, isOpen: true);
        _changes.Switch(7, isOpen: false);

        Assert.Equal(new[] { new SystemSwitched(3, true), new SystemSwitched(7, false) }, _changes.SwitchedSystems);
    }

    [Fact]
    public void An_unlock_alone_is_a_change_to_send()
    {
        _changes.Switch(7, isOpen: true);

        Assert.False(_changes.IsEmpty);
    }

    [Fact]
    public void Clearing_after_sending_starts_the_next_frame_empty()
    {
        _changes.Make(9, MadeKind.Robot);
        _changes.TakeAway(4);
        _changes.Switch(7, isOpen: true);
        _changes.Clear();

        Assert.True(_changes.IsEmpty);
    }
}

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
        _changes.Move(3, "Building_2", Pose.Origin);
        _changes.Clear();

        Assert.True(_changes.IsEmpty);
    }

    [Fact]
    public void Furniture_moved_twice_in_one_frame_goes_out_once_where_it_ended_up()
    {
        var there = new Pose(4, 0, 2, 0, 0.7071068f, 0, 0.7071068f);

        _changes.Move(3, "Building_1", Pose.Origin);
        _changes.Move(8, "Building_5", Pose.Origin);
        _changes.Move(3, "Building_2", there);

        Assert.Equal(new[] { new FurnitureMoved(8, "Building_5", Pose.Origin), new FurnitureMoved(3, "Building_2", there) }, _changes.MovedFurniture);
    }

    [Fact]
    public void A_move_of_furniture_taken_away_in_the_same_frame_isnt_sent()
    {
        _changes.Move(3, "Building_1", Pose.Origin);
        _changes.TakeAway(3);

        Assert.Empty(_changes.MovedFurniture);
        Assert.Equal(new long[] { 3 }, _changes.GoneThings);
    }

    [Fact]
    public void A_swap_sends_both_pieces()
    {
        // The game swaps two pieces by moving each into the other's slot.
        _changes.Move(3, "Building_2", Pose.Origin);
        _changes.Move(4, "Building_1", Pose.Origin);

        var sent = _changes.ToSend(_ => null);

        Assert.Equal(new Message[] { new FurnitureMoved(3, "Building_2", Pose.Origin), new FurnitureMoved(4, "Building_1", Pose.Origin) }, sent);
    }

    [Fact]
    public void A_frame_goes_out_as_unlocks_then_gone_then_made_then_moved()
    {
        _changes.Move(6, "Building_3", Pose.Origin);
        _changes.Make(6, MadeKind.Furniture);
        _changes.TakeAway(2);
        _changes.Switch(7, isOpen: true);

        var sent = _changes.ToSend(agent => new[] { (byte)agent });

        Assert.Collection(sent,
            first => Assert.Equal(new SystemSwitched(7, true), first),
            second => Assert.Equal(new AgentGone(2), second),
            third =>
            {
                var made = Assert.IsType<AgentMade>(third);
                Assert.Equal(6, made.Agent);
                Assert.Equal(new byte[] { 6 }, made.Save);
            },
            fourth => Assert.Equal(new FurnitureMoved(6, "Building_3", Pose.Origin), fourth));
    }

    [Fact]
    public void A_made_thing_that_cant_be_saved_is_left_out_and_the_rest_still_go()
    {
        _changes.Make(5, MadeKind.Robot);
        _changes.Make(6, MadeKind.Furniture);

        var sent = _changes.ToSend(agent => agent == 5 ? null : new byte[] { 1 });

        Assert.Equal(6, Assert.IsType<AgentMade>(Assert.Single(sent)).Agent);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void Only_a_switch_that_really_changed_the_game_goes_out(bool wasOpen, bool isOpen, bool isSent)
    {
        _changes.Switch(7, (bool?)wasOpen, isOpen);

        Assert.Equal(isSent, !_changes.IsEmpty);
    }

    [Fact]
    public void A_switch_the_game_doesnt_know_isnt_sent()
    {
        _changes.Switch(7, wasOpen: null, isOpen: true);
        _changes.Switch(8, wasOpen: false, isOpen: null);

        Assert.True(_changes.IsEmpty);
    }
}

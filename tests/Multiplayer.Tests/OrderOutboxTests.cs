using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A friend's orders run on the host, so every agent in them must be named the way the host names it.</summary>
public class OrderOutboxTests
{
    private const int Walk = 1;
    private const long HostBench = 12884947300;
    private const long LocalBench = 12884950100;

    private static readonly Pose Spot = new(4, 0, -2, 0, 0, 0, 1);

    private static IdTable Ids()
    {
        var ids = new IdTable();

        ids.Add(HostBench, LocalBench);

        return ids;
    }

    [Fact]
    public void An_action_on_furniture_goes_out_with_the_hosts_id_for_it()
    {
        var outbox = new OrderOutbox();

        outbox.QueueAction(7, LocalBench, Spot, Ids());

        Assert.Equal(new Order[] { new QueueAction(7, HostBench, Spot) }, outbox.Take());
    }

    [Fact]
    public void Walking_with_no_target_keeps_the_none_value()
    {
        var outbox = new OrderOutbox();

        outbox.QueueAction(Walk, -1, Spot, Ids());

        Assert.Equal(new Order[] { new QueueAction(Walk, -1, Spot) }, outbox.Take());
    }

    [Fact]
    public void An_action_on_something_the_host_does_not_have_is_dropped_and_says_so()
    {
        var outbox = new OrderOutbox();

        Assert.Equal(ActionSent.TargetNotOnHost, outbox.QueueAction(7, LocalBench + 1, Spot, Ids()));
        Assert.Empty(outbox.Take());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void An_action_id_the_game_would_ignore_is_dropped_and_says_so(int actionId)
    {
        var outbox = new OrderOutbox();

        Assert.Equal(ActionSent.NoSuchAction, outbox.QueueAction(actionId, LocalBench, Spot, Ids()));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void A_sent_action_says_it_was_sent()
    {
        Assert.Equal(ActionSent.Sent, new OrderOutbox().QueueAction(7, LocalBench, Spot, Ids()));
    }

    [Fact]
    public void The_clicked_menu_entry_and_the_map_an_action_leads_to_go_along()
    {
        var outbox = new OrderOutbox();

        outbox.QueueAction(7, LocalBench, Spot, Ids(), func: 3, jumpMap: 105);

        Assert.Equal(new Order[] { new QueueAction(7, HostBench, Spot, 3, 105) }, outbox.Take());
    }

    [Fact]
    public void A_map_jump_action_never_goes_since_on_the_host_it_would_move_the_hosts_character()
    {
        var outbox = new OrderOutbox();

        Assert.Equal(ActionSent.MapJump, outbox.QueueAction(QueueAction.MapJump, -1, Spot, Ids()));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void Orders_keep_the_order_they_were_given_in()
    {
        var outbox = new OrderOutbox();

        outbox.ClearQueued();
        outbox.QueueAction(Walk, -1, Spot, Ids());
        outbox.StartQueued();
        outbox.GoToMap(102, 101);

        Assert.Equal(new Order[] { new ClearQueued(), new QueueAction(Walk, -1, Spot), new StartQueued(), new GoToMap(102, 101) }, outbox.Take());
    }

    [Fact]
    public void Taking_empties_the_outbox()
    {
        var outbox = new OrderOutbox();

        outbox.StartQueued();
        outbox.Take();

        Assert.True(outbox.IsEmpty);
        Assert.Empty(outbox.Take());
    }
}

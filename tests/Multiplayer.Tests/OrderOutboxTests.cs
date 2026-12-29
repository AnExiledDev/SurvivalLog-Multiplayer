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
    public void The_stairs_the_player_picked_go_along_so_the_host_takes_the_same_ones()
    {
        var outbox = new OrderOutbox();
        var stairs = new StairPick(4012, 1.5f, 0, -7f, 102);

        outbox.QueueAction(54, -1, Spot, Ids(), stairs: stairs);

        Assert.Equal(new Order[] { new QueueAction(54, -1, Spot, Stairs: stairs) }, outbox.Take());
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

    // A piece put in from the bag has an item id. The friend's screens list the host's items, so that id is already the
    // host's, and the table of agents has no match for it.
    private const long HostBagItem = (2L << 32) | 731;

    [Fact]
    public void A_bag_item_picked_on_the_hosts_screens_goes_out_as_it_is()
    {
        var outbox = new OrderOutbox();

        var sent = outbox.QueueAction(7, HostBagItem, Spot, Ids(), hasHostItems: true);

        Assert.Equal(ActionSent.Sent, sent);
        Assert.Equal(new Order[] { new QueueAction(7, HostBagItem, Spot) }, outbox.Take());
    }

    [Fact]
    public void An_item_that_is_not_in_the_friends_bag_is_not_sent_since_its_id_is_only_the_friends()
    {
        var outbox = new OrderOutbox();

        Assert.Equal(ActionSent.TargetNotOnHost, outbox.QueueAction(7, HostBagItem, Spot, Ids()));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void A_bag_item_from_the_friends_own_screens_is_sent_as_its_kind_so_the_host_picks_one_from_their_bag()
    {
        var outbox = new OrderOutbox();

        var sent = outbox.QueueAction(7, HostBagItem, Spot, Ids(), bagItem: 20014);

        Assert.Equal(ActionSent.Sent, sent);
        Assert.Equal(new Order[] { new QueueAction(7, 0, Spot, BagItem: 20014) }, outbox.Take());
    }

    [Fact]
    public void An_unknown_agent_is_not_sent_even_while_showing_the_hosts_items()
    {
        var outbox = new OrderOutbox();

        Assert.Equal(ActionSent.TargetNotOnHost, outbox.QueueAction(7, LocalBench + 1, Spot, Ids(), hasHostItems: true));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void A_moved_piece_goes_out_with_the_hosts_id_the_spot_picked_for_it_and_its_turn()
    {
        var outbox = new OrderOutbox();

        Assert.True(outbox.PlanMove(LocalBench, "F1_Slot_12", true, Ids()));
        Assert.Equal(new Order[] { new PlanMove(HostBench, "F1_Slot_12", true) }, outbox.Take());
    }

    [Fact]
    public void Moving_a_piece_the_host_has_no_match_for_sends_nothing()
    {
        var outbox = new OrderOutbox();

        Assert.False(outbox.PlanMove(LocalBench + 1, "F1_Slot_12", false, Ids()));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void A_package_in_the_friends_bag_sends_its_spot_and_turn_with_the_hosts_id_ahead_of_the_work()
    {
        const long package = (2L << 32) + 77;
        var outbox = new OrderOutbox();

        Assert.True(outbox.PlanInstall(package, "F1_Slot_3", isTurned: true, Ids(), hasHostItems: true));
        Assert.Equal(ActionSent.Sent, outbox.QueueAction(7, package, Spot, Ids(), hasHostItems: true));

        var sent = outbox.Take();

        Assert.Equal(new PlanInstall(package, "F1_Slot_3", true), sent[0]);
        Assert.IsType<QueueAction>(sent[1]);
    }

    [Fact]
    public void A_package_put_in_unturned_says_so_to_clear_an_earlier_turn_on_the_host()
    {
        var outbox = new OrderOutbox();

        Assert.True(outbox.PlanInstall(LocalBench, "F1_Slot_3", isTurned: false, Ids(), hasHostItems: false));
        Assert.Equal(new Order[] { new PlanInstall(HostBench, "F1_Slot_3", false) }, outbox.Take());
    }

    [Fact]
    public void The_spot_of_a_package_the_host_has_no_match_for_sends_nothing()
    {
        var outbox = new OrderOutbox();

        Assert.False(outbox.PlanInstall(LocalBench + 1, "F1_Slot_3", isTurned: true, Ids(), hasHostItems: true));
        Assert.Empty(outbox.Take());
    }

    [Fact]
    public void Buying_defense_squares_sends_the_squares_picked()
    {
        var outbox = new OrderOutbox();

        outbox.BuySlots(new[] { "Ring1_A", "Ring1_B" });

        Assert.Equal(new Order[] { new BuySlots(new[] { "Ring1_A", "Ring1_B" }) }, outbox.Take());
    }

    [Fact]
    public void Buying_with_no_squares_picked_sends_nothing()
    {
        var outbox = new OrderOutbox();

        outbox.BuySlots(System.Array.Empty<string>());

        Assert.True(outbox.IsEmpty);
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

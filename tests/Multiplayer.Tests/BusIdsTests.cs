using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// A friend's screens name agents by the friend's ids and the host's events by the host's, so every id in a bus value
/// must be swapped on the way through, wherever it sits.
/// </summary>
public class BusIdsTests
{
    private const long HostAnn = 12884947156;
    private const long LocalAnn = 12884950000;
    private const long HostBench = 12884947300;
    private const long LocalBench = 12884950100;
    private const long ItemId = 2L << 32 | 77;

    private readonly IdTable _ids = new();

    public BusIdsTests()
    {
        _ids.Add(HostAnn, LocalAnn);
        _ids.Add(HostBench, LocalBench);
    }

    [Fact]
    public void An_agent_id_becomes_the_local_one()
    {
        Assert.Equal(new IntValue(LocalAnn), BusIds.Swap(new IntValue(HostAnn), _ids.Local));
    }

    [Fact]
    public void A_local_id_becomes_the_hosts()
    {
        Assert.Equal(HostBench, BusIds.Swap(LocalBench, _ids.Host));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(5L)]
    [InlineData(ItemId)]
    public void Numbers_that_are_not_known_agents_stay_as_they_are(long number)
    {
        Assert.Equal(number, BusIds.Swap(number, _ids.Local));
    }

    [Fact]
    public void An_entity_the_other_copy_knows_gets_its_id_there()
    {
        Assert.Equal(LocalBench, BusIds.Entity(HostBench, _ids.Local));
    }

    [Fact]
    public void An_entity_the_other_copy_doesnt_know_has_no_id_there()
    {
        Assert.Null(BusIds.Entity(HostAnn + 1, _ids.Local));
    }

    [Fact]
    public void An_event_for_every_listener_stays_for_every_listener()
    {
        Assert.Equal(0, BusIds.Entity(0, _ids.Local));
    }

    [Fact]
    public void Ids_inside_fields_lists_and_dictionaries_are_swapped()
    {
        var hosts = new FieldsValue(new BusValue[]
        {
            new IntValue(HostAnn),
            new ItemsValue(new BusValue[] { new TextValue("bench"), new IntValue(HostBench) }),
            new PairsValue(new[] { new BusPair(new IntValue(HostBench), new IntValue(HostAnn)) }),
        });

        var local = Assert.IsType<FieldsValue>(BusIds.Swap(hosts, _ids.Local));

        Assert.Equal(new IntValue(LocalAnn), local.Fields[0]);
        Assert.Equal(new IntValue(LocalBench), Assert.IsType<ItemsValue>(local.Fields[1]).Items[1]);
        Assert.Equal(new BusPair(new IntValue(LocalBench), new IntValue(LocalAnn)), Assert.IsType<PairsValue>(local.Fields[2]).Pairs[0]);
    }

    [Fact]
    public void Values_around_a_swapped_id_are_kept()
    {
        var args = new BusValue[] { new TextValue("open"), new IntValue(HostAnn), new FloatValue(1.5f), new CallbackValue(3) };

        var local = BusIds.Swap(args, _ids.Local);

        Assert.Equal(new BusValue[] { new TextValue("open"), new IntValue(LocalAnn), new FloatValue(1.5f), new CallbackValue(3) }, local);
    }

    [Fact]
    public void Values_with_no_known_id_come_back_as_the_same_list()
    {
        IReadOnlyList<BusValue> args = new BusValue[]
        {
            new IntValue(ItemId), new FieldsValue(new BusValue[] { new IntValue(4), BusValue.Nothing }),
        };

        Assert.Same(args, BusIds.Swap(args, _ids.Local));
    }

    [Fact]
    public void Swapping_leaves_what_it_was_given_alone()
    {
        var items = new BusValue[] { new IntValue(HostAnn) };

        BusIds.Swap(new ItemsValue(items), _ids.Local);

        Assert.Equal(new IntValue(HostAnn), items[0]);
    }

    [Fact]
    public void A_bag_size_for_an_agent_this_copy_has_is_shown()
    {
        Assert.False(BusIds.IsBagSizeForUnknownAgent(BagSize(HostBench), _ids.Local));
    }

    [Fact]
    public void A_bag_size_for_an_agent_this_copy_cant_match_is_dropped()
    {
        // Left as it was, the host's id could be another agent here, and that agent's bag would get the wrong size.
        Assert.True(BusIds.IsBagSizeForUnknownAgent(BagSize(HostBench + 1), _ids.Local));
    }

    [Fact]
    public void Other_events_for_an_unknown_agent_are_not_bag_sizes()
    {
        var sound = new BusEvent(BusSide.Screen, BusKeys.PlaySoundAt, 0, new BusValue[] { new IntValue(HostBench + 1), new IntValue(30) });

        Assert.False(BusIds.IsBagSizeForUnknownAgent(sound, _ids.Local));
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(5L)]
    public void A_bag_size_with_no_agent_id_is_kept(long owner)
    {
        Assert.False(BusIds.IsBagSizeForUnknownAgent(BagSize(owner), _ids.Local));
    }

    private static BusEvent BagSize(long owner) =>
        new(BusSide.Screen, BusKeys.SetItemBag, 0, new BusValue[] { new IntValue(owner), new IntValue(30) });
}

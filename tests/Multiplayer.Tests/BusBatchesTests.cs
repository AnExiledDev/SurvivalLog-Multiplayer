using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BusBatchesTests
{
    /// <summary>A connection refuses one message bigger than this, so no batch may come near it.</summary>
    private const int ConnectionLimit = 512 * 1024;

    private static List<IReadOnlyList<int>> SendAll(BusBatches<int> batches)
    {
        var sent = new List<IReadOnlyList<int>>();
        batches.Send(batch => sent.Add(batch.ToArray()));

        return sent;
    }

    [Fact]
    public void Everything_waiting_goes_in_order_and_is_then_forgotten()
    {
        var batches = new BusBatches<int>(_ => 1);
        batches.Add(3);
        batches.Add(1);
        batches.Add(2);

        var sent = SendAll(batches);

        Assert.Equal(new[] { 3, 1, 2 }, Assert.Single(sent));
        Assert.True(batches.IsEmpty);
        Assert.Empty(SendAll(batches));
    }

    [Fact]
    public void A_big_queue_is_split_so_no_batch_passes_the_limit_and_the_order_holds()
    {
        var batches = new BusBatches<int>(_ => 10_000);

        for (var i = 0; i < 12; i++) batches.Add(i);

        var sent = SendAll(batches);

        Assert.Equal(3, sent.Count);
        Assert.All(sent, batch => Assert.True(batch.Count * 10_000 <= BusBatches<int>.MostBytes));
        Assert.Equal(Enumerable.Range(0, 12), sent.SelectMany(batch => batch));
    }

    [Fact]
    public void One_item_bigger_than_the_limit_goes_alone()
    {
        var batches = new BusBatches<int>(size => size);
        batches.Add(10);
        batches.Add(60_000);
        batches.Add(10);

        var sent = SendAll(batches);

        Assert.Equal(new[] { new[] { 10 }, new[] { 60_000 }, new[] { 10 } }, sent.Select(batch => batch.ToArray()));
    }

    [Fact]
    public void A_full_batch_of_real_events_fits_in_one_message()
    {
        var batches = new BusBatches<BusEvent>(BusBatches<BusEvent>.SizeOfEvent);
        var args = new BusValue[] { new IntValue(long.MinValue), new TextValue(new string('水', 200)), new ItemsValue(BusTests.EveryValue) };

        for (var i = 0; i < 2_000; i++) batches.Add(new BusEvent(BusSide.Screen, int.MinValue, long.MinValue, args));

        var messages = new List<byte[]>();
        batches.Send(batch => messages.Add(Protocol.Encode(new BusEvents(batch))));

        Assert.True(messages.Count > 1);
        Assert.All(messages, message => Assert.True(message.Length <= BusBatches<BusEvent>.MostBytes + 16, $"{message.Length} bytes"));
        Assert.All(messages, message => Assert.True(message.Length < ConnectionLimit));
    }

    [Fact]
    public void A_full_batch_of_real_calls_fits_in_one_message()
    {
        var batches = new BusBatches<BusCall>(BusBatches<BusCall>.SizeOfCall);
        var listener = "GameCore.HotUpdate.Battle.Logic.水Manager::OnSomething";

        for (var i = 0; i < 2_000; i++) batches.Add(new BusCall(int.MinValue, long.MinValue, listener, BusTests.EveryValue));

        var messages = new List<byte[]>();
        batches.Send(batch => messages.Add(Protocol.Encode(new BusCalls(batch))));

        Assert.True(messages.Count > 1);
        Assert.All(messages, message => Assert.True(message.Length <= BusBatches<BusCall>.MostBytes + 16, $"{message.Length} bytes"));
    }
}

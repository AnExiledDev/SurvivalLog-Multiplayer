using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BusOutboxTests
{
    private static BusEvent Shown(int key) => new(BusSide.Screen, key, 0, new BusValue[] { new IntValue(key) });

    private static List<Message> SendAll(BusOutbox outbox)
    {
        var sent = new List<Message>();
        outbox.Send(sent.Add);

        return sent;
    }

    [Fact]
    public void Events_next_to_each_other_go_out_together()
    {
        var outbox = new BusOutbox();
        outbox.Add(Shown(1));
        outbox.Add(Shown(2));

        var sent = Assert.Single(SendAll(outbox));

        Assert.Equal(new[] { 1, 2 }, Assert.IsType<BusEvents>(sent).Events.Select(shown => shown.Key));
    }

    [Fact]
    public void An_answer_goes_between_the_events_where_the_host_gave_it()
    {
        var outbox = new BusOutbox();
        outbox.Add(Shown(1));
        outbox.Add(new BusReply(7, Array.Empty<BusValue>()));
        outbox.Add(Shown(2));

        var sent = SendAll(outbox);

        Assert.Equal(3, sent.Count);
        Assert.Equal(1, Assert.Single(Assert.IsType<BusEvents>(sent[0]).Events).Key);
        Assert.Equal(7, Assert.IsType<BusReply>(sent[1]).Token);
        Assert.Equal(2, Assert.Single(Assert.IsType<BusEvents>(sent[2]).Events).Key);
    }

    [Fact]
    public void Answers_to_the_friends_questions_go_ahead_of_the_events_that_make_the_screens_ask_again()
    {
        var outbox = new BusOutbox();
        var question = new BusCall(3059, 0, "QuickStore", new BusValue[] { new CallbackValue(0) });
        outbox.Add(Shown(1));
        outbox.Add(new BusAnswer(question, new BusValue[] { new IntValue(4) }));

        var sent = SendAll(outbox);

        Assert.Equal(2, sent.Count);
        Assert.Equal(question, Assert.IsType<BusAnswer>(sent[0]).Question);
        Assert.IsType<BusEvents>(sent[1]);
        Assert.True(outbox.IsEmpty);
    }

    [Fact]
    public void Only_a_screen_event_counts_as_something_the_friends_screens_redraw_on()
    {
        var outbox = new BusOutbox();
        outbox.Add(new BusEvent(BusSide.Show, 20003, 0, Array.Empty<BusValue>()));

        Assert.False(outbox.HasScreenEvents);

        outbox.Add(Shown(1));

        Assert.True(outbox.HasScreenEvents);

        SendAll(outbox);

        Assert.False(outbox.HasScreenEvents);
    }

    [Fact]
    public void Nothing_is_sent_twice()
    {
        var outbox = new BusOutbox();
        outbox.Add(Shown(1));
        outbox.Add(new BusReply(7, Array.Empty<BusValue>()));

        SendAll(outbox);

        Assert.True(outbox.IsEmpty);
        Assert.Empty(SendAll(outbox));
    }

    [Fact]
    public void Many_big_events_are_split_so_no_message_passes_the_limit()
    {
        var outbox = new BusOutbox();
        var big = new TextValue(new string('a', 20 * 1024));

        for (var i = 0; i < 6; i++) outbox.Add(new BusEvent(BusSide.Screen, i, 0, new BusValue[] { big }));

        var sent = SendAll(outbox);

        Assert.True(sent.Count > 1);
        Assert.All(sent, message => Assert.True(Protocol.Encode(message).Length <= BusBatches<BusEvent>.MostBytes + 64));
        Assert.Equal(Enumerable.Range(0, 6), sent.SelectMany(message => ((BusEvents)message).Events).Select(shown => shown.Key));
    }
}

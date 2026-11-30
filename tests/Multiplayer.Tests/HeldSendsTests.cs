using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Steam refuses messages to a player while too much already waits to go to them. A refused save piece left the
/// friend with a gap in the save, so every refused reliable message has to go later, in order.
/// </summary>
public class HeldSendsTests
{
    private const ulong Ann = 1;
    private const ulong Bob = 2;

    private readonly Wire _wire = new();
    private readonly List<string> _log = new();

    private HeldSends Held(long mostBytes = HeldSends.MostBytes) => new(_wire.Send, _log.Add, mostBytes);

    private static byte[] Message(byte number) => new[] { number };

    [Fact]
    public void Reliable_messages_the_connection_refused_go_later_and_in_order()
    {
        var held = Held();

        _wire.Room[Ann] = 2;

        for (byte i = 1; i <= 5; i++) held.Send(Ann, Message(i), isReliable: true, now: 0);

        Assert.Equal(new byte[] { 1, 2 }, _wire.To(Ann));
        Assert.Equal(3, held.WaitingFor(Ann));

        _wire.Room[Ann] = 2;
        held.Frame(1);

        Assert.Equal(new byte[] { 1, 2, 3, 4 }, _wire.To(Ann));

        _wire.Room[Ann] = 10;
        held.Frame(2);

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, _wire.To(Ann));
        Assert.Equal(0, held.WaitingFor(Ann));
    }

    [Fact]
    public void A_reliable_message_waits_behind_refused_ones_even_once_there_is_room()
    {
        var held = Held();

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        _wire.Room[Ann] = 10;
        held.Send(Ann, Message(2), isReliable: true, now: 0);

        Assert.Empty(_wire.To(Ann));

        held.Frame(1);

        Assert.Equal(new byte[] { 1, 2 }, _wire.To(Ann));
    }

    [Fact]
    public void A_refused_unreliable_message_is_dropped_and_holds_nothing_up()
    {
        var held = Held();

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: false, now: 0);

        Assert.Equal(0, held.WaitingFor(Ann));

        _wire.Room[Ann] = 10;
        held.Send(Ann, Message(2), isReliable: true, now: 0);
        held.Frame(1);

        Assert.Equal(new byte[] { 2 }, _wire.To(Ann));
    }

    [Fact]
    public void One_player_with_a_full_connection_holds_up_nobody_else()
    {
        var held = Held();

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        held.Send(Bob, Message(2), isReliable: true, now: 0);

        Assert.Equal(new byte[] { 2 }, _wire.To(Bob));
        Assert.Equal(1, held.WaitingFor(Ann));
        Assert.Equal(0, held.WaitingFor(Bob));
    }

    [Fact]
    public void A_waiting_message_that_fails_is_dropped_and_the_rest_still_go()
    {
        var held = Held();

        _wire.Room[Ann] = 0;

        for (byte i = 1; i <= 3; i++) held.Send(Ann, Message(i), isReliable: true, now: 0);

        _wire.Broken.Add(2);
        _wire.Room[Ann] = 10;
        held.Frame(1);

        Assert.Equal(new byte[] { 1, 3 }, _wire.To(Ann));
        Assert.Equal(0, held.WaitingFor(Ann));
    }

    [Fact]
    public void A_player_whose_connection_took_nothing_for_too_long_loses_what_waited_and_the_log_says_so()
    {
        var held = Held();

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        held.Send(Ann, Message(2), isReliable: true, now: 0);
        held.Frame(HeldSends.GiveUpSeconds - 1);

        Assert.Equal(2, held.WaitingFor(Ann));

        _wire.Room[Ann] = 10;
        held.Frame(HeldSends.GiveUpSeconds + 1);

        Assert.Empty(_wire.To(Ann));
        Assert.Equal(0, held.WaitingFor(Ann));
        Assert.Contains("Dropped 2 messages to 1", Assert.Single(_log));
        Assert.Equal(new[] { Ann }, Dropped(held));

        held.Send(Ann, Message(3), isReliable: true, now: HeldSends.GiveUpSeconds + 2);

        Assert.Equal(new byte[] { 3 }, _wire.To(Ann));
    }

    [Fact]
    public void After_a_line_is_dropped_nothing_more_goes_to_that_player_until_they_are_cut_off()
    {
        var held = Held();

        // A friend's link stalls in the middle of the save.
        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        _wire.Room[Ann] = 10;
        held.Frame(HeldSends.GiveUpSeconds + 1);

        // The link came back. Sending the next pieces now would leave the friend with a hole in the save.
        held.Send(Ann, Message(2), isReliable: true, now: HeldSends.GiveUpSeconds + 1);
        held.Send(Ann, Message(3), isReliable: false, now: HeldSends.GiveUpSeconds + 1);
        held.Frame(HeldSends.GiveUpSeconds + 2);

        Assert.Empty(_wire.To(Ann));
        Assert.Equal(new[] { Ann }, Dropped(held));
        Assert.Empty(Dropped(held));
    }

    [Fact]
    public void Dropping_one_player_holds_up_nobody_else()
    {
        var held = Held(mostBytes: 1);

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        held.Send(Ann, Message(2), isReliable: true, now: 0);
        held.Send(Bob, Message(3), isReliable: true, now: 0);

        Assert.Equal(new byte[] { 3 }, _wire.To(Bob));
        Assert.Equal(new[] { Ann }, Dropped(held));
    }

    [Fact]
    public void A_shut_connection_loses_what_waited_and_is_not_cut_off_again()
    {
        var held = Held(mostBytes: 1);

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(1), isReliable: true, now: 0);
        held.Forget(Ann);
        _wire.Room[Ann] = 10;
        held.Frame(1);

        Assert.Empty(_wire.To(Ann));
        Assert.Equal(0, held.WaitingFor(Ann));

        _wire.Room[Ann] = 0;
        held.Send(Ann, Message(2), isReliable: true, now: 2);
        held.Send(Ann, Message(3), isReliable: true, now: 2);
        held.Forget(Ann);

        Assert.Empty(Dropped(held));

        _wire.Room[Ann] = 10;
        held.Send(Ann, Message(4), isReliable: true, now: 3);

        Assert.Equal(new byte[] { 4 }, _wire.To(Ann));
    }

    private static List<ulong> Dropped(HeldSends held)
    {
        var dropped = new List<ulong>();

        held.TakeDropped(dropped);

        return dropped;
    }

    [Fact]
    public void Each_message_the_connection_takes_starts_the_wait_again()
    {
        var held = Held();

        _wire.Room[Ann] = 0;

        for (byte i = 1; i <= 3; i++) held.Send(Ann, Message(i), isReliable: true, now: 0);

        _wire.Room[Ann] = 1;
        held.Frame(20);
        _wire.Room[Ann] = 10;
        held.Frame(20 + HeldSends.GiveUpSeconds - 1);

        Assert.Equal(new byte[] { 1, 2, 3 }, _wire.To(Ann));
        Assert.Empty(_log);
    }

    [Fact]
    public void Too_much_waiting_for_one_player_is_dropped_and_the_log_says_so()
    {
        var held = Held(mostBytes: 3);

        _wire.Room[Ann] = 0;

        for (byte i = 1; i <= 4; i++) held.Send(Ann, Message(i), isReliable: true, now: 0);

        Assert.Equal(0, held.WaitingFor(Ann));
        Assert.Contains("Dropped 4 messages to 1", Assert.Single(_log));
        Assert.Equal(new[] { Ann }, Dropped(held));

        _wire.Room[Ann] = 10;
        held.Send(Ann, Message(5), isReliable: true, now: 1);
        held.Frame(1);

        Assert.Equal(new byte[] { 5 }, _wire.To(Ann));
    }

    /// <summary>
    /// A connection that takes as many more messages for each player as their <see cref="Room"/> says, then answers
    /// that it is full, the way Steam does once its buffer for that player fills.
    /// </summary>
    private sealed class Wire
    {
        private readonly List<(ulong Player, byte Number)> _sent = new();

        public Dictionary<ulong, int> Room { get; } = new();

        /// <summary>Messages, by their one byte, that fail every time.</summary>
        public HashSet<byte> Broken { get; } = new();

        public byte[] To(ulong player) => _sent.Where(sent => sent.Player == player).Select(sent => sent.Number).ToArray();

        public SendResult Send(ulong player, byte[] bytes, bool isReliable)
        {
            if (Broken.Contains(bytes[0])) return SendResult.Failed;

            var room = Room.TryGetValue(player, out var left) ? left : int.MaxValue;

            if (room == 0) return SendResult.Full;

            Room[player] = room - 1;
            _sent.Add((player, bytes[0]));

            return SendResult.Sent;
        }
    }
}

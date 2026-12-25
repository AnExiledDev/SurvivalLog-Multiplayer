using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Multiplayer.Adapters;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// A host that forwards its port can be reached by anyone, so the local network host has to hold its own against
/// strangers, close one player when the session says so, and never make the game wait while it closes. Real
/// connections on this machine, with a clock the tests move by hand.
/// </summary>
public sealed class LanLimitTests : IDisposable
{
    private readonly List<IDisposable> _open = new();
    private readonly List<(ulong From, Message Message)> _heard = new();
    private long _now;

    public void Dispose()
    {
        foreach (var open in _open) open.Dispose();
    }

    private LanHost Host()
    {
        var host = LanHost.Open(0, out var problem, () => _now) ?? throw new InvalidOperationException(problem);

        _open.Add(host);

        return host;
    }

    /// <summary>A bare connection that says nothing unless told to, like a port scanner or a stranger.</summary>
    private Socket Stranger(LanHost host)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        socket.Connect(IPAddress.Loopback, host.Port);
        _open.Add(socket);

        return socket;
    }

    private static void Say(Socket socket, Message message) => socket.Send(Frames.Frame(Protocol.Encode(message)));

    private static Message Read(byte[] bytes) => Assert.IsType<Readable>(Protocol.Decode(bytes)).Message;

    /// <summary>The host closed this connection.</summary>
    private static bool IsShut(Socket socket)
    {
        try
        {
            return socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0;
        }
        catch (SocketException)
        {
            return true;
        }
    }

    private void Receive(LanHost host) => host.Receive((from, bytes) => _heard.Add((from, Read(bytes))));

    /// <summary>Runs <paramref name="frame"/> until <paramref name="isDone"/>, or fails after five seconds.</summary>
    private static void Until(Func<bool> isDone, Action frame)
    {
        var clock = Stopwatch.StartNew();

        while (!isDone())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), "nothing happened in time");

            frame();
            Thread.Sleep(5);
        }
    }

    private void Until(LanHost host, Func<bool> isDone) => Until(isDone, () => Receive(host));

    [Fact]
    public void Strangers_who_say_nothing_are_let_in_only_eight_at_a_time()
    {
        var host = Host();
        var quiet = Enumerable.Range(0, LanHost.MostQuiet).Select(_ => Stranger(host)).ToList();

        Until(host, () => host.Connections == LanHost.MostQuiet);

        var ninth = Stranger(host);

        Until(host, () => IsShut(ninth));

        Assert.Equal(LanHost.MostQuiet, host.Connections);

        Say(quiet[0], new Ping(1));
        Until(host, () => _heard.Count == 1);

        var tenth = Stranger(host);

        Until(host, () => host.Connections == LanHost.MostQuiet + 1);

        Assert.False(IsShut(tenth));
    }

    [Fact]
    public void Two_connections_from_one_address_are_two_players_with_that_address()
    {
        var host = Host();

        Say(Stranger(host), new Ping(1));
        Say(Stranger(host), new Ping(2));
        Until(host, () => _heard.Count == 2);

        var players = _heard.Select(h => h.From).Distinct().ToList();

        Assert.Equal(2, players.Count);
        Assert.All(players, player => Assert.Equal("127.0.0.1", host.AddressOf(player)));
    }

    [Fact]
    public void No_more_than_32_connections_are_open_at_once()
    {
        var host = Host();

        for (var batch = 0; batch < LanHost.MostConnections / LanHost.MostQuiet; batch++)
        {
            for (var i = 0; i < LanHost.MostQuiet; i++) Say(Stranger(host), new Ping(1));

            var heard = (batch + 1) * LanHost.MostQuiet;

            Until(host, () => _heard.Count == heard);
        }

        var extra = Stranger(host);

        Until(host, () => IsShut(extra));

        Assert.Equal(LanHost.MostConnections, host.Connections);
    }

    [Fact]
    public void A_connection_that_sends_nothing_for_10_seconds_is_closed_and_read_as_goodbye()
    {
        var host = Host();
        var quiet = Stranger(host);

        Until(host, () => host.Connections == 1);

        var talker = Stranger(host);

        Say(talker, new Ping(1));
        Until(host, () => _heard.Count == 1);

        _now = LanHost.QuietMs - 1;
        Receive(host);

        Assert.Equal(2, host.Connections);

        _now = LanHost.QuietMs;
        Receive(host);

        Assert.Equal(1, host.Connections);
        Assert.Equal((1UL, (Message)new Bye()), _heard[^1]);
        Until(host, () => IsShut(quiet));
        Assert.False(IsShut(talker));
    }

    [Fact]
    public void Closing_a_player_sends_what_was_already_waiting_then_shuts_them_and_reads_as_goodbye()
    {
        var host = Host();
        var friend = new LanFriend(IPAddress.Loopback, host.Port);
        var friendHeard = new List<Message>();
        var save = Enumerable.Range(0, 900_000).Select(i => (byte)(i * 11)).ToArray();

        _open.Add(friend);
        void BothSides()
        {
            Receive(host);
            friend.Receive((_, bytes) => friendHeard.Add(Read(bytes)));
        }

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _heard.Count == 1, BothSides);
        host.Send(1, Protocol.Encode(new SaveChunk(0, save)), isReliable: true);
        host.Close(1);
        host.Send(1, Protocol.Encode(new Pong(9)), isReliable: false);
        Until(() => friend.Problem is not null, BothSides);

        Assert.Equal(save, Assert.IsType<SaveChunk>(friendHeard[0]).Bytes);
        Assert.Equal(new Message[] { new Bye() }, friendHeard.Skip(1));
        Assert.Equal((1UL, (Message)new Bye()), _heard[^1]);
        Assert.Equal(0, host.Connections);
    }

    [Fact]
    public void Closing_a_player_while_reading_them_reads_nothing_more_from_them()
    {
        var host = Host();
        var stranger = Stranger(host);
        var heard = new List<(ulong, Message)>();

        Say(stranger, new Ping(1));
        Say(stranger, new Ping(2));
        Say(stranger, new Ping(3));
        Until(() => heard.Count > 0 && heard[^1].Item2 is Bye, () => host.Receive((from, bytes) =>
        {
            heard.Add((from, Read(bytes)));

            if (Read(bytes) is Ping) host.Close(from);
        }));

        Assert.Equal(new (ulong, Message)[] { (1, new Ping(1)), (1, new Bye()) }, heard);
    }

    /// <summary>A stranger connects and is let in, then the host closes them and finishes closing.</summary>
    private void LetInThenClose(LanHost host, ulong player)
    {
        Stranger(host);
        Until(host, () => host.Connections == 1);
        host.Close(player);
        Receive(host);

        Assert.Equal(0, host.Connections);
    }

    [Fact]
    public void An_address_the_host_closed_waits_longer_each_time_then_is_forgotten_after_10_minutes()
    {
        var host = Host();

        LetInThenClose(host, 1);

        var tooSoon = Stranger(host);

        Until(host, () => IsShut(tooSoon));

        _now = LanHost.FirstWaitMs;
        LetInThenClose(host, 2);

        _now = LanHost.FirstWaitMs + 2 * LanHost.FirstWaitMs - 1;

        var stillTooSoon = Stranger(host);

        Until(host, () => IsShut(stillTooSoon));

        _now = LanHost.FirstWaitMs + 2 * LanHost.FirstWaitMs;
        LetInThenClose(host, 3);

        _now += LanHost.ForgetMs;
        LetInThenClose(host, 4);

        _now += LanHost.FirstWaitMs;
        Stranger(host);
        Until(host, () => host.Connections == 1);
    }

    /// <summary>
    /// A friend who joins again too soon after the host closed them gets a connection that shuts before any answer.
    /// That has to read differently from nobody hosting at all, or the friend is told to check an address that is right.
    /// </summary>
    [Fact]
    public void A_friend_back_too_soon_reads_as_closed_before_an_answer()
    {
        var host = Host();

        LetInThenClose(host, 1);

        var friend = new LanFriend(IPAddress.Loopback, host.Port);

        _open.Add(friend);
        Until(() => friend.Problem is not null, () =>
        {
            Receive(host);
            friend.Receive((_, _) => { });
        });

        Assert.True(friend.WasClosedUnanswered);
    }

    [Fact]
    public void A_friend_who_heard_from_the_host_or_never_reached_one_was_not_closed_unanswered()
    {
        var host = Host();
        var friend = new LanFriend(IPAddress.Loopback, host.Port);

        _open.Add(friend);
        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _heard.Count == 1, () =>
        {
            Receive(host);
            friend.Receive((_, _) => { });
        });
        var friendHeard = 0;

        host.Send(1, Protocol.Encode(new Ping(2)), isReliable: true);
        Until(() => friendHeard > 0, () =>
        {
            Receive(host);
            friend.Receive((_, _) => friendHeard++);
        });
        host.Dispose();
        Until(() => friend.Problem is not null, () => friend.Receive((_, _) => { }));

        Assert.False(friend.WasClosedUnanswered);

        var nobody = new LanFriend(IPAddress.Loopback, host.Port);

        _open.Add(nobody);
        Until(() => nobody.Problem is not null, () => nobody.Receive((_, _) => { }));

        Assert.False(nobody.WasClosedUnanswered);
    }

    [Theory]
    [InlineData("203.0.113.9", "203.0.113.9")]
    [InlineData("::ffff:203.0.113.9", "203.0.113.9")]
    [InlineData("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2::")]
    [InlineData("2001:db8:1:3::1", "2001:db8:1:3::")]
    [InlineData("fe80::1", "fe80::1")]
    [InlineData("::1", "::1")]
    public void A_new_IPv6_address_from_the_same_home_counts_as_the_same_place(string address, string source)
    {
        Assert.Equal(IPAddress.Parse(source), LanHost.Source(IPAddress.Parse(address)));
    }

    [Fact]
    public void The_wait_stops_growing_at_a_minute()
    {
        var host = Host();

        for (var player = 1UL; player <= 8; player++)
        {
            LetInThenClose(host, player);
            _now += LanHost.MostWaitMs;
        }

        Stranger(host);
        Until(host, () => host.Connections == 1);
    }

    [Fact]
    public void A_connection_that_fails_to_be_taken_doesnt_stop_everyone_else_being_read()
    {
        var host = Host();
        var talker = Stranger(host);
        var threw = false;

        Say(talker, new Ping(1));
        Until(host, () => _heard.Count == 1);
        host.TakeConnection = listener =>
        {
            if (threw) return listener.AcceptSocket();

            threw = true;
            throw new SocketException((int)SocketError.ConnectionReset);
        };
        Say(talker, new Ping(2));
        Stranger(host);
        Thread.Sleep(50);
        Receive(host);

        Assert.True(threw);
        Assert.Equal((1UL, (Message)new Ping(2)), _heard[^1]);

        Until(host, () => host.Connections == 2);
    }

    [Fact]
    public void Stopping_hosting_returns_at_once_when_a_friend_never_closes_their_side()
    {
        var host = Host();
        var stuck = Stranger(host);

        Say(stuck, new Ping(1));
        Until(host, () => _heard.Count == 1);
        host.Send(1, Protocol.Encode(new SaveChunk(0, new byte[900_000])), isReliable: true);

        var clock = Stopwatch.StartNew();

        host.Dispose();

        Assert.True(clock.ElapsedMilliseconds < 300, $"stopping took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Leaving_returns_at_once_when_the_host_never_closes_its_side()
    {
        var host = Host();
        var friend = new LanFriend(IPAddress.Loopback, host.Port);

        _open.Add(friend);
        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _heard.Count == 1, () =>
        {
            Receive(host);
            friend.Receive((_, _) => { });
        });

        var clock = Stopwatch.StartNew();

        friend.Dispose();

        Assert.True(clock.ElapsedMilliseconds < 300, $"leaving took {clock.ElapsedMilliseconds} ms");
    }

    [Theory]
    [InlineData("192.168.1")]
    [InlineData("10")]
    [InlineData("192.168.1.256")]
    [InlineData("1.2.3.4.5")]
    [InlineData("192.168..1")]
    [InlineData("1234.1.1.1")]
    public void Numbers_that_arent_a_whole_address_are_not_an_address(string text)
    {
        Assert.Null(LanFriend.Address(text));
    }

    [Fact]
    public void Whole_addresses_still_read()
    {
        Assert.Equal(IPAddress.Parse("10.0.0.255"), LanFriend.Address("10.0.0.255"));
        Assert.Equal(IPAddress.IPv6Loopback, LanFriend.Address("::1"));
    }

    [Fact]
    public void Joining_a_half_typed_address_fails_at_once_instead_of_waiting()
    {
        var friend = new LanFriend("192.168.1", 27016);
        var heard = new List<Message>();
        var clock = Stopwatch.StartNew();

        _open.Add(friend);
        Until(() => heard.Count > 0, () => friend.Receive((_, bytes) => heard.Add(Read(bytes))));

        Assert.True(clock.ElapsedMilliseconds < 1000, $"failing took {clock.ElapsedMilliseconds} ms");
        Assert.Equal(new Bye(), Assert.Single(heard));
        Assert.Contains("HostNotFound", friend.Problem);
    }
}

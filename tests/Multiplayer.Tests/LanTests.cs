using System.Diagnostics;
using System.Net;
using Multiplayer.Adapters;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Playing over the local network, tested over real connections on this machine. Port 0 lets the system pick a free
/// port, so tests never clash with each other or with a game that is hosting.
/// </summary>
public sealed class LanTests : IDisposable
{
    private readonly LanHost _host;
    private readonly List<IDisposable> _open = new();
    private readonly List<(ulong From, Message Message)> _hostHeard = new();

    public LanTests()
    {
        _host = LanHost.Open(0, out var problem) ?? throw new InvalidOperationException(problem);
    }

    public void Dispose()
    {
        foreach (var open in _open) open.Dispose();

        _host.Dispose();
    }

    private LanFriend Friend(int? port = null)
    {
        var friend = new LanFriend(IPAddress.Loopback, port ?? _host.Port);

        _open.Add(friend);

        return friend;
    }

    private static Message Read(byte[] bytes) => Assert.IsType<Readable>(Protocol.Decode(bytes)).Message;

    /// <summary>Runs every frame's reading until <paramref name="isDone"/>, or fails after five seconds.</summary>
    private void Until(Func<bool> isDone, params (LanFriend Friend, List<Message> Heard)[] friends)
    {
        var clock = Stopwatch.StartNew();

        while (!isDone())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), "nothing arrived in time");

            _host.Receive((from, bytes) => _hostHeard.Add((from, Read(bytes))));

            foreach (var (friend, heard) in friends) friend.Receive((_, bytes) => heard.Add(Read(bytes)));

            Thread.Sleep(5);
        }
    }

    [Fact]
    public void What_a_friend_sends_before_it_has_connected_still_reaches_the_host()
    {
        var friend = Friend();
        var hello = new Hello("0.6.0", "1.1.21271", "Ann");

        friend.Send(LanFriend.Host, Protocol.Encode(hello), isReliable: true);
        Until(() => _hostHeard.Count > 0, (friend, new List<Message>()));

        Assert.Equal((1UL, (Message)hello), Assert.Single(_hostHeard));
    }

    [Fact]
    public void The_host_answers_the_player_number_it_heard_from()
    {
        var friend = Friend();
        var heard = new List<Message>();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(7)), isReliable: false);
        Until(() => _hostHeard.Count > 0, (friend, heard));
        _host.Send(_hostHeard[0].From, Protocol.Encode(new Pong(7)), isReliable: false);
        Until(() => heard.Count > 0, (friend, heard));

        Assert.Equal(new Pong(7), Assert.Single(heard));
    }

    [Fact]
    public void Two_friends_get_their_own_player_numbers()
    {
        var ann = Friend();
        var bob = Friend();

        ann.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (ann, new List<Message>()));
        bob.Send(LanFriend.Host, Protocol.Encode(new Ping(2)), isReliable: false);
        Until(() => _hostHeard.Count == 2, (bob, new List<Message>()));

        Assert.Equal(new[] { (1UL, (Message)new Ping(1)), (2UL, new Ping(2)) }, _hostHeard);
    }

    [Fact]
    public void A_big_message_and_many_small_ones_all_arrive_whole_and_in_order()
    {
        var friend = Friend();
        var heard = new List<Message>();
        var save = Enumerable.Range(0, 2_000_000).Select(i => (byte)(i * 13)).ToArray();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(0)), isReliable: false);
        Until(() => _hostHeard.Count > 0, (friend, heard));
        _host.Send(1, Protocol.Encode(new SaveChunk(0, save)), isReliable: true);

        for (uint i = 1; i <= 100; i++) _host.Send(1, Protocol.Encode(new Pong(i)), isReliable: false);

        Until(() => heard.Count == 101, (friend, heard));

        Assert.Equal(save, Assert.IsType<SaveChunk>(heard[0]).Bytes);
        Assert.Equal(Enumerable.Range(1, 100).Select(i => (Message)new Pong((uint)i)), heard.Skip(1));
    }

    [Fact]
    public void A_friend_closing_the_connection_reads_on_the_host_as_that_friend_saying_bye()
    {
        var friend = Friend();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (friend, new List<Message>()));
        friend.Dispose();
        Until(() => _hostHeard.Count == 2);

        Assert.Equal((1UL, (Message)new Bye()), _hostHeard[1]);
    }

    [Fact]
    public void The_host_closing_reads_on_the_friend_as_the_host_saying_bye_once()
    {
        var friend = Friend();
        var heard = new List<Message>();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (friend, heard));
        _host.Dispose();
        Until(() => heard.Count > 0, (friend, heard));
        friend.Receive((_, bytes) => heard.Add(Read(bytes)));

        Assert.Equal(new Bye(), Assert.Single(heard));
        Assert.NotNull(friend.Problem);
    }

    [Fact]
    public void A_host_that_says_goodbye_before_closing_did_not_cut_the_friend_off()
    {
        var friend = Friend();
        var heard = new List<Message>();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (friend, heard));
        _host.Send(1, Protocol.Encode(new Bye()), isReliable: true);
        _host.Dispose();
        Until(() => friend.Problem is not null, (friend, heard));

        Assert.True(friend.HeardBye);
        Assert.False(friend.IsCutOff);
    }

    [Fact]
    public void A_host_that_closes_without_a_goodbye_cut_the_friend_off()
    {
        var friend = Friend();
        var heard = new List<Message>();

        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(1)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (friend, heard));
        _host.Dispose();
        Until(() => friend.Problem is not null, (friend, heard));

        Assert.False(friend.HeardBye);
        Assert.True(friend.IsCutOff);
    }

    [Fact]
    public void A_friend_can_connect_by_computer_name()
    {
        var friend = new LanFriend("localhost", _host.Port);

        _open.Add(friend);
        friend.Send(LanFriend.Host, Protocol.Encode(new Ping(7)), isReliable: false);
        Until(() => _hostHeard.Count == 1, (friend, new List<Message>()));

        Assert.Equal(new Ping(7), _hostHeard[0].Message);
    }

    [Fact]
    public void Connecting_where_nobody_is_hosting_reads_as_bye_with_the_reason()
    {
        var closed = LanHost.Open(0, out _)!;
        var port = closed.Port;

        closed.Dispose();

        var friend = Friend(port);
        var heard = new List<Message>();

        Until(() => heard.Count > 0, (friend, heard));

        Assert.Equal(new Bye(), Assert.Single(heard));
        Assert.Contains("connect", friend.Problem);
    }

    [Fact]
    public void Hosting_on_a_port_already_in_use_says_why_it_failed()
    {
        var second = LanHost.Open(_host.Port, out var problem);

        Assert.Null(second);
        Assert.Contains(_host.Port.ToString(), problem);
    }

    [Fact]
    public void An_address_can_be_typed_as_numbers_or_as_localhost()
    {
        Assert.Equal(IPAddress.Parse("192.168.1.20"), LanFriend.Address(" 192.168.1.20 "));
        Assert.Equal(IPAddress.Loopback, LanFriend.Address("localhost"));
        Assert.Null(LanFriend.Address("my friend's pc"));
    }
}

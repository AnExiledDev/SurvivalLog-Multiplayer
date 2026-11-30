using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BothLinksTests
{
    private const ulong LanFriend = 2;
    private const ulong SteamFriend = 76561198000000001;

    private readonly FakeSteam _lan = new();
    private readonly FakeHostLink _steam = new();

    private BothLinks Links() => new(_lan, _steam);

    [Fact]
    public void Each_player_is_sent_to_over_the_connection_they_came_in_on()
    {
        var links = Links();

        links.Send(LanFriend, Protocol.Encode(new Ping(1)), isReliable: false);
        links.Send(SteamFriend, Protocol.Encode(new Ping(2)), isReliable: true);

        Assert.Equal(new Ping(1), Assert.Single(_lan.Out.To<Ping>(LanFriend)));
        Assert.Empty(_lan.Out.To<Ping>(SteamFriend));
        Assert.Equal(new Ping(2), Assert.Single(_steam.Out.To<Ping>(SteamFriend)));
        Assert.Empty(_steam.Out.To<Ping>(LanFriend));
    }

    [Fact]
    public void Closing_a_player_shuts_only_the_connection_they_came_in_on()
    {
        var links = Links();

        links.Close(LanFriend);
        links.Close(SteamFriend);

        Assert.Equal(new[] { LanFriend }, _lan.Out.Closed);
        Assert.Equal(new[] { SteamFriend }, _steam.Out.Closed);
    }

    [Fact]
    public void A_player_has_the_address_of_the_connection_they_came_in_on()
    {
        var links = Links();
        _lan.Out.Addresses[LanFriend] = "192.168.1.30";
        _steam.Out.Addresses[SteamFriend] = "steam friend";

        Assert.Equal("192.168.1.30", links.AddressOf(LanFriend));
        Assert.Equal("steam friend", links.AddressOf(SteamFriend));
    }

    [Fact]
    public void Both_connections_are_read()
    {
        var links = Links();
        var heard = new List<ulong>();

        _lan.Arrive(LanFriend, new Ping(1));
        _steam.Arrive(SteamFriend, new Ping(2));
        links.Accept(SteamFriend);
        links.Receive((player, _) => heard.Add(player));

        Assert.Equal(new[] { LanFriend, SteamFriend }, heard);
    }

    [Fact]
    public void Hosting_shows_on_Steam()
    {
        var links = Links();

        links.StartHosting("0.10.0");

        Assert.Equal("0.10.0", _steam.Hosting);

        links.StopHosting();

        Assert.Equal("", _steam.Hosting);
    }

    [Fact]
    public void Steam_ids_and_local_numbers_never_overlap()
    {
        Assert.True(BothLinks.IsLan(1));
        Assert.True(BothLinks.IsLan(uint.MaxValue));
        Assert.False(BothLinks.IsLan(76561197960265729));
    }
}

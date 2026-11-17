using System.Text.Json;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WindowViewTests
{
    private const ulong SteamFriend = 76561198000000001;

    private static WindowView View(PublicAddress? address = null, BagsPanel? bags = null) => new(
        WindowTab.Players,
        WindowRole.Hosting,
        IsChinese: false,
        Hotkey: "None",
        new HostPanel(true, null, 27960, new[] { "192.168.1.20:27960" }, address ?? new PublicAddress.Hidden(), "pw \"quoted\"", HasSteam: true, Friends: 1, MostFriends: 3),
        new JoinPanel("", "Ann", new RecentHost[0], HasSteam: true, new SteamHostRow[0], null, null),
        new[]
        {
            new PlayerRow(SteamFriend, "Bo", IsHost: false, IsMe: false, PingMs: 48, "Home", PlayerState.Playing, 1, null, null),
        },
        bags);

    [Fact]
    public void A_Steam_id_reaches_the_page_exactly()
    {
        using var json = JsonDocument.Parse(View().ToJson());

        Assert.Equal(SteamFriend.ToString(), json.RootElement.GetProperty("players")[0].GetProperty("id").GetString());
    }

    [Fact]
    public void The_internet_address_is_left_out_until_the_host_asks_for_it()
    {
        var hidden = View().ToJson();
        var found = View(new PublicAddress.Found("203.0.113.9:27960")).ToJson();

        Assert.DoesNotContain("203.0.113.9", hidden);

        using var json = JsonDocument.Parse(found);

        Assert.Equal("203.0.113.9:27960", json.RootElement.GetProperty("host").GetProperty("public").GetProperty("address").GetString());
    }

    [Fact]
    public void A_password_with_quotes_still_reads_as_JSON()
    {
        using var json = JsonDocument.Parse(View().ToJson());

        Assert.Equal("pw \"quoted\"", json.RootElement.GetProperty("host").GetProperty("password").GetString());
    }

    [Fact]
    public void Only_a_host_gets_the_bags()
    {
        using var friend = JsonDocument.Parse(View().ToJson());

        Assert.Equal(JsonValueKind.Null, friend.RootElement.GetProperty("bags").ValueKind);

        var bags = new BagsPanel(
            new[] { new BagFriendRow("Bo", BagFriendState.Saved, 2) },
            new OpenBag("Bo", BagFriendState.Saved, new[] { new BagItemRow(new BagItem.Kept(1), 1001, "Rope", 2, null) }),
            new[] { new BagTarget(-1, "Your bag", IsMe: true) });

        using var host = JsonDocument.Parse(View(bags: bags).ToJson());
        var item = host.RootElement.GetProperty("bags").GetProperty("open").GetProperty("items")[0];

        Assert.Equal("k1", item.GetProperty("key").GetString());
        Assert.Equal("saved", host.RootElement.GetProperty("bags").GetProperty("friends")[0].GetProperty("state").GetString());
    }
}

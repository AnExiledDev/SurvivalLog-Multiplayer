using System.Text.Json;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WindowViewTests
{
    private const ulong SteamFriend = 76561198000000001;

    private static WindowView View(PublicAddress? address = null, BagsPanel? bags = null, string skin = "Ask", bool isChinese = false) => new(
        WindowTab.Players,
        WindowRole.Hosting,
        isChinese,
        Hotkey: "None",
        new HostPanel(true, null, 27960, new[] { "192.168.1.20:27960" }, address ?? new PublicAddress.Hidden(), "pw \"quoted\"", HasSteam: true, Friends: 1, MostFriends: 3),
        new JoinPanel("", "Ann", new RecentHost[0], HasSteam: true, new SteamHostRow[0], null, null),
        new[]
        {
            new PlayerRow(SteamFriend, "Bo", IsHost: false, IsMe: false, PingMs: 48, "Home", PlayerState.Playing, 1, null, null),
        },
        bags,
        SkinPanel.For(skin, isChinese));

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

    [Fact]
    public void The_Skin_tab_asks_while_the_setting_says_ask_and_nothing_is_picked_yet()
    {
        using var json = JsonDocument.Parse(View(skin: "Ask").ToJson());
        var skin = json.RootElement.GetProperty("skin");

        Assert.True(skin.GetProperty("asking").GetBoolean());
        Assert.Equal(Skins.Normal, skin.GetProperty("chosen").GetInt32());
    }

    [Fact]
    public void The_Skin_tab_marks_the_picked_skin_and_stops_asking()
    {
        using var json = JsonDocument.Parse(View(skin: "Veteran").ToJson());
        var skin = json.RootElement.GetProperty("skin");

        Assert.False(skin.GetProperty("asking").GetBoolean());
        Assert.Equal(1004, skin.GetProperty("chosen").GetInt32());
    }

    [Fact]
    public void The_Skin_tab_lists_every_skin_by_row_in_the_player_s_language()
    {
        using var english = JsonDocument.Parse(View().ToJson());
        using var chinese = JsonDocument.Parse(View(isChinese: true).ToJson());
        var options = english.RootElement.GetProperty("skin").GetProperty("options").EnumerateArray().ToList();
        var veteran = chinese.RootElement.GetProperty("skin").GetProperty("options").EnumerateArray().Single(option => option.GetProperty("id").GetInt32() == 1004);

        Assert.Equal(Skins.All.Select(s => s.Row), options.Select(option => option.GetProperty("id").GetInt32()));
        Assert.Equal(Skins.All.Select(s => s.English), options.Select(option => option.GetProperty("name").GetString()));
        Assert.Equal("退伍军人", veteran.GetProperty("name").GetString());
    }

    [Fact]
    public void A_name_with_a_script_tag_reaches_the_page_as_escaped_text()
    {
        // The JSON goes straight into the page's script as open(...) or update(...), so a raw '<' could close the
        // script tag and a raw U+2028 could end the line in the middle of a string.
        var raw = HostileView.Of(WindowTab.Players, WindowRole.Hosting).ToJson();

        Assert.DoesNotContain("<", raw);
        Assert.DoesNotContain("\u2028", raw);
        Assert.DoesNotContain("\u2029", raw);

        using var json = JsonDocument.Parse(raw);

        Assert.Equal(HostileView.Text, json.RootElement.GetProperty("players")[0].GetProperty("name").GetString());
    }

    [Fact]
    public void A_panel_that_fails_to_read_shows_empty_and_the_rest_of_the_window_still_draws()
    {
        var logged = new List<string>();
        var failures = new Failures(logged.Add);

        var host = WindowView.Part<HostPanel>(failures, "show the host panel", () => throw new InvalidOperationException("no port"), HostPanel.Empty);
        var join = WindowView.Part<JoinPanel>(failures, "show the join panel", () => throw new InvalidOperationException("no name"), JoinPanel.Empty);
        var skin = WindowView.Part<SkinPanel>(failures, "show the skin panel", () => throw new InvalidOperationException("no skins"), SkinPanel.Empty);
        var players = WindowView.Part<IReadOnlyList<PlayerRow>>(failures, "show the players", () => new[] { new PlayerRow(SteamFriend, "Bo", false, false, 48, "Home", PlayerState.Playing, 1, null, null) }, Array.Empty<PlayerRow>());

        var view = new WindowView(WindowTab.Host, WindowRole.Hosting, false, "", host, join, players, null, skin);

        using var json = JsonDocument.Parse(view.ToJson());

        Assert.False(json.RootElement.GetProperty("host").GetProperty("canHost").GetBoolean());
        Assert.Equal("", json.RootElement.GetProperty("join").GetProperty("name").GetString());
        Assert.Equal(0, json.RootElement.GetProperty("skin").GetProperty("options").GetArrayLength());
        Assert.Equal("Bo", json.RootElement.GetProperty("players")[0].GetProperty("name").GetString());
        Assert.Equal("hosting", json.RootElement.GetProperty("role").GetString());
        Assert.Equal(3, failures.Count);
        Assert.StartsWith("Couldn't show the host panel: System.InvalidOperationException: no port", logged[0]);
    }
}

using System.Text.Json;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WindowViewEscapingTests
{
    // A Steam name can be anything. The page gets the JSON as script text, so a raw "<" could close the script tag and
    // a raw line separator ends a JavaScript string early.
    private const string Hostile = "</script><img src=x onerror=alert(1)>\u2028\u2029";

    private static string Json(string name) => new WindowView(
        WindowTab.Players,
        WindowRole.Hosting,
        IsChinese: false,
        Hotkey: "None",
        new HostPanel(true, null, 27960, new[] { "192.168.1.20:27960" }, new PublicAddress.Hidden(), name, HasSteam: true, Friends: 1, MostFriends: 3),
        new JoinPanel("", name, new RecentHost[0], HasSteam: true, new SteamHostRow[0], null, null),
        new[]
        {
            new PlayerRow(76561198000000001, name, IsHost: false, IsMe: false, PingMs: 48, "Home", PlayerState.Playing, 1, null, null),
        },
        null,
        SkinPanel.For("Ask", false)).ToJson();

    [Fact]
    public void A_players_name_cant_close_the_pages_script_tag()
    {
        var raw = Json(Hostile);

        Assert.DoesNotContain("<", raw);
        Assert.DoesNotContain(">", raw);
    }

    [Fact]
    public void A_players_name_cant_end_a_script_string_with_a_line_separator()
    {
        var raw = Json(Hostile);

        Assert.DoesNotContain("\u2028", raw);
        Assert.DoesNotContain("\u2029", raw);
    }

    [Fact]
    public void The_escaped_name_still_reads_back_exactly()
    {
        using var json = JsonDocument.Parse(Json(Hostile));

        Assert.Equal(Hostile, json.RootElement.GetProperty("players")[0].GetProperty("name").GetString());
    }
}

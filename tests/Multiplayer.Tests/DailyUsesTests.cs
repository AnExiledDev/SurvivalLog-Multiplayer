using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class DailyUsesTests
{
    [Fact]
    public void The_host_keeps_the_game_s_own_count_so_a_save_played_alone_counts_as_before()
    {
        Assert.Equal("ffuse.daily.11", DailyUses.KeyFor("ffuse.daily.11", null));
        Assert.Equal("ffuse.daily.11", DailyUses.KeyFor("ffuse.daily.11", ""));
    }

    [Theory]
    [InlineData(11)] // read
    [InlineData(207)] // shower
    [InlineData(212)] // toilet
    [InlineData(215)] // count the supplies on a shelf
    [InlineData(1780)] // furniture added by mods
    public void A_friend_gets_their_own_use_of_a_rest_a_game_or_a_wash(int ledger)
    {
        Assert.Equal($"ffuse.daily.{ledger}.Ann", DailyUses.KeyFor($"ffuse.daily.{ledger}", "Ann"));
    }

    [Fact]
    public void Two_friends_and_the_host_each_count_on_their_own()
    {
        var keys = new HashSet<string>
        {
            DailyUses.KeyFor("ffuse.daily.12", null),
            DailyUses.KeyFor("ffuse.daily.12", "Ann"),
            DailyUses.KeyFor("ffuse.daily.12", "Bob"),
        };

        Assert.Equal(3, keys.Count);
    }

    [Theory]
    [InlineData(202)] // water the plants
    [InlineData(204)] // take a tissue
    [InlineData(210)] // rummage for items
    [InlineData(213)] // make ice
    [InlineData(1730)] // repair the stairs
    public void A_use_that_takes_something_out_of_the_world_stays_shared(int ledger)
    {
        Assert.Equal($"ffuse.daily.{ledger}", DailyUses.KeyFor($"ffuse.daily.{ledger}", "Ann"));
    }

    [Theory]
    [InlineData("ffuse.cd.11")]
    [InlineData("ffuse.daily.")]
    [InlineData("ffuse.daily.abc")]
    [InlineData("ffuse.daily.-11")]
    [InlineData("other.11")]
    public void A_key_that_isn_t_a_daily_furniture_count_is_left_alone(string key)
    {
        Assert.Equal(key, DailyUses.KeyFor(key, "Ann"));
    }

    [Fact]
    public void Every_friend_s_count_is_cleared_with_the_game_s_at_midnight()
    {
        // The game clears every counter that starts with "ffuse.daily." when the day starts.
        Assert.StartsWith("ffuse.daily.", DailyUses.KeyFor("ffuse.daily.11", "Ann"));
        Assert.StartsWith("ffuse.daily.", DailyUses.ItemKey(2405, "Ann"));
    }

    [Theory]
    [InlineData("Ann")]
    [InlineData("A.nn")]
    [InlineData("12")]
    public void A_friend_s_item_count_reads_back_as_the_item_it_counts(string player)
    {
        Assert.True(DailyUses.TryItemOf(DailyUses.ItemKey(2405, player), player, out var item));
        Assert.Equal(2405, item);
    }

    [Fact]
    public void An_item_count_of_another_friend_is_not_theirs()
    {
        Assert.False(DailyUses.TryItemOf(DailyUses.ItemKey(2405, "Bob"), "Ann", out _));
        Assert.False(DailyUses.TryItemOf(DailyUses.ItemKey(2405, "Ann"), "nn", out _));
        Assert.False(DailyUses.TryItemOf("ffuse.daily.11.Ann", "Ann", out _));
    }

    [Fact]
    public void The_host_finds_a_friend_s_name_from_their_character()
    {
        var names = new Dictionary<string, long> { ["Ann"] = 7, ["Bob"] = 9 };

        Assert.Equal("Bob", DailyUses.NameOf(9, names));
        Assert.Null(DailyUses.NameOf(3, names));
        Assert.Null(DailyUses.NameOf(0, names));
    }

    [Fact]
    public void A_friend_finds_their_own_name_from_the_character_the_host_gave_them()
    {
        var roster = new[]
        {
            new RosterEntry(1, "Host", IsHost: true, -1, 1, Body: 5),
            new RosterEntry(2, "Ann", IsHost: false, 30, 1, Body: 7),
            new RosterEntry(3, "Bob", IsHost: false, 40, 1, Body: 9),
        };

        Assert.Equal("Ann", DailyUses.OwnName(7, roster));
        Assert.Null(DailyUses.OwnName(5, roster));
        Assert.Null(DailyUses.OwnName(null, roster));
        Assert.Null(DailyUses.OwnName(0, roster));
        Assert.Null(DailyUses.OwnName(7, null));
    }
}

/// <summary>Checks the list of personal daily uses against the furniture function table in game-ref's Data Dump.</summary>
[Trait("Category", "GameBuild")]
public class DailyUsesGameBuildTests
{
    [Fact]
    public void Every_personal_ledger_is_a_function_with_a_daily_limit()
    {
        var limits = DailyLimits();

        Assert.All(DailyUses.OwnLedgers, ledger =>
            Assert.True(limits.TryGetValue(ledger, out var max) && max > 0, $"function {ledger} has no daily limit in Config_FurnitureFunc"));
    }

    [Fact]
    public void Every_function_with_a_daily_limit_was_sorted_into_personal_or_shared()
    {
        var unsorted = new List<int>();

        foreach (var (id, max) in DailyLimits())
        {
            if (max > 0 && !DailyUses.OwnLedgers.Contains(id) && !Shared.Contains(id)) unsorted.Add(id);
        }

        Assert.True(unsorted.Count == 0, "functions with a daily limit nobody sorted: " + string.Join(", ", unsorted));
    }

    /// <summary>
    /// The functions with a daily limit that stay shared, since a use takes something out of the world or gives items,
    /// food or belief: plants, tissues, rummaging, ice, books, searches, the abandoned can, obstacles, the car dealer's
    /// sink, boiling water, the try outs, the decorations that give points, the repairs, the magazine pile and the cat's
    /// sofa. 13, 104 and 105 are test rows no furniture uses, and 7241 and 7242 count under 226.
    /// </summary>
    private static readonly HashSet<int> Shared = new()
    {
        13, 104, 105, 202, 204, 209, 210, 213, 216, 217, 251, 401, 402, 1107, 1707, 1710, 1712, 1713, 1714, 1715, 1716,
        1717, 1730, 1731, 1739, 1749, 1757, 2109, 7241, 7242, 48705, 48706,
    };

    private static Dictionary<int, int> DailyLimits()
    {
        var limits = new Dictionary<int, int>();

        foreach (var line in File.ReadLines(DataDump("Config_FurnitureFunc.jsonl")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            using var row = JsonDocument.Parse(line);
            limits[row.RootElement.GetProperty("ID").GetInt32()] = row.RootElement.GetProperty("DailyMax").GetInt32();
        }

        return limits;
    }

    private static string DataDump(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "game-ref", "BepInEx", "data-dump", name);

            if (File.Exists(file)) return file;
        }

        throw new FileNotFoundException($"no game-ref/BepInEx/data-dump/{name} above the tests; run tools/refresh-game-ref.sh");
    }
}

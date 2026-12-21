using System.Text.Json;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class SkinsTests
{
    private static readonly RosterEntry Host = new(0, "Ann", IsHost: true, -1, 3, Body: 500, null, Skin: 1003);
    private static readonly RosterEntry Bo = new(76561198000000001, "Bo", IsHost: false, 48, 3, Body: 600, null, Skin: 18);
    private static readonly RosterEntry Cy = new(76561198000000002, "Cy", IsHost: false, 210, 3, Body: 700, null);

    [Fact]
    public void Every_skin_comes_back_from_its_setting_value()
    {
        foreach (var skin in Skins.All)
        {
            Assert.Equal(skin.Row, Skins.FromSetting(Skins.SettingFor(skin.Row)));
        }
    }

    [Theory]
    [InlineData("Ask")]
    [InlineData("Default")]
    [InlineData("")]
    [InlineData("Zombie")]
    public void Ask_default_and_anything_unknown_keep_the_character_s_look(string value)
    {
        Assert.Equal(Skins.Normal, Skins.FromSetting(value));
    }

    [Fact]
    public void The_setting_lists_default_first_then_ask_then_every_skin()
    {
        Assert.Equal(new[] { "Default", "Ask" }, Skins.SettingValues.Take(2));
        Assert.Equal(Skins.All.Select(skin => skin.Key), Skins.SettingValues.Skip(2));
    }

    [Fact]
    public void A_saved_value_that_is_no_longer_on_the_list_keeps_the_look_without_asking()
    {
        // BepInEx sets a saved value that isn't on the list to the first one, so a Normal saved by 0.12.2 or earlier
        // turns into it. It has to keep the look and not open the Skin tab again.
        var first = Skins.SettingValues[0];

        Assert.Equal(Skins.Normal, Skins.FromSetting(first));
        Assert.False(Skins.IsAsking(first));
    }

    [Fact]
    public void Only_ask_is_asking()
    {
        Assert.True(Skins.IsAsking("Ask"));
        Assert.False(Skins.IsAsking("Default"));
        Assert.False(Skins.IsAsking("Veteran"));
    }

    [Fact]
    public void No_two_skins_share_a_row_or_a_setting_value()
    {
        Assert.Equal(Skins.All.Count, Skins.All.Select(skin => skin.Row).Distinct().Count());
        Assert.Equal(Skins.All.Count, Skins.All.Select(skin => skin.Key.ToLowerInvariant()).Distinct().Count());
        Assert.DoesNotContain(Skins.All, skin => skin.Row == Skins.Normal);
        Assert.DoesNotContain(Skins.All, skin => skin.Key is Skins.AskKey or Skins.DefaultKey);
    }

    [Theory]
    [InlineData(1003, 1003)]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(-1, 0)]
    public void A_row_a_friend_sends_is_kept_only_when_it_is_a_skin(int sent, int kept)
    {
        Assert.Equal(kept, Skins.Checked(sent));
    }

    [Fact]
    public void The_host_shows_every_player_s_skin_on_their_character_and_skips_normal_ones()
    {
        var looks = Skins.ForHost(new[] { Host, Bo, Cy });

        Assert.Equal(new Dictionary<long, int> { [500] = 1003, [600] = 18 }, looks);
    }

    [Fact]
    public void The_host_skips_a_friend_whose_character_is_not_in_the_world_yet()
    {
        var looks = Skins.ForHost(new[] { Host, Bo with { Body = 0 } });

        Assert.Equal(new Dictionary<long, int> { [500] = 1003 }, looks);
    }

    [Fact]
    public void A_friend_sees_everyone_by_the_ids_on_their_copy_and_their_skin_from_their_setting()
    {
        var ids = new Dictionary<long, long> { [500] = 9500, [600] = 9600, [700] = 9700 };

        // Bo just picked the Veteran; the roster still says the Little Girl until the host's next one.
        var looks = Skins.ForFriend(new[] { Host, Bo, Cy }, myBody: 600, mySkin: 1004, Local(ids));

        Assert.Equal(new Dictionary<long, int> { [9500] = 1003, [9600] = 1004 }, looks);
    }

    [Fact]
    public void A_friend_who_went_back_to_normal_is_left_out_even_while_the_roster_still_has_their_old_skin()
    {
        var ids = new Dictionary<long, long> { [500] = 500, [600] = 600 };

        var looks = Skins.ForFriend(new[] { Host, Bo }, myBody: 600, mySkin: Skins.Normal, Local(ids));

        Assert.Equal(new Dictionary<long, int> { [500] = 1003 }, looks);
    }

    [Fact]
    public void A_character_this_copy_has_not_matched_yet_is_left_out()
    {
        var ids = new Dictionary<long, long> { [600] = 600 };

        var looks = Skins.ForFriend(new[] { Host, Bo }, myBody: 600, mySkin: 1004, Local(ids));

        Assert.Equal(new Dictionary<long, int> { [600] = 1004 }, looks);
    }

    [Fact]
    public void Before_a_friend_knows_which_character_is_theirs_every_other_player_still_shows_their_skin()
    {
        var ids = new Dictionary<long, long> { [500] = 500, [600] = 600 };

        var looks = Skins.ForFriend(new[] { Host, Bo }, myBody: null, mySkin: 1004, Local(ids));

        Assert.Equal(new Dictionary<long, int> { [500] = 1003, [600] = 18 }, looks);
    }

    [Fact]
    public void Every_skin_has_a_picture_for_the_Skin_tab()
    {
        var folder = SourceFolder("src", "Multiplayer", "Skins");

        Assert.All(Skins.All, skin => Assert.True(File.Exists(Path.Combine(folder, $"{skin.Row}.png")), $"no picture for {skin.Name.En}"));
    }

    [Theory]
    [InlineData("Игрок - Заведующий складом", "Player - Warehouse Manager", "Warehouse Manager", "Заведующий складом")]
    [InlineData("학생", "Student", "Student", "학생")]
    [InlineData("Продавщица-консультант", "Sales Assistant", "Sales Assistant", "Продавщица-консультант")]
    [InlineData("중년-손님", "Middle-Aged Customer", "Middle-Aged Customer", "중년-손님")]
    public void A_translation_pack_names_a_look_without_the_player_prefix(string shown, string english, string name, string expected)
    {
        Assert.Equal(expected, Skins.PackName(shown, english, name));
    }

    [Theory]
    [InlineData("Student", "Student", "Student")]
    [InlineData("", "Student", "Student")]
    [InlineData("학생", null, "Student")]
    [InlineData("손님", "Customer", "Young Woman")]
    public void The_pack_s_name_is_skipped_when_the_pack_has_no_line_for_the_look_or_names_another_person(string shown, string? english, string name)
    {
        Assert.Null(Skins.PackName(shown, english, name));
    }

    private static Func<long, long?> Local(Dictionary<long, long> ids) => host => ids.TryGetValue(host, out var local) ? local : null;

    private static string SourceFolder(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var folder = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());

            if (Directory.Exists(folder)) return folder;
        }

        throw new DirectoryNotFoundException($"no {Path.Combine(parts)} above the tests");
    }
}

/// <summary>
/// Checks each skin against the player table in game-ref's Data Dump, so a game update that moves a row or renames a
/// model fails here instead of showing the wrong person in a player's game.
/// </summary>
[Trait("Category", "GameBuild")]
public class SkinsGameBuildTests
{
    [Fact]
    public void Every_skin_is_a_row_of_the_player_table_with_the_model_the_mod_expects()
    {
        var models = PlayerModels();

        Assert.All(Skins.All, skin =>
        {
            Assert.True(models.TryGetValue(skin.Row, out var model), $"no row {skin.Row} ({skin.Name.En}) in Config_Player");
            Assert.Equal(skin.Model, model);
        });
    }

    [Fact]
    public void Every_look_but_the_two_customers_has_the_game_s_English_name_so_a_translation_pack_names_it()
    {
        using var english = JsonDocument.Parse(File.ReadAllText(DataDump("lang-en.json")));
        var fromPack = Skins.All
            .Where(skin => Skins.PackName("pack", english.RootElement.GetProperty($"Player_Name_{skin.Row}").GetString(), skin.Name.En) != null)
            .Select(skin => skin.Row);

        Assert.Equal(Skins.All.Select(skin => skin.Row).Except(new[] { 20, 21 }), fromPack);
    }

    private static Dictionary<int, string> PlayerModels()
    {
        var models = new Dictionary<int, string>();

        foreach (var line in File.ReadLines(DataDump("Config_Player.jsonl")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            using var row = JsonDocument.Parse(line);
            models[row.RootElement.GetProperty("ID").GetInt32()] = row.RootElement.GetProperty("SpineName").GetString() ?? "";
        }

        return models;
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

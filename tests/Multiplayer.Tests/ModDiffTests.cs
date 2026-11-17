using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ModDiffTests
{
    private static readonly ModEntry Toolkit = new("com.dev.toolkit", "Exiled's Toolkit", "0.23.1");
    private static readonly ModEntry Packs = new("com.dev.packrat", "Pack Rat", "0.4.0");
    private static readonly ModEntry Power = new("com.dev.power", "Power Manager", "0.3.0");

    [Fact]
    public void The_same_mods_on_the_same_versions_match()
    {
        Assert.True(ModDiff.Compare(new[] { Toolkit, Packs }, new[] { Packs, Toolkit }).IsSame);
    }

    [Fact]
    public void A_mod_only_one_player_has_is_named_on_their_side()
    {
        var diff = ModDiff.Compare(new[] { Toolkit, Packs }, new[] { Toolkit, Power });

        Assert.Equal(new[] { Packs }, diff.OnlyMine);
        Assert.Equal(new[] { Power }, diff.OnlyTheirs);
        Assert.Empty(diff.Different);
        Assert.False(diff.IsSame);
    }

    [Fact]
    public void A_mod_on_another_version_shows_both_versions()
    {
        var theirs = Packs with { Version = "0.3.9" };

        var diff = ModDiff.Compare(new[] { Toolkit, Packs }, new[] { Toolkit, theirs });

        Assert.Equal(new[] { new VersionGap(Packs, theirs) }, diff.Different);
        Assert.Empty(diff.OnlyMine);
        Assert.Empty(diff.OnlyTheirs);
    }

    [Fact]
    public void Mods_are_listed_by_name()
    {
        var diff = ModDiff.Compare(new[] { Power, Toolkit, Packs }, new ModEntry[0]);

        Assert.Equal(new[] { Toolkit, Packs, Power }, diff.OnlyMine);
    }

    [Fact]
    public void A_list_with_the_same_mod_twice_still_compares()
    {
        var diff = ModDiff.Compare(new[] { Packs, Packs with { Version = "9.9.9" } }, new[] { Packs });

        Assert.True(diff.IsSame);
    }
}

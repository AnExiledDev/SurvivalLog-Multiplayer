using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class KeptFriendsTests
{
    private const int ThisRun = 3;

    private static readonly byte[] AnnsBag = { 1, 2, 3 };
    private static readonly byte[] AnnsNewBag = { 4, 5 };
    private static readonly byte[] BobsBag = { 9 };

    private static Dictionary<string, byte[]> Characters(params (string Name, byte[] Save)[] characters) =>
        characters.ToDictionary(pair => pair.Name, pair => pair.Save);

    [Fact]
    public void A_kept_file_reads_back_every_friends_character_and_its_run()
    {
        var kept = new Kept(ThisRun, Characters(("Ann", AnnsBag), ("Bob", BobsBag)));

        var read = KeptFriends.Decode(KeptFriends.Encode(kept));

        Assert.NotNull(read);
        Assert.Equal(ThisRun, read.Run);
        Assert.Equal(AnnsBag, read.Characters["Ann"]);
        Assert.Equal(BobsBag, read.Characters["Bob"]);
        Assert.Equal(2, read.Characters.Count);
    }

    [Fact]
    public void The_same_characters_always_give_the_same_file()
    {
        var one = new Kept(ThisRun, Characters(("Ann", AnnsBag), ("Bob", BobsBag)));
        var other = new Kept(ThisRun, Characters(("Bob", BobsBag), ("Ann", AnnsBag)));

        Assert.Equal(KeptFriends.Encode(one), KeptFriends.Encode(other));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 2, 0, 0 })]
    [InlineData(new byte[] { 1, 6, 1, 3, 65 })]
    public void A_file_this_mod_didnt_write_reads_as_nothing(byte[] bytes)
    {
        Assert.Null(KeptFriends.Decode(bytes));
    }

    [Fact]
    public void A_file_with_bytes_after_the_last_character_reads_as_nothing()
    {
        var bytes = KeptFriends.Encode(new Kept(ThisRun, Characters(("Ann", AnnsBag)))).Append((byte)7).ToArray();

        Assert.Null(KeptFriends.Decode(bytes));
    }

    [Fact]
    public void Characters_from_an_earlier_run_never_come_back_after_a_restart()
    {
        var kept = new Kept(ThisRun, Characters(("Ann", AnnsBag)));

        Assert.Empty(kept.For(ThisRun + 1));
        Assert.Equal(AnnsBag, kept.For(ThisRun)["Ann"]);
    }

    [Fact]
    public void A_save_puts_each_character_in_the_world_over_its_old_copy()
    {
        var merged = KeptFriends.Merge(Characters(("Ann", AnnsBag)), new Dictionary<string, InWorld> { ["Ann"] = new InWorld.Alive(AnnsNewBag) });

        Assert.Equal(AnnsNewBag, merged["Ann"]);
    }

    [Fact]
    public void A_friend_who_hasnt_joined_since_the_load_keeps_their_character()
    {
        var merged = KeptFriends.Merge(Characters(("Ann", AnnsBag), ("Bob", BobsBag)), new Dictionary<string, InWorld> { ["Ann"] = new InWorld.Alive(AnnsNewBag) });

        Assert.Equal(BobsBag, merged["Bob"]);
    }

    [Fact]
    public void A_character_that_died_is_dropped_so_its_friend_starts_over()
    {
        var merged = KeptFriends.Merge(Characters(("Ann", AnnsBag), ("Bob", BobsBag)), new Dictionary<string, InWorld> { ["Ann"] = new InWorld.Dead() });

        Assert.False(merged.ContainsKey("Ann"));
        Assert.True(merged.ContainsKey("Bob"));
    }

    [Fact]
    public void A_friend_who_joined_for_the_first_time_is_kept_from_the_next_save()
    {
        var merged = KeptFriends.Merge(Characters(), new Dictionary<string, InWorld> { ["Ann"] = new InWorld.Alive(AnnsBag) });

        Assert.Equal(AnnsBag, merged["Ann"]);
    }
}

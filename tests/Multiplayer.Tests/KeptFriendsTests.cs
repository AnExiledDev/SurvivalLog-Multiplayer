using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class KeptFriendsTests
{
    private const int ThisRun = 3;
    private const int ThisStamp = 7;

    private static readonly byte[] AnnsBag = { 1, 2, 3 };
    private static readonly byte[] AnnsNewBag = { 4, 5 };
    private static readonly byte[] BobsBag = { 9 };

    private static Dictionary<string, byte[]> Characters(params (string Name, byte[] Save)[] characters) =>
        characters.ToDictionary(pair => pair.Name, pair => pair.Save);

    [Fact]
    public void A_kept_file_reads_back_every_friends_character_and_its_run()
    {
        var kept = new Kept(ThisRun, ThisStamp, Characters(("Ann", AnnsBag), ("Bob", BobsBag)));

        var read = KeptFriends.Decode(KeptFriends.Encode(kept));

        Assert.NotNull(read);
        Assert.Equal(ThisRun, read.Run);
        Assert.Equal(ThisStamp, read.Stamp);
        Assert.Equal(AnnsBag, read.Characters["Ann"]);
        Assert.Equal(BobsBag, read.Characters["Bob"]);
        Assert.Equal(2, read.Characters.Count);
    }

    [Fact]
    public void The_same_characters_always_give_the_same_file()
    {
        var one = new Kept(ThisRun, ThisStamp, Characters(("Ann", AnnsBag), ("Bob", BobsBag)));
        var other = new Kept(ThisRun, ThisStamp, Characters(("Bob", BobsBag), ("Ann", AnnsBag)));

        Assert.Equal(KeptFriends.Encode(one), KeptFriends.Encode(other));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 3, 0, 0, 0 })]
    [InlineData(new byte[] { 1, 6, 1, 3, 65 })]
    public void A_file_this_mod_didnt_write_reads_as_nothing(byte[] bytes)
    {
        Assert.Null(KeptFriends.Decode(bytes));
    }

    [Fact]
    public void A_file_with_bytes_after_the_last_character_reads_as_nothing()
    {
        var bytes = KeptFriends.Encode(new Kept(ThisRun, ThisStamp, Characters(("Ann", AnnsBag)))).Append((byte)7).ToArray();

        Assert.Null(KeptFriends.Decode(bytes));
    }

    [Fact]
    public void Characters_from_an_earlier_run_never_come_back_after_a_restart()
    {
        var kept = new Kept(ThisRun, ThisStamp, Characters(("Ann", AnnsBag)));

        Assert.Empty(kept.For(ThisRun + 1, ThisStamp));
        Assert.Equal(AnnsBag, kept.For(ThisRun, ThisStamp)["Ann"]);
    }

    // The host saves on day 4 with Ann's bag full, then the game rolls the world back to day 3. That save still has the
    // stamp from day 3, so the day 4 bag must not come back on top of it, or the items are in the world twice.
    [Fact]
    public void Characters_saved_after_the_day_the_game_rolled_back_to_dont_come_back()
    {
        const int DayThreeStamp = 3;
        var keptOnDayFour = new Kept(ThisRun, ThisStamp, Characters(("Ann", AnnsBag)));

        Assert.Empty(keptOnDayFour.For(ThisRun, DayThreeStamp));
    }

    // A file from before stamps were added, next to a save that never had one: the friends' characters must still load.
    [Fact]
    public void A_file_from_before_stamps_still_matches_a_save_with_no_stamp()
    {
        var wire = new WireWriter();

        wire.Byte(1);
        wire.VarInt(ThisRun);
        wire.VarUInt(1);
        wire.String("Ann");
        wire.Bytes(AnnsBag);

        var read = KeptFriends.Decode(wire.ToArray());

        Assert.NotNull(read);
        Assert.Equal(AnnsBag, read.For(ThisRun, KeptFriends.NoStamp)["Ann"]);
    }

    [Fact]
    public void A_new_stamp_is_never_the_no_stamp_value_or_the_last_one()
    {
        var rolls = new Queue<int>(new[] { KeptFriends.NoStamp, ThisStamp, KeptFriends.NoStamp, ThisStamp, 42 });

        Assert.Equal(42, KeptFriends.NextStamp(ThisStamp, rolls.Dequeue));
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

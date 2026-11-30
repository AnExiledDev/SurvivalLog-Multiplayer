using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class KeptFriendsTests
{
    private const int ThisRun = 3;
    private const int ThisStamp = 7;

    // The game keeps three day copies here, so day 4 goes in slot 1 and day 5 in slot 2.
    private const int Slots = 3;

    private const int DayFourStamp = 40;
    private const int DayFiveStamp = 50;
    private const int AfterTakeStamp = 51;

    private static readonly byte[] AnnsBag = { 1, 2, 3 };
    private static readonly byte[] AnnsNewBag = { 4, 5 };
    private static readonly byte[] AnnsEmptiedBag = { 6 };
    private static readonly byte[] BobsBag = { 9 };

    private static Dictionary<string, byte[]> Characters(params (string Name, byte[] Save)[] characters) =>
        characters.ToDictionary(pair => pair.Name, pair => pair.Save);

    private static Kept At(int stamp, params (string Name, byte[] Save)[] characters) => new(ThisRun, stamp, Characters(characters));

    private static KeptAt Stamp(int stamp) => new(ThisRun, stamp);

    private static GameSnapshot.Day DayCopy(int day) => new(day % Slots);

    private static KeptHistory RoundTrip(KeptHistory history) => KeptFriends.Decode(KeptFriends.Encode(history)) ?? throw new InvalidOperationException("the file didn't read back");

    /// <summary>
    /// Day 4 saved with Ann's full bag and the game kept a copy of it, then day 5 the same, then the host took from
    /// Ann's bag on day 5 and saved again.
    /// </summary>
    private static KeptHistory TakenFromOnDayFive() =>
        KeptHistory.Of(At(DayFourStamp, ("Ann", AnnsBag)))
            .Pinned(DayCopy(4), Stamp(DayFourStamp))
            .Saved(At(DayFiveStamp, ("Ann", AnnsBag)), Stamp(DayFourStamp))
            .Pinned(DayCopy(5), Stamp(DayFiveStamp))
            .Saved(At(AfterTakeStamp, ("Ann", AnnsEmptiedBag)), Stamp(DayFiveStamp));

    [Fact]
    public void A_kept_file_reads_back_every_friends_character_and_its_run()
    {
        var read = RoundTrip(KeptHistory.Of(At(ThisStamp, ("Ann", AnnsBag), ("Bob", BobsBag))));
        var characters = read.For(ThisRun, ThisStamp);

        Assert.Equal(Stamp(ThisStamp), read.Current);
        Assert.Equal(AnnsBag, characters["Ann"]);
        Assert.Equal(BobsBag, characters["Bob"]);
        Assert.Equal(2, characters.Count);
    }

    [Fact]
    public void A_kept_file_reads_back_every_stamp_and_which_copy_holds_it()
    {
        var read = RoundTrip(TakenFromOnDayFive().Pinned(new GameSnapshot.Ending(2), Stamp(AfterTakeStamp)));

        Assert.Equal(Stamp(AfterTakeStamp), read.Current);
        Assert.Equal(AnnsBag, read.For(ThisRun, DayFourStamp)["Ann"]);
        Assert.Equal(AnnsBag, read.For(ThisRun, DayFiveStamp)["Ann"]);
        Assert.Equal(AnnsEmptiedBag, read.For(ThisRun, AfterTakeStamp)["Ann"]);
        Assert.Equal(Stamp(DayFourStamp), read.Pins[DayCopy(4)]);
        Assert.Equal(Stamp(DayFiveStamp), read.Pins[DayCopy(5)]);
        Assert.Equal(Stamp(AfterTakeStamp), read.Pins[new GameSnapshot.Ending(2)]);
        Assert.Equal(3, read.Pins.Count);
    }

    [Fact]
    public void The_same_characters_always_give_the_same_file()
    {
        var one = KeptHistory.Of(At(DayFourStamp, ("Ann", AnnsBag), ("Bob", BobsBag)))
            .Pinned(DayCopy(4), Stamp(DayFourStamp))
            .Saved(At(DayFiveStamp, ("Ann", AnnsBag)), Stamp(DayFourStamp))
            .Pinned(new GameSnapshot.Ending(1), Stamp(DayFiveStamp));
        var other = KeptHistory.Of(At(DayFourStamp, ("Bob", BobsBag), ("Ann", AnnsBag)))
            .Pinned(new GameSnapshot.Ending(1), Stamp(DayFourStamp))
            .Pinned(DayCopy(4), Stamp(DayFourStamp))
            .Saved(At(DayFiveStamp, ("Ann", AnnsBag)), Stamp(DayFourStamp))
            .Pinned(new GameSnapshot.Ending(1), Stamp(DayFiveStamp));

        Assert.Equal(KeptFriends.Encode(one), KeptFriends.Encode(other));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 9, 0, 0, 0 })]
    [InlineData(new byte[] { 1, 6, 1, 3, 65 })]
    public void A_file_this_mod_didnt_write_reads_as_nothing(byte[] bytes)
    {
        Assert.Null(KeptFriends.Decode(bytes));
    }

    [Fact]
    public void A_file_with_bytes_after_the_last_character_reads_as_nothing()
    {
        var bytes = KeptFriends.Encode(KeptHistory.Of(At(ThisStamp, ("Ann", AnnsBag)))).Append((byte)7).ToArray();

        Assert.Null(KeptFriends.Decode(bytes));
    }

    // A file that says the save's stamp is one it has no characters for would give the friends nothing back.
    [Fact]
    public void A_file_without_the_characters_for_its_latest_stamp_reads_as_nothing()
    {
        var wire = new WireWriter();

        wire.Byte(3);
        wire.VarInt(ThisRun);
        wire.VarInt(ThisStamp);
        wire.VarUInt(1);
        wire.VarInt(ThisRun);
        wire.VarInt(ThisStamp + 1);
        wire.VarUInt(0);
        wire.VarUInt(0);

        Assert.Null(KeptFriends.Decode(wire.ToArray()));
    }

    [Fact]
    public void Characters_from_an_earlier_run_never_come_back_after_a_restart()
    {
        var history = KeptHistory.Of(At(ThisStamp, ("Ann", AnnsBag)));

        Assert.Empty(history.For(ThisRun + 1, ThisStamp));
        Assert.Equal(AnnsBag, history.For(ThisRun, ThisStamp)["Ann"]);
    }

    // The host took from Ann's kept bag on day 5 and saved, then the game went back to day 4. Day 4's copy of the save
    // has day 4's stamp, so Ann gets her bag as it was that day, with the items the host took still in it.
    [Fact]
    public void Going_back_to_day_four_after_a_take_on_day_five_gives_the_day_four_bag()
    {
        var history = RoundTrip(TakenFromOnDayFive());

        Assert.Equal(AnnsBag, history.For(ThisRun, DayFourStamp)["Ann"]);
    }

    // The host saved on day 4 and again on day 5 with a new bag for Ann, then the game went back to day 4. Ann's
    // character must come back, and with the day 4 bag, or the day 5 items are in the world twice.
    [Fact]
    public void Going_back_to_an_earlier_day_gives_that_days_characters_instead_of_nothing()
    {
        var history = KeptHistory.Of(At(DayFourStamp, ("Ann", AnnsBag), ("Bob", BobsBag)))
            .Pinned(DayCopy(4), Stamp(DayFourStamp))
            .Saved(At(DayFiveStamp, ("Ann", AnnsNewBag), ("Bob", BobsBag)), Stamp(DayFourStamp));

        var dayFour = RoundTrip(history).For(ThisRun, DayFourStamp);

        Assert.Equal(AnnsBag, dayFour["Ann"]);
        Assert.Equal(BobsBag, dayFour["Bob"]);
    }

    // After going back to day 4, the next save is made from day 4's characters. The day 5 stamp the game wrote over
    // is gone from the save on disk once the game is done, so nothing needs it unless a copy still holds it.
    [Fact]
    public void A_save_after_going_back_keeps_what_the_copies_hold_and_drops_the_rest()
    {
        const int NextStamp = 60;

        var history = TakenFromOnDayFive().Saved(At(NextStamp, ("Ann", AnnsBag)), Stamp(DayFourStamp));
        var kept = history.Entries.Select(entry => entry.At).ToHashSet();

        Assert.Equal(new HashSet<KeptAt> { Stamp(DayFourStamp), Stamp(DayFiveStamp), Stamp(NextStamp) }, kept);
    }

    [Fact]
    public void A_stamp_no_copy_holds_is_dropped_two_saves_later()
    {
        var history = KeptHistory.Of(At(1, ("Ann", AnnsBag)))
            .Saved(At(2, ("Ann", AnnsBag)), Stamp(1))
            .Saved(At(3, ("Ann", AnnsNewBag)), Stamp(2));

        Assert.Equal(new HashSet<KeptAt> { Stamp(2), Stamp(3) }, history.Entries.Select(entry => entry.At).ToHashSet());
        Assert.Empty(history.For(ThisRun, 1));
    }

    [Fact]
    public void A_stamp_a_copy_holds_stays_through_any_number_of_saves()
    {
        var history = KeptHistory.Of(At(1, ("Ann", AnnsBag))).Pinned(new GameSnapshot.Ending(4), Stamp(1));

        for (var stamp = 2; stamp < 10; stamp++) history = history.Saved(At(stamp, ("Ann", AnnsNewBag)), Stamp(stamp - 1));

        Assert.Equal(AnnsBag, history.For(ThisRun, 1)["Ann"]);
        Assert.Equal(3, history.Entries.Count());
    }

    // Day 7 goes in the same slot as day 4, so day 4's copy is gone and so is its need for those characters.
    [Fact]
    public void A_day_copy_written_over_drops_the_stamp_only_it_held()
    {
        const int DaySevenStamp = 70;

        var history = TakenFromOnDayFive()
            .Saved(At(DaySevenStamp, ("Ann", AnnsEmptiedBag)), Stamp(AfterTakeStamp))
            .Pinned(DayCopy(7), Stamp(DaySevenStamp));

        Assert.Empty(history.For(ThisRun, DayFourStamp));
        Assert.Equal(AnnsBag, history.For(ThisRun, DayFiveStamp)["Ann"]);
        Assert.Equal(Stamp(DaySevenStamp), history.Pins[DayCopy(4)]);
    }

    [Fact]
    public void Noting_a_copy_never_drops_the_latest_characters()
    {
        var history = KeptHistory.Of(At(DayFourStamp, ("Ann", AnnsBag)))
            .Saved(At(DayFiveStamp, ("Ann", AnnsNewBag)), Stamp(DayFourStamp))
            .Pinned(DayCopy(5), Stamp(DayFourStamp));

        Assert.Equal(AnnsNewBag, history.For(ThisRun, DayFiveStamp)["Ann"]);
    }

    // A new save made from day 4's copy or an ending copy has that copy's stamp, so it gets the characters from then.
    [Fact]
    public void A_new_save_made_from_a_copy_keeps_that_copys_characters()
    {
        var made = TakenFromOnDayFive().Only(Stamp(DayFourStamp));

        Assert.NotNull(made);
        Assert.Equal(Stamp(DayFourStamp), made.Current);
        Assert.Equal(AnnsBag, made.For(ThisRun, DayFourStamp)["Ann"]);
        Assert.Single(made.Entries);
        Assert.Empty(made.Pins);
    }

    [Fact]
    public void A_new_save_made_from_a_stamp_nothing_was_kept_for_gets_no_file()
    {
        Assert.Null(TakenFromOnDayFive().Only(Stamp(ThisStamp)));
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

    // A file from before the history was added holds the characters of the last save only, and still loads with it.
    [Fact]
    public void A_file_with_one_stamp_still_matches_its_save()
    {
        var wire = new WireWriter();

        wire.Byte(2);
        wire.VarInt(ThisRun);
        wire.VarInt(ThisStamp);
        wire.VarUInt(1);
        wire.String("Ann");
        wire.Bytes(AnnsBag);

        var read = KeptFriends.Decode(wire.ToArray());

        Assert.NotNull(read);
        Assert.Equal(Stamp(ThisStamp), read.Current);
        Assert.Equal(AnnsBag, read.For(ThisRun, ThisStamp)["Ann"]);
        Assert.Empty(read.Pins);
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

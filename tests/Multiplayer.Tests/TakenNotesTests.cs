using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TakenNotesTests
{
    private const int Run = 3;

    // Stamps of saves made one after another: A, then B over A, then C over B. D is made over A after going back to it.
    private const int A = 11;
    private const int B = 22;
    private const int C = 33;
    private const int D = 44;

    private static readonly TakenItem[] Rope = { new(1001, 2) };

    private static TakenNotes Notes()
    {
        var next = 0L;

        return new TakenNotes(Run, () => ++next);
    }

    /// <summary>The notes file after a take from Ann was saved at <see cref="B"/>.</summary>
    private static TakenNotes SavedAtB()
    {
        var world = Notes();
        var file = Notes();

        world.Add("Ann", Rope);
        file.Saved(A, B, world.TakeAll());

        return file;
    }

    [Fact]
    public void Each_take_is_its_own_note_with_its_own_id()
    {
        var notes = Notes();

        var first = notes.Add("Ann", Rope);
        var second = notes.Add("Ann", new[] { new TakenItem(1001, 3) });

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(new[] { first, second }, notes.For("Ann", A));
    }

    [Fact]
    public void Nothing_taken_leaves_no_note()
    {
        var notes = Notes();

        var note = notes.Add("Ann", new[] { new TakenItem(1001, 0) });

        Assert.Empty(note.Items);
        Assert.True(notes.IsEmpty);
    }

    [Fact]
    public void A_note_stays_until_the_friend_says_they_have_it()
    {
        var notes = Notes();
        var note = notes.Add("Ann", Rope);

        notes.For("Ann", A);

        Assert.Single(notes.For("Ann", A));
        Assert.True(notes.Forget("Ann", new[] { note.Id }));
        Assert.Empty(notes.For("Ann", A));
    }

    [Fact]
    public void A_friend_can_only_forget_their_own_notes()
    {
        var notes = Notes();
        var note = notes.Add("Ann", Rope);

        Assert.False(notes.Forget("Bo", new[] { note.Id }));
        Assert.Single(notes.For("Ann", A));
    }

    [Fact]
    public void A_saved_take_is_told_in_its_save_and_in_saves_made_after_it()
    {
        var file = SavedAtB();

        file.Saved(B, C, Array.Empty<(string, TakenNote)>());

        Assert.Single(file.For("Ann", B));
        Assert.Single(file.For("Ann", C));
    }

    [Fact]
    public void A_take_undone_by_going_back_a_day_is_never_told()
    {
        var file = SavedAtB();

        // The host went back to the day saved at A, which is before the take, and saved again.
        Assert.Empty(file.For("Ann", A));

        file.Saved(A, D, Array.Empty<(string, TakenNote)>());

        Assert.Empty(file.For("Ann", D));
    }

    [Fact]
    public void Takes_not_saved_yet_are_told_whatever_save_is_loaded()
    {
        var notes = Notes();

        notes.Add("Ann", Rope);

        Assert.Single(notes.For("Ann", D));
    }

    [Fact]
    public void Forgetting_the_last_note_forgets_the_saves_too_so_the_file_stays_small()
    {
        var file = SavedAtB();
        file.Saved(B, C, Array.Empty<(string, TakenNote)>());
        var note = Assert.Single(file.For("Ann", C));

        file.Forget("Ann", new[] { note.Id });

        Assert.True(file.IsEmpty);
        Assert.Equal(0, file.Links);
    }

    [Fact]
    public void A_save_with_no_note_at_or_before_it_is_not_remembered()
    {
        var file = Notes();

        file.Saved(A, B, Array.Empty<(string, TakenNote)>());

        Assert.Equal(0, file.Links);
    }

    [Fact]
    public void Notes_read_back_from_their_file_with_their_ids_and_saves()
    {
        var file = SavedAtB();
        file.Saved(B, C, Array.Empty<(string, TakenNote)>());
        var bo = Notes();
        var unsaved = bo.Add("Bo", new[] { new TakenItem(-7, 40) });
        file.Saved(C, C, new[] { ("Bo", unsaved) });

        var read = TakenNotes.Decode(file.Encode(), Run);

        var ann = Assert.Single(file.For("Ann", C));
        var annRead = Assert.Single(read.For("Ann", C));
        var boRead = Assert.Single(read.For("Bo", C));
        Assert.Equal(ann.Id, annRead.Id);
        Assert.Equal(Rope, annRead.Items);
        Assert.Empty(read.For("Ann", A));
        Assert.Equal(unsaved.Id, boRead.Id);
        Assert.Equal(unsaved.Items, boRead.Items);
        Assert.Equal(file.Encode(), read.Encode());
    }

    [Fact]
    public void A_file_from_before_ids_is_told_and_its_note_can_be_forgotten_after_reading_it_again()
    {
        var wire = new WireWriter();
        wire.Byte(1);
        wire.VarInt(Run);
        wire.VarUInt(1);
        wire.String("Ann");
        wire.VarUInt(1);
        wire.VarInt(1001);
        wire.VarInt(2);
        var bytes = wire.ToArray();

        var note = Assert.Single(TakenNotes.Decode(bytes, Run).For("Ann", D));
        var again = TakenNotes.Decode(bytes, Run);

        Assert.Equal(Rope, note.Items);
        Assert.True(again.Forget("Ann", new[] { note.Id }));
    }

    [Fact]
    public void Notes_from_before_a_restart_are_dropped()
    {
        var read = TakenNotes.Decode(SavedAtB().Encode(), Run + 1);

        Assert.True(read.IsEmpty);
        Assert.Equal(Run + 1, read.Run);
    }

    [Fact]
    public void A_broken_file_reads_as_no_notes()
    {
        var bytes = SavedAtB().Encode();

        Assert.True(TakenNotes.Decode(bytes[..^1], Run).IsEmpty);
        Assert.True(TakenNotes.Decode(new byte[] { 9, 1, 2 }, Run).IsEmpty);
        Assert.True(TakenNotes.Decode(new byte[0], Run).IsEmpty);
    }

    [Fact]
    public void A_damaged_or_newer_file_is_told_apart_from_one_from_another_run()
    {
        var whole = SavedAtB().Encode();
        var newer = (byte[])whole.Clone();
        newer[0] = 99;

        Assert.True(TakenNotes.CanRead(whole));
        Assert.False(TakenNotes.CanRead(whole[..^1]));
        Assert.False(TakenNotes.CanRead(newer));
        Assert.False(TakenNotes.CanRead(Array.Empty<byte>()));
    }
}

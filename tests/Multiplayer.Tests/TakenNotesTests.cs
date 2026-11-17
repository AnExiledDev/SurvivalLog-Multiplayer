using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TakenNotesTests
{
    private const int Run = 3;

    [Fact]
    public void Takes_of_the_same_item_add_up()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });
        notes.Add("Ann", new[] { new TakenItem(1001, 3), new TakenItem(1002, 1) });

        Assert.Equal(new[] { new TakenItem(1001, 5), new TakenItem(1002, 1) }, notes.Take("Ann"));
    }

    [Fact]
    public void A_friend_is_told_once()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });
        notes.Take("Ann");

        Assert.Empty(notes.Take("Ann"));
    }

    [Fact]
    public void Nothing_taken_leaves_no_note()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 0) });

        Assert.Empty(notes.Names);
    }

    [Fact]
    public void Notes_read_back_from_their_file()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });
        notes.Add("Bo", new[] { new TakenItem(-7, 40) });

        var read = TakenNotes.Decode(notes.Encode(), Run);

        Assert.Equal(new[] { new TakenItem(1001, 2) }, read.Take("Ann"));
        Assert.Equal(new[] { new TakenItem(-7, 40) }, read.Take("Bo"));
    }

    [Fact]
    public void Notes_from_before_a_restart_are_dropped()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });

        var read = TakenNotes.Decode(notes.Encode(), Run + 1);

        Assert.Empty(read.Names);
        Assert.Equal(Run + 1, read.Run);
    }

    [Fact]
    public void A_broken_file_reads_as_no_notes()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });

        var bytes = notes.Encode();

        Assert.Empty(TakenNotes.Decode(bytes[..^1], Run).Names);
        Assert.Empty(TakenNotes.Decode(new byte[] { 9, 1, 2 }, Run).Names);
        Assert.Empty(TakenNotes.Decode(new byte[0], Run).Names);
    }

    [Fact]
    public void A_copy_keeps_its_own_notes()
    {
        var notes = new TakenNotes(Run);

        notes.Add("Ann", new[] { new TakenItem(1001, 2) });

        var copy = notes.Copy();

        notes.Take("Ann");

        Assert.Equal(new[] { new TakenItem(1001, 2) }, copy.Take("Ann"));
    }
}

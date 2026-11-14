using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A local network connection is one stream of bytes, so messages must come out whole however the bytes arrive.</summary>
public class FramesTests
{
    private static byte[] Message(int length, int seed = 1) => Enumerable.Range(0, length).Select(i => (byte)(i * seed + 3)).ToArray();

    private static List<byte[]> Read(FrameReader reader, byte[] stream, int pieceBytes)
    {
        var whole = new List<byte[]>();

        for (var offset = 0; offset < stream.Length; offset += pieceBytes)
        {
            var length = Math.Min(pieceBytes, stream.Length - offset);

            reader.Add(stream.AsSpan(offset, length), whole.Add);
        }

        return whole;
    }

    [Fact]
    public void A_message_arriving_in_one_piece_comes_out_as_it_went_in()
    {
        var sent = Message(300);
        var whole = Read(new FrameReader(), Frames.Frame(sent), pieceBytes: 10_000);

        Assert.Equal(sent, Assert.Single(whole));
    }

    [Fact]
    public void A_message_arriving_one_byte_at_a_time_still_comes_out_whole_and_only_once()
    {
        var sent = Message(300);
        var whole = Read(new FrameReader(), Frames.Frame(sent), pieceBytes: 1);

        Assert.Equal(sent, Assert.Single(whole));
    }

    [Fact]
    public void Several_messages_in_one_read_come_out_in_order()
    {
        var first = Message(5, seed: 1);
        var second = Message(0);
        var third = Message(70, seed: 9);
        var stream = Frames.Frame(first).Concat(Frames.Frame(second)).Concat(Frames.Frame(third)).ToArray();

        var whole = Read(new FrameReader(), stream, pieceBytes: stream.Length);

        Assert.Equal(new[] { first, second, third }, whole);
    }

    [Fact]
    public void Messages_bigger_than_the_buffer_still_come_out_whole()
    {
        var big = Message(300_000, seed: 7);
        var small = Message(12);
        var stream = Frames.Frame(big).Concat(Frames.Frame(small)).ToArray();

        var whole = Read(new FrameReader(), stream, pieceBytes: 4_093);

        Assert.Equal(new[] { big, small }, whole);
    }

    [Fact]
    public void Reading_many_messages_in_odd_pieces_loses_nothing()
    {
        var sent = Enumerable.Range(1, 200).Select(i => Message(i * 37 % 1000, seed: i)).ToList();
        var stream = sent.SelectMany(Frames.Frame).ToArray();

        var whole = Read(new FrameReader(), stream, pieceBytes: 977);

        Assert.Equal(sent, whole);
    }

    [Fact]
    public void A_length_no_message_could_have_stops_the_reading_for_good()
    {
        var reader = new FrameReader();
        var broken = new byte[] { 0xFF, 0xFF, 0xFF, 0x7F, 1, 2, 3 };
        var whole = new List<byte[]>();

        reader.Add(broken, whole.Add);
        reader.Add(Frames.Frame(Message(4)), whole.Add);

        Assert.NotNull(reader.Problem);
        Assert.Empty(whole);
    }

    [Fact]
    public void A_negative_length_stops_the_reading()
    {
        var reader = new FrameReader();

        reader.Add(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, _ => { });

        Assert.NotNull(reader.Problem);
    }
}

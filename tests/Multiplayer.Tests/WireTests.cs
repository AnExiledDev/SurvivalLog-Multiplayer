using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WireTests
{
    [Theory]
    [InlineData(0UL, 1)]
    [InlineData(127UL, 1)]
    [InlineData(128UL, 2)]
    [InlineData(16_383UL, 2)]
    [InlineData(16_384UL, 3)]
    [InlineData(ulong.MaxValue, 10)]
    public void Whole_numbers_come_back_and_small_ones_stay_short(ulong value, int bytes)
    {
        var wire = new WireWriter();

        wire.VarUInt(value);

        Assert.Equal(bytes, wire.Length);
        Assert.Equal(value, new WireReader(wire.ToArray()).VarUInt());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(-1L)]
    [InlineData(63L)]
    [InlineData(-64L)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void Signed_numbers_come_back(long value)
    {
        var wire = new WireWriter();

        wire.VarInt(value);

        Assert.Equal(value, new WireReader(wire.ToArray()).VarInt());
    }

    [Fact]
    public void Minus_one_takes_one_byte_like_one()
    {
        var minus = new WireWriter();
        var plus = new WireWriter();

        minus.VarInt(-1);
        plus.VarInt(1);

        Assert.Equal(1, minus.Length);
        Assert.Equal(1, plus.Length);
    }

    [Fact]
    public void Every_kind_of_value_comes_back_in_order()
    {
        var wire = new WireWriter(1);

        wire.Byte(200);
        wire.Bool(true);
        wire.Bool(false);
        wire.Float(-3.25f);
        wire.Float(float.MaxValue);
        wire.ULong(0x0123_4567_89AB_CDEFUL);
        wire.String("Hello 你好");
        wire.String("");
        wire.Bytes(new byte[] { 9, 8, 7 });
        wire.Bytes(Array.Empty<byte>());

        var reader = new WireReader(wire.ToArray());

        Assert.Equal(200, reader.Byte());
        Assert.True(reader.Bool());
        Assert.False(reader.Bool());
        Assert.Equal(-3.25f, reader.Float());
        Assert.Equal(float.MaxValue, reader.Float());
        Assert.Equal(0x0123_4567_89AB_CDEFUL, reader.ULong());
        Assert.Equal("Hello 你好", reader.String());
        Assert.Equal("", reader.String());
        Assert.Equal(new byte[] { 9, 8, 7 }, reader.Bytes());
        Assert.Empty(reader.Bytes());
        Assert.True(reader.IsAtEnd);
    }

    [Fact]
    public void A_float_is_written_little_end_first()
    {
        var wire = new WireWriter();

        wire.Float(1f);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x80, 0x3F }, wire.ToArray());
    }

    [Fact]
    public void Text_length_counts_bytes_not_letters()
    {
        var wire = new WireWriter();

        wire.String("你");

        Assert.Equal(new byte[] { 3, 0xE4, 0xBD, 0xA0 }, wire.ToArray());
    }

    [Fact]
    public void Reading_past_the_end_throws()
    {
        Assert.Throws<WireException>(() => new WireReader(Array.Empty<byte>()).Byte());
        Assert.Throws<WireException>(() => new WireReader(new byte[] { 1, 2, 3 }).Float());
        Assert.Throws<WireException>(() => new WireReader(new byte[7]).ULong());
    }

    [Fact]
    public void A_number_cut_short_throws()
    {
        Assert.Throws<WireException>(() => new WireReader(new byte[] { 0x80, 0x80 }).VarUInt());
    }

    [Fact]
    public void A_number_longer_than_ten_bytes_throws()
    {
        var tooLong = Enumerable.Repeat((byte)0xFF, 10).Append((byte)0x01).ToArray();

        Assert.Throws<WireException>(() => new WireReader(tooLong).VarUInt());
    }

    [Fact]
    public void A_bool_that_is_not_zero_or_one_throws()
    {
        Assert.Throws<WireException>(() => new WireReader(new byte[] { 2 }).Bool());
    }

    [Fact]
    public void Text_longer_than_what_is_left_throws()
    {
        Assert.Throws<WireException>(() => new WireReader(new byte[] { 5, (byte)'a', (byte)'b' }).String());
        Assert.Throws<WireException>(() => new WireReader(new byte[] { 5, 1, 2 }).Bytes());
    }

    [Fact]
    public void A_number_too_big_for_its_type_throws()
    {
        var tooBigForInt = new WireWriter();
        var tooBigForUInt = new WireWriter();

        tooBigForInt.VarInt((long)int.MaxValue + 1);
        tooBigForUInt.VarUInt((ulong)uint.MaxValue + 1);

        Assert.Throws<WireException>(() => new WireReader(tooBigForInt.ToArray()).Int());
        Assert.Throws<WireException>(() => new WireReader(tooBigForUInt.ToArray()).UInt());
    }

    [Fact]
    public void The_edges_of_int_and_uint_still_fit()
    {
        var wire = new WireWriter();

        wire.VarInt(int.MinValue);
        wire.VarInt(int.MaxValue);
        wire.VarUInt(uint.MaxValue);

        var reader = new WireReader(wire.ToArray());

        Assert.Equal(int.MinValue, reader.Int());
        Assert.Equal(int.MaxValue, reader.Int());
        Assert.Equal(uint.MaxValue, reader.UInt());
    }

    [Fact]
    public void An_item_count_that_cannot_fit_in_what_is_left_throws()
    {
        var wire = new WireWriter();

        wire.VarUInt(3);
        wire.Byte(0);
        wire.Byte(0);
        wire.Byte(0);
        wire.Byte(0);
        wire.Byte(0);

        Assert.Throws<WireException>(() => new WireReader(wire.ToArray()).Items(2));
        Assert.Equal(3, new WireReader(wire.ToArray()).Items(1));
    }

    [Fact]
    public void A_huge_item_count_throws_instead_of_making_a_huge_list()
    {
        var wire = new WireWriter();

        wire.VarUInt(ulong.MaxValue);

        Assert.Throws<WireException>(() => new WireReader(wire.ToArray()).Items(1));
    }

    [Theory]
    [InlineData(0x02)]
    [InlineData(0x7F)]
    public void A_tenth_byte_with_more_than_the_top_bit_throws_instead_of_losing_bits(byte tenth)
    {
        var bytes = Enumerable.Repeat((byte)0xFF, 9).Append(tenth).ToArray();

        Assert.Throws<WireException>(() => new WireReader(bytes).VarUInt());
    }

    [Fact]
    public void A_tenth_byte_of_one_is_the_biggest_number()
    {
        var bytes = Enumerable.Repeat((byte)0xFF, 9).Append((byte)0x01).ToArray();

        Assert.Equal(ulong.MaxValue, new WireReader(bytes).VarUInt());
    }

    [Fact]
    public void Text_longer_than_its_limit_throws_and_text_at_the_limit_reads()
    {
        var wire = new WireWriter();

        wire.String("abcd");

        Assert.Equal("abcd", new WireReader(wire.ToArray()).String(4));
        Assert.Throws<WireException>(() => new WireReader(wire.ToArray()).String(3));
    }

    [Fact]
    public void The_text_limit_counts_letters_not_bytes()
    {
        var wire = new WireWriter();

        wire.String("安安");

        Assert.Equal("安安", new WireReader(wire.ToArray()).String(2));
    }

    [Fact]
    public void More_bytes_than_their_limit_throw()
    {
        var wire = new WireWriter();

        wire.Bytes(new byte[5]);

        Assert.Equal(5, new WireReader(wire.ToArray()).Bytes(5).Length);
        Assert.Throws<WireException>(() => new WireReader(wire.ToArray()).Bytes(4));
    }

    [Fact]
    public void An_item_count_over_its_limit_throws_even_when_the_bytes_are_there()
    {
        var wire = new WireWriter();

        wire.VarUInt(3);
        wire.Byte(0);
        wire.Byte(0);
        wire.Byte(0);

        Assert.Equal(3, new WireReader(wire.ToArray()).Items(1, most: 3));
        Assert.Throws<WireException>(() => new WireReader(wire.ToArray()).Items(1, most: 2));
    }

    [Fact]
    public void A_list_made_from_a_count_off_the_wire_starts_small()
    {
        Assert.Equal(10, WireReader.Presize(10));
        Assert.Equal(WireReader.MostPresized, WireReader.Presize(64_000_000));
    }
}

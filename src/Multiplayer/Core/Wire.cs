using System;
using System.Text;

namespace Multiplayer.Core;

/// <summary>Bytes from another player that can't be read: cut short, a length past the end, or a kind this version doesn't know.</summary>
public sealed class WireException : Exception
{
    public WireException(string message) : base(message)
    {
    }
}

/// <summary>
/// Writes the values a message is made of. Whole numbers are written 7 bits a byte, so small ids and counts take one or
/// two bytes; signed ones are zigzagged first so -1 is as short as 1. Floats are 4 bytes, little end first.
/// </summary>
public sealed class WireWriter
{
    private byte[] _buffer;
    private int _length;

    public WireWriter(int capacity = 64) => _buffer = new byte[Math.Max(capacity, 16)];

    public int Length => _length;

    public void Byte(byte value)
    {
        Room(1);
        _buffer[_length++] = value;
    }

    public void Bool(bool value) => Byte(value ? (byte)1 : (byte)0);

    public void VarUInt(ulong value)
    {
        Room(10);

        while (value >= 0x80)
        {
            _buffer[_length++] = (byte)(value | 0x80);
            value >>= 7;
        }

        _buffer[_length++] = (byte)value;
    }

    public void VarInt(long value) => VarUInt((ulong)((value << 1) ^ (value >> 63)));

    public void Float(float value)
    {
        Room(4);
        var bits = BitConverter.SingleToInt32Bits(value);

        _buffer[_length++] = (byte)bits;
        _buffer[_length++] = (byte)(bits >> 8);
        _buffer[_length++] = (byte)(bits >> 16);
        _buffer[_length++] = (byte)(bits >> 24);
    }

    /// <summary>A full 8 bytes, for values that are rarely small, such as hashes.</summary>
    public void ULong(ulong value)
    {
        Room(8);

        for (var i = 0; i < 8; i++) _buffer[_length++] = (byte)(value >> (8 * i));
    }

    public void String(string value)
    {
        var count = Encoding.UTF8.GetByteCount(value);

        VarUInt((ulong)count);
        Room(count);
        _length += Encoding.UTF8.GetBytes(value, 0, value.Length, _buffer, _length);
    }

    public void Bytes(ReadOnlySpan<byte> value)
    {
        VarUInt((ulong)value.Length);
        Room(value.Length);
        value.CopyTo(_buffer.AsSpan(_length));
        _length += value.Length;
    }

    public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();

    private void Room(int count)
    {
        if (_length + count <= _buffer.Length) return;

        var bigger = new byte[Math.Max(_buffer.Length * 2, _length + count)];

        _buffer.AsSpan(0, _length).CopyTo(bigger);
        _buffer = bigger;
    }
}

/// <summary>Reads what <see cref="WireWriter"/> wrote, in the same order. Anything that doesn't fit throws <see cref="WireException"/>.</summary>
public sealed class WireReader
{
    private readonly byte[] _data;
    private int _position;

    public WireReader(byte[] data) => _data = data;

    public bool IsAtEnd => _position == _data.Length;

    public int Left => _data.Length - _position;

    public byte Byte()
    {
        Need(1, "a byte");
        return _data[_position++];
    }

    public bool Bool() => Byte() switch
    {
        0 => false,
        1 => true,
        var other => throw new WireException($"{other} is not true or false"),
    };

    public ulong VarUInt()
    {
        ulong value = 0;

        for (var shift = 0; shift < 64; shift += 7)
        {
            Need(1, "a number");
            var next = _data[_position++];

            value |= (ulong)(next & 0x7F) << shift;

            if ((next & 0x80) == 0) return value;
        }

        throw new WireException("a number runs past 10 bytes");
    }

    public long VarInt()
    {
        var raw = VarUInt();

        return (long)(raw >> 1) ^ -(long)(raw & 1);
    }

    public int Int()
    {
        var value = VarInt();

        if (value is < int.MinValue or > int.MaxValue) throw new WireException($"{value} does not fit in an int");

        return (int)value;
    }

    public uint UInt()
    {
        var value = VarUInt();

        if (value > uint.MaxValue) throw new WireException($"{value} does not fit in a uint");

        return (uint)value;
    }

    public float Float()
    {
        Need(4, "a float");
        var bits = _data[_position] | _data[_position + 1] << 8 | _data[_position + 2] << 16 | _data[_position + 3] << 24;

        _position += 4;
        return BitConverter.Int32BitsToSingle(bits);
    }

    public ulong ULong()
    {
        Need(8, "8 bytes");
        ulong value = 0;

        for (var i = 0; i < 8; i++) value |= (ulong)_data[_position++] << (8 * i);

        return value;
    }

    public string String()
    {
        var count = Count("text");
        var value = Encoding.UTF8.GetString(_data, _position, count);

        _position += count;
        return value;
    }

    public byte[] Bytes()
    {
        var count = Count("bytes");
        var value = _data.AsSpan(_position, count).ToArray();

        _position += count;
        return value;
    }

    /// <summary>A count of items that follow, each at least <paramref name="leastBytes"/> long, so a broken count can't make a huge list.</summary>
    public int Items(int leastBytes)
    {
        var count = VarUInt();

        if (count > (ulong)(Left / Math.Max(leastBytes, 1))) throw new WireException($"{count} items can't fit in the {Left} bytes left");

        return (int)count;
    }

    private int Count(string what)
    {
        var count = VarUInt();

        if (count > (ulong)Left) throw new WireException($"{count} bytes of {what} run past the end ({Left} left)");

        return (int)count;
    }

    private void Need(int count, string what)
    {
        if (Left < count) throw new WireException($"the message ends in the middle of {what}");
    }
}

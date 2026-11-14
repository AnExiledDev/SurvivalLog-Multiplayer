using System;
using System.Buffers.Binary;

namespace Multiplayer.Core;

/// <summary>
/// Keeps messages apart on a connection that is one stream of bytes, like a local network one: each message goes out
/// with its length in front, as four bytes, lowest first.
/// </summary>
public static class Frames
{
    public const int LengthBytes = 4;

    /// <summary>A message can't be longer than the biggest save a host may send, plus room for its kind and length.</summary>
    public const int MostBytes = SaveAssembly.MostBytes + 1024;

    public static byte[] Frame(byte[] message)
    {
        var framed = new byte[LengthBytes + message.Length];

        BinaryPrimitives.WriteInt32LittleEndian(framed, message.Length);
        message.CopyTo(framed, LengthBytes);

        return framed;
    }
}

/// <summary>Puts messages back together from a stream of bytes that arrive in pieces of any size.</summary>
public sealed class FrameReader
{
    private byte[] _buffer = new byte[64 * 1024];
    private int _start;
    private int _end;

    /// <summary>Why the stream can't be read any further, or null while it can. Once set, nothing more is read.</summary>
    public string? Problem { get; private set; }

    /// <summary>Takes the next bytes off the stream and hands every message they complete to <paramref name="message"/>.</summary>
    public void Add(ReadOnlySpan<byte> bytes, Action<byte[]> message)
    {
        if (Problem is not null) return;

        MakeRoom(bytes.Length);
        bytes.CopyTo(_buffer.AsSpan(_end));
        _end += bytes.Length;

        while (Problem is null && TakeOne() is { } whole) message(whole);
    }

    private byte[]? TakeOne()
    {
        if (_end - _start < Frames.LengthBytes) return null;

        var length = BinaryPrimitives.ReadInt32LittleEndian(_buffer.AsSpan(_start));

        if (length < 0 || length > Frames.MostBytes)
        {
            Problem = $"a message said it was {length} bytes long, which no message is";
            return null;
        }

        if (_end - _start - Frames.LengthBytes < length) return null;

        var whole = _buffer.AsSpan(_start + Frames.LengthBytes, length).ToArray();

        _start += Frames.LengthBytes + length;

        return whole;
    }

    /// <summary>Moves what is still unread to the front, and grows the buffer when that still isn't enough.</summary>
    private void MakeRoom(int incoming)
    {
        if (_start == _end) _start = _end = 0;

        var unread = _end - _start;

        if (_buffer.Length - _end >= incoming) return;

        if (_buffer.Length < unread + incoming) Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, unread + incoming));

        Array.Copy(_buffer, _start, _buffer, 0, unread);
        _start = 0;
        _end = unread;
    }
}

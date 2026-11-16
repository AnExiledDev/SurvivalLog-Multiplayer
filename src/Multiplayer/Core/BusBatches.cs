using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Bus events or calls waiting to go to one player, sent once a frame. They are split into batches of about
/// <see cref="MostBytes"/> each, since a connection takes messages only up to a size; one event bigger than that goes
/// alone.
/// </summary>
public sealed class BusBatches<T>
{
    public const int MostBytes = 48 * 1024;

    private readonly Func<T, int> _sizeOf;
    private readonly List<T> _waiting = new();

    public BusBatches(Func<T, int> sizeOf) => _sizeOf = sizeOf;

    public bool IsEmpty => _waiting.Count == 0;

    public int Count => _waiting.Count;

    public void Add(T item) => _waiting.Add(item);

    public void Clear() => _waiting.Clear();

    /// <summary>Hands everything waiting to <paramref name="send"/>, one batch at a time and in order, then forgets it.</summary>
    public void Send(Action<IReadOnlyList<T>> send)
    {
        if (_waiting.Count == 0) return;

        var batch = new List<T>();
        var size = 0;

        foreach (var item in _waiting)
        {
            var itemSize = _sizeOf(item);

            if (batch.Count > 0 && size + itemSize > MostBytes)
            {
                send(batch);
                batch = new List<T>();
                size = 0;
            }

            batch.Add(item);
            size += itemSize;
        }

        send(batch);
        _waiting.Clear();
    }

    /// <summary>The side (1 byte), key (up to 5), entity (up to 10) and argument count (up to 5) of an event.</summary>
    private const int EventHeaderBytes = 21;

    /// <summary>The key (up to 5 bytes), entity (up to 10), listener name length (up to 5) and argument count (up to 5) of a call.</summary>
    private const int CallHeaderBytes = 25;

    public static int SizeOfEvent(BusEvent shown) => EventHeaderBytes + BusWire.SizeOf(shown.Args);

    public static int SizeOfCall(BusCall call) => CallHeaderBytes + call.Listener.Length * 3 + BusWire.SizeOf(call.Args);
}

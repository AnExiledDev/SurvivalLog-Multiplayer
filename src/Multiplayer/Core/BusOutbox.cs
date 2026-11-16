using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// What the host's game has for one friend's screens, in the order it happened: game events, and answers to the
/// friend's callbacks. Events next to each other go out together in batches; an answer goes between them where it
/// came, so the friend's screens see both in the host's order.
/// </summary>
public sealed class BusOutbox
{
    private readonly BusBatches<BusEvent> _events = new(BusBatches<BusEvent>.SizeOfEvent);
    private readonly List<Message> _ready = new();

    public bool IsEmpty => _events.IsEmpty && _ready.Count == 0;

    public void Add(BusEvent shown) => _events.Add(shown);

    public void Add(BusReply reply)
    {
        CloseBatch();
        _ready.Add(reply);
    }

    /// <summary>Hands every waiting message to <paramref name="send"/> in order, then forgets them.</summary>
    public void Send(Action<Message> send)
    {
        CloseBatch();

        foreach (var message in _ready) send(message);

        _ready.Clear();
    }

    public void Clear()
    {
        _events.Clear();
        _ready.Clear();
    }

    private void CloseBatch() => _events.Send(batch => _ready.Add(new BusEvents(batch)));
}

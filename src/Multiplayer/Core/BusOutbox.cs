using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// What the host's game has for one friend's screens, in the order it happened: game events, and answers to the
/// friend's callbacks. Events next to each other go out together in batches; an answer goes between them where it
/// came, so the friend's screens see both in the host's order. Answers to the friend's questions go ahead of all of
/// it: the events can make the screens ask again, and they should get the new answer when they do.
/// </summary>
public sealed class BusOutbox
{
    private readonly BusBatches<BusEvent> _events = new(BusBatches<BusEvent>.SizeOfEvent);
    private readonly List<BusAnswer> _answers = new();
    private readonly List<Message> _ready = new();

    public bool IsEmpty => _events.IsEmpty && _answers.Count == 0 && _ready.Count == 0;

    /// <summary>Whether a screen event waits to go. The friend's screens redraw on those, so that is when answers can change.</summary>
    public bool HasScreenEvents { get; private set; }

    public void Add(BusEvent shown)
    {
        _events.Add(shown);
        HasScreenEvents |= shown.Side == BusSide.Screen;
    }

    public void Add(BusReply reply)
    {
        CloseBatch();
        _ready.Add(reply);
    }

    public void Add(BusAnswer answer) => _answers.Add(answer);

    /// <summary>Hands every waiting message to <paramref name="send"/>, answers first and the rest in order, then forgets them.</summary>
    public void Send(Action<Message> send)
    {
        CloseBatch();

        foreach (var answer in _answers) send(answer);
        foreach (var message in _ready) send(message);

        Clear();
    }

    public void Clear()
    {
        _events.Clear();
        _answers.Clear();
        _ready.Clear();
        HasScreenEvents = false;
    }

    private void CloseBatch() => _events.Send(batch => _ready.Add(new BusEvents(batch)));
}

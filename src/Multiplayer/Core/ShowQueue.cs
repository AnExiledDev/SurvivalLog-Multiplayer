using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Show events from the host, held until the friend's copy shows their moment, so animations line up with the poses
/// that are shown the same amount behind the host. Shows messages travel reliably and in order.
/// </summary>
public sealed class ShowQueue
{
    private readonly Queue<(double Time, ShowEvent Event)> _waiting = new();

    public int Count => _waiting.Count;

    public void Add(Shows shows)
    {
        var time = shows.HostMs / 1000.0;

        foreach (var shown in shows.Events) _waiting.Enqueue((time, shown));
    }

    /// <summary>The events whose moment is at or before <paramref name="showTime"/>, in the order the host made them.</summary>
    public List<ShowEvent> TakeDue(double showTime)
    {
        var due = new List<ShowEvent>();

        TakeDue(showTime, due);

        return due;
    }

    /// <summary>Like <see cref="TakeDue(double)"/>, but adds the events to <paramref name="into"/>, so a frame needs no new list.</summary>
    public void TakeDue(double showTime, List<ShowEvent> into)
    {
        while (_waiting.Count > 0 && _waiting.Peek().Time <= showTime) into.Add(_waiting.Dequeue().Event);
    }
}

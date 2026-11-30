using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Show events from the host, held until the friend's copy shows their moment, so animations line up with the poses
/// that are shown the same amount behind the host. Shows messages travel reliably and in order.
/// </summary>
public sealed class ShowQueue
{
    /// <summary>
    /// How far behind the show time a one-off animation may be and still play. Each frame takes what is due, so only a
    /// long hitch here leaves events this late, and playing all of them at once would be a burst of old animations.
    /// </summary>
    public const double MostLateSeconds = 1.0;

    /// <summary>Far more than a second of shows, so only a friend that stopped taking them ever gets here.</summary>
    public const int MostWaiting = 4096;

    private readonly Queue<(double Time, ShowEvent Event)> _waiting = new();

    public int Count => _waiting.Count;

    public void Add(Shows shows)
    {
        var time = shows.HostMs / 1000.0;

        foreach (var shown in shows.Events)
        {
            if (_waiting.Count >= MostWaiting) _waiting.Dequeue();

            _waiting.Enqueue((time, shown));
        }
    }

    /// <summary>
    /// The events whose moment is at or before <paramref name="showTime"/>, in the order the host made them. One-off
    /// animations more than <see cref="MostLateSeconds"/> late are dropped.
    /// </summary>
    public List<ShowEvent> TakeDue(double showTime)
    {
        var due = new List<ShowEvent>();

        TakeDue(showTime, due);

        return due;
    }

    /// <summary>Like <see cref="TakeDue(double)"/>, but adds the events to <paramref name="into"/>, so a frame needs no new list.</summary>
    public void TakeDue(double showTime, List<ShowEvent> into)
    {
        while (_waiting.Count > 0 && _waiting.Peek().Time <= showTime)
        {
            var (time, shown) = _waiting.Dequeue();

            if (time >= showTime - MostLateSeconds || LeavesStateBehind(shown)) into.Add(shown);
        }
    }

    /// <summary>
    /// Events that leave the model in a state later ones build on still play however late they are, so the model ends up
    /// like the host's. An end still plays so an action started in time stops. When its start was dropped, the friend
    /// never kept its id, so the end does nothing.
    /// </summary>
    private static bool LeavesStateBehind(ShowEvent shown) => shown is MoveGear or SetState or RestoreIdle or EndAction;
}

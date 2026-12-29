using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The event windows friends have open, and the events someone already answered. The game puts an event off when
/// another one takes its window, and brings it back once that window closes. It keeps this for one player, so with
/// friends it would bring back an event another player answered in the meantime, over and over.
/// </summary>
public sealed class EventDialogs
{
    private readonly HashSet<long> _reading = new();
    private readonly HashSet<int> _answered = new();

    /// <summary>Notes a friend's event window opening or closing. True when the call was one of those two.</summary>
    public bool Heard(long friend, int key)
    {
        switch (key)
        {
            case BusKeys.EventWindowOpened:
                _reading.Add(friend);

                return true;

            case BusKeys.EventWindowClosed:
                _reading.Remove(friend);

                return true;

            default:
                return false;
        }
    }

    public void Left(long friend) => _reading.Remove(friend);

    /// <summary>A player picked an answer or took the task, so nobody needs to see this event again.</summary>
    public void Answered(int evt) => _answered.Add(evt);

    /// <summary>
    /// The game is showing the event's next part, or the same event on a later day, which nobody has answered.
    /// <paramref name="isTrackingOnly"/> is true when it only puts a running task back on the list of tasks.
    /// </summary>
    public void Showing(int evt, bool isTrackingOnly)
    {
        if (!isTrackingOnly) _answered.Remove(evt);
    }

    /// <summary>The events someone answered. The game shouldn't bring these back.</summary>
    public IReadOnlyCollection<int> Done => _answered;

    /// <summary>
    /// False while a friend has an event window open. An event brought back now would take that window, or be put off
    /// again right away.
    /// </summary>
    public bool CanBringBack => _reading.Count == 0;

    public void Clear()
    {
        _reading.Clear();
        _answered.Clear();
    }
}

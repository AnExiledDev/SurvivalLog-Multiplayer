using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The notes of <see cref="ItemsTaken"/> a friend's copy already showed. The host sends a note again when the friend's
/// "got it" never arrived, and this keeps the second one quiet. It lives as long as the game does, so a friend who
/// drops and joins again still remembers.
/// </summary>
public sealed class ShownTakes
{
    /// <summary>More notes than one friend ever has waiting. The oldest go first, and they were sent long ago.</summary>
    public const int MostKept = 1024;

    private readonly object _lock = new();
    private readonly HashSet<long> _shown = new();
    private readonly Queue<long> _order = new();

    /// <summary>The one every session in this game shares, so a session made for a new join still knows what was shown.</summary>
    public static ShownTakes InThisGame { get; } = new();

    /// <summary>Marks <paramref name="id"/> as shown. False when it already was.</summary>
    public bool Show(long id)
    {
        lock (_lock)
        {
            if (!_shown.Add(id)) return false;

            _order.Enqueue(id);

            if (_order.Count > MostKept) _shown.Remove(_order.Dequeue());

            return true;
        }
    }
}

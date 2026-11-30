using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Repeats something the game did for one player for every other player. The game only knows one player, so a plan
/// buff or a world penalty lands on whoever sits in the player's seat, and the rest miss it.
/// </summary>
public sealed class EveryoneElse
{
    private bool _isRepeating;

    /// <summary>
    /// Runs <paramref name="repeat"/> once for every player in <paramref name="players"/> but <paramref name="did"/>.
    /// Does nothing when <paramref name="did"/> is no player, or when this call comes from inside one of the repeats.
    /// </summary>
    public void Repeat(long did, IReadOnlyCollection<long> players, Action<long> repeat)
    {
        if (_isRepeating || !Contains(players, did)) return;

        _isRepeating = true;

        try
        {
            foreach (var player in players)
            {
                if (player != did) repeat(player);
            }
        }
        finally
        {
            _isRepeating = false;
        }
    }

    private static bool Contains(IReadOnlyCollection<long> players, long id)
    {
        foreach (var player in players)
        {
            if (player == id) return true;
        }

        return false;
    }
}

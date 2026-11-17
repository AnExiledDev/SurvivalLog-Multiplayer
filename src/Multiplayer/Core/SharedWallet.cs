using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Every player spends and earns from one pot of gold. The game keeps gold on each character, so when one player's gold
/// changes, every other player's character is set to the same total.
/// </summary>
public sealed class SharedWallet
{
    private bool _isSpreading;

    /// <summary>
    /// Gives <paramref name="changed"/>'s new total to every other player in <paramref name="players"/>. Does nothing when
    /// <paramref name="changed"/> is no player's character, or when the change is one of the copies this is making.
    /// </summary>
    public void Spread(long changed, IReadOnlyCollection<long> players, Action<long> setTotal)
    {
        if (_isSpreading || !Contains(players, changed)) return;

        _isSpreading = true;

        try
        {
            foreach (var player in players)
            {
                if (player != changed) setTotal(player);
            }
        }
        finally
        {
            _isSpreading = false;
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

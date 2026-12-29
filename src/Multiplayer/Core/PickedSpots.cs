using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>The spots players picked for furniture they are on the way to place or move.</summary>
public static class PickedSpots
{
    /// <summary>The spots the game just forgot although some player's queue still holds the work for them.</summary>
    public static List<(long Id, string Node)> ToPutBack(IReadOnlyDictionary<long, string> before, Func<long, bool> isKept, Func<long, bool> isQueued)
    {
        var lost = new List<(long, string)>();

        foreach (var (id, node) in before)
        {
            if (!isKept(id) && isQueued(id)) lost.Add((id, node));
        }

        return lost;
    }
}

using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>Which defense squares to buy for a friend, and which of the host's own picks stay picked afterwards.</summary>
public static class SlotPicks
{
    /// <summary>The friend's squares with each one once. The game adds up the price of the list as it is, so a square listed twice costs twice.</summary>
    public static List<string> ToBuy(IReadOnlyList<string> nodes)
    {
        var seen = new HashSet<string>();
        var once = new List<string>(nodes.Count);

        foreach (var node in nodes)
        {
            if (seen.Add(node)) once.Add(node);
        }

        return once;
    }

    /// <summary>The host's picks that are still closed. The game drops picks it can't buy without a word, so only the square itself says if it was bought.</summary>
    public static List<string> StillPicked(IEnumerable<string> hostPicks, Func<string, bool> isOpen)
    {
        var kept = new List<string>();

        foreach (var node in hostPicks)
        {
            if (!isOpen(node)) kept.Add(node);
        }

        return kept;
    }
}

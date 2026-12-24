using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>Finds which friend a typed name means. The host keeps each friend's character under the name they joined with.</summary>
public static class FriendNames
{
    /// <summary>
    /// The name in <paramref name="known"/> that <paramref name="typed"/> means: the same name, or one that differs
    /// only in capital letters or spaces around it. A name nobody used yet comes back as it was typed.
    /// </summary>
    public static string Match(string typed, IEnumerable<string> known)
    {
        var name = typed.Trim();
        string? close = null;

        foreach (var other in known)
        {
            if (string.Equals(other, name, StringComparison.Ordinal)) return other;

            if (string.Equals(other.Trim(), name, StringComparison.OrdinalIgnoreCase)) close ??= other;
        }

        return close ?? name;
    }
}

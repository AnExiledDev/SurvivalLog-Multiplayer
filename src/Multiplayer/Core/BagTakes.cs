using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Items the host took out of friends' kept bags (the bags of friends whose characters aren't in the world), by each
/// item's place in the kept character as it was when the world loaded. The kept file changes only when the host saves,
/// so a host who quits without saving loses nothing from the bag and gains nothing either. Each loaded world gets a new
/// one, which is never cleared before that world closes, since every save takes the same items out of the same copy again.
/// </summary>
public sealed class BagTakes
{
    private readonly Dictionary<string, HashSet<int>> _byName = new(StringComparer.Ordinal);

    /// <summary>Marks the item at <paramref name="index"/> in <paramref name="name"/>'s kept bag as taken. False when it already was.</summary>
    public bool Take(string name, int index)
    {
        if (!_byName.TryGetValue(name, out var taken)) _byName[name] = taken = new HashSet<int>();

        return taken.Add(index);
    }

    public bool IsTaken(string name, int index) => _byName.TryGetValue(name, out var taken) && taken.Contains(index);

    /// <summary>The places taken from <paramref name="name"/>'s kept bag, or none.</summary>
    public IReadOnlySet<int> Taken(string name) => _byName.TryGetValue(name, out var taken) ? taken : EmptySet;

    private static readonly IReadOnlySet<int> EmptySet = new HashSet<int>();
}

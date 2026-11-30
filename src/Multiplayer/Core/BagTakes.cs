using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Items the host took out of friends' kept bags (the bags of friends whose characters aren't in the world): how many
/// were taken from each item, by its place in the kept character as it was when the world loaded. The kept file changes
/// only when the host saves, so a host who quits without saving loses nothing from the bag and gains nothing either.
/// Each loaded world gets a new one, which is never cleared before that world closes, since every save takes the same
/// items out of the same copy again.
/// </summary>
public sealed class BagTakes
{
    private readonly Dictionary<string, Dictionary<int, int>> _byName = new(StringComparer.Ordinal);

    /// <summary>How many of the <paramref name="count"/> saved at <paramref name="index"/> are still in the kept bag.</summary>
    public int Left(string name, int index, int count) => Math.Max(0, count - TakenAt(name, index));

    /// <summary>Notes that <paramref name="count"/> more were taken from the item at <paramref name="index"/>.</summary>
    public void Take(string name, int index, int count)
    {
        if (count <= 0) return;

        if (!_byName.TryGetValue(name, out var taken)) _byName[name] = taken = new Dictionary<int, int>();

        taken[index] = TakenAt(name, index) + count;
    }

    /// <summary>True when anything was taken from <paramref name="name"/>'s kept bag.</summary>
    public bool HasTaken(string name) => _byName.ContainsKey(name);

    /// <summary>
    /// How many of <paramref name="moving"/> items ended up in the place they were added to. The game's add tops up
    /// stacks already there before it looks for a free spot for the rest, and when there is none it says nothing was
    /// added but keeps the top up. So when it says no, what landed is how much the place's count of that item grew.
    /// </summary>
    public static int Landed(bool isAdded, int before, int after, int moving) => isAdded ? moving : Math.Clamp(after - before, 0, moving);

    private int TakenAt(string name, int index) =>
        _byName.TryGetValue(name, out var taken) && taken.TryGetValue(index, out var count) ? count : 0;
}

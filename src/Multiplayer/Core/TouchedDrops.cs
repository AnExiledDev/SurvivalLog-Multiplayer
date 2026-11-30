using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The ground items the game's calls touched since the host last looked, so it reads and compares only those. Reading
/// an item costs several calls into the game, and a big base has hundreds lying around. A call that names no item, or
/// more items than are worth reading one by one, means the whole ground gets read.
/// </summary>
public sealed class TouchedDrops
{
    /// <summary>Past this many, one read of the whole ground costs less than finding each item.</summary>
    public const int MostNamed = 64;

    private readonly HashSet<long> _named = new();

    /// <summary>True when the whole ground needs reading.</summary>
    public bool IsEverything { get; private set; }

    public bool IsAny => IsEverything || _named.Count > 0;

    /// <summary>The items to read when <see cref="IsEverything"/> is false.</summary>
    public IReadOnlyCollection<long> Named => _named;

    public void Touched(long drop)
    {
        if (IsEverything || _named.Contains(drop)) return;

        if (drop == 0 || _named.Count >= MostNamed)
        {
            TouchedSomewhere();
            return;
        }

        _named.Add(drop);
    }

    /// <summary>For a call that changes the ground without naming the item in a way the host can look up.</summary>
    public void TouchedSomewhere()
    {
        IsEverything = true;
        _named.Clear();
    }

    public void Clear()
    {
        IsEverything = false;
        _named.Clear();
    }
}

using System;

namespace Multiplayer.Core;

/// <summary>
/// Remembers which game list was last searched and its version number. The game adds one to a list's version on
/// every add and remove, so a list with the same address and version still holds the same things.
/// </summary>
public sealed class ListStamp
{
    /// <summary>How many searches in a row may miss something before the list counts as searched until it changes.</summary>
    public const int MostMisses = 30;

    private bool _isKnown;
    private int _misses;
    private IntPtr _list;
    private int _version;

    /// <summary>
    /// True when the list was never searched, was replaced or changed since the last search, or when that search missed
    /// something and is worth another try.
    /// </summary>
    public bool IsChanged(IntPtr list, int version) => !IsSame(list, version) || _misses is > 0 and < MostMisses;

    /// <summary>
    /// Call after every search. <paramref name="isMissed"/> says something in the list wasn't ready, so the next search
    /// looks again even if the list didn't change. Something that is never ready stops counting after
    /// <see cref="MostMisses"/> tries, so it can't keep the search going for the rest of the run.
    /// </summary>
    public void Searched(IntPtr list, int version, bool isMissed)
    {
        _misses = !isMissed ? 0 : IsSame(list, version) ? _misses + 1 : 1;
        _isKnown = true;
        _list = list;
        _version = version;
    }

    private bool IsSame(IntPtr list, int version) => _isKnown && list == _list && version == _version;
}

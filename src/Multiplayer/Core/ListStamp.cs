using System;

namespace Multiplayer.Core;

/// <summary>
/// Remembers which game list was last searched and its version number. The game adds one to a list's version on
/// every add and remove, so a list with the same address and version still holds the same things.
/// </summary>
public sealed class ListStamp
{
    private bool _isKnown;
    private IntPtr _list;
    private int _version;

    /// <summary>True when the list was never searched, or was replaced or changed since the last search.</summary>
    public bool IsChanged(IntPtr list, int version) => !_isKnown || list != _list || version != _version;

    /// <summary>Call after a search that found everything in the list.</summary>
    public void Searched(IntPtr list, int version)
    {
        _isKnown = true;
        _list = list;
        _version = version;
    }

    /// <summary>Call when a search missed something, so the next one looks again even if the list didn't change.</summary>
    public void Forget() => _isKnown = false;
}

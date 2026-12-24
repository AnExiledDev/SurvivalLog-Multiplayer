using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>The friends a player can join, read from Steam again every few seconds while the list is open.</summary>
public sealed class HostList
{
    /// <summary>
    /// How often Steam is read again, only while the Join tab is open. A friend who starts hosting shows up within this
    /// long. Steam tells about a friend's new status only through a callback, which isn't proven to reach the mod.
    /// </summary>
    public const double ReadSeconds = 5;

    private readonly ISteamLink _steam;
    private double _nextRead;

    /// <summary>The list reads Steam on its first <see cref="Frame"/>.</summary>
    public HostList(ISteamLink steam, double now)
    {
        _steam = steam;
        _nextRead = now;
    }

    public IReadOnlyList<SteamFriend> Joinable { get; private set; } = Array.Empty<SteamFriend>();

    /// <summary>Reads Steam when it's time. True when the list changed, so the screen draws it again only then.</summary>
    public bool Frame(double now)
    {
        if (now < _nextRead) return false;

        // Set first, so a read that throws waits as long as one that works.
        _nextRead = now + ReadSeconds;

        var joinable = Hosts.Joinable(_steam.Friends(), _steam.App);
        var isChanged = !joinable.SequenceEqual(Joinable);

        Joinable = joinable;

        return isChanged;
    }
}

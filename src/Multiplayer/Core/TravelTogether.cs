using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Keeps the players in one place. Before the disaster the stores are maps in the same world as home, and the game
/// only moves the character that travels, so the others would stay behind. Floors of one building are one place, so
/// players can still be on different floors.
/// </summary>
public sealed class TravelTogether
{
    private readonly Func<int, int, bool> _isSamePlace;
    private readonly HashSet<long> _behind = new();
    private int _asked;

    /// <param name="isSamePlace">Whether two maps are the same map or two floors of one building.</param>
    public TravelTogether(Func<int, int, bool> isSamePlace) => _isSamePlace = isSamePlace;

    /// <summary>
    /// A friend asked to go to <paramref name="map"/>. True when that takes everyone, so the host has to go first (see
    /// <see cref="TakeAsked"/>). False when the friend goes alone: to the place the host is already in, or with a dead
    /// host who can't go anywhere.
    /// </summary>
    public bool Asked(int map, int hostMap, bool isHostAlive)
    {
        if (!isHostAlive || hostMap <= 0 || _isSamePlace(map, hostMap)) return false;

        _asked = map;

        return true;
    }

    /// <summary>The map a friend asked to go to since the last call, or null.</summary>
    public int? TakeAsked()
    {
        if (_asked == 0) return null;

        var map = _asked;

        _asked = 0;

        return map;
    }

    /// <summary>The host arrived somewhere, so every friend playing has to be there too.</summary>
    public void HostArrived(IEnumerable<long> friends) => _behind.UnionWith(friends);

    /// <summary>The friends who may still be somewhere else than the host.</summary>
    public IReadOnlyCollection<long> Behind => _behind;

    public bool IsWithHost(int map, int hostMap) => _isSamePlace(map, hostMap);

    /// <summary>The friend is where the host is, left the game or died, so nobody has to bring them any more.</summary>
    public void Settled(long friend) => _behind.Remove(friend);
}

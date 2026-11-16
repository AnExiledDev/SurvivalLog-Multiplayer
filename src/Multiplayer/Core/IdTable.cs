using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Which agent in a friend's copy is which agent in the host's world. Loading gives every agent a new id, so the same
/// character has one id on the host and another on the friend's copy. Ids are never reused while the game runs.
/// </summary>
public sealed class IdTable
{
    private readonly Dictionary<long, long> _toLocal = new();
    private readonly Dictionary<long, long> _toHost = new();

    public int Count => _toLocal.Count;

    /// <summary>Every host id with the id the friend's copy has for it.</summary>
    public IReadOnlyDictionary<long, long> HostToLocal => _toLocal;

    /// <summary>Pairs a host id with a local one. Either one's old pair is forgotten, so each id has at most one partner.</summary>
    public void Add(long host, long local)
    {
        if (_toLocal.Remove(host, out var oldLocal)) _toHost.Remove(oldLocal);
        if (_toHost.Remove(local, out var oldHost)) _toLocal.Remove(oldHost);

        _toLocal[host] = local;
        _toHost[local] = host;
    }

    /// <summary>The id the friend's copy has for the host's <paramref name="host"/>, or null when it has none.</summary>
    public long? Local(long host) => _toLocal.TryGetValue(host, out var local) ? local : null;

    /// <summary>The host's id for the friend's <paramref name="local"/>, or null when the host has none.</summary>
    public long? Host(long local) => _toHost.TryGetValue(local, out var host) ? host : null;

    public void Clear()
    {
        _toLocal.Clear();
        _toHost.Clear();
    }
}

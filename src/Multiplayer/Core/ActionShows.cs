using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The actions the host's models are showing that went to friends as started, so only their ends go out too. The game
/// ends a buff's show with the same code as an action's, so the end hook hears every buff ending as well, and the
/// friend never got those.
/// </summary>
public sealed class HostActionShows
{
    private readonly RecentIds<bool> _started = new(RecentIds<bool>.MostKept);

    public void Started(long showId) => _started.Put(showId, true);

    /// <summary>True when the end should go to friends: the action went out as started and hasn't ended yet.</summary>
    public bool Ended(long showId) => _started.Remove(showId, out _);

    public void Clear() => _started.Clear();
}

/// <summary>
/// The friend's own show id for each action show the host started. Show ids come from one counter in each game, so
/// the host's id can already be in use here, and showing it under that id would fail or end a show of the friend's.
/// </summary>
public sealed class FriendActionShows
{
    private readonly RecentIds<long> _localOf = new(RecentIds<long>.MostKept);

    /// <summary>A new id here for the host's action show, from <paramref name="newId"/>, kept for its end.</summary>
    public long Started(long hostShowId, Func<long> newId)
    {
        var local = newId();

        _localOf.Put(hostShowId, local);

        return local;
    }

    /// <summary>The id here of the host's action show that ended, or null for one that never started here.</summary>
    public long? Ended(long hostShowId) => _localOf.Remove(hostShowId, out var local) ? local : null;

    public void Clear() => _localOf.Clear();
}

/// <summary>
/// Up to a set number of values by id. Making room drops the one put longest ago. An action that ends without its end
/// event, like when its agent is taken away, would otherwise stay forever.
/// </summary>
public sealed class RecentIds<TValue>
{
    /// <summary>Far more shows than run at once, so only ones that ended unseen get dropped.</summary>
    public const int MostKept = 1024;

    private readonly int _most;
    private readonly Dictionary<long, TValue> _byId = new();
    private readonly Queue<long> _order = new();

    public RecentIds(int most) => _most = most;

    public int Count => _byId.Count;

    public void Put(long id, TValue value)
    {
        if (!_byId.ContainsKey(id))
        {
            DropOldestPastLimit();
            _order.Enqueue(id);
        }

        _byId[id] = value;
    }

    public bool Remove(long id, out TValue value)
    {
        if (!_byId.Remove(id, out var removed))
        {
            value = default!;

            return false;
        }

        value = removed;

        return true;
    }

    public void Clear()
    {
        _byId.Clear();
        _order.Clear();
    }

    /// <summary>
    /// The order queue still holds ids already removed, so it skips those. It is trimmed when it gets to twice the limit,
    /// so many removed ids can't grow it either.
    /// </summary>
    private void DropOldestPastLimit()
    {
        while (_byId.Count >= _most && _order.Count > 0) _byId.Remove(_order.Dequeue());

        if (_order.Count < 2 * _most) return;

        var live = new Queue<long>(_byId.Count);

        foreach (var id in _order)
        {
            if (_byId.ContainsKey(id)) live.Enqueue(id);
        }

        _order.Clear();

        foreach (var id in live) _order.Enqueue(id);
    }
}

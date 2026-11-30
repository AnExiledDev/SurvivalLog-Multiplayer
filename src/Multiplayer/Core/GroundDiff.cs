using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// What changed on the host's ground since the last look. One serves every friend: each friend with the save has had
/// every change sent since it joined, and a friend who joins gets every item at once (<see cref="All"/>) first. A long
/// list goes in several messages, since a connection takes only so much in one.
/// </summary>
public sealed class GroundDiff
{
    public const int MostPerMessage = 200;

    private readonly Dictionary<long, GroundItem> _sent = new();
    private readonly HashSet<long> _lying = new();
    private readonly List<long> _gone = new();

    /// <summary>Every item on the host's ground, for a friend who just joined. There is always at least one message.</summary>
    public static List<GroundItems> All(IReadOnlyList<GroundItem> lying) => Messages(isAll: true, lying, Array.Empty<long>());

    /// <summary>
    /// The items that were made or look different since the last call, and the ids of the ones that are gone, or none
    /// when nothing changed. The first call after <see cref="Clear"/> has every item in it.
    /// </summary>
    public List<GroundItems> Since(IReadOnlyList<GroundItem> lying)
    {
        var changed = Changed(lying);

        _gone.Clear();

        foreach (var drop in _sent.Keys)
        {
            if (!_lying.Contains(drop)) _gone.Add(drop);
        }

        return Changes(changed);
    }

    /// <summary>
    /// Like <see cref="Since"/>, but only for the items in <paramref name="named"/>, so the host reads just the items the
    /// game's calls touched. <paramref name="lying"/> holds the named items still on the ground; a named one missing from
    /// it is gone. Items not named are left as they were sent.
    /// </summary>
    public List<GroundItems> SinceNamed(IReadOnlyCollection<long> named, IReadOnlyList<GroundItem> lying)
    {
        var changed = Changed(lying);

        _gone.Clear();

        foreach (var drop in named)
        {
            if (!_lying.Contains(drop) && _sent.ContainsKey(drop)) _gone.Add(drop);
        }

        return Changes(changed);
    }

    /// <summary>Forgets what was sent, for a new run or when hosting stops.</summary>
    public void Clear() => _sent.Clear();

    /// <summary>The items in <paramref name="lying"/> that are new or look different, kept as sent. Fills <see cref="_lying"/> with their ids.</summary>
    private List<GroundItem> Changed(IReadOnlyList<GroundItem> lying)
    {
        var changed = new List<GroundItem>();

        _lying.Clear();

        foreach (var item in lying)
        {
            _lying.Add(item.Drop);

            if (_sent.TryGetValue(item.Drop, out var was) && was.LooksLike(item)) continue;

            _sent[item.Drop] = item;
            changed.Add(item);
        }

        return changed;
    }

    /// <summary>Forgets the gone items and puts the changes in messages, or none when nothing changed.</summary>
    private List<GroundItems> Changes(List<GroundItem> changed)
    {
        foreach (var drop in _gone) _sent.Remove(drop);

        if (changed.Count == 0 && _gone.Count == 0) return new List<GroundItems>();

        return Messages(isAll: false, changed, _gone.ToArray());
    }

    /// <summary>The items split into messages of at most <see cref="MostPerMessage"/>. The gone ids are few bytes each, so they all go in the first.</summary>
    private static List<GroundItems> Messages(bool isAll, IReadOnlyList<GroundItem> lying, IReadOnlyList<long> gone)
    {
        var messages = new List<GroundItems>();

        for (var start = 0; start < lying.Count || messages.Count == 0; start += MostPerMessage)
        {
            var part = lying.Skip(start).Take(MostPerMessage).ToArray();

            messages.Add(new GroundItems(isAll, part, messages.Count == 0 ? gone : Array.Empty<long>()));
        }

        return messages;
    }
}

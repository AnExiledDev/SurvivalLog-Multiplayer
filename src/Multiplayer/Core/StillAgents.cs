using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Agents already found not to move, like furniture, so the search for agents that move looks at each of them once.
/// An agent that is gone from the world is forgotten at the end of the next search.
/// </summary>
public sealed class StillAgents
{
    private readonly HashSet<long> _still = new();
    private readonly HashSet<long> _seen = new();

    /// <summary>Call before going through every agent.</summary>
    public void StartSearch() => _seen.Clear();

    /// <summary>True when <paramref name="agent"/> was already found not to move, so it needs no new look.</summary>
    public bool IsKnown(long agent)
    {
        if (!_still.Contains(agent)) return false;

        _seen.Add(agent);

        return true;
    }

    /// <summary>Call when a look found that <paramref name="agent"/> never moves.</summary>
    public void Add(long agent)
    {
        _still.Add(agent);
        _seen.Add(agent);
    }

    /// <summary>Call after going through every agent. Forgets the ones the search didn't come across.</summary>
    public void EndSearch() => _still.IntersectWith(_seen);
}

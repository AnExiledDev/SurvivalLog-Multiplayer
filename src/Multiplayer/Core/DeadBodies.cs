using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Friends' characters that died, and when each one comes out of the world. The game never removes a dead player
/// character, so the host's game does it, a few seconds after the death so everyone sees it fall.
/// </summary>
public sealed class DeadBodies
{
    /// <summary>How long a dead character stays in the world before it is removed.</summary>
    public const double StaySeconds = 5;

    private readonly Dictionary<long, double> _removeAt = new();
    private readonly List<long> _due = new();

    /// <summary>Call when <paramref name="body"/> died. A second call for the same character keeps the first time.</summary>
    public void Died(long body, double now) => _removeAt.TryAdd(body, now + StaySeconds);

    /// <summary>The characters whose time is up. Each one is given once, and then forgotten here.</summary>
    public IReadOnlyList<long> Due(double now)
    {
        _due.Clear();

        foreach (var (body, at) in _removeAt)
        {
            if (now >= at) _due.Add(body);
        }

        foreach (var body in _due) _removeAt.Remove(body);

        return _due;
    }
}

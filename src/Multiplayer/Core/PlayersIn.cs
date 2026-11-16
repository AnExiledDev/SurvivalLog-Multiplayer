using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The friends other mods heard join. Mods only hear a friend left if they heard them join, and when the game closes
/// they hear everyone left.
/// </summary>
public sealed class PlayersIn
{
    private readonly List<long> _in = new();

    /// <summary>A friend is in. A friend who joins again is told again, so mods send them what they keep once more.</summary>
    public void Join(long body)
    {
        if (!_in.Contains(body)) _in.Add(body);
    }

    /// <summary>True when the friend was in, so mods hear they left.</summary>
    public bool Leave(long body) => _in.Remove(body);

    /// <summary>Everyone who was in, oldest first, and nobody is in after.</summary>
    public List<long> LeaveAll()
    {
        var left = new List<long>(_in);

        _in.Clear();

        return left;
    }
}

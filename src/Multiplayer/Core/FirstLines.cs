using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Lets each line through once, up to a limit, so a message the game repeats every frame is logged once and a flood of
/// different ones can't fill the log.
/// </summary>
public sealed class FirstLines
{
    private readonly HashSet<string> _seen = new();
    private readonly int _most;

    public FirstLines(int most) => _most = most;

    /// <summary>The line to log, or null when it was logged before or the limit is reached. The last one says so.</summary>
    public string? Pass(string line)
    {
        if (_seen.Count >= _most || !_seen.Add(line)) return null;

        return _seen.Count == _most ? $"{line} (the game's later messages aren't logged)" : line;
    }
}

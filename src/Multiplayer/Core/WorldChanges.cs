using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>A thing the host's world made, waiting for the next frame to be saved and sent.</summary>
public readonly record struct Made(long Agent, MadeKind Kind);

/// <summary>
/// What the host's world made, took away, unlocked and locked since the last frame. A thing is saved when the frame's
/// changes go out, not when it is made, since whatever made it fills it in afterwards. One made and taken away in the
/// same frame never goes out.
/// </summary>
public sealed class WorldChanges
{
    private readonly List<Made> _made = new();
    private readonly List<long> _gone = new();
    private readonly List<SystemSwitched> _switched = new();

    public IReadOnlyList<Made> MadeThings => _made;

    public IReadOnlyList<long> GoneThings => _gone;

    /// <summary>The parts of the game unlocked or locked, each once, as it ended up.</summary>
    public IReadOnlyList<SystemSwitched> SwitchedSystems => _switched;

    public bool IsEmpty => _made.Count == 0 && _gone.Count == 0 && _switched.Count == 0;

    public void Make(long agent, MadeKind kind) => _made.Add(new Made(agent, kind));

    public void TakeAway(long agent)
    {
        for (var i = 0; i < _made.Count; i++)
        {
            if (_made[i].Agent != agent) continue;

            _made.RemoveAt(i);

            return;
        }

        _gone.Add(agent);
    }

    public void Switch(int system, bool isOpen)
    {
        for (var i = 0; i < _switched.Count; i++)
        {
            if (_switched[i].System != system) continue;

            _switched.RemoveAt(i);
            break;
        }

        _switched.Add(new SystemSwitched(system, isOpen));
    }

    public void Clear()
    {
        _made.Clear();
        _gone.Clear();
        _switched.Clear();
    }
}

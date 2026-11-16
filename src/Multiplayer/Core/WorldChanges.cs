using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>A thing the host's world made, waiting for the next frame to be saved and sent.</summary>
public readonly record struct Made(long Agent, MadeKind Kind);

/// <summary>
/// What the host's world made and took away since the last frame. A thing is saved when the frame's changes go out,
/// not when it is made, since whatever made it fills it in afterwards. One made and taken away in the same frame never
/// goes out.
/// </summary>
public sealed class WorldChanges
{
    private readonly List<Made> _made = new();
    private readonly List<long> _gone = new();

    public IReadOnlyList<Made> MadeThings => _made;

    public IReadOnlyList<long> GoneThings => _gone;

    public bool IsEmpty => _made.Count == 0 && _gone.Count == 0;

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

    public void Clear()
    {
        _made.Clear();
        _gone.Clear();
    }
}

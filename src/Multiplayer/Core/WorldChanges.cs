using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>A thing the host's world made, waiting for the next frame to be saved and sent.</summary>
public readonly record struct Made(long Agent, MadeKind Kind);

/// <summary>
/// What the host's world made, took away, moved, unlocked and locked since the last frame. A thing is saved when the
/// frame's changes go out, not when it is made, since whatever made it fills it in afterwards. One made and taken away
/// in the same frame never goes out, and neither does a move of something taken away.
/// </summary>
public sealed class WorldChanges
{
    private readonly List<Made> _made = new();
    private readonly List<long> _gone = new();
    private readonly List<SystemSwitched> _switched = new();
    private readonly List<FurnitureMoved> _moved = new();

    public IReadOnlyList<Made> MadeThings => _made;

    public IReadOnlyList<long> GoneThings => _gone;

    /// <summary>The parts of the game unlocked or locked, each once, as it ended up.</summary>
    public IReadOnlyList<SystemSwitched> SwitchedSystems => _switched;

    /// <summary>The furniture moved, each piece once, where it ended up.</summary>
    public IReadOnlyList<FurnitureMoved> MovedFurniture => _moved;

    public bool IsEmpty => _made.Count == 0 && _gone.Count == 0 && _switched.Count == 0 && _moved.Count == 0;

    public void Make(long agent, MadeKind kind) => _made.Add(new Made(agent, kind));

    public void TakeAway(long agent)
    {
        _moved.RemoveAll(moved => moved.Agent == agent);

        for (var i = 0; i < _made.Count; i++)
        {
            if (_made[i].Agent != agent) continue;

            _made.RemoveAt(i);

            return;
        }

        _gone.Add(agent);
    }

    /// <summary>A piece moved to another slot. Moved twice in one frame, only where it ended up goes out.</summary>
    public void Move(long agent, string node, Pose place)
    {
        _moved.RemoveAll(moved => moved.Agent == agent);
        _moved.Add(new FurnitureMoved(agent, node, place));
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

    /// <summary>
    /// A switch the game was asked to make, given whether the part was open before and after, or null where the game
    /// doesn't know it. The game skips a switch that is locked or already set, so only a real change is kept.
    /// </summary>
    public void Switch(int system, bool? wasOpen, bool? isOpen)
    {
        if (wasOpen is { } before && isOpen is { } after && after != before) Switch(system, after);
    }

    /// <summary>
    /// This frame's changes as messages, in the order a friend's copy has to make them: what was unlocked first, then
    /// what went, then what was made, then what moved, so a piece made and moved in the same frame exists before it
    /// moves. <paramref name="save"/> gives a made thing's save, or null when it can't be saved, and then it is left out.
    /// </summary>
    public List<Message> ToSend(Func<long, byte[]?> save)
    {
        var messages = new List<Message>(_switched);

        foreach (var gone in _gone) messages.Add(new AgentGone(gone));

        foreach (var made in _made)
        {
            if (save(made.Agent) is { } bytes) messages.Add(new AgentMade(made.Agent, made.Kind, bytes));
        }

        messages.AddRange(_moved);

        return messages;
    }

    public void Clear()
    {
        _made.Clear();
        _gone.Clear();
        _switched.Clear();
        _moved.Clear();
    }
}

using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>One action of a character: what it acts on, and whether it only walks there.</summary>
public readonly record struct CharacterAction(long Target, bool IsWalk);

/// <summary>
/// What another player's character is doing now and what comes first in its queue. Either is null when there is
/// none, like in the short pause the game puts between two actions.
/// </summary>
public readonly record struct PlayerDoing(long Agent, CharacterAction? Now, CharacterAction? Next);

/// <summary>What a character about to use some furniture does.</summary>
public enum Turn
{
    /// <summary>Nobody else is using it, so the action starts.</summary>
    Go,

    /// <summary>Someone else is using it, so the character waits. The player hears about it once.</summary>
    StartWaiting,

    /// <summary>Still waiting for the same furniture.</summary>
    KeepWaiting,
}

/// <summary>
/// Decides when a player's character may start using a piece of furniture. The game only has one player, so it lets two
/// characters use the same oven at once, and one of their queues stops. Instead the second character waits, with its
/// action still first in its queue, until nobody else is using it.
/// </summary>
public sealed class FurnitureTurns
{
    /// <summary>Who used each piece of furniture last, so someone using it several times in a row keeps it between uses.</summary>
    private readonly Dictionary<long, long> _lastUser = new();

    private readonly Dictionary<long, long> _waitingFor = new();

    /// <summary>
    /// Call when <paramref name="agent"/>'s next action, one that isn't a walk, is about to start on
    /// <paramref name="furniture"/>. <paramref name="others"/> is what every other player's character is doing.
    /// </summary>
    public Turn Next(long agent, long furniture, IReadOnlyList<PlayerDoing> others)
    {
        if (IsInUse(agent, furniture, others))
        {
            if (_waitingFor.TryGetValue(agent, out var waited) && waited == furniture) return Turn.KeepWaiting;

            _waitingFor[agent] = furniture;

            return Turn.StartWaiting;
        }

        _waitingFor.Remove(agent);
        _lastUser[furniture] = agent;

        return Turn.Go;
    }

    /// <summary>Call when the character's next action uses no furniture, so its next wait counts as a new one.</summary>
    public void NotWaiting(long agent) => _waitingFor.Remove(agent);

    /// <summary>True while <paramref name="agent"/> waits for someone else to finish with some furniture.</summary>
    public bool IsWaiting(long agent) => _waitingFor.ContainsKey(agent);

    /// <summary>
    /// Call when <paramref name="agent"/>'s player leaves. Their character stays and is theirs again when they join back,
    /// so it starts with no wait and holds no furniture.
    /// </summary>
    public void Left(long agent)
    {
        _waitingFor.Remove(agent);

        var held = new List<long>();

        foreach (var (furniture, user) in _lastUser)
        {
            if (user == agent) held.Add(furniture);
        }

        foreach (var furniture in held) _lastUser.Remove(furniture);
    }

    private bool IsInUse(long agent, long furniture, IReadOnlyList<PlayerDoing> others)
    {
        foreach (var other in others)
        {
            if (other.Agent == agent) continue;

            if (IsUsing(other.Now, furniture))
            {
                _lastUser[furniture] = other.Agent;

                return true;
            }

            if (other.Now == null && IsUsing(other.Next, furniture) && IsLastUser(other.Agent, furniture)) return true;
        }

        return false;
    }

    private bool IsLastUser(long agent, long furniture) => _lastUser.TryGetValue(furniture, out var last) && last == agent;

    private static bool IsUsing(CharacterAction? action, long furniture) => action is { IsWalk: false } used && used.Target == furniture;
}

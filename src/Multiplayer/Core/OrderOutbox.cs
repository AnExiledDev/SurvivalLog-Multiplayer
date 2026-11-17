using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Collects the orders a friend gives their character during a frame, with every agent put in the host's ids, so they
/// go to the host in one message. An order about an agent the host doesn't have can't be run there and is dropped.
/// </summary>
public sealed class OrderOutbox
{
    private readonly List<Order> _steps = new();

    public bool IsEmpty => _steps.Count == 0;

    /// <summary>
    /// Adds an action, and says why when it doesn't. <paramref name="localTarget"/> is in the friend's ids; zero or
    /// less means no agent and goes as it is.
    /// </summary>
    public ActionSent QueueAction(int actionId, long localTarget, Pose spot, IdTable ids, int func = 0, int jumpMap = 0)
    {
        var target = localTarget <= 0 ? localTarget : ids.Host(localTarget);

        if (actionId <= 0) return ActionSent.NoSuchAction;
        if (actionId == Core.QueueAction.MapJump) return ActionSent.MapJump;
        if (target is null) return ActionSent.TargetNotOnHost;

        _steps.Add(new QueueAction(actionId, target.Value, spot, func, jumpMap));

        return ActionSent.Sent;
    }

    public void StartQueued() => _steps.Add(new StartQueued());

    public void ClearQueued() => _steps.Add(new ClearQueued());

    public void GoToMap(int map, int fromMap) => _steps.Add(new GoToMap(map, fromMap));

    /// <summary>The orders so far, in the order they were given. The outbox is empty afterwards.</summary>
    public List<Order> Take()
    {
        var taken = new List<Order>(_steps);

        _steps.Clear();

        return taken;
    }
}

/// <summary>Whether an action went into the outbox, and if not, why.</summary>
public enum ActionSent
{
    Sent,

    /// <summary>The game ignores an action id of zero or less, so the host would run nothing.</summary>
    NoSuchAction,

    /// <summary>On the host it would move the host's character, so the friend's copy sends <see cref="GoToMap"/> instead.</summary>
    MapJump,

    /// <summary>The target has no match on the host's copy, so there it could be another agent or nothing.</summary>
    TargetNotOnHost,
}

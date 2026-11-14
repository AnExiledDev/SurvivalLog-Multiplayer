using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Collects the orders a friend gives their character during a frame, with every agent put in the host's ids, so they
/// go to the host in one message. An order about an agent the host doesn't have can't be run there and is dropped.
/// </summary>
public sealed class OrderOutbox
{
    private readonly List<Order> _steps = new();

    /// <summary>How many orders were dropped: about an agent the host doesn't have, or a map jump.</summary>
    public int Dropped { get; private set; }

    public bool IsEmpty => _steps.Count == 0;

    /// <summary>
    /// Adds an action. <paramref name="localTarget"/> is in the friend's ids; zero or less means no agent and goes as
    /// it is. A map jump is dropped too: the friend's copy sends <see cref="GoToMap"/> for that instead.
    /// </summary>
    public void QueueAction(int actionId, long localTarget, Pose spot, IdTable ids, int func = 0, int jumpMap = 0)
    {
        var target = localTarget <= 0 ? localTarget : ids.Host(localTarget);

        if (target is null || actionId == Core.QueueAction.MapJump)
        {
            Dropped++;
            return;
        }

        _steps.Add(new QueueAction(actionId, target.Value, spot, func, jumpMap));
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

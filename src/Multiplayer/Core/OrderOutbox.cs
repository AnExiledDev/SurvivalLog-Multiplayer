using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Collects the orders a friend gives their character during a frame, with every agent put in the host's ids, so they
/// go to the host in one message. An order about an agent the host doesn't have can't be run there and is dropped.
/// </summary>
public sealed class OrderOutbox
{
    /// <summary>The kind the game gives item ids, its InstanceIdType.Item.</summary>
    private const long ItemIdKind = 2;

    private readonly List<Order> _steps = new();

    public bool IsEmpty => _steps.Count == 0;

    /// <summary>
    /// Adds an action, and says why when it doesn't. <paramref name="localTarget"/> is in the friend's ids; zero or
    /// less means no agent and goes as it is. <paramref name="hasHostItems"/> is true while the friend's screens list
    /// the host's items: then an item the friend picked there already has the host's id, like a piece of furniture
    /// carried in the bag, and it goes as it is. <paramref name="bagItem"/> is the kind of item the target is when it lies
    /// in the friend's own bag, else zero. It goes instead of an id the host doesn't have.
    /// </summary>
    public ActionSent QueueAction(int actionId, long localTarget, Pose spot, IdTable ids, int func = 0, int jumpMap = 0, StairPick stairs = default,
        bool hasHostItems = false, int bagItem = 0)
    {
        var target = localTarget <= 0 ? localTarget : ids.Host(localTarget) ?? HostItem(localTarget, hasHostItems);

        if (actionId <= 0) return ActionSent.NoSuchAction;
        if (actionId == Core.QueueAction.MapJump) return ActionSent.MapJump;
        if (target is null && bagItem <= 0) return ActionSent.TargetNotOnHost;

        _steps.Add(new QueueAction(actionId, target ?? 0, spot, func, jumpMap, stairs, target is null ? bagItem : 0));

        return ActionSent.Sent;
    }

    public void StartQueued() => _steps.Add(new StartQueued());

    public void ClearQueued() => _steps.Add(new ClearQueued());

    public void GoToMap(int map, int fromMap) => _steps.Add(new GoToMap(map, fromMap));

    /// <summary>
    /// Adds the slot the friend picked for a package they put in, and whether they turned it. False when the host has no match for the package.
    /// <paramref name="hasHostItems"/> is as in <see cref="QueueAction"/>.
    /// </summary>
    public bool PlanInstall(long localPackage, string node, bool isTurned, IdTable ids, bool hasHostItems)
    {
        if ((ids.Host(localPackage) ?? HostItem(localPackage, hasHostItems)) is not { } package) return false;

        _steps.Add(new PlanInstall(package, node, isTurned));

        return true;
    }

    /// <summary>
    /// Adds the slot the friend picked for a piece of furniture they move, and whether they turned it. False when the host has no match for the
    /// piece, so it can't be planned there.
    /// </summary>
    public bool PlanMove(long localFurniture, string node, bool isTurned, IdTable ids)
    {
        if (ids.Host(localFurniture) is not { } furniture) return false;

        _steps.Add(new PlanMove(furniture, node, isTurned));

        return true;
    }

    /// <summary>Adds a buy of the defense squares the friend picked. No picks buy nothing, so nothing is added.</summary>
    public void BuySlots(IReadOnlyList<string> nodes)
    {
        if (nodes.Count > 0) _steps.Add(new BuySlots(nodes));
    }

    /// <summary>
    /// The id as it is when it names an item and the friend's screens list the host's items, else null. The game keeps
    /// what kind of thing an id names above its low 32 bits.
    /// </summary>
    private static long? HostItem(long id, bool hasHostItems) => hasHostItems && id >> 32 == ItemIdKind ? id : null;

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

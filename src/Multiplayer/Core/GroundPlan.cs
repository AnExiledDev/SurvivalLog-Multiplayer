using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

public enum GroundStepKind
{
    /// <summary>Take the item here away.</summary>
    TakeAway,

    /// <summary>Put the host's item down here and pair its id with the one it gets here.</summary>
    Make,

    /// <summary>Set the item here to the host's count and saved copy.</summary>
    Update,
}

/// <summary>One thing a friend's copy does to its ground. <see cref="Local"/> is zero for <see cref="GroundStepKind.Make"/>.</summary>
public readonly record struct GroundStep(GroundStepKind Kind, long Local, GroundItem Item);

/// <summary>Works out what a friend's copy does to its ground to match what the host sent.</summary>
public static class GroundPlan
{
    /// <summary>
    /// The steps that make the ground here match <paramref name="ground"/>. <paramref name="here"/> is every item on the
    /// ground here, by its id here. An item still lying where the host's is gets updated. One that rotted into something
    /// else or lies somewhere new is taken away and made again, since the game draws each kind of item in its place once.
    /// When <paramref name="ground"/> lists every item, the items here that aren't paired with one of the host's go: the
    /// save puts items down without the ids the host's game knows them by. Every item may come in several messages, so
    /// an item an earlier one paired up stays.
    /// </summary>
    public static List<GroundStep> For(GroundItems ground, IReadOnlyDictionary<long, GroundItem> here, IdTable ids)
    {
        var steps = new List<GroundStep>();
        var hosts = new HashSet<long>();

        foreach (var item in ground.Lying) hosts.Add(item.Drop);

        if (ground.IsAll)
        {
            foreach (var local in here.Keys)
            {
                if (ids.Host(local) is null) steps.Add(TakeAway(local, here[local]));
            }
        }

        foreach (var item in ground.Lying)
        {
            if (ids.Local(item.Drop) is { } local && here.TryGetValue(local, out var mine))
            {
                if (IsSamePlace(mine, item))
                {
                    steps.Add(new GroundStep(GroundStepKind.Update, local, item));
                    continue;
                }

                steps.Add(TakeAway(local, mine));
            }

            steps.Add(new GroundStep(GroundStepKind.Make, 0, item));
        }

        foreach (var gone in ground.Gone)
        {
            if (hosts.Contains(gone)) continue;

            if (ids.Local(gone) is { } local && here.TryGetValue(local, out var mine)) steps.Add(TakeAway(local, mine));
        }

        return steps;
    }

    private static GroundStep TakeAway(long local, GroundItem mine) => new(GroundStepKind.TakeAway, local, mine);

    /// <summary>The same kind of item lying in the same spot. Ids aren't compared, since the two sides number them apart.</summary>
    private static bool IsSamePlace(GroundItem mine, GroundItem host) =>
        mine.Config == host.Config && mine.Map == host.Map && mine.X == host.X && mine.Y == host.Y && mine.Z == host.Z &&
        mine.Turn == host.Turn && mine.IsWaveLoot == host.IsWaveLoot;
}

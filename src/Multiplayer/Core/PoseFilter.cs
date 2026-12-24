using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Picks which poses the host sends: only the characters that moved, turned or changed map since they were last sent,
/// so a base full of standing furniture and sleeping zombies costs almost nothing. Every few seconds everyone is sent,
/// so a pose that got lost on the way is put right.
/// </summary>
public sealed class PoseFilter
{
    /// <summary>Moving less than this isn't worth sending.</summary>
    public const float LeastMeters = 0.02f;

    /// <summary>Turns smaller than about two degrees aren't worth sending. Two rotations match when their dot product is near 1.</summary>
    public const float SameTurn = 0.9998f;

    public const double EveryoneSeconds = 2;

    /// <summary>
    /// How often the host sends poses. Often enough that a friend sees characters move smoothly. Characters move a
    /// little every frame with no event for it, so this is a network send on a clock.
    /// </summary>
    public const double SendEverySeconds = 0.05;

    private readonly Dictionary<long, AgentPose> _sent = new();
    private double _nextEveryone = double.NegativeInfinity;

    public List<AgentPose> Pick(IReadOnlyList<AgentPose> now, double time)
    {
        var picked = new List<AgentPose>();

        Pick(now, time, picked);

        return picked;
    }

    /// <summary>Like <see cref="Pick(IReadOnlyList{AgentPose}, double)"/>, but adds the poses to <paramref name="picked"/>.</summary>
    public void Pick(IReadOnlyList<AgentPose> now, double time, List<AgentPose> picked)
    {
        var isEveryone = time >= _nextEveryone;

        if (isEveryone)
        {
            _nextEveryone = time + EveryoneSeconds;
            _sent.Clear();
        }

        foreach (var agent in now)
        {
            if (!isEveryone && _sent.TryGetValue(agent.Agent, out var last) && !HasChanged(last, agent)) continue;

            _sent[agent.Agent] = agent;
            picked.Add(agent);
        }
    }

    private static bool HasChanged(AgentPose last, AgentPose now)
    {
        if (last.Map != now.Map) return true;
        if (last.Pose.MetersTo(now.Pose) > LeastMeters) return true;

        var a = last.Pose;
        var b = now.Pose;
        var dot = Math.Abs(a.Qx * b.Qx + a.Qy * b.Qy + a.Qz * b.Qz + a.Qw * b.Qw);

        return dot < SameTurn;
    }
}

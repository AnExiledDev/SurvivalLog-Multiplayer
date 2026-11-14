using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The host's world as a friend's copy has heard it: the host's clock, where each character is, the animations
/// waiting for their moment, and the time of day, needs and zombies to show.
/// </summary>
public sealed class FriendWorld
{
    private readonly Dictionary<long, PoseTrack> _tracks = new();
    private readonly Queue<AgentBytes> _newBodies = new();
    private TimeOfDay? _time;
    private Needs? _needs;
    private Zombies? _zombies;

    public HostClock Clock { get; } = new();

    public ShowQueue Shows { get; } = new();

    /// <summary>Every character the host has sent a pose for.</summary>
    public Dictionary<long, PoseTrack>.KeyCollection Agents => _tracks.Keys;

    /// <summary>True when friends' characters arrived that the friend's copy hasn't made yet.</summary>
    public bool HasNewBodies => _newBodies.Count > 0;

    /// <summary>The poses heard for <paramref name="agent"/>, or null when none were.</summary>
    public PoseTrack? Track(long agent) => _tracks.GetValueOrDefault(agent);

    public void Heard(Poses poses, double now)
    {
        Clock.Heard(poses.HostMs, now);

        var time = poses.HostMs / 1000.0;

        foreach (var agent in poses.Agents)
        {
            if (!_tracks.TryGetValue(agent.Agent, out var track)) _tracks[agent.Agent] = track = new PoseTrack();

            track.Add(time, agent.Map, agent.Pose);
        }
    }

    /// <summary>A friend's character from the host, waiting for the friend's copy to make it.</summary>
    public void Heard(AgentBytes agent) => _newBodies.Enqueue(agent);

    /// <summary>The friends' characters that arrived since the last call, in the order they came.</summary>
    public List<AgentBytes> TakeNewBodies()
    {
        var taken = new List<AgentBytes>(_newBodies);

        _newBodies.Clear();

        return taken;
    }

    public void Heard(TimeOfDay time) => _time = time;

    /// <summary>The newest time from the host, once: null when none came since the last call.</summary>
    public TimeOfDay? TakeTime()
    {
        var time = _time;

        _time = null;

        return time;
    }

    public void Heard(Needs needs) => _needs = needs;

    /// <summary>The newest needs from the host, once: null when none came since the last call.</summary>
    public Needs? TakeNeeds()
    {
        var needs = _needs;

        _needs = null;

        return needs;
    }

    public void Heard(Zombies zombies) => _zombies = zombies;

    /// <summary>The newest list of the host's zombies, once: null when none came since the last call.</summary>
    public Zombies? TakeZombies()
    {
        var zombies = _zombies;

        _zombies = null;

        return zombies;
    }

    /// <summary>Forgets a character the host no longer has, so it no longer counts as one the host sends.</summary>
    public void Forget(long agent) => _tracks.Remove(agent);

    public void Heard(Shows shows, double now)
    {
        Clock.Heard(shows.HostMs, now);
        Shows.Add(shows);
    }

    /// <summary>Forgets the poses no character needs to show <paramref name="showTime"/> or later.</summary>
    public void DropBefore(double showTime)
    {
        foreach (var track in _tracks.Values) track.DropBefore(showTime);
    }
}

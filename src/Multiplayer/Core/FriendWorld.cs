using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// The host's world as a friend's copy has heard it: the host's clock, where each character is, the animations
/// waiting for their moment, and the time of day, needs, zombies, speed, Daily Log and notices to show.
/// </summary>
public sealed class FriendWorld
{
    /// <summary>
    /// How long, in the host's seconds, poses for a character the host took away are ignored. A pose sent before it
    /// went can arrive after the message that took it away, but never this late.
    /// </summary>
    public const double ForgetSeconds = 5;

    private readonly Dictionary<long, PoseTrack> _tracks = new();

    /// <summary>Characters the host took away, with the host time until which poses for them are ignored.</summary>
    private readonly Dictionary<long, double> _forgotten = new();

    private readonly List<long> _expired = new();
    private readonly Queue<AgentBytes> _newBodies = new();
    private readonly Queue<WaitingChange> _changes = new();
    private readonly Queue<NoticeKind> _notices = new();
    private readonly Queue<ItemsTaken> _taken = new();
    private readonly Queue<Message> _bus = new();
    private readonly Queue<ModMessage> _mods = new();
    private TimeOfDay? _time;
    private Needs? _needs;
    private Zombies? _zombies;

    /// <summary>The newest host time heard when the waiting zombie list came, or when the oldest one still waiting came.</summary>
    private double _zombiesAt;

    /// <summary>
    /// The latest host time shown so far. A pose for a moment before it came too late: its character stood still
    /// waiting for it, then jumped.
    /// </summary>
    private double _shownUpTo = double.NegativeInfinity;

    private int _posesHeard;
    private int _posesLate;

    /// <summary>The newest host time heard, in seconds.</summary>
    private double _newestHost = double.NegativeInfinity;

    private readonly ShownTakes _shownTakes;
    private readonly Action<IReadOnlyList<long>> _takesSeen;

    public FriendWorld() : this(new ShownTakes(), _ => { }) { }

    /// <param name="shownTakes">The notes of takes already shown, so one the host sends again stays quiet.</param>
    /// <param name="takesSeen">Tells the host which notes this copy has, so it forgets them.</param>
    public FriendWorld(ShownTakes shownTakes, Action<IReadOnlyList<long>> takesSeen)
    {
        _shownTakes = shownTakes;
        _takesSeen = takesSeen;
    }

    public HostClock Clock { get; } = new();

    public ShowQueue Shows { get; } = new();

    /// <summary>Every character the host has sent a pose for.</summary>
    public Dictionary<long, PoseTrack>.KeyCollection Agents => _tracks.Keys;

    /// <summary>True when friends' characters arrived that the friend's copy hasn't made yet.</summary>
    public bool HasNewBodies => _newBodies.Count > 0;

    /// <summary>How many pose messages arrived, how many came too late, and how far behind the host the world is shown.</summary>
    public PoseTiming Timing => new(_posesHeard, _posesLate, Clock.BehindSeconds);

    /// <summary>The host time to show the world at now, or null before the host was heard.</summary>
    public double? ShowTime(double now)
    {
        var shown = Clock.ShowTime(now);

        if (shown is { } time) _shownUpTo = time;

        return shown;
    }

    /// <summary>The poses heard for <paramref name="agent"/>, or null when none were.</summary>
    public PoseTrack? Track(long agent) => _tracks.GetValueOrDefault(agent);

    public void Heard(Poses poses, double now)
    {
        Clock.Heard(poses.HostMs, now);

        var time = poses.HostMs / 1000.0;

        _posesHeard++;
        HeardHostTime(time);

        if (time < _shownUpTo) _posesLate++;

        foreach (var agent in poses.Agents)
        {
            if (IsForgotten(agent.Agent, time)) continue;

            if (!_tracks.TryGetValue(agent.Agent, out var track)) _tracks[agent.Agent] = track = new PoseTrack();

            track.Add(time, agent.Map, agent.Pose);
        }
    }

    /// <summary>A friend's character from the host, waiting for the friend's copy to make it.</summary>
    public void Heard(AgentBytes agent)
    {
        _forgotten.Remove(agent.Agent);
        _newBodies.Enqueue(agent);
    }

    /// <summary>Something the host's world made, waiting for the friend's copy to make it too.</summary>
    public void Heard(AgentMade made)
    {
        _forgotten.Remove(made.Agent);
        AddChange(made);
    }

    /// <summary>Something the host's world took away, waiting for the friend's copy to take it away too.</summary>
    public void Heard(AgentGone gone) => AddChange(gone);

    /// <summary>A part of the game the host's world unlocked or locked, waiting in line with what it made and took away.</summary>
    public void Heard(SystemSwitched switched) => AddChange(switched);

    /// <summary>Items that changed on the host's ground, waiting in line with what the host's world made and took away.</summary>
    public void Heard(GroundItems ground) => AddChange(ground);

    /// <summary>Furniture the host's world moved, waiting in line with what it made and took away.</summary>
    public void Heard(FurnitureMoved moved) => AddChange(moved);

    /// <summary>Defense squares the host opened, waiting in line with what the host's world made and took away.</summary>
    public void Heard(TagsAdded added) => AddChange(added);

    /// <summary>
    /// The oldest change from the host's world that the friend's copy hasn't made yet, or null when none waits. With a
    /// <paramref name="showTime"/>, a change waits until the world is shown at the moment it was heard, so a wall goes
    /// when its demolish animation plays and not before. They come out in the order they came, so a later one waits
    /// behind an earlier one. Without one, the oldest comes out at once.
    /// </summary>
    public Message? TakeChange(double? showTime = null)
    {
        if (_changes.Count == 0 || !IsDue(_changes.Peek().At, showTime)) return null;

        return _changes.Dequeue().Change;
    }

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

    public void Heard(Zombies zombies)
    {
        foreach (var zombie in zombies.Alive) _forgotten.Remove(zombie.Agent);

        // A newer list keeps the time of the one it replaces, so lists that come faster than they fall due still get out.
        if (_zombies == null) _zombiesAt = _newestHost;

        _zombies = zombies;
    }

    /// <summary>
    /// The newest list of the host's zombies, once: null when none came since the last call. With a
    /// <paramref name="showTime"/>, it waits like <see cref="TakeChange"/> does, so a zombie that died stops where it
    /// died and not where it is still shown walking.
    /// </summary>
    public Zombies? TakeZombies(double? showTime = null)
    {
        if (_zombies is not { } zombies || !IsDue(_zombiesAt, showTime)) return null;

        _zombies = null;

        return zombies;
    }

    /// <summary>
    /// The newest speed from the host, kept, since a friend's copy matches it every frame and asks it whether the
    /// friend may change the speed. Null before any came.
    /// </summary>
    public Speed? LastSpeed { get; private set; }

    public void Heard(Speed speed) => LastSpeed = speed;

    /// <summary>The Daily Log open on the host, which the friend's copy should show too, or null when none is.</summary>
    public DailyLog? DailyLog { get; private set; }

    public void Heard(DailyLog log) => DailyLog = log;

    public void DailyLogClosed() => DailyLog = null;

    public void Heard(Notice notice) => _notices.Enqueue(notice.Kind);

    /// <summary>The oldest notice not yet shown, or null when there is none.</summary>
    public NoticeKind? TakeNotice() => _notices.Count > 0 ? _notices.Dequeue() : null;

    public void Heard(ItemsTaken taken) => _taken.Enqueue(taken);

    /// <summary>
    /// The next takes from this friend's bag to show, or null when there are none. The host hears about every note that
    /// comes out, shown now or before, so it stops sending them. A note shown before is left out, so no take is shown
    /// twice.
    /// </summary>
    public ItemsTaken? TakeItemsTaken()
    {
        while (_taken.Count > 0)
        {
            var notes = _taken.Dequeue().Notes;
            var fresh = notes.Where(note => _shownTakes.Show(note.Id)).ToList();

            _takesSeen(notes.Select(note => note.Id).ToList());

            if (fresh.Count > 0) return new ItemsTaken(fresh);
        }

        return null;
    }

    /// <summary>A message from another mod's copy on the host. They wait here until the world is in, and come out in order.</summary>
    public void Heard(ModMessage mod) => _mods.Enqueue(mod);

    public ModMessage? TakeMod() => _mods.Count > 0 ? _mods.Dequeue() : null;

    /// <summary>Game events for the friend's screens and answers to the friend's calls, kept in the order they came.</summary>
    public void Heard(BusEvents events) => _bus.Enqueue(events);

    public void Heard(BusReply reply) => _bus.Enqueue(reply);

    public void Heard(BusAnswer answer) => _bus.Enqueue(answer);

    /// <summary>
    /// The next <see cref="BusEvents"/>, <see cref="BusReply"/> or <see cref="BusAnswer"/> to hand the screens, or null
    /// when none is waiting.
    /// </summary>
    public Message? TakeBus() => _bus.Count > 0 ? _bus.Dequeue() : null;

    /// <summary>Forgets what the host sent for the screens, for a copy that doesn't show them.</summary>
    public void DropBus() => _bus.Clear();

    /// <summary>
    /// Forgets a character the host no longer has, so it no longer counts as one the host sends. Poses for it that
    /// were sent before it went are ignored, until the host makes it again.
    /// </summary>
    public void Forget(long agent)
    {
        _tracks.Remove(agent);
        DropOldForgets();

        // Before any host time is heard there is nothing to count from yet, so it is set once the first one comes.
        _forgotten[agent] = double.IsNegativeInfinity(_newestHost) ? double.PositiveInfinity : _newestHost + ForgetSeconds;
    }

    public void Heard(Shows shows, double now)
    {
        Clock.Heard(shows.HostMs, now);
        HeardHostTime(shows.HostMs / 1000.0);
        Shows.Add(shows);
    }

    /// <summary>Forgets the poses no character needs to show <paramref name="showTime"/> or later.</summary>
    public void DropBefore(double showTime)
    {
        foreach (var track in _tracks.Values) track.DropBefore(showTime);
    }

    private bool IsForgotten(long agent, double time) => _forgotten.TryGetValue(agent, out var until) && time < until;

    /// <summary>
    /// Keeps the newest host time. The first one also starts the wait for characters forgotten before it came, since
    /// their stale poses can only come after it.
    /// </summary>
    private void HeardHostTime(double time)
    {
        var isFirst = double.IsNegativeInfinity(_newestHost);

        _newestHost = Math.Max(_newestHost, time);

        if (!isFirst) return;

        foreach (var (agent, until) in _forgotten)
        {
            if (double.IsPositiveInfinity(until)) _expired.Add(agent);
        }

        foreach (var agent in _expired) _forgotten[agent] = _newestHost + ForgetSeconds;

        _expired.Clear();
    }

    /// <summary>Changes wait in line, each with the newest host time heard when it came, which is close to when the host made it.</summary>
    private void AddChange(Message change) => _changes.Enqueue(new WaitingChange(_newestHost, change));

    /// <summary>Due once the world is shown at <paramref name="heardAt"/>. Before the host's clock is known, everything is.</summary>
    private static bool IsDue(double heardAt, double? showTime) => showTime is not { } shown || heardAt <= shown;

    private readonly record struct WaitingChange(double At, Message Change);

    /// <summary>Lets go of the characters whose late poses can no longer come, so the list doesn't grow all session.</summary>
    private void DropOldForgets()
    {
        foreach (var (agent, until) in _forgotten)
        {
            if (until <= _newestHost) _expired.Add(agent);
        }

        foreach (var agent in _expired) _forgotten.Remove(agent);

        _expired.Clear();
    }
}

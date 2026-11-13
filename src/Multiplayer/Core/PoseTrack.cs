using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>Where to show a character: its map and pose.</summary>
public readonly record struct Placed(int Map, Pose Pose);

/// <summary>
/// The poses the host sent for one character, and where to show it at a given host time. A friend's copy shows the
/// world a little behind the host, so it nearly always has a pose on each side of the moment it shows and slides
/// between them.
/// </summary>
public sealed class PoseTrack
{
    /// <summary>
    /// The longest a slide between two poses takes. The host may not send a pose while a character stands still, so
    /// the pose before one it sends when the character starts walking can be seconds old. Sliding over that whole gap
    /// would show it creeping; it stands still instead, then slides over the last part only.
    /// </summary>
    public const double LongestSlideSeconds = 0.25;

    /// <summary>Farther than this between two poses on the same map is a teleport, and shows as a jump instead of a slide.</summary>
    public const float JumpMeters = 3f;

    private readonly List<Sample> _samples = new();

    public int Count => _samples.Count;

    /// <summary>Adds a pose. A late one goes in its place by time; one for a time already here replaces it.</summary>
    public void Add(double time, int map, Pose pose)
    {
        var sample = new Sample(time, new Placed(map, pose));
        var at = _samples.Count;

        while (at > 0 && _samples[at - 1].Time > time) at--;

        if (at > 0 && _samples[at - 1].Time == time) _samples[at - 1] = sample;
        else _samples.Insert(at, sample);
    }

    /// <summary>
    /// Where the character is at <paramref name="time"/>, or null before any pose arrived. Before the first pose it is
    /// at the first; after the last it stays at the last, since guessing ahead makes characters run past corners.
    /// </summary>
    public Placed? At(double time)
    {
        if (_samples.Count == 0) return null;

        var next = FirstAfter(time);

        if (next == 0) return _samples[0].Where;
        if (next == _samples.Count) return _samples[^1].Where;

        return Between(_samples[next - 1], _samples[next], time);
    }

    /// <summary>Forgets the poses no longer needed to show <paramref name="time"/> or later: all but the last one at or before it.</summary>
    public void DropBefore(double time)
    {
        var keepFrom = FirstAfter(time) - 1;

        if (keepFrom > 0) _samples.RemoveRange(0, keepFrom);
    }

    private static Placed Between(Sample from, Sample to, double time)
    {
        var isJump = from.Where.Map != to.Where.Map || from.Where.Pose.MetersTo(to.Where.Pose) > JumpMeters;
        var slideStart = Math.Max(from.Time, to.Time - LongestSlideSeconds);

        if (isJump || time <= slideStart) return from.Where;

        var part = (float)((time - slideStart) / (to.Time - slideStart));

        return new Placed(from.Where.Map, Pose.Between(from.Where.Pose, to.Where.Pose, part));
    }

    /// <summary>The index of the first pose later than <paramref name="time"/>, or the count when there is none.</summary>
    private int FirstAfter(double time)
    {
        var low = 0;
        var high = _samples.Count;

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (_samples[middle].Time > time) high = middle;
            else low = middle + 1;
        }

        return low;
    }

    private readonly record struct Sample(double Time, Placed Where);
}

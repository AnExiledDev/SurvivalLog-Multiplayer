using System;

namespace Multiplayer.Core;

/// <summary>
/// The host's clock as seen from a friend's copy, worked out from the host times on the messages it hears and when they
/// arrive, and the host time to show the world at.
/// </summary>
/// <remarks>
/// Messages are late by a varying amount. The least late one tells the most, so the clock jumps ahead at once to an
/// earlier arrival and only drifts back slowly for later ones. The world is shown far enough behind the host that the
/// next pose has nearly always arrived before its moment comes: the time between two poses, plus how late messages
/// have been lately, plus a little spare. Showing it too close makes characters stop and jump, which is the stutter
/// this is here to prevent. The time shown runs smoothly at close to real speed, even while that distance changes.
/// </remarks>
public sealed class HostClock
{
    /// <summary>
    /// How far the clock moves back toward a message that arrived later than expected, as a share of the gap. Small, so
    /// one slow message barely moves it, while a clock that keeps drifting is still followed.
    /// </summary>
    public const double FollowLater = 0.02;

    /// <summary>Kept on top of the time between poses and how late messages have been.</summary>
    public const double SpareSeconds = 0.05;

    public const double LeastBehindSeconds = 0.1;

    /// <summary>The most the world is shown behind the host, however late messages get.</summary>
    public const double MostBehindSeconds = 1.0;

    /// <summary>
    /// How long it takes for half of a late spell to be forgotten, so the world comes back closer to the host. Slow,
    /// because a network that was late once is often late again soon.
    /// </summary>
    public const double LateHalfLifeSeconds = 6;

    /// <summary>The most the time shown slows down to fall further behind: a share of real time.</summary>
    public const double MostSlowDown = 0.2;

    /// <summary>The most the time shown speeds up to catch up: a share of real time, kept small so it doesn't show.</summary>
    public const double MostSpeedUp = 0.1;

    /// <summary>Further off than this and the time shown jumps straight there, like after the host's game comes back from a pause.</summary>
    public const double JumpSeconds = 1.0;

    private double? _hostMinusLocal;
    private double _lateSeconds;
    private double _lateAt;
    private double? _shown;
    private double _shownAt;

    /// <summary>How far behind the host the world is meant to be shown now.</summary>
    public double BehindSeconds => Math.Clamp(PoseFilter.SendEverySeconds + _lateSeconds + SpareSeconds, LeastBehindSeconds, MostBehindSeconds);

    /// <summary>A message stamped <paramref name="hostMs"/> arrived at <paramref name="localSeconds"/> on this machine's clock.</summary>
    public void Heard(int hostMs, double localSeconds)
    {
        var seen = hostMs / 1000.0 - localSeconds;

        if (_hostMinusLocal is not { } known || seen > known) _hostMinusLocal = seen;
        else _hostMinusLocal = known + (seen - known) * FollowLater;

        var late = _hostMinusLocal.Value - seen;
        var faded = _lateSeconds * Math.Pow(0.5, Math.Max(0, localSeconds - _lateAt) / LateHalfLifeSeconds);

        _lateSeconds = Math.Max(late, faded);
        _lateAt = localSeconds;
    }

    /// <summary>The host's time now, in seconds, or null before any message arrived.</summary>
    public double? HostNow(double localSeconds) => localSeconds + _hostMinusLocal;

    /// <summary>
    /// The host time to show now, about <see cref="BehindSeconds"/> behind the host. It never goes back, and asking
    /// twice at the same moment gives the same answer, unless it is so far off that it jumps.
    /// </summary>
    public double? ShowTime(double localSeconds)
    {
        if (HostNow(localSeconds) is not { } hostNow) return null;

        var wanted = hostNow - BehindSeconds;
        var elapsed = localSeconds - _shownAt;

        if (_shown is not { } shown || Math.Abs(wanted - (shown + Math.Max(0, elapsed))) > JumpSeconds)
        {
            _shown = wanted;
            _shownAt = localSeconds;

            return wanted;
        }

        if (elapsed <= 0) return shown;

        var running = shown + elapsed;
        var nudge = Math.Clamp(wanted - running, -MostSlowDown * elapsed, MostSpeedUp * elapsed);

        _shown = running + nudge;
        _shownAt = localSeconds;

        return _shown;
    }
}

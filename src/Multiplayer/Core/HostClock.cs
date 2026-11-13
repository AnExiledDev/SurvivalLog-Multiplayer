namespace Multiplayer.Core;

/// <summary>
/// The host's clock as seen from a friend's copy, worked out from the host times on the messages it hears and when they
/// arrive. Messages are late by a varying amount, and the least late one tells the most, so the clock jumps ahead at
/// once to an earlier arrival and only drifts back slowly for later ones.
/// </summary>
public sealed class HostClock
{
    /// <summary>How far behind the host the friend shows the world, so a late message still lands before its moment is shown.</summary>
    public const double ShowBehindSeconds = 0.15;

    /// <summary>
    /// How far the clock moves back toward a message that arrived later than expected, as a share of the gap. Small, so
    /// one slow message barely moves it, while a clock that keeps drifting is still followed.
    /// </summary>
    public const double FollowLater = 0.02;

    private double? _hostMinusLocal;

    /// <summary>A message stamped <paramref name="hostMs"/> arrived at <paramref name="localSeconds"/> on this machine's clock.</summary>
    public void Heard(int hostMs, double localSeconds)
    {
        var seen = hostMs / 1000.0 - localSeconds;

        if (_hostMinusLocal is not { } known || seen > known) _hostMinusLocal = seen;
        else _hostMinusLocal = known + (seen - known) * FollowLater;
    }

    /// <summary>The host's time now, in seconds, or null before any message arrived.</summary>
    public double? HostNow(double localSeconds) => localSeconds + _hostMinusLocal;

    /// <summary>The host time to show now: <see cref="ShowBehindSeconds"/> behind the host.</summary>
    public double? ShowTime(double localSeconds) => HostNow(localSeconds) - ShowBehindSeconds;
}

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Multiplayer.Core;

/// <summary>
/// How many pose messages a friend's copy heard, how many of them came too late to show smoothly, both counted from
/// the start, and how far behind the host the world is shown.
/// </summary>
public readonly record struct PoseTiming(int Heard, int Late, double BehindSeconds);

/// <summary>
/// A line for the friend's log every half minute while joined, counting what came from the host and what this copy
/// did with it. Each kind of failure is only logged in full the first time, so this is where the count of the rest
/// shows up.
/// </summary>
public sealed class FriendReport
{
    /// <summary>
    /// The line counts what happened over a stretch of time, so it goes out on a clock. It reads only the mod's own
    /// counters, never the game.
    /// </summary>
    public const double EverySeconds = 30;

    /// <summary>How many of the missing characters' ids a line names.</summary>
    public const int MostIdsNamed = 5;

    private double? _since;
    private int _played;
    private int _skipped;
    private int _showFailures;
    private int _moveFailures;
    private int _clicksLost;
    private int _orders;
    private int _zombiesMade;
    private int _zombiesGone;
    private int _zombieFailures;
    private PoseTiming _timingBefore;

    /// <summary>One of the host's animations played on a model here.</summary>
    public void Played() => _played++;

    /// <summary>One of the host's animations had no model here to play on.</summary>
    public void Skipped() => _skipped++;

    public void ShowFailed() => _showFailures++;

    public void MoveFailed() => _moveFailures++;

    /// <summary>A click or pick-up that failed on its way to the host, so it did nothing.</summary>
    public void ClickLost() => _clicksLost++;

    public void Sent(int orders) => _orders += orders;

    /// <summary>One of the host's zombies was made here.</summary>
    public void ZombieMade() => _zombiesMade++;

    /// <summary>A zombie here was removed because the host no longer has it.</summary>
    public void ZombieGone() => _zombiesGone++;

    /// <summary>Making, updating or removing one of the host's zombies here failed.</summary>
    public void ZombieFailed() => _zombieFailures++;

    /// <summary>
    /// The line to log, or null until <see cref="EverySeconds"/> have passed since the last one. The first call starts
    /// the wait. <paramref name="heard"/> is every character the host sent a pose for, and
    /// <paramref name="isMoving"/> says whether one of them is moving here. The line counts the poses heard since the
    /// last line from the totals in <paramref name="timing"/>.
    /// </summary>
    public string? Line(double now, IEnumerable<long> heard, Func<long, bool> isMoving, PoseTiming timing, double? roundTripSeconds)
    {
        if (_since is not { } since)
        {
            Restart(now, timing);
            return null;
        }

        if (now - since < EverySeconds) return null;

        var line = $"Last {Math.Round(now - since)} s: {Characters(heard, isMoving)}; {Poses(timing)}; {Shows()}; moves failed: {_moveFailures}; clicks lost: {_clicksLost}; orders sent: {_orders}; {Zombies()}; {RoundTrip(roundTripSeconds)}";

        Restart(now, timing);

        return line;
    }

    private static string Characters(IEnumerable<long> heard, Func<long, bool> isMoving)
    {
        var count = 0;
        var moving = 0;
        var missing = new List<long>();

        foreach (var agent in heard)
        {
            count++;

            if (isMoving(agent)) moving++;
            else missing.Add(agent);
        }

        return $"characters sent: {count}, moving here: {moving}{Missing(missing)}";
    }

    private static string Missing(List<long> missing)
    {
        if (missing.Count == 0) return "";

        missing.Sort();

        var named = string.Join(", ", missing.GetRange(0, Math.Min(missing.Count, MostIdsNamed)));
        var more = missing.Count > MostIdsNamed ? $" and {missing.Count - MostIdsNamed} more" : "";

        return $", not here: {missing.Count} ({named}{more})";
    }

    private string Poses(PoseTiming timing) =>
        $"poses heard: {timing.Heard - _timingBefore.Heard}, too late: {timing.Late - _timingBefore.Late}, shown {Ms(timing.BehindSeconds)} ms behind the host";

    private string Shows() => $"animations played: {_played}, no model here: {_skipped}, failed: {_showFailures}";

    private string Zombies() => $"zombies made: {_zombiesMade}, gone: {_zombiesGone}, failed: {_zombieFailures}";

    private static string RoundTrip(double? seconds) => seconds is { } known ? $"round trip: {Ms(known)} ms" : "no round trip yet";

    private static string Ms(double seconds) => Math.Round(seconds * 1000).ToString(CultureInfo.InvariantCulture);

    private void Restart(double now, PoseTiming timing)
    {
        _since = now;
        _timingBefore = timing;
        _played = 0;
        _skipped = 0;
        _showFailures = 0;
        _moveFailures = 0;
        _clicksLost = 0;
        _orders = 0;
        _zombiesMade = 0;
        _zombiesGone = 0;
        _zombieFailures = 0;
    }
}

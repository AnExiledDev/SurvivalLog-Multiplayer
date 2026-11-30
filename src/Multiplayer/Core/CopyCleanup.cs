using System;

namespace Multiplayer.Core;

/// <summary>
/// When to delete the friend's copy of the host's save: once the friend is back at the title screen, and once at
/// startup for a copy a crash left behind. A delete that fails, say while a virus scanner holds the file, is tried
/// again a few times before it gives up. Only the first failure and the giving up are logged.
/// </summary>
public sealed class CopyCleanup
{
    /// <summary>Seconds to wait while the game can't delete yet, like while a run is loaded.</summary>
    public const double WaitEvery = 1;

    /// <summary>Seconds between tries after a delete failed.</summary>
    public const double RetryEvery = 5;

    /// <summary>Failed deletes before it gives up until the next time the copy is left.</summary>
    public const int MostFailures = 12;

    private readonly Action<string> _log;
    private bool _isDue = true;
    private double _next;
    private int _failures;

    public CopyCleanup(Action<string> log) => _log = log;

    /// <summary>True when it's time to try the delete.</summary>
    public bool IsTime(double now) => _isDue && now >= _next;

    /// <summary>The friend left the host's save, so the copy is due to go.</summary>
    public void Start()
    {
        _isDue = true;
        _next = 0;
        _failures = 0;
    }

    /// <summary>The friend is joining, and the copy is about to be used.</summary>
    public void Stop() => _isDue = false;

    /// <summary>The game can't delete it yet. This doesn't count as a failure.</summary>
    public void Wait(double now) => _next = now + WaitEvery;

    public void Deleted() => _isDue = false;

    public void Failed(string problem, double now)
    {
        _failures++;
        _next = now + RetryEvery;

        if (_failures == 1) _log($"Couldn't delete the copy of the host's save, trying again: {problem}");

        if (_failures < MostFailures) return;

        _isDue = false;
        _log($"Gave up deleting the copy of the host's save after {_failures} tries: {problem}");
    }
}

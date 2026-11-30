using System;

namespace Multiplayer.Core;

/// <summary>
/// Holds the game's close for a moment so the goodbyes can go out. Once the game is gone, Steam's queue and the
/// threads closing local network connections go with it, and friends would only see the host go quiet.
/// </summary>
public static class QuitWait
{
    /// <summary>Longest the close waits. Long enough for a goodbye to reach a friend, short enough that nobody notices.</summary>
    public const double MostSeconds = 1.5;

    /// <summary>How long each check sleeps before the next.</summary>
    public const int StepMs = 20;

    /// <summary>
    /// Checks <paramref name="isDone"/> until it is true or <paramref name="mostSeconds"/> have passed on
    /// <paramref name="clock"/>, sleeping between checks. True when it finished in time.
    /// </summary>
    public static bool Run(Func<bool> isDone, Func<double> clock, Action<int> sleep, double mostSeconds = MostSeconds)
    {
        var deadline = clock() + mostSeconds;

        while (true)
        {
            if (isDone()) return true;
            if (clock() >= deadline) return false;

            sleep(StepMs);
        }
    }
}

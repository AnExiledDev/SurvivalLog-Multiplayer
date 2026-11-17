namespace Multiplayer.Core;

/// <summary>What a friend's copy does this frame while the host's save opens in it.</summary>
public enum OpenStep
{
    /// <summary>The game is still loading, or hasn't started its clock yet.</summary>
    Wait,

    /// <summary>The save is in and the game started its clock, so the copy can follow the host now.</summary>
    Play,

    /// <summary>The save is in but the game never started its clock: start it here, then follow the host.</summary>
    StartClock,
}

/// <summary>
/// The host's save opening on a friend's copy. The game runs a new world only once its loading is done, and starts
/// its clock a few frames after that. Time Control's speed keys and buttons wait for that clock. Once the copy follows
/// the host it stops its world for good, so following any sooner left the clock stopped and the friend's speed keys
/// did nothing.
/// </summary>
public sealed class OpeningCopy
{
    /// <summary>How long, in seconds, the game may take to start its clock after loading before the copy starts it.</summary>
    public const double LongestClockStart = 10;

    private bool _sawLoading;
    private double? _loadedAt;

    /// <summary>When the game said its loading was done, or null while it hasn't.</summary>
    public double? LoadedAt => _loadedAt;

    /// <param name="isLoadingFinished">
    /// The game says its loading is done. It still says so for the last run until the new load starts, so it counts
    /// only after it was seen false.
    /// </param>
    /// <param name="isHostThere">The host's character is in the world, on a map.</param>
    /// <param name="isClockStarted">The game started its clock.</param>
    public OpenStep Next(double now, bool isLoadingFinished, bool isHostThere, bool isClockStarted)
    {
        if (!isLoadingFinished)
        {
            _sawLoading = true;
            _loadedAt = null;

            return OpenStep.Wait;
        }

        if (!_sawLoading) return OpenStep.Wait;

        _loadedAt ??= now;

        if (!isHostThere) return OpenStep.Wait;
        if (isClockStarted) return OpenStep.Play;

        return now - _loadedAt.Value >= LongestClockStart ? OpenStep.StartClock : OpenStep.Wait;
    }
}

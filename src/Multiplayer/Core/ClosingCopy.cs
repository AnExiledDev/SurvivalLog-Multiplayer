namespace Multiplayer.Core;

/// <summary>What to do this frame about a copy of the host's save that was still opening when the join ended.</summary>
public enum CopyStep
{
    /// <summary>It's still opening.</summary>
    Wait,

    /// <summary>It opened, so go back to the title.</summary>
    Close,

    /// <summary>There's nothing left to close: the title came back, so the save never opened, or it took too long.</summary>
    Done,
}

/// <summary>
/// A join ended while the host's save was still opening. The save opens anyway, and without the host it would play on
/// by itself as the host's character, so once it's in and done loading the game goes back to the title.
/// </summary>
public sealed class ClosingCopy
{
    /// <summary>How long a save may take to open, in seconds, before this stops waiting for it.</summary>
    public const double LongestLoad = 300;

    private readonly double _since;
    private bool _sawLoading;

    /// <param name="since">When the join ended.</param>
    /// <param name="sawLoading">The load was already seen unfinished, by a follow that handed the copy over.</param>
    public ClosingCopy(double since, bool sawLoading = false)
    {
        _since = since;
        _sawLoading = sawLoading;
    }

    public CopyStep Next(double now, bool isInRun, bool isLoadingFinished, double titleOpenedAt)
    {
        if (titleOpenedAt > _since || now - _since > LongestLoad) return CopyStep.Done;

        // Every load marks the world unfinished first, so a finished mark left from an earlier run doesn't count.
        if (!isLoadingFinished) _sawLoading = true;

        return isInRun && _sawLoading && isLoadingFinished ? CopyStep.Close : CopyStep.Wait;
    }
}

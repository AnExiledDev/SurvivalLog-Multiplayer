namespace Multiplayer.Core;

/// <summary>
/// Skips the queue resend the game makes right after a character was held back to wait for furniture. The game resends
/// a character's queue and item marks after each look at its next action. Every real change to the queue resends it by
/// itself, so the resend after a wait has nothing new in it, and it would run once per action interval for as long as
/// the wait lasts.
/// </summary>
public sealed class WaitingSync
{
    private long _skip;

    /// <summary>Call when <paramref name="agent"/>'s next action was held back to wait.</summary>
    public void Waited(long agent) => _skip = agent;

    /// <summary>
    /// Call on every queue resend. True when it is the one right after <paramref name="agent"/> waited, so it can be
    /// skipped. Only the first resend after a wait counts.
    /// </summary>
    public bool IsSkipped(long agent)
    {
        var isSkipped = _skip != 0 && _skip == agent;

        _skip = 0;

        return isSkipped;
    }
}

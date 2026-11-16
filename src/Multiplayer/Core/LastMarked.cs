namespace Multiplayer.Core;

/// <summary>
/// The character the game last sent the marks on queued items for. The game keeps one copy of the last marks and skips
/// sending marks that match it. With friends playing, that copy may be another player's, so marks for a different
/// character always go out.
/// </summary>
public sealed class LastMarked
{
    private long _agent;

    /// <summary>True when the last marks were for someone other than <paramref name="agent"/>. Remembers <paramref name="agent"/> either way.</summary>
    public bool IsOtherThan(long agent)
    {
        var isOther = agent != _agent;

        _agent = agent;

        return isOther;
    }
}

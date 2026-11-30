namespace Multiplayer.Core;

/// <summary>
/// Counts the failures in a row of one step that is tried again each frame, so it can be given up after a few instead
/// of failing every frame for the rest of the session.
/// </summary>
public sealed class FailStreak
{
    private readonly int _most;
    private int _failed;

    public FailStreak(int most) => _most = most;

    /// <summary>True when this failure is the last one allowed. The count then starts over.</summary>
    public bool Failed()
    {
        if (++_failed < _most) return false;

        _failed = 0;

        return true;
    }

    public void Worked() => _failed = 0;
}

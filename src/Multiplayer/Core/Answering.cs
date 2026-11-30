namespace Multiplayer.Core;

/// <summary>
/// Knows when the host's game is answering a friend's questions. The game runs every question again whenever the
/// friend's screens change, and some raise a toast while they answer, like the install question saying an install is
/// already going. Sending those would show the friend the same toast over and over without them doing anything.
/// </summary>
public sealed class Answering
{
    private int _depth;

    /// <summary>True while a question is being answered.</summary>
    public bool IsOn => _depth > 0;

    public void Start() => _depth++;

    public void End()
    {
        if (_depth > 0) _depth--;
    }

    /// <summary>True when an event going <paramref name="route"/> goes to friends at all.</summary>
    public bool Sends(RouteKind route) => route != RouteKind.Host && !IsOn;
}

namespace Multiplayer.Core;

/// <summary>
/// The weather a friend's copy should show. The game only changes the weather when its clock runs, and a friend's
/// clock is set instead, so this says when the host's weather is a new one.
/// </summary>
public sealed class HostWeather
{
    private int? _showing;

    /// <summary>
    /// The weather to switch to, or null when it is the one already showing. A 0 from the host means its game has no
    /// weather yet, and changes nothing.
    /// </summary>
    public int? Change(int weather)
    {
        if (weather <= 0 || weather == _showing) return null;

        _showing = weather;

        return weather;
    }
}

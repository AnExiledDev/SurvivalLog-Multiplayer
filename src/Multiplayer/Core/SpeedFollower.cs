using System;

namespace Multiplayer.Core;

/// <summary>
/// What a friend's copy changes this frame to match the host's speed: a speed button to press, a time scale to hold
/// and whether the world should be held still. Null means leave it as it is.
/// </summary>
public readonly record struct SpeedSteps(int? Press, float? Scale, bool? IsWorldPaused)
{
    public bool IsNothing => Press is null && Scale is null && IsWorldPaused is null;
}

/// <summary>
/// Matches a friend's copy to the host's speed. A button is pressed only when the host picks a new one, so the speed
/// buttons light up the way the host's do. Mods on the host can hold a speed between the buttons, which this copy
/// can read as a different button, so the button is never pressed again for that; the scale is held instead.
/// </summary>
public sealed class SpeedFollower
{
    /// <summary>Closer than this, two time scales are the same: the game's pause check uses the same margin.</summary>
    public const float ScaleSlack = 0.0001f;

    private int? _pressed;

    /// <param name="host">The host's speed, from its newest message.</param>
    /// <param name="here">This copy's speed, read now.</param>
    public SpeedSteps Next(GameSpeed host, GameSpeed here)
    {
        int? press = null;

        if (host.Level != _pressed)
        {
            _pressed = host.Level;

            if (GameSpeed.IsLevel(host.Level) && host.Level != here.Level) press = host.Level;
        }

        // Pressing a button sets the button's scale, so the host's scale goes on after it.
        var isScaleOff = press is not null || Math.Abs(here.Scale - host.Scale) > ScaleSlack;
        bool? isWorldPaused = here.IsWorldPaused == host.IsWorldPaused ? null : host.IsWorldPaused;

        return new SpeedSteps(press, isScaleOff ? host.Scale : null, isWorldPaused);
    }
}

using System;

namespace Multiplayer.Core;

/// <summary>
/// Stamps for pings. Each side stamps a ping with its own clock and reads only the stamps it made, so the two clocks
/// never need to agree.
/// </summary>
public static class Pings
{
    /// <summary>The time in milliseconds, wrapping around: only the difference between two stamps matters.</summary>
    public static uint Stamp(double now) => unchecked((uint)(long)Math.Round(now * 1000));

    /// <summary>How long ago a ping stamped <paramref name="sent"/> went out, in seconds.</summary>
    public static double Since(uint sent, double now) => unchecked(Stamp(now) - sent) / 1000.0;
}

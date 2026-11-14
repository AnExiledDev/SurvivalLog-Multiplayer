using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The daylight a friend's copy should show as the host's clock moves. The game's table gives the hour each light
/// starts at, and a light lasts until the next one starts, past midnight too. The game only changes the light when its
/// clock runs, and a friend's clock is set instead, so this says when to change it.
/// </summary>
public sealed class Daylight
{
    private const int SecondsPerHour = 3600;

    private readonly IReadOnlyDictionary<int, int> _lightByStartHour;
    private int? _showing;

    public Daylight(IReadOnlyDictionary<int, int> lightByStartHour) => _lightByStartHour = lightByStartHour;

    /// <summary>The light to switch to at this second of the day, or null when it is the one already showing.</summary>
    public int? Change(int secondOfDay)
    {
        var light = At(secondOfDay / SecondsPerHour);

        if (light == _showing) return null;

        _showing = light;

        return light;
    }

    /// <summary>The light that started last at or before this hour, or the day's last one before the first starts.</summary>
    private int? At(int hour)
    {
        int? today = null;
        int? lastOfDay = null;
        var todayStart = -1;
        var lastStart = -1;

        foreach (var (start, light) in _lightByStartHour)
        {
            if (start > lastStart)
            {
                lastStart = start;
                lastOfDay = light;
            }

            if (start <= hour && start > todayStart)
            {
                todayStart = start;
                today = light;
            }
        }

        return today ?? lastOfDay;
    }
}

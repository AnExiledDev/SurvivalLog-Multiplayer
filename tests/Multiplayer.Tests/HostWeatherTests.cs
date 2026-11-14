using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostWeatherTests
{
    private const int Sunny = 1;
    private const int Rain = 3;

    [Fact]
    public void The_first_weather_heard_is_shown()
    {
        Assert.Equal(Sunny, new HostWeather().Change(Sunny));
    }

    [Fact]
    public void The_same_weather_again_changes_nothing()
    {
        var weather = new HostWeather();

        weather.Change(Rain);

        Assert.Null(weather.Change(Rain));
    }

    [Fact]
    public void A_new_weather_is_shown_each_time_it_changes()
    {
        var weather = new HostWeather();

        Assert.Equal(Sunny, weather.Change(Sunny));
        Assert.Equal(Rain, weather.Change(Rain));
        Assert.Equal(Sunny, weather.Change(Sunny));
    }

    [Fact]
    public void A_host_with_no_weather_leaves_the_weather_alone()
    {
        var weather = new HostWeather();

        Assert.Null(weather.Change(0));
        Assert.Equal(Rain, weather.Change(Rain));
        Assert.Null(weather.Change(0));
        Assert.Null(weather.Change(Rain));
    }
}

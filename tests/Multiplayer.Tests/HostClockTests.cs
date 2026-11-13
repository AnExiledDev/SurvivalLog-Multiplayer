using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostClockTests
{
    [Fact]
    public void Before_hearing_the_host_there_is_no_host_time()
    {
        var clock = new HostClock();

        Assert.Null(clock.HostNow(10));
        Assert.Null(clock.ShowTime(10));
    }

    [Fact]
    public void The_host_time_runs_on_from_the_first_message()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 1000, localSeconds: 5.0);

        AssertNear(1.5, clock.HostNow(5.5));
    }

    [Fact]
    public void The_world_is_shown_a_little_behind_the_host()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 1000, localSeconds: 5.0);

        AssertNear(1.5 - HostClock.ShowBehindSeconds, clock.ShowTime(5.5));
    }

    [Fact]
    public void A_message_that_arrives_sooner_than_expected_moves_the_clock_ahead_at_once()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 1000, localSeconds: 5.2);
        clock.Heard(hostMs: 2000, localSeconds: 6.0);

        AssertNear(2.0, clock.HostNow(6.0));
    }

    [Fact]
    public void One_slow_message_moves_the_clock_back_only_a_little()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 1000, localSeconds: 5.0);
        clock.Heard(hostMs: 2000, localSeconds: 6.5);

        AssertNear(2.5 - 0.5 * HostClock.FollowLater, clock.HostNow(6.5));
    }

    [Fact]
    public void Steady_slow_messages_pull_the_clock_back_in_the_end()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 0, localSeconds: 0);

        for (var i = 1; i <= 1000; i++) clock.Heard(hostMs: i * 100, localSeconds: i * 0.1 + 0.3);

        AssertNear(100.0, clock.HostNow(100.3), within: 0.001);
    }

    private static void AssertNear(double expected, double? actual, double within = 1e-9) =>
        Assert.InRange(actual ?? double.NaN, expected - within, expected + within);
}

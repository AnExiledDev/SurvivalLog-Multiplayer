using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostClockTests
{
    private const double Frame = 1 / 60.0;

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
    public void Messages_on_time_show_the_world_as_close_behind_the_host_as_it_gets()
    {
        var clock = new HostClock();

        clock.Heard(hostMs: 1000, localSeconds: 5.0);

        AssertNear(HostClock.LeastBehindSeconds, clock.BehindSeconds);
        AssertNear(1.5 - HostClock.LeastBehindSeconds, clock.ShowTime(5.5));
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

    [Fact]
    public void A_late_message_puts_the_world_further_behind_at_once()
    {
        var clock = OnTimeUntil(seconds: 1);

        clock.Heard(hostMs: 1100, localSeconds: 1.4);

        var late = 0.3 * (1 - HostClock.FollowLater);

        AssertNear(PoseFilter.SendEverySeconds + late + HostClock.SpareSeconds, clock.BehindSeconds);
    }

    [Fact]
    public void After_a_late_spell_the_world_comes_back_closer_slowly()
    {
        var clock = OnTimeUntil(seconds: 1);

        clock.Heard(hostMs: 1100, localSeconds: 1.4);
        OnTime(clock, from: 1.5, to: 1.4 + HostClock.LateHalfLifeSeconds);

        var halfOfLate = 0.3 * (1 - HostClock.FollowLater) / 2;

        AssertNear(PoseFilter.SendEverySeconds + halfOfLate + HostClock.SpareSeconds, clock.BehindSeconds, within: 1e-6);

        OnTime(clock, from: 1.4 + HostClock.LateHalfLifeSeconds, to: 1.4 + 20 * HostClock.LateHalfLifeSeconds);

        AssertNear(HostClock.LeastBehindSeconds, clock.BehindSeconds, within: 1e-6);
    }

    [Fact]
    public void However_late_messages_get_the_world_is_shown_at_most_a_second_behind()
    {
        var clock = OnTimeUntil(seconds: 1);

        clock.Heard(hostMs: 1100, localSeconds: 6);

        Assert.Equal(HostClock.MostBehindSeconds, clock.BehindSeconds);
    }

    [Fact]
    public void Asking_twice_at_the_same_moment_gives_the_same_time()
    {
        var clock = OnTimeUntil(seconds: 1);

        clock.ShowTime(1.0);
        clock.Heard(hostMs: 1100, localSeconds: 1.4);

        var first = clock.ShowTime(1.5);

        Assert.Equal(first, clock.ShowTime(1.5));
    }

    [Fact]
    public void When_the_world_falls_further_behind_the_time_shown_slows_down_and_never_goes_back()
    {
        var clock = OnTimeUntil(seconds: 1);
        var before = clock.ShowTime(1.4) ?? double.NaN;

        clock.Heard(hostMs: 1100, localSeconds: 1.4);

        for (var now = 1.4 + Frame; now < 4; now += Frame)
        {
            var shown = clock.ShowTime(now) ?? double.NaN;

            Assert.InRange(shown - before, (1 - HostClock.MostSlowDown) * Frame - 1e-9, Frame + 1e-9);

            before = shown;
        }
    }

    [Fact]
    public void When_the_host_turns_out_to_be_further_ahead_the_time_shown_speeds_up_only_a_little()
    {
        var clock = OnTimeUntil(seconds: 1);
        var before = clock.ShowTime(1.0) ?? double.NaN;

        clock.Heard(hostMs: 1100, localSeconds: 1.0);

        for (var now = 1.0 + Frame; now < 3; now += Frame)
        {
            var shown = clock.ShowTime(now) ?? double.NaN;

            Assert.InRange(shown - before, Frame - 1e-9, (1 + HostClock.MostSpeedUp) * Frame + 1e-9);

            before = shown;
        }
    }

    [Fact]
    public void A_time_shown_far_off_jumps_straight_to_where_it_should_be()
    {
        var clock = OnTimeUntil(seconds: 1);

        clock.ShowTime(1.0);
        clock.Heard(hostMs: 60_000, localSeconds: 1.1);

        AssertNear(60 - clock.BehindSeconds, clock.ShowTime(1.1));
    }

    /// <summary>
    /// The host sends poses on its own frames, the network delays each by a different amount but keeps them in order,
    /// and the friend reads them on its own frames. Once the clock has seen what the network is like, every moment it
    /// shows already has the pose that comes after it, so a moving character never stops to wait for one.
    /// </summary>
    [Theory]
    [InlineData(0.002, 0.01)]
    [InlineData(0.03, 0.12)]
    [InlineData(0.08, 0.3)]
    public void On_a_jittery_network_the_next_pose_has_always_arrived_by_the_time_it_is_needed(double leastLate, double mostLate)
    {
        var random = new Random(7);
        var clock = new HostClock();
        var sent = new Queue<(double HostTime, double Arrives)>();
        var arrived = double.NegativeInfinity;
        var newest = double.NegativeInfinity;
        var nextSend = 0.0;
        var stops = 0;

        for (var frame = 0; frame * Frame < 60; frame++)
        {
            var hostNow = frame * Frame;

            if (hostNow >= nextSend)
            {
                nextSend = Math.Max(nextSend + PoseFilter.SendEverySeconds, hostNow);
                arrived = Math.Max(arrived, hostNow + leastLate + random.NextDouble() * (mostLate - leastLate));
                sent.Enqueue((hostNow, arrived));
            }

            var now = hostNow + 0.004;

            while (sent.Count > 0 && sent.Peek().Arrives <= now)
            {
                var (hostTime, _) = sent.Dequeue();

                clock.Heard((int)Math.Round(hostTime * 1000), now);
                newest = hostTime;
            }

            if (clock.ShowTime(now) is { } shown && now > 5 && shown > newest) stops++;
        }

        Assert.Equal(0, stops);
    }

    /// <summary>A clock that heard a message on time every tenth of a second up to <paramref name="seconds"/>.</summary>
    private static HostClock OnTimeUntil(double seconds)
    {
        var clock = new HostClock();

        OnTime(clock, from: 0, to: seconds);

        return clock;
    }

    private static void OnTime(HostClock clock, double from, double to)
    {
        for (var tenths = (int)Math.Round(from * 10); tenths <= (int)Math.Round(to * 10); tenths++) clock.Heard(hostMs: tenths * 100, localSeconds: tenths / 10.0);
    }

    private static void AssertNear(double expected, double? actual, double within = 1e-9) =>
        Assert.InRange(actual ?? double.NaN, expected - within, expected + within);
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>Sending only what moved keeps the host's traffic small without letting a friend's copy fall out of step.</summary>
public class PoseFilterTests
{
    private const long Ann = 1;
    private const long Zombie = 2;
    private const int Ground = 101;

    private static AgentPose At(long agent, float x, int map = Ground) => new(agent, map, new Pose(x, 0, 0, 0, 0, 0, 1));

    private static AgentPose Turned(long agent, float degrees)
    {
        var half = degrees * MathF.PI / 360;

        return new AgentPose(agent, Ground, new Pose(0, 0, 0, 0, MathF.Sin(half), 0, MathF.Cos(half)));
    }

    private static List<long> Picked(PoseFilter filter, double time, params AgentPose[] now) => filter.Pick(now, time).Select(p => p.Agent).ToList();

    [Fact]
    public void Everyone_is_sent_the_first_time()
    {
        var filter = new PoseFilter();

        Assert.Equal(new[] { Ann, Zombie }, Picked(filter, 0, At(Ann, 0), At(Zombie, 5)));
    }

    [Fact]
    public void Characters_standing_still_are_not_sent_again()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0), At(Zombie, 5) }, 0);

        Assert.Empty(Picked(filter, 0.1, At(Ann, 0), At(Zombie, 5)));
    }

    [Fact]
    public void Only_the_character_that_moved_is_sent()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0), At(Zombie, 5) }, 0);

        Assert.Equal(new[] { Ann }, Picked(filter, 0.1, At(Ann, 0.5f), At(Zombie, 5)));
    }

    [Fact]
    public void A_tiny_shuffle_is_not_sent()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0) }, 0);

        Assert.Empty(Picked(filter, 0.1, At(Ann, 0.01f)));
    }

    [Fact]
    public void Tiny_moves_that_add_up_are_sent_once_they_are_big_enough()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0) }, 0);
        filter.Pick(new[] { At(Ann, 0.015f) }, 0.1);

        Assert.Equal(new[] { Ann }, Picked(filter, 0.2, At(Ann, 0.03f)));
    }

    [Fact]
    public void Turning_on_the_spot_is_sent()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { Turned(Ann, 0) }, 0);

        Assert.Equal(new[] { Ann }, Picked(filter, 0.1, Turned(Ann, 20)));
    }

    [Fact]
    public void A_turn_of_a_fraction_of_a_degree_is_not_sent()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { Turned(Ann, 0) }, 0);

        Assert.Empty(Picked(filter, 0.1, Turned(Ann, 0.5f)));
    }

    [Fact]
    public void Changing_map_is_sent_even_without_moving()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0) }, 0);

        Assert.Equal(new[] { Ann }, Picked(filter, 0.1, At(Ann, 0, map: Ground + 1)));
    }

    [Fact]
    public void A_character_seen_for_the_first_time_is_sent()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0) }, 0);

        Assert.Equal(new[] { Zombie }, Picked(filter, 0.1, At(Ann, 0), At(Zombie, 5)));
    }

    [Fact]
    public void Every_two_seconds_everyone_is_sent_again_so_a_lost_pose_is_put_right()
    {
        var filter = new PoseFilter();

        filter.Pick(new[] { At(Ann, 0), At(Zombie, 5) }, 0);
        filter.Pick(new[] { At(Ann, 0), At(Zombie, 5) }, 1.9);

        Assert.Equal(new[] { Ann, Zombie }, Picked(filter, PoseFilter.EveryoneSeconds, At(Ann, 0), At(Zombie, 5)));
        Assert.Empty(Picked(filter, PoseFilter.EveryoneSeconds + 0.1, At(Ann, 0), At(Zombie, 5)));
    }
}

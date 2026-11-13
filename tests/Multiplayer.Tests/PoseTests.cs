using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class PoseTests
{
    /// <summary>A quarter turn round the up axis, written with every number negated. It is the same turn.</summary>
    private static readonly Pose QuarterTurnNegated = new(0, 0, 0, 0, -0.70710677f, 0, -0.70710677f);

    [Fact]
    public void Halfway_through_a_turn_takes_the_short_way_round()
    {
        var halfway = Pose.Between(Pose.Origin, QuarterTurnNegated, 0.5f);
        var eighthTurn = new Pose(0, 0, 0, 0, 0.38268343f, 0, 0.9238795f);

        Assert.InRange(MathF.Abs(Dot(halfway, eighthTurn)), 0.9999f, 1.0001f);
    }

    [Fact]
    public void The_turn_between_two_poses_is_a_proper_rotation()
    {
        var halfway = Pose.Between(Pose.Origin, QuarterTurnNegated, 0.3f);

        Assert.InRange(Dot(halfway, halfway), 0.9999f, 1.0001f);
    }

    [Fact]
    public void Position_moves_in_a_straight_line()
    {
        var from = Pose.Origin with { X = 1, Y = 2, Z = 3 };
        var to = Pose.Origin with { X = 5, Y = 2, Z = -1 };
        var part = Pose.Between(from, to, 0.25f);

        Assert.Equal((2f, 2f, 2f), (part.X, part.Y, part.Z));
    }

    [Fact]
    public void Distance_is_in_meters_and_ignores_the_turn()
    {
        var from = Pose.Origin;
        var to = QuarterTurnNegated with { X = 3, Z = 4 };

        Assert.Equal(5f, from.MetersTo(to));
    }

    private static float Dot(Pose a, Pose b) => a.Qx * b.Qx + a.Qy * b.Qy + a.Qz * b.Qz + a.Qw * b.Qw;
}

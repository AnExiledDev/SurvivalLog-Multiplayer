using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class PoseTrackTests
{
    private const int House = 1;
    private const int Forest = 2;

    [Fact]
    public void A_character_with_no_poses_yet_is_nowhere()
    {
        Assert.Null(new PoseTrack().At(5));
    }

    [Fact]
    public void Before_the_first_pose_it_stands_at_the_first()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(2));
        track.Add(1.1, House, At(3));

        Assert.Equal(2f, track.At(0.5)?.Pose.X);
    }

    [Fact]
    public void After_the_last_pose_it_stays_there_instead_of_guessing_ahead()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(2));
        track.Add(1.1, House, At(3));

        Assert.Equal(3f, track.At(5)?.Pose.X);
    }

    [Fact]
    public void Between_two_close_poses_it_slides()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.1, House, At(1));

        AssertNear(0.5f, track.At(1.05)?.Pose.X);
        AssertNear(0.25f, track.At(1.025)?.Pose.X);
    }

    [Fact]
    public void After_standing_still_it_waits_then_slides_over_the_last_part_only()
    {
        var track = new PoseTrack();

        track.Add(0, House, At(0));
        track.Add(2, House, At(1));

        Assert.Equal(0f, track.At(1)?.Pose.X);
        AssertNear(0.5f, track.At(2 - PoseTrack.LongestSlideSeconds / 2)?.Pose.X);
    }

    [Fact]
    public void A_map_change_is_a_jump_not_a_slide()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.1, Forest, At(1));

        Assert.Equal(new Placed(House, At(0)), track.At(1.09));
        Assert.Equal(new Placed(Forest, At(1)), track.At(1.1));
    }

    [Fact]
    public void A_teleport_on_the_same_map_is_a_jump_not_a_slide()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.1, House, At(PoseTrack.JumpMeters + 1));

        Assert.Equal(0f, track.At(1.09)?.Pose.X);
    }

    [Fact]
    public void A_pose_that_arrives_late_goes_in_its_place()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.2, House, At(2));
        track.Add(1.1, House, At(0) with { Z = 1 });

        Assert.Equal(1f, track.At(1.1)?.Pose.Z);
        Assert.Equal(2f, track.At(1.2)?.Pose.X);
    }

    [Fact]
    public void A_second_pose_for_the_same_moment_replaces_the_first()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.0, House, At(1));

        Assert.Equal(1, track.Count);
        Assert.Equal(1f, track.At(1.0)?.Pose.X);
    }

    [Fact]
    public void Dropping_old_poses_keeps_what_is_needed_to_show_from_then_on()
    {
        var track = new PoseTrack();

        for (var i = 0; i < 4; i++) track.Add(i * 0.1, House, At(i * 0.5f));

        var before = track.At(0.15);

        track.DropBefore(0.15);

        Assert.Equal(3, track.Count);
        Assert.Equal(before, track.At(0.15));
    }

    [Fact]
    public void Dropping_before_the_first_pose_keeps_everything()
    {
        var track = new PoseTrack();

        track.Add(1.0, House, At(0));
        track.Add(1.1, House, At(1));
        track.DropBefore(0.5);

        Assert.Equal(2, track.Count);
    }

    private static Pose At(float x) => Pose.Origin with { X = x };

    private static void AssertNear(float expected, float? actual) => Assert.InRange(actual ?? float.NaN, expected - 1e-4f, expected + 1e-4f);
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FriendWorldTests
{
    private static Pose At(float x) => new(x, 0, 0, 0, 0, 0, 1);

    [Fact]
    public void Each_character_keeps_its_own_positions()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(1)), new AgentPose(2, 3, At(2)) }), now: 50);

        Assert.Equal(new[] { 1L, 2L }, world.Agents.Order());
        Assert.Equal(new Placed(0, At(1)), world.Track(1)?.At(1.0));
        Assert.Equal(new Placed(3, At(2)), world.Track(2)?.At(1.0));
        Assert.Null(world.Track(3));
    }

    [Fact]
    public void Animations_wait_in_the_queue_and_set_the_hosts_clock()
    {
        var world = new FriendWorld();

        world.Heard(new Shows(4000, new ShowEvent[] { new RestoreIdle(1) }), now: 10);

        Assert.Equal(1, world.Shows.Count);
        Assert.Equal(4.0, world.Clock.HostNow(10));
    }

    [Fact]
    public void Dropping_old_positions_keeps_what_is_needed_to_show_the_time_asked_for()
    {
        var world = new FriendWorld();
        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(new Poses(2000, new[] { new AgentPose(1, 0, At(1)) }), now: 51);
        world.Heard(new Poses(3000, new[] { new AgentPose(1, 0, At(2)) }), now: 52);

        world.DropBefore(2.5);

        Assert.Equal(2, world.Track(1)?.Count);
        Assert.Equal(new Placed(0, At(1)), world.Track(1)?.At(2.0));
    }

    [Fact]
    public void A_pose_for_a_moment_already_shown_counts_as_late()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.ShowTime(50.5);
        world.Heard(new Poses(1300, new[] { new AgentPose(1, 0, At(1)) }), now: 50.6);
        world.Heard(new Poses(1500, new[] { new AgentPose(1, 0, At(2)) }), now: 50.6);

        Assert.Equal(3, world.Timing.Heard);
        Assert.Equal(1, world.Timing.Late);
    }

    [Fact]
    public void Before_anything_is_shown_no_pose_is_late()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(new Poses(500, new[] { new AgentPose(1, 0, At(1)) }), now: 51);

        Assert.Equal(0, world.Timing.Late);
    }

    [Fact]
    public void The_world_is_shown_as_far_behind_the_host_as_its_clock_says()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);

        Assert.Equal(1.5 - world.Timing.BehindSeconds, world.ShowTime(50.5));
    }

    [Fact]
    public void Only_the_newest_time_and_needs_are_kept_and_each_is_taken_once()
    {
        var world = new FriendWorld();
        var newer = new Needs(1, new[] { new Need(1, 2, 0) });

        world.Heard(new TimeOfDay(1, 100, 1));
        world.Heard(new TimeOfDay(1, 101, 3));
        world.Heard(new Needs(1, new[] { new Need(1, 1, 0) }));
        world.Heard(newer);

        Assert.Equal(new TimeOfDay(1, 101, 3), world.TakeTime());
        Assert.Same(newer, world.TakeNeeds());
        Assert.Null(world.TakeTime());
        Assert.Null(world.TakeNeeds());
    }

    [Fact]
    public void Only_the_newest_zombie_list_is_kept_and_it_is_taken_once()
    {
        var world = new FriendWorld();
        var newer = new Zombies(new[] { new ZombieSeen(9, 9001, 1, Pose.Origin, 50, 100) });

        world.Heard(new Zombies(new[] { new ZombieSeen(8, 9001, 1, Pose.Origin, 50, 100) }));
        world.Heard(newer);

        Assert.Same(newer, world.TakeZombies());
        Assert.Null(world.TakeZombies());
    }

    [Fact]
    public void A_forgotten_character_is_no_longer_one_the_host_sends()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, Pose.Origin), new AgentPose(2, 0, Pose.Origin) }), now: 50);
        world.Forget(1);

        Assert.Equal(new long[] { 2 }, world.Agents);
        Assert.Null(world.Track(1));
    }

    [Fact]
    public void A_pose_sent_before_a_character_went_doesnt_bring_it_back()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Forget(1);
        world.Heard(new Poses(1200, new[] { new AgentPose(1, 0, At(1)), new AgentPose(2, 0, At(2)) }), now: 50.3);

        Assert.Equal(new long[] { 2 }, world.Agents);
        Assert.Null(world.Track(1));
    }

    [Fact]
    public void A_character_the_host_still_sends_long_after_it_went_is_followed_again()
    {
        var world = new FriendWorld();
        var later = 1000 + (int)(FriendWorld.ForgetSeconds * 1000);

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Forget(1);
        world.Heard(new Poses(later, new[] { new AgentPose(1, 0, At(3)) }), now: 50 + FriendWorld.ForgetSeconds);

        Assert.Equal(new Placed(0, At(3)), world.Track(1)?.At(later / 1000.0));
    }

    [Theory]
    [InlineData("made")]
    [InlineData("friend")]
    [InlineData("zombie")]
    public void A_character_the_host_has_again_is_followed_at_once(string how)
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Forget(1);

        switch (how)
        {
            case "made":
                world.Heard(new AgentMade(1, MadeKind.Robot, Array.Empty<byte>()));
                break;
            case "friend":
                world.Heard(new AgentBytes(1, Array.Empty<byte>()));
                break;
            default:
                world.Heard(new Zombies(new[] { new ZombieSeen(1, 9001, 0, Pose.Origin, 50, 100) }));
                break;
        }

        world.Heard(new Poses(1100, new[] { new AgentPose(1, 0, At(1)) }), now: 50.1);

        Assert.Equal(new Placed(0, At(1)), world.Track(1)?.At(1.1));
    }

    [Fact]
    public void Only_the_character_taken_away_is_ignored()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(1000, new[] { new AgentPose(1, 0, At(0)), new AgentPose(2, 0, At(0)) }), now: 50);
        world.Forget(1);
        world.Heard(new Poses(1100, new[] { new AgentPose(2, 0, At(2)) }), now: 50.1);

        Assert.Equal(new Placed(0, At(2)), world.Track(2)?.At(1.1));
    }

    [Fact]
    public void A_character_forgotten_before_any_pose_came_is_still_ignored_when_the_first_poses_come()
    {
        var world = new FriendWorld();
        var later = 10_000 + (int)(FriendWorld.ForgetSeconds * 1000);

        // The host took it away while the save loaded, and the first poses still carry it.
        world.Forget(1);
        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)), new AgentPose(2, 0, At(0)) }), now: 50);

        Assert.Equal(new long[] { 2 }, world.Agents);

        world.Heard(new Poses(later, new[] { new AgentPose(1, 0, At(3)) }), now: 50 + FriendWorld.ForgetSeconds);

        Assert.Equal(new Placed(0, At(3)), world.Track(1)?.At(later / 1000.0));
    }

    [Fact]
    public void A_change_waits_until_the_world_is_shown_at_the_moment_it_came()
    {
        var world = new FriendWorld();

        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(new AgentGone(5));

        // The wall's demolish animation plays at 10 s, so the wall stays until then.
        Assert.Null(world.TakeChange(showTime: 9.5));
        Assert.Equal(new AgentGone(5), world.TakeChange(showTime: 10.0));
    }

    [Fact]
    public void A_change_that_came_before_the_hosts_clock_did_is_made_at_once()
    {
        var world = new FriendWorld();

        world.Heard(new AgentMade(5, MadeKind.Furniture, new byte[] { 1 }));
        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);

        Assert.Equal(5, Assert.IsType<AgentMade>(world.TakeChange(showTime: 9.0)).Agent);
    }

    [Fact]
    public void Changes_come_out_in_the_order_they_came_each_when_it_is_due()
    {
        var world = new FriendWorld();
        var moved = new FurnitureMoved(5, "Building_2", At(4));

        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(moved);
        world.Heard(new Poses(12_000, new[] { new AgentPose(1, 0, At(0)) }), now: 52);
        world.Heard(new AgentGone(5));

        Assert.Equal(moved, world.TakeChange(showTime: 11.0));
        Assert.Null(world.TakeChange(showTime: 11.0));
        Assert.Equal(new AgentGone(5), world.TakeChange(showTime: 12.0));
    }

    [Fact]
    public void A_zombie_list_waits_until_the_world_is_shown_at_the_moment_it_came()
    {
        var world = new FriendWorld();
        var zombies = new Zombies(new[] { new ZombieSeen(8, 9001, 1, Pose.Origin, 50, 100) });

        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(zombies);

        Assert.Null(world.TakeZombies(showTime: 9.5));
        Assert.Same(zombies, world.TakeZombies(showTime: 10.0));
    }

    [Fact]
    public void A_newer_zombie_list_doesnt_push_back_the_one_it_replaces()
    {
        var world = new FriendWorld();
        var newer = new Zombies(new[] { new ZombieSeen(9, 9001, 1, Pose.Origin, 50, 100) });

        world.Heard(new Poses(10_000, new[] { new AgentPose(1, 0, At(0)) }), now: 50);
        world.Heard(new Zombies(new[] { new ZombieSeen(8, 9001, 1, Pose.Origin, 50, 100) }));
        world.Heard(new Poses(11_000, new[] { new AgentPose(1, 0, At(0)) }), now: 51);
        world.Heard(newer);

        Assert.Same(newer, world.TakeZombies(showTime: 10.0));
    }

    [Fact]
    public void The_newest_speed_wins_and_stays_until_another_comes()
    {
        var world = new FriendWorld();
        var slow = new Speed(new GameSpeed(4, 0.5f, false), true);
        var paused = new Speed(new GameSpeed(0, 0.0001f, false), false);

        Assert.Null(world.LastSpeed);

        world.Heard(slow);
        world.Heard(paused);

        Assert.Equal(paused, world.LastSpeed);
        Assert.Equal(paused, world.LastSpeed);
    }

    [Fact]
    public void The_end_of_day_log_stays_open_until_the_host_closes_it()
    {
        var world = new FriendWorld();
        var log = new DailyLog(4, 4, 10, 100, 300, "", new[] { 1 }, 0, Array.Empty<int>(), "", "");

        world.Heard(log);

        Assert.Same(log, world.DailyLog);
        Assert.Same(log, world.DailyLog);

        world.DailyLogClosed();

        Assert.Null(world.DailyLog);
    }

    [Fact]
    public void Every_notice_is_shown_in_the_order_it_came()
    {
        var world = new FriendWorld();

        world.Heard(new Notice(NoticeKind.ScreenNotShared));
        world.Heard(new Notice(NoticeKind.PopupNotShared));

        Assert.Equal(NoticeKind.ScreenNotShared, world.TakeNotice());
        Assert.Equal(NoticeKind.PopupNotShared, world.TakeNotice());
        Assert.Null(world.TakeNotice());
    }
}

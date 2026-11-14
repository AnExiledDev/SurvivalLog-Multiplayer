using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class SpeedFollowerTests
{
    private static readonly GameSpeed Normal = new(1, 1f, false);
    private static readonly GameSpeed Paused = new(0, 0f, false);
    private static readonly GameSpeed Fast = new(3, 2.5f, false);

    [Fact]
    public void A_friend_paused_while_the_host_plays_presses_the_host_s_button()
    {
        var steps = new SpeedFollower().Next(Normal, Paused);

        Assert.Equal(1, steps.Press);
        Assert.Equal(1f, steps.Scale);
        Assert.Null(steps.IsWorldPaused);
    }

    [Fact]
    public void The_host_pausing_pauses_the_friend()
    {
        var follower = new SpeedFollower();

        follower.Next(Normal, Normal);

        var steps = follower.Next(Paused, Normal);

        Assert.Equal(GameSpeed.Paused, steps.Press);
    }

    [Fact]
    public void Matching_speeds_change_nothing()
    {
        var follower = new SpeedFollower();

        Assert.True(follower.Next(Fast, Fast).IsNothing);
        Assert.True(follower.Next(Fast, Fast).IsNothing);
    }

    [Fact]
    public void A_button_is_pressed_once_even_when_the_friend_reads_it_as_another()
    {
        // A mod on the host holds 1.5x and calls it the fast button; the friend's copy reads 1.5x as normal.
        var host = new GameSpeed(2, 1.5f, false);
        var follower = new SpeedFollower();

        Assert.Equal(2, follower.Next(host, Normal).Press);

        var later = follower.Next(host, new GameSpeed(1, 1.5f, false));

        Assert.Null(later.Press);
        Assert.Null(later.Scale);
    }

    [Fact]
    public void A_scale_that_drifted_is_held_without_pressing_a_button()
    {
        var follower = new SpeedFollower();

        follower.Next(Fast, Fast);

        var steps = follower.Next(Fast, new GameSpeed(3, 2f, false));

        Assert.Null(steps.Press);
        Assert.Equal(2.5f, steps.Scale);
    }

    [Fact]
    public void A_scale_within_the_slack_is_left_alone()
    {
        var follower = new SpeedFollower();

        follower.Next(Fast, Fast);

        Assert.Null(follower.Next(Fast, new GameSpeed(3, 2.5f + SpeedFollower.ScaleSlack / 2, false)).Scale);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-1)]
    public void A_speed_with_no_button_is_held_as_a_scale(int level)
    {
        var steps = new SpeedFollower().Next(new GameSpeed(level, 4f, false), Normal);

        Assert.Null(steps.Press);
        Assert.Equal(4f, steps.Scale);
    }

    [Fact]
    public void A_screen_holding_the_host_s_world_still_holds_the_friend_s_too()
    {
        var follower = new SpeedFollower();

        Assert.True(follower.Next(Normal with { IsWorldPaused = true }, Normal).IsWorldPaused);
        Assert.False(follower.Next(Normal, Normal with { IsWorldPaused = true }).IsWorldPaused);
        Assert.Null(follower.Next(Normal, Normal).IsWorldPaused);
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WorldPauseTests
{
    [Fact]
    public void A_host_playing_alone_pauses_for_screens_as_always()
    {
        Assert.True(WorldPause.Allows(hasFriends: false, isDayEnding: false, isRunOver: false));
    }

    [Fact]
    public void A_screen_only_one_player_sees_leaves_the_world_running_for_friends()
    {
        Assert.False(WorldPause.Allows(hasFriends: true, isDayEnding: false, isRunOver: false));
    }

    [Fact]
    public void The_end_of_day_log_stops_the_world_for_everyone()
    {
        Assert.True(WorldPause.Allows(hasFriends: true, isDayEnding: true, isRunOver: false));
    }

    [Fact]
    public void The_end_of_the_run_stops_the_world_for_everyone()
    {
        Assert.True(WorldPause.Allows(hasFriends: true, isDayEnding: false, isRunOver: true));
    }
}

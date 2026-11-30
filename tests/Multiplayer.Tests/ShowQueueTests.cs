using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ShowQueueTests
{
    [Fact]
    public void Events_wait_for_their_moment_then_come_out_in_the_order_the_host_made_them()
    {
        var queue = new ShowQueue();
        var first = new MoveGear(7, 1);
        var second = new PlayState(7, "Wave");
        var later = new RestoreIdle(7);

        queue.Add(new Shows(1000, new ShowEvent[] { first, second }));
        queue.Add(new Shows(1500, new ShowEvent[] { later }));

        Assert.Empty(queue.TakeDue(0.999));
        Assert.Equal(new ShowEvent[] { first, second }, queue.TakeDue(1.0));
        Assert.Empty(queue.TakeDue(1.4));
        Assert.Equal(new ShowEvent[] { later }, queue.TakeDue(2.0));
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Events_already_due_when_they_arrive_come_out_at_the_next_look()
    {
        var queue = new ShowQueue();
        var late = new EndAction(88);

        queue.Add(new Shows(1000, new ShowEvent[] { late }));

        Assert.Equal(new ShowEvent[] { late }, queue.TakeDue(9.0));
    }

    [Fact]
    public void After_a_long_hitch_old_one_off_animations_are_dropped()
    {
        // Ten seconds of a hitch would otherwise play every wave, swing and action from it in one frame.
        var queue = new ShowQueue();
        var oldWave = new PlayState(7, "Wave");
        var oldSwing = new TriggerState(7, 3);
        var oldAction = new StartAction(7, null, 12, 501, default);
        var oldBreak = new BreakAction(7, "Chop");
        var recentWave = new PlayState(7, "Nod");

        queue.Add(new Shows(1000, new ShowEvent[] { oldWave, oldSwing, oldAction, oldBreak }));
        queue.Add(new Shows(10_500, new ShowEvent[] { recentWave }));

        Assert.Equal(new ShowEvent[] { recentWave }, queue.TakeDue(11.0));
    }

    [Fact]
    public void After_a_long_hitch_events_that_set_a_lasting_state_still_play_in_order()
    {
        // Dropping these would leave the friend's copy walking at the wrong speed or stuck in a pose until the next change.
        var queue = new ShowQueue();
        var walk = new MoveGear(7, 2);
        var sit = new SetState(7, 4, true);
        var idle = new RestoreIdle(7);
        var end = new EndAction(501);

        queue.Add(new Shows(1000, new ShowEvent[] { walk, new PlayState(7, "Wave"), sit, idle, end }));

        Assert.Equal(new ShowEvent[] { walk, sit, idle, end }, queue.TakeDue(11.0));
    }

    [Fact]
    public void An_animation_just_inside_the_limit_still_plays()
    {
        var queue = new ShowQueue();
        var wave = new PlayState(7, "Wave");

        queue.Add(new Shows(1000, new ShowEvent[] { wave }));

        Assert.Equal(new ShowEvent[] { wave }, queue.TakeDue(1.0 + ShowQueue.MostLateSeconds));
    }

    [Fact]
    public void A_friend_that_stops_taking_shows_keeps_only_the_newest()
    {
        var queue = new ShowQueue();
        var newest = new MoveGear(7, 9);

        for (var i = 0; i < ShowQueue.MostWaiting; i++) queue.Add(new Shows(1000, new ShowEvent[] { new MoveGear(7, 1) }));

        queue.Add(new Shows(2000, new ShowEvent[] { newest }));

        Assert.Equal(ShowQueue.MostWaiting, queue.Count);
        Assert.Equal(newest, queue.TakeDue(2.0)[^1]);
    }
}

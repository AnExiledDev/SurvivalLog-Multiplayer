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
}

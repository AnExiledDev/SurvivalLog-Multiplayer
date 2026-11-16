using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class GroundPlanTests
{
    private readonly IdTable _ids = new();
    private readonly Dictionary<long, GroundItem> _here = new();

    private static GroundItem Apple(long drop, int count = 2, float x = 1f, int config = 1001) =>
        new(drop, 102, x, 0f, 5f, 90f, IsWaveLoot: false, IsNewLoot: true, config, count, new byte[] { 7 });

    private static GroundItems Changes(params GroundItem[] lying) => new(IsAll: false, lying, Array.Empty<long>());

    private static GroundItems Gone(params long[] drops) => new(IsAll: false, Array.Empty<GroundItem>(), drops);

    private static GroundItems All(params GroundItem[] lying) => new(IsAll: true, lying, Array.Empty<long>());

    private void Lying(long host, long local, GroundItem item)
    {
        _ids.Add(host, local);
        _here[local] = item with { Drop = local };
    }

    [Fact]
    public void An_item_the_host_put_down_is_made_here()
    {
        var steps = GroundPlan.For(Changes(Apple(40)), _here, _ids);

        var step = Assert.Single(steps);
        Assert.Equal(GroundStepKind.Make, step.Kind);
        Assert.Equal(40, step.Item.Drop);
    }

    [Fact]
    public void An_item_already_here_in_the_same_spot_is_updated_with_the_hosts_count()
    {
        Lying(40, 900, Apple(40, count: 3));

        var step = Assert.Single(GroundPlan.For(Changes(Apple(40, count: 1)), _here, _ids));

        Assert.Equal(GroundStepKind.Update, step.Kind);
        Assert.Equal(900, step.Local);
        Assert.Equal(1, step.Item.Count);
    }

    [Fact]
    public void An_item_that_rotted_into_something_else_is_taken_away_and_made_again()
    {
        Lying(40, 900, Apple(40));

        var steps = GroundPlan.For(Changes(Apple(40, config: 1002)), _here, _ids);

        Assert.Equal(new[] { GroundStepKind.TakeAway, GroundStepKind.Make }, steps.Select(s => s.Kind));
        Assert.Equal(900, steps[0].Local);
        Assert.Equal(1002, steps[1].Item.Config);
    }

    [Fact]
    public void An_item_lying_somewhere_new_is_taken_away_and_made_again()
    {
        Lying(40, 900, Apple(40, x: 1f));

        var steps = GroundPlan.For(Changes(Apple(40, x: 3f)), _here, _ids);

        Assert.Equal(new[] { GroundStepKind.TakeAway, GroundStepKind.Make }, steps.Select(s => s.Kind));
    }

    [Fact]
    public void An_item_picked_up_on_the_host_is_taken_away_here()
    {
        Lying(40, 900, Apple(40));

        var step = Assert.Single(GroundPlan.For(Gone(40), _here, _ids));

        Assert.Equal(GroundStepKind.TakeAway, step.Kind);
        Assert.Equal(900, step.Local);
    }

    [Fact]
    public void An_item_gone_on_the_host_that_was_never_here_needs_nothing()
    {
        Lying(40, 900, Apple(40));
        _here.Remove(900);

        Assert.Empty(GroundPlan.For(Gone(40, 41), _here, _ids));
    }

    [Fact]
    public void Changes_leave_the_other_items_here_alone()
    {
        Lying(40, 900, Apple(40));
        _here[901] = Apple(901);

        var step = Assert.Single(GroundPlan.For(Changes(Apple(41)), _here, _ids));

        Assert.Equal(GroundStepKind.Make, step.Kind);
    }

    [Fact]
    public void Every_item_at_once_takes_away_the_items_here_the_host_does_not_have()
    {
        // The save puts items down without the ids the host's game knows them by, so none of them pair up.
        Lying(40, 900, Apple(40));
        _here[901] = Apple(901);
        _here[902] = Apple(902);

        var steps = GroundPlan.For(All(Apple(40), Apple(42)), _here, _ids);

        Assert.Equal(new long[] { 901, 902 }, steps.Where(s => s.Kind == GroundStepKind.TakeAway).Select(s => s.Local).Order());
        Assert.Equal(900, Assert.Single(steps, s => s.Kind == GroundStepKind.Update).Local);
        Assert.Equal(42, Assert.Single(steps, s => s.Kind == GroundStepKind.Make).Item.Drop);
    }

    [Fact]
    public void A_later_message_of_every_item_keeps_the_items_an_earlier_one_put_down()
    {
        Lying(40, 900, Apple(40));

        Assert.Empty(GroundPlan.For(All(), _here, _ids));
    }

    [Fact]
    public void An_item_both_gone_and_made_again_in_one_message_stays()
    {
        Lying(40, 900, Apple(40));

        var steps = GroundPlan.For(new GroundItems(IsAll: false, new[] { Apple(40, count: 5) }, new[] { 40L }), _here, _ids);

        Assert.Equal(GroundStepKind.Update, Assert.Single(steps).Kind);
    }
}

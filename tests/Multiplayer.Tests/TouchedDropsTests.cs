using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TouchedDropsTests
{
    [Fact]
    public void A_pickup_in_a_big_base_reads_only_the_item_it_named()
    {
        // Reading hundreds of items every frame someone picks one up is the cost this saves.
        var touched = new TouchedDrops();

        touched.Touched(40);
        touched.Touched(41);
        touched.Touched(40);

        Assert.True(touched.IsAny);
        Assert.False(touched.IsEverything);
        Assert.Equal(new[] { 40L, 41L }, touched.Named.OrderBy(id => id));
    }

    [Fact]
    public void A_call_that_names_no_item_reads_the_whole_ground()
    {
        var touched = new TouchedDrops();
        touched.Touched(40);

        touched.TouchedSomewhere();
        touched.Touched(41);

        Assert.True(touched.IsEverything);
        Assert.Empty(touched.Named);
    }

    [Fact]
    public void An_id_of_zero_reads_the_whole_ground()
    {
        // Zero is no item, so the call that gave it could have changed any of them.
        var touched = new TouchedDrops();

        touched.Touched(0);

        Assert.True(touched.IsEverything);
    }

    [Fact]
    public void Too_many_named_items_read_the_whole_ground_instead()
    {
        var touched = new TouchedDrops();

        for (long id = 1; id <= TouchedDrops.MostNamed; id++) touched.Touched(id);

        Assert.False(touched.IsEverything);

        touched.Touched(TouchedDrops.MostNamed + 1);

        Assert.True(touched.IsEverything);
    }

    [Fact]
    public void After_a_look_nothing_is_touched()
    {
        var touched = new TouchedDrops();
        touched.TouchedSomewhere();

        touched.Clear();

        Assert.False(touched.IsAny);
        Assert.False(touched.IsEverything);
    }
}

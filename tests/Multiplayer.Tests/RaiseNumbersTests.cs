using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class RaiseNumbersTests
{
    private const int Key = 6001;

    [Fact]
    public void Every_listener_of_one_global_event_gets_the_same_number()
    {
        var raises = new RaiseNumbers();
        raises.Raised(Key, depth: 0);

        Assert.Equal(raises.Of(Key, 0, isGlobal: true), raises.Of(Key, 0, isGlobal: true));
    }

    [Fact]
    public void Each_call_of_an_entitys_listener_is_its_own_event()
    {
        var raises = new RaiseNumbers();
        raises.Raised(Key, depth: 0);

        Assert.NotEqual(raises.Of(Key, 0, isGlobal: false), raises.Of(Key, 0, isGlobal: false));
    }

    [Fact]
    public void A_second_raise_of_the_key_is_a_new_event()
    {
        var raises = new RaiseNumbers();
        raises.Raised(Key, depth: 0);
        var first = raises.Of(Key, 0, isGlobal: true);

        raises.Raised(Key, depth: 0);

        Assert.NotEqual(first, raises.Of(Key, 0, isGlobal: true));
    }

    [Fact]
    public void A_listener_that_raises_its_own_key_leaves_the_outer_raise_its_number()
    {
        // The first listener of the outer raise runs and raises the same key. Its listeners hear that one a level deeper.
        var raises = new RaiseNumbers();
        raises.Raised(Key, depth: 0);
        var outer = raises.Of(Key, 0, isGlobal: true);

        raises.Raised(Key, depth: 1);
        var inner = raises.Of(Key, 1, isGlobal: true);

        // Back out, the outer raise's later listeners must not look like repeats of the inner raise, or they'd be dropped.
        Assert.NotEqual(outer, inner);
        Assert.Equal(outer, raises.Of(Key, 0, isGlobal: true));
    }

    [Fact]
    public void Numbers_after_a_clear_never_repeat_old_ones()
    {
        var raises = new RaiseNumbers();
        raises.Raised(Key, depth: 0);
        var before = raises.Of(Key, 0, isGlobal: true);

        raises.Clear();
        raises.Raised(Key, depth: 0);

        Assert.True(raises.Of(Key, 0, isGlobal: true) > before);
    }
}

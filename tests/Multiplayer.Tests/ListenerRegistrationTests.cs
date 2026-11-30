using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ListenerRegistrationTests
{
    [Fact]
    public void A_listener_added_again_in_the_same_place_is_not_logged()
    {
        var first = new ListenerRegistration(6001, 0, IsGlobal: true);

        Assert.Null(first.MovedTo(new ListenerRegistration(6001, 0, IsGlobal: true)));
    }

    [Theory]
    [InlineData(6002, 0L, true)]
    [InlineData(6001, 77L, false)]
    [InlineData(6001, 0L, false)]
    public void A_listener_added_again_for_another_event_is_logged_with_both(int key, long entity, bool isGlobal)
    {
        // Its calls still go out under the first key, so a friend could get the wrong event. The log is the only trace.
        var moved = new ListenerRegistration(6001, 0, IsGlobal: true).MovedTo(new ListenerRegistration(key, entity, isGlobal));

        Assert.NotNull(moved);
        Assert.Contains($"event {key} on {entity}", moved);
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class PickedSpotsTests
{
    private const long HostsBox = 101;
    private const long AnnsBox = 102;
    private const long CancelledBox = 103;

    [Fact]
    public void A_spot_another_player_still_walks_to_is_put_back_and_a_cancelled_one_is_not()
    {
        var before = new Dictionary<long, string> { [HostsBox] = "F1_Slot_1", [AnnsBox] = "F1_Slot_2", [CancelledBox] = "F1_Slot_3" };

        var lost = PickedSpots.ToPutBack(before, isKept: id => id == AnnsBox, isQueued: id => id != CancelledBox);

        Assert.Equal(new[] { (HostsBox, "F1_Slot_1") }, lost);
    }
}

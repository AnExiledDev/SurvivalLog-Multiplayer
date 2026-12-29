using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WorkbenchNewsTests
{
    [Theory]
    [InlineData(7, 7, true)]
    [InlineData(8, 7, false)]
    [InlineData(8, 0, true)]
    public void A_finished_craft_shows_only_in_the_window_of_its_own_bench(long finished, long open, bool isShown)
    {
        Assert.Equal(isShown, WorkbenchNews.IsForWindow(finished, open));
    }
}

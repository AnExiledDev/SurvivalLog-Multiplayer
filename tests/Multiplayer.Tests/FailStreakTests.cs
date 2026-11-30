using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public sealed class FailStreakTests
{
    [Fact]
    public void A_step_that_keeps_failing_is_given_up_on_the_last_try_allowed()
    {
        var streak = new FailStreak(3);

        Assert.False(streak.Failed());
        Assert.False(streak.Failed());
        Assert.True(streak.Failed());
    }

    [Fact]
    public void A_step_that_works_in_between_starts_its_count_again()
    {
        var streak = new FailStreak(3);

        streak.Failed();
        streak.Failed();
        streak.Worked();

        Assert.False(streak.Failed());
        Assert.False(streak.Failed());
        Assert.True(streak.Failed());
    }

    [Fact]
    public void After_giving_up_the_next_failure_counts_from_the_start()
    {
        var streak = new FailStreak(2);

        streak.Failed();
        streak.Failed();

        Assert.False(streak.Failed());
        Assert.True(streak.Failed());
    }
}

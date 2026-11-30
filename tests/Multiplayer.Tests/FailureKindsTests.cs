using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FailureKindsTests
{
    [Fact]
    public void A_new_kind_of_failure_is_logged_after_another_kind_failed_many_times()
    {
        // A listener that throws on every call early in a session must not hide a tapping failure later.
        var failures = new FailureKinds();

        for (var i = 0; i < 100; i++) failures.Note("Agent.OnHurt failed");

        Assert.Equal(1, failures.Note("listening in on the game's events"));
    }

    [Fact]
    public void After_the_first_a_kind_is_logged_only_every_so_often_with_its_count()
    {
        var failures = new FailureKinds();
        var logged = new List<int>();

        for (var i = 0; i < 2 * Failures.LogEvery; i++)
        {
            if (failures.Note("a callback the game kept longer") is { } count) logged.Add(count);
        }

        Assert.Equal(new[] { 1, Failures.LogEvery, 2 * Failures.LogEvery }, logged);
    }

    [Fact]
    public void A_new_session_logs_each_kind_again()
    {
        var failures = new FailureKinds();
        failures.Note("listening in on the game's events");

        failures.Reset();

        Assert.Equal(1, failures.Note("listening in on the game's events"));
    }

    [Fact]
    public void Kinds_past_the_limit_share_one_count()
    {
        var failures = new FailureKinds();

        for (var i = 0; i < FailureKinds.MostKinds; i++) failures.Note($"Listener{i}.Run failed");

        Assert.Equal(1, failures.Note("one more kind"));
        Assert.Null(failures.Note("and another"));
    }
}

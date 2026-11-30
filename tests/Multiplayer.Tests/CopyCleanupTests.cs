using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class CopyCleanupTests
{
    private readonly List<string> _log = new();

    [Fact]
    public void A_copy_a_crash_left_behind_is_deleted_at_startup()
    {
        var cleanup = new CopyCleanup(_log.Add);

        Assert.True(cleanup.IsTime(0));
    }

    // The friend goes back to the title while a virus scanner holds the copy. The delete fails, so it must be tried
    // again a few seconds later, and the log gets one line, not one a try.
    [Fact]
    public void A_delete_that_failed_is_tried_again_and_logged_once()
    {
        var cleanup = new CopyCleanup(_log.Add);

        cleanup.Failed("the file is in use", now: 10);

        Assert.False(cleanup.IsTime(10 + CopyCleanup.RetryEvery - 0.1));
        Assert.True(cleanup.IsTime(10 + CopyCleanup.RetryEvery));

        cleanup.Failed("the file is in use", now: 10 + CopyCleanup.RetryEvery);

        Assert.True(cleanup.IsTime(10 + 2 * CopyCleanup.RetryEvery));
        Assert.Single(_log);
    }

    [Fact]
    public void After_too_many_failures_it_gives_up_and_says_so()
    {
        var cleanup = new CopyCleanup(_log.Add);

        for (var i = 0; i < CopyCleanup.MostFailures; i++) cleanup.Failed("the file is in use", now: i * CopyCleanup.RetryEvery);

        Assert.False(cleanup.IsTime(1000));
        Assert.Equal(2, _log.Count);
        Assert.StartsWith("Gave up", _log[1]);
    }

    [Fact]
    public void Leaving_the_host_again_starts_the_tries_over()
    {
        var cleanup = new CopyCleanup(_log.Add);

        for (var i = 0; i < CopyCleanup.MostFailures; i++) cleanup.Failed("the file is in use", now: 0);

        cleanup.Start();
        cleanup.Failed("the file is in use", now: 0);

        Assert.True(cleanup.IsTime(CopyCleanup.RetryEvery));
    }

    // While a run is loaded the game can't delete the copy. Waiting for that must not use up the tries.
    [Fact]
    public void Waiting_for_the_game_doesnt_count_as_a_failure()
    {
        var cleanup = new CopyCleanup(_log.Add);

        for (var i = 0; i < CopyCleanup.MostFailures * 2; i++) cleanup.Wait(now: i);

        Assert.True(cleanup.IsTime(CopyCleanup.MostFailures * 2 + CopyCleanup.WaitEvery));
        Assert.Empty(_log);
    }

    [Fact]
    public void A_joined_friend_keeps_the_copy_and_a_deleted_one_is_done()
    {
        var joining = new CopyCleanup(_log.Add);
        var deleted = new CopyCleanup(_log.Add);

        joining.Stop();
        deleted.Deleted();

        Assert.False(joining.IsTime(1000));
        Assert.False(deleted.IsTime(1000));
    }
}

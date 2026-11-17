using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ClosingCopyTests
{
    private const double Ended = 100;
    private const double TitleBefore = 40;

    [Fact]
    public void Waits_while_the_save_is_still_loading()
    {
        var closing = new ClosingCopy(Ended);

        Assert.Equal(CopyStep.Wait, closing.Next(Ended + 1, isInRun: false, isLoadingFinished: false, TitleBefore));
        Assert.Equal(CopyStep.Wait, closing.Next(Ended + 2, isInRun: true, isLoadingFinished: false, TitleBefore));
    }

    [Fact]
    public void Closes_once_the_save_has_loaded()
    {
        var closing = new ClosingCopy(Ended);

        closing.Next(Ended + 1, isInRun: true, isLoadingFinished: false, TitleBefore);

        Assert.Equal(CopyStep.Close, closing.Next(Ended + 2, isInRun: true, isLoadingFinished: true, TitleBefore));
    }

    /// <summary>A world left marked as loaded from before must not close the copy in the middle of its load.</summary>
    [Fact]
    public void A_loaded_mark_from_before_the_load_does_not_count()
    {
        var closing = new ClosingCopy(Ended);

        Assert.Equal(CopyStep.Wait, closing.Next(Ended + 1, isInRun: true, isLoadingFinished: true, TitleBefore));
        Assert.Equal(CopyStep.Wait, closing.Next(Ended + 2, isInRun: true, isLoadingFinished: false, TitleBefore));
        Assert.Equal(CopyStep.Close, closing.Next(Ended + 3, isInRun: true, isLoadingFinished: true, TitleBefore));
    }

    [Fact]
    public void A_loaded_world_outside_a_run_is_not_closed()
    {
        var closing = new ClosingCopy(Ended);

        closing.Next(Ended + 1, isInRun: false, isLoadingFinished: false, TitleBefore);

        Assert.Equal(CopyStep.Wait, closing.Next(Ended + 2, isInRun: false, isLoadingFinished: true, TitleBefore));
    }

    [Fact]
    public void A_follow_that_saw_the_load_closes_as_soon_as_it_is_in()
    {
        var closing = new ClosingCopy(Ended, sawLoading: true);

        Assert.Equal(CopyStep.Close, closing.Next(Ended + 1, isInRun: true, isLoadingFinished: true, TitleBefore));
    }

    /// <summary>The game went back to the title on its own, so the save didn't open and there's nothing to close.</summary>
    [Fact]
    public void Is_done_when_the_title_opens_after_the_join_ended()
    {
        var closing = new ClosingCopy(Ended);

        Assert.Equal(CopyStep.Done, closing.Next(Ended + 5, isInRun: false, isLoadingFinished: false, titleOpenedAt: Ended + 4));
    }

    [Fact]
    public void Stops_waiting_for_a_save_that_never_opens()
    {
        var closing = new ClosingCopy(Ended);

        Assert.Equal(CopyStep.Wait, closing.Next(Ended + ClosingCopy.LongestLoad, isInRun: false, isLoadingFinished: false, TitleBefore));
        Assert.Equal(CopyStep.Done, closing.Next(Ended + ClosingCopy.LongestLoad + 1, isInRun: false, isLoadingFinished: false, TitleBefore));
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// A friend's copy stops its world once it follows the host. Multiplayer 0.10.2 followed the host 6 seconds after the
/// world appeared, even while the game was still loading, so the game never started its clock and Time Control's
/// speed keys and buttons did nothing for the friend.
/// </summary>
public class OpeningCopyTests
{
    [Fact]
    public void Waits_while_the_game_is_still_loading_however_long_it_takes()
    {
        var opening = new OpeningCopy();

        Assert.Equal(OpenStep.Wait, opening.Next(1, isLoadingFinished: false, isHostThere: true, isClockStarted: false));
        Assert.Equal(OpenStep.Wait, opening.Next(60, isLoadingFinished: false, isHostThere: true, isClockStarted: false));
    }

    /// <summary>The game's loading mark is still on from the friend's last run until the new load clears it.</summary>
    [Fact]
    public void A_loaded_mark_left_from_the_last_run_does_not_count()
    {
        var opening = new OpeningCopy();

        Assert.Equal(OpenStep.Wait, opening.Next(1, isLoadingFinished: true, isHostThere: true, isClockStarted: true));
        Assert.Equal(OpenStep.Wait, opening.Next(100, isLoadingFinished: true, isHostThere: true, isClockStarted: true));
        Assert.Null(opening.LoadedAt);
    }

    [Fact]
    public void Waits_for_the_game_to_start_its_clock_after_loading()
    {
        var opening = new OpeningCopy();

        opening.Next(1, isLoadingFinished: false, isHostThere: false, isClockStarted: false);

        Assert.Equal(OpenStep.Wait, opening.Next(2, isLoadingFinished: true, isHostThere: true, isClockStarted: false));
        Assert.Equal(OpenStep.Play, opening.Next(2.1, isLoadingFinished: true, isHostThere: true, isClockStarted: true));
        Assert.Equal(2, opening.LoadedAt);
    }

    [Fact]
    public void Starts_the_clock_itself_when_the_game_never_does()
    {
        var opening = new OpeningCopy();

        opening.Next(1, isLoadingFinished: false, isHostThere: true, isClockStarted: false);
        opening.Next(2, isLoadingFinished: true, isHostThere: true, isClockStarted: false);

        Assert.Equal(OpenStep.Wait, opening.Next(2 + OpeningCopy.LongestClockStart - 0.1, isLoadingFinished: true, isHostThere: true, isClockStarted: false));
        Assert.Equal(OpenStep.StartClock, opening.Next(2 + OpeningCopy.LongestClockStart, isLoadingFinished: true, isHostThere: true, isClockStarted: false));
    }

    [Fact]
    public void Waits_for_the_host_character_even_with_the_clock_running()
    {
        var opening = new OpeningCopy();

        opening.Next(1, isLoadingFinished: false, isHostThere: false, isClockStarted: false);

        Assert.Equal(OpenStep.Wait, opening.Next(2, isLoadingFinished: true, isHostThere: false, isClockStarted: true));
        Assert.Equal(OpenStep.Wait, opening.Next(30, isLoadingFinished: true, isHostThere: false, isClockStarted: false));
        Assert.Equal(OpenStep.Play, opening.Next(31, isLoadingFinished: true, isHostThere: true, isClockStarted: true));
    }

    /// <summary>A second load in the middle (the game reopening the world) starts the wait over.</summary>
    [Fact]
    public void A_new_load_after_loading_starts_the_clock_wait_over()
    {
        var opening = new OpeningCopy();

        opening.Next(1, isLoadingFinished: false, isHostThere: true, isClockStarted: false);
        opening.Next(2, isLoadingFinished: true, isHostThere: true, isClockStarted: false);
        opening.Next(5, isLoadingFinished: false, isHostThere: true, isClockStarted: false);
        opening.Next(9, isLoadingFinished: true, isHostThere: true, isClockStarted: false);

        Assert.Equal(OpenStep.Wait, opening.Next(2 + OpeningCopy.LongestClockStart, isLoadingFinished: true, isHostThere: true, isClockStarted: false));
        Assert.Equal(9, opening.LoadedAt);
    }
}

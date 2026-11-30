using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Closing the game while hosting or joined used to end it at once, so the goodbye never left and friends waited 30
/// seconds for "host silent". The close now waits a moment for the goodbyes, and never longer than that.
/// </summary>
public class QuitWaitTests
{
    private double _now;

    private void Sleep(int ms) => _now += ms / 1000.0;

    [Fact]
    public void The_close_waits_until_the_goodbyes_are_out()
    {
        var checks = 0;

        // Steam confirms the goodbye arrived on the fifth check.
        var isDone = QuitWait.Run(() => ++checks >= 5, () => _now, Sleep);

        Assert.True(isDone);
        Assert.Equal(5, checks);
        Assert.True(_now < QuitWait.MostSeconds);
    }

    [Fact]
    public void Nothing_to_send_means_no_wait_at_all()
    {
        var isDone = QuitWait.Run(() => true, () => _now, Sleep);

        Assert.True(isDone);
        Assert.Equal(0, _now);
    }

    [Fact]
    public void A_friend_who_never_answers_holds_the_close_only_so_long()
    {
        var isDone = QuitWait.Run(() => false, () => _now, Sleep);

        Assert.False(isDone);
        // Two steps of slack, since adding up steps on a double can land a hair under the limit.
        Assert.InRange(_now, QuitWait.MostSeconds, QuitWait.MostSeconds + 2 * QuitWait.StepMs / 1000.0);
    }
}

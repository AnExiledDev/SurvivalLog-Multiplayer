using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class AnsweringTests
{
    private readonly Answering _answering = new();

    [Fact]
    public void A_toast_the_install_question_raises_while_answered_again_goes_to_nobody()
    {
        _answering.Start();

        Assert.False(_answering.Sends(RouteKind.Friend));
        Assert.False(_answering.Sends(RouteKind.Everyone));
        Assert.False(_answering.Sends(RouteKind.Idle));
    }

    [Fact]
    public void A_toast_from_the_friends_own_order_goes_to_them_once_the_answers_are_done()
    {
        _answering.Start();
        _answering.End();

        Assert.True(_answering.Sends(RouteKind.Friend));
    }

    [Fact]
    public void What_stays_on_the_host_never_goes_to_friends()
    {
        Assert.False(_answering.Sends(RouteKind.Host));
    }

    [Fact]
    public void A_question_answered_inside_another_keeps_answering_on_until_both_are_done()
    {
        _answering.Start();
        _answering.Start();
        _answering.End();

        Assert.False(_answering.Sends(RouteKind.Friend));

        _answering.End();

        Assert.True(_answering.Sends(RouteKind.Friend));
    }

    [Fact]
    public void An_extra_end_doesnt_leave_the_next_answers_sending()
    {
        _answering.End();
        _answering.Start();

        Assert.False(_answering.Sends(RouteKind.Friend));
    }
}

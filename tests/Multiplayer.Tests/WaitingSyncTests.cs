using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WaitingSyncTests
{
    private const long Host = 1;
    private const long Anker = 2;

    private readonly WaitingSync _sync = new();

    [Fact]
    public void The_resend_right_after_a_wait_is_skipped()
    {
        _sync.Waited(Anker);

        Assert.True(_sync.IsSkipped(Anker));
    }

    [Fact]
    public void Only_the_first_resend_after_a_wait_is_skipped()
    {
        _sync.Waited(Anker);
        _sync.IsSkipped(Anker);

        Assert.False(_sync.IsSkipped(Anker));
    }

    [Fact]
    public void A_resend_for_another_character_goes_out_and_clears_the_wait()
    {
        _sync.Waited(Anker);

        Assert.False(_sync.IsSkipped(Host));
        Assert.False(_sync.IsSkipped(Anker));
    }

    [Fact]
    public void A_resend_with_no_wait_before_it_goes_out()
    {
        Assert.False(_sync.IsSkipped(Anker));
    }
}

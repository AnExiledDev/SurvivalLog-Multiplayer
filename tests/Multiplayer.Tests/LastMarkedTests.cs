using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class LastMarkedTests
{
    private readonly LastMarked _marked = new();

    [Fact]
    public void Marks_for_the_same_character_again_can_be_skipped_when_they_match()
    {
        _marked.IsOtherThan(7);

        Assert.False(_marked.IsOtherThan(7));
    }

    [Fact]
    public void Marks_for_another_player_after_the_host_always_go_out()
    {
        _marked.IsOtherThan(7);

        Assert.True(_marked.IsOtherThan(9));
    }

    [Fact]
    public void Marks_back_for_the_host_after_a_friend_always_go_out()
    {
        _marked.IsOtherThan(7);
        _marked.IsOtherThan(9);

        Assert.True(_marked.IsOtherThan(7));
    }
}

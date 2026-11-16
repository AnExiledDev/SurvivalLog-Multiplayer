using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>Other mods keep things per friend, so each leave they hear must match a join they heard, and none may be missed.</summary>
public class PlayersInTests
{
    private const long Ann = 12884947156;
    private const long Bob = 12884947300;

    [Fact]
    public void A_friend_who_joined_leaves_once()
    {
        var players = new PlayersIn();

        players.Join(Ann);

        Assert.True(players.Leave(Ann));
        Assert.False(players.Leave(Ann));
    }

    [Fact]
    public void A_friend_who_never_got_in_has_nothing_to_leave()
    {
        var players = new PlayersIn();

        players.Join(Ann);

        Assert.False(players.Leave(Bob));
        Assert.True(players.Leave(Ann));
    }

    [Fact]
    public void A_friend_who_joins_again_is_still_in_once()
    {
        var players = new PlayersIn();

        players.Join(Ann);
        players.Join(Ann);

        Assert.Equal(new[] { Ann }, players.LeaveAll());
    }

    [Fact]
    public void A_closing_game_has_everyone_leave_in_the_order_they_came_and_then_nobody_is_in()
    {
        var players = new PlayersIn();

        players.Join(Bob);
        players.Join(Ann);
        players.Leave(Bob);
        players.Join(Bob);

        Assert.Equal(new[] { Ann, Bob }, players.LeaveAll());
        Assert.Empty(players.LeaveAll());
        Assert.False(players.Leave(Ann));
    }
}

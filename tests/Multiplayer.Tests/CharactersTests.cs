using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A friend who looks just like the host can't tell which character is theirs.</summary>
public class CharactersTests
{
    [Fact]
    public void A_host_playing_the_wage_slave_gets_friends_who_play_the_student()
    {
        Assert.Equal(Characters.Student, Characters.FriendFor(Characters.WageSlave));
    }

    [Fact]
    public void A_host_playing_the_student_gets_friends_who_play_the_wage_slave()
    {
        Assert.Equal(Characters.WageSlave, Characters.FriendFor(Characters.Student));
    }

    [Fact]
    public void Any_other_character_gets_friends_who_play_the_student()
    {
        Assert.Equal(Characters.Student, Characters.FriendFor(1003));
    }
}

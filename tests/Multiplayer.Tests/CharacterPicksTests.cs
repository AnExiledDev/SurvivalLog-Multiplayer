using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class CharacterPicksTests
{
    [Fact]
    public void A_friend_who_comes_back_gets_the_character_they_left()
    {
        Assert.Equal(CharacterPick.Same, CharacterPicks.For(hasPlayed: true, isInUse: false, isAlive: true));
    }

    [Fact]
    public void A_friend_whose_character_died_gets_a_new_one_rather_than_a_body_that_cant_move()
    {
        Assert.Equal(CharacterPick.New, CharacterPicks.For(hasPlayed: true, isInUse: false, isAlive: false));
    }

    [Fact]
    public void A_friend_whose_character_someone_else_plays_gets_a_new_one()
    {
        Assert.Equal(CharacterPick.New, CharacterPicks.For(hasPlayed: true, isInUse: true, isAlive: true));
    }

    [Fact]
    public void A_friend_with_no_character_yet_this_run_gets_the_one_kept_with_the_save()
    {
        Assert.Equal(CharacterPick.FromSave, CharacterPicks.For(hasPlayed: false, isInUse: false, isAlive: false));
    }
}

using System;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FriendNamesTests
{
    [Theory]
    [InlineData("ann")]
    [InlineData("ANN")]
    [InlineData(" Ann ")]
    public void A_friend_who_types_their_name_a_little_differently_is_still_known(string typed)
    {
        Assert.Equal("Ann", FriendNames.Match(typed, new[] { "Bob", "Ann" }));
    }

    [Fact]
    public void Two_friends_kept_as_Ann_and_ann_each_get_their_own()
    {
        Assert.Equal("ann", FriendNames.Match("ann", new[] { "Ann", "ann" }));
        Assert.Equal("Ann", FriendNames.Match("Ann", new[] { "ann", "Ann" }));
    }

    [Fact]
    public void A_new_name_stays_as_typed()
    {
        Assert.Equal("Anna", FriendNames.Match("Anna", new[] { "Ann" }));
        Assert.Equal("Ann", FriendNames.Match("Ann", Array.Empty<string>()));
    }
}

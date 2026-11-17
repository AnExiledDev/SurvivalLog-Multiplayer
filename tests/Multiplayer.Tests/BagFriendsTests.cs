using System.Collections.Generic;
using System.Linq;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BagFriendsTests
{
    [Fact]
    public void Playing_friends_come_first_then_those_who_left_then_those_in_the_save()
    {
        var inWorld = new Dictionary<string, long> { ["Zed"] = 10, ["Ann"] = 11 };

        var friends = BagFriends.List(inWorld, new[] { 10L }, new[] { "Bo" });

        Assert.Equal(new[] { ("Zed", BagFriendState.Online), ("Ann", BagFriendState.Away), ("Bo", BagFriendState.Saved) }, friends.Select(f => (f.Name, f.State)));
    }

    [Fact]
    public void Friends_in_the_same_state_go_by_name()
    {
        var friends = BagFriends.List(new Dictionary<string, long>(), new long[0], new[] { "cara", "Bo", "Ann" });

        Assert.Equal(new[] { "Ann", "Bo", "cara" }, friends.Select(f => f.Name));
    }

    [Fact]
    public void A_friend_back_in_the_world_shows_once_with_their_character()
    {
        var friends = BagFriends.List(new Dictionary<string, long> { ["Ann"] = 11 }, new long[0], new[] { "Ann" });

        var ann = Assert.Single(friends);
        Assert.Equal(BagFriendState.Away, ann.State);
        Assert.Equal(11, ann.Body);
    }

    [Fact]
    public void A_friend_only_in_the_save_has_no_character()
    {
        var bo = Assert.Single(BagFriends.List(new Dictionary<string, long>(), new long[0], new[] { "Bo" }));

        Assert.Null(bo.Body);
    }
}

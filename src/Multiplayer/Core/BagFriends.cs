using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>A friend whose bag the host can open. <paramref name="Body"/> is their character in the world, null when they are only in the save.</summary>
public sealed record BagFriend(string Name, BagFriendState State, long? Body);

/// <summary>The friends whose bags the host can open: those with a character in the world, and those kept with the save.</summary>
public static class BagFriends
{
    /// <summary>
    /// Every friend with a bag: playing ones first, then those who left, then those only in the save, each group by
    /// name. <paramref name="inWorld"/> is each friend's character in the world by name, <paramref name="online"/> the
    /// characters of friends playing now, and <paramref name="kept"/> the names kept with the save. A name that is in
    /// the world counts as in the world, even when the save keeps an older copy of it.
    /// </summary>
    public static IReadOnlyList<BagFriend> List(IReadOnlyDictionary<string, long> inWorld, IReadOnlyCollection<long> online, IEnumerable<string> kept)
    {
        var friends = inWorld
            .Select(pair => new BagFriend(pair.Key, online.Contains(pair.Value) ? BagFriendState.Online : BagFriendState.Away, pair.Value))
            .Concat(kept.Where(name => !inWorld.ContainsKey(name)).Distinct(StringComparer.Ordinal).Select(name => new BagFriend(name, BagFriendState.Saved, null)));

        return friends.OrderBy(friend => friend.State).ThenBy(friend => friend.Name, StringComparer.OrdinalIgnoreCase).ThenBy(friend => friend.Name, StringComparer.Ordinal).ToList();
    }
}

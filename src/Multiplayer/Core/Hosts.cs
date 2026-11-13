using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>A Steam friend as Steam reports them right now.</summary>
/// <param name="PlayingApp">The Steam app they are playing, or 0 when none.</param>
/// <param name="Hosting">What they put in <see cref="Hosts.PresenceKey"/>: the mod version they host on, or empty when not hosting.</param>
public sealed record SteamFriend(ulong Player, string Name, uint PlayingApp, string Hosting);

/// <summary>
/// Finding each other through the Steam friends list. A host says it is hosting in its Steam rich presence, so a friend
/// can list the hosts among their friends with no lobby and no server of our own.
/// </summary>
public static class Hosts
{
    /// <summary>The rich presence key a host sets to its mod version, and clears when it stops.</summary>
    public const string PresenceKey = "multiplayer_host";

    /// <summary>The friends a player can join: in this game and hosting, by name.</summary>
    public static List<SteamFriend> Joinable(IEnumerable<SteamFriend> friends, uint app) =>
        friends.Where(f => f.PlayingApp == app && f.Hosting.Length > 0).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>
    /// The friends who might ask to join a host: everyone in this game. Steam holds back a player's messages until the
    /// host accepts their session, so the host accepts these before any of them has asked.
    /// </summary>
    public static IEnumerable<ulong> MightJoin(IEnumerable<SteamFriend> friends, uint app) =>
        friends.Where(f => f.PlayingApp == app).Select(f => f.Player);
}

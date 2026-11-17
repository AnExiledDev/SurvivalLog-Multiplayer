using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// A host this player joined before. <paramref name="Address"/> is how to reach it: "1.2.3.4:27960" over the network,
/// or "steam:" and a Steam id over Steam.
/// </summary>
public sealed record RecentHost(string Address, string Name)
{
    private const string SteamPrefix = "steam:";

    public static RecentHost Steam(ulong player, string name) => new(SteamPrefix + player.ToString(CultureInfo.InvariantCulture), name);

    /// <summary>The Steam id of a host joined over Steam, or null for one joined by address.</summary>
    public ulong? SteamPlayer =>
        Address.StartsWith(SteamPrefix, StringComparison.Ordinal) &&
        ulong.TryParse(Address.AsSpan(SteamPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var player) && player != 0
            ? player
            : null;
}

/// <summary>The last few hosts a player joined, newest first, kept as one line each in a text file.</summary>
public static class RecentHosts
{
    public const int Most = 5;

    /// <summary>The list with <paramref name="host"/> at the top. A host already in it moves up and takes the new name.</summary>
    public static List<RecentHost> Add(IEnumerable<RecentHost> hosts, RecentHost host) =>
        hosts.Where(old => !IsSame(old, host)).Prepend(host).Take(Most).ToList();

    public static List<RecentHost> Remove(IEnumerable<RecentHost> hosts, string address) =>
        hosts.Where(old => !string.Equals(old.Address, address, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>One host a line: the address, a tab, then the name.</summary>
    public static string Encode(IEnumerable<RecentHost> hosts) =>
        string.Concat(hosts.Select(host => $"{host.Address}\t{Clean(host.Name)}\n"));

    /// <summary>What a file this mod wrote holds, newest first. Blank lines and repeats are skipped, so a hand edit can't break it.</summary>
    public static List<RecentHost> Decode(string text)
    {
        var hosts = new List<RecentHost>();

        foreach (var line in text.Split('\n'))
        {
            var parts = line.TrimEnd('\r').Split('\t');
            var host = new RecentHost(parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "");

            if (host.Address.Length == 0 || hosts.Any(old => IsSame(old, host))) continue;

            hosts.Add(host);
        }

        return hosts.Take(Most).ToList();
    }

    private static bool IsSame(RecentHost a, RecentHost b) => string.Equals(a.Address, b.Address, StringComparison.OrdinalIgnoreCase);

    /// <summary>A name with no tab or line break in it, so it can't split the line it is written on.</summary>
    private static string Clean(string name) => name.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}

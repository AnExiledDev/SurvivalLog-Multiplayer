using System;
using System.Globalization;

namespace Multiplayer.Core;

/// <summary>Where a friend joins: an address on the network, or a Steam friend who is hosting.</summary>
public abstract record JoinTarget
{
    private JoinTarget() { }

    public sealed record Lan(HostAddress Address) : JoinTarget;

    public sealed record Steam(ulong Host, string Name) : JoinTarget;

    /// <summary>The host as a player reads it: the address typed, or the Steam name.</summary>
    public string Where => this switch
    {
        Lan lan => lan.Address.ToString(),
        Steam steam => steam.Name.Length > 0 ? steam.Name : steam.Host.ToString(CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException(GetType().Name),
    };

    /// <summary>How the recent hosts list keeps this host, named <paramref name="name"/>.</summary>
    public RecentHost Recent(string name) => this switch
    {
        Lan lan => new RecentHost(lan.Address.ToString(), name),
        Steam steam => RecentHost.Steam(steam.Host, name.Length > 0 ? name : steam.Name),
        _ => throw new InvalidOperationException(GetType().Name),
    };

    /// <summary>A host from the recent list, or null when its address no longer reads.</summary>
    public static JoinTarget? From(RecentHost host, int defaultPort)
    {
        if (host.SteamPlayer is { } player) return new Steam(player, host.Name);

        return HostAddress.Parse(host.Address, defaultPort) is { } address ? new Lan(address) : null;
    }
}

using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The plate over one other player's character: their name, how they are doing and their ping.
/// <paramref name="Body"/> is the character's agent id in this PC's world.
/// </summary>
public sealed record Plate(long Body, string Name, PlayerStats? Stats, int? PingMs);

public enum PingLevel
{
    Good,
    Fair,
    Poor,
}

/// <summary>Who gets a plate on this PC, and what its numbers read.</summary>
public static class Plates
{
    /// <summary>A ping under this many milliseconds is good.</summary>
    public const int GoodPingMs = 120;

    /// <summary>A ping under this many milliseconds is fair; anything slower is poor.</summary>
    public const int FairPingMs = 250;

    /// <summary>A bar at or under this share of its maximum is low, the same point where the HUD warns.</summary>
    private const double LowShare = 0.2;

    /// <summary>The host's plates: one over each friend's character, with the host's round trip to them.</summary>
    public static List<Plate> ForHost(IReadOnlyList<RosterEntry> roster)
    {
        var plates = new List<Plate>(roster.Count);

        foreach (var player in roster)
        {
            if (player.IsHost || player.Body == 0) continue;

            plates.Add(new Plate(player.Body, player.Name, player.Stats, Known(player.PingMs)));
        }

        return plates;
    }

    /// <summary>
    /// A friend's plates: one over the host's character and one over each other friend's, found by the id this copy has
    /// for them. The host's plate shows this friend's own round trip to the host, since that is the ping this friend has.
    /// Another friend's shows the host's round trip to them.
    /// </summary>
    /// <param name="myBody">This friend's character, by the host's id.</param>
    /// <param name="myPingMs">This friend's round trip to the host, or null when not known yet.</param>
    /// <param name="localOf">The id this copy has for a host id, or null when it has none.</param>
    public static List<Plate> ForFriend(IReadOnlyList<RosterEntry> roster, long? myBody, int? myPingMs, Func<long, long?> localOf)
    {
        var plates = new List<Plate>(roster.Count);

        foreach (var player in roster)
        {
            if (player.Body == 0 || player.Body == myBody || localOf(player.Body) is not { } here) continue;

            plates.Add(new Plate(here, player.Name, player.Stats, player.IsHost ? myPingMs : Known(player.PingMs)));
        }

        return plates;
    }

    /// <summary>A bar's numbers the way the HUD writes them: current over max.</summary>
    public static string BarText(StatBar bar) => $"{bar.Now}/{bar.Max}";

    public static bool IsLow(StatBar bar) => bar.Max > 0 && bar.Now <= bar.Max * LowShare;

    public static string PingText(int ms) => $"{ms} ms";

    public static PingLevel LevelOf(int pingMs) => pingMs < GoodPingMs ? PingLevel.Good : pingMs < FairPingMs ? PingLevel.Fair : PingLevel.Poor;

    private static int? Known(int pingMs) => pingMs >= 0 ? pingMs : null;
}

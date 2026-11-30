using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The plate over one other player's character: their name, how they are doing and their ping.
/// <paramref name="Body"/> is the character's agent id in this PC's world.
/// </summary>
public sealed record Plate(long Body, string Name, PlayerStats? Stats, int? PingMs);

/// <summary>Which rows a plate shows: the four bars and the bag come with the stats, and the ping when it is known.</summary>
public readonly record struct PlateParts(bool HasBars, bool HasPing)
{
    /// <summary>The row under the name, which holds the bag and the ping. It hides when both are hidden.</summary>
    public bool HasExtras => HasBars || HasPing;
}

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

    /// <summary>
    /// Adds to <paramref name="gone"/> each character in <paramref name="shown"/> that has a plate but is no longer in
    /// <paramref name="plates"/>, so its plate comes off.
    /// </summary>
    public static void Gone<T>(IReadOnlyList<Plate> plates, Dictionary<long, T> shown, List<long> gone)
    {
        gone.Clear();

        foreach (var body in shown.Keys)
        {
            if (!IsListed(plates, body)) gone.Add(body);
        }
    }

    /// <summary>
    /// True when a plate has to be built again: the game gave the character a new head bar or destroyed the old one,
    /// or the player changed the plate size, which is set when a plate is built.
    /// </summary>
    public static bool NeedsNewView(bool isOnHeadBar, int builtSizePercent, int sizePercent) => !isOnHeadBar || builtSizePercent != sizePercent;

    public static PlateParts PartsOf(Plate plate) => new(HasBars: plate.Stats != null, HasPing: plate.PingMs != null);

    /// <summary>A bar the way the HUD shows it: the value rounded up, over the maximum.</summary>
    public static StatBar BarOf(float now, int max) => new((int)Math.Ceiling(now), max);

    /// <summary>The plate's numbers, or null when any of the four bars is missing, since a plate shows all four or none.</summary>
    public static PlayerStats? StatsOf(StatBar? satiety, StatBar? morale, StatBar? stamina, StatBar? vitality, int bagItems) =>
        satiety is { } s && morale is { } m && stamina is { } st && vitality is { } v ? new PlayerStats(s, m, st, v, bagItems) : null;

    /// <summary>A bar's numbers the way the HUD writes them: current over max.</summary>
    public static string BarText(StatBar bar) => $"{bar.Now}/{bar.Max}";

    public static bool IsLow(StatBar bar) => bar.Max > 0 && bar.Now <= bar.Max * LowShare;

    public static string PingText(int ms) => $"{ms} ms";

    public static PingLevel LevelOf(int pingMs) => pingMs < GoodPingMs ? PingLevel.Good : pingMs < FairPingMs ? PingLevel.Fair : PingLevel.Poor;

    private static int? Known(int pingMs) => pingMs >= 0 ? pingMs : null;

    private static bool IsListed(IReadOnlyList<Plate> plates, long body)
    {
        foreach (var plate in plates)
        {
            if (plate.Body == body) return true;
        }

        return false;
    }
}

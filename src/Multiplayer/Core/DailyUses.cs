using System;
using System.Collections.Generic;
using System.Globalization;

namespace Multiplayer.Core;

/// <summary>
/// Which once a day uses each player gets for themselves. The game counts a furniture function's uses per world, under
/// "ffuse.daily." and the function's ledger id, so when one player reads the book nobody else can read it until
/// tomorrow. Each friend gets their own count by adding their name to the key. The game saves every key with the run
/// and clears everything under "ffuse.daily." at midnight, so the friends' counts are saved and cleared with the
/// host's. The host keeps the key the game uses, so a save played alone counts the same as before.
/// </summary>
public static class DailyUses
{
    /// <summary>The start of every daily furniture count key (FurnitureFuncGlobalUsage.DailyKey, build 1.3.25706).</summary>
    public const string Prefix = "ffuse.daily.";

    /// <summary>Where a friend's item uses of the day are kept. Under <see cref="Prefix"/>, so the game clears them at midnight.</summary>
    public const string ItemPrefix = Prefix + "item.";

    /// <summary>
    /// The ledgers whose limit is about the person using it: a rest, a game, a wash, a look out the window, some
    /// exercise. Each player gets their own use of these. A ledger is the function id the game counts a use under
    /// (several functions can share one). Every other ledger stays shared, since its use takes something out of the
    /// world: it gives items, food or belief, waters the plants, clears or repairs something, or makes ice.
    /// </summary>
    public static readonly IReadOnlySet<int> OwnLedgers = new HashSet<int>
    {
        11, // read
        12, // play games
        31, // look out the window
        32, // listen to the radio
        35, // yoga
        200, // run
        201, // darts
        203, // wash hands
        205, // listen to music
        206, // relax
        207, // shower
        208, // ice bath
        211, // play a game
        212, // use the toilet
        214, // telescope
        215, // count the supplies
        226, // paper plane, also the ledger of 7241 and 7242
        241, // fly the drone
        243, // look at the statue
        311, 312, 320, 323, 324, // clean up
        328, // read
        403, // go out the bedroom door
        1718, // massage
        1720, // hair dryer
        1780, 1781, 1782, // look at a decoration, also the ledgers of furniture added by mods
        7234, // foosball
        80011, // watch TV
        80063, // billiards
        80069, // pull ups
        80070, // monkey bars
    };

    /// <summary>
    /// The key a use of the day is counted under for <paramref name="player"/>. A null player is the host or a
    /// character nobody plays, which keeps <paramref name="gameKey"/>. A friend gets their own key for the ledgers in
    /// <see cref="OwnLedgers"/>, and the shared one for the rest.
    /// </summary>
    public static string KeyFor(string gameKey, string? player)
    {
        if (string.IsNullOrEmpty(player) || !gameKey.StartsWith(Prefix, StringComparison.Ordinal)) return gameKey;

        if (!int.TryParse(gameKey.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var ledger)) return gameKey;

        return OwnLedgers.Contains(ledger) ? gameKey + "." + player : gameKey;
    }

    /// <summary>
    /// The key a friend's uses today of item <paramref name="itemConfig"/> are kept under. Every item limit of the day
    /// is about the person using it (a dose of medicine, a smoke, the toothbrush), and each use takes the item, so every
    /// player gets their own.
    /// </summary>
    public static string ItemKey(int itemConfig, string player) =>
        ItemPrefix + itemConfig.ToString(CultureInfo.InvariantCulture) + "." + player;

    /// <summary>The item a key from <see cref="ItemKey"/> is for, when the key is <paramref name="player"/>'s.</summary>
    public static bool TryItemOf(string key, string player, out int itemConfig)
    {
        itemConfig = 0;

        var end = "." + player;

        if (!key.StartsWith(ItemPrefix, StringComparison.Ordinal) || !key.EndsWith(end, StringComparison.Ordinal)) return false;

        var length = key.Length - ItemPrefix.Length - end.Length;

        return length > 0 && int.TryParse(key.AsSpan(ItemPrefix.Length, length), NumberStyles.None, CultureInfo.InvariantCulture, out itemConfig);
    }

    /// <summary>The name of the player whose character is <paramref name="body"/>, from the host's list of friends' characters.</summary>
    public static string? NameOf(long body, IReadOnlyDictionary<string, long> names)
    {
        if (body == 0) return null;

        foreach (var (name, id) in names)
        {
            if (id == body) return name;
        }

        return null;
    }

    /// <summary>
    /// The name the host keeps this player's character under: the roster row with the character the host gave them.
    /// Null before the host said which character is theirs.
    /// </summary>
    public static string? OwnName(long? body, IReadOnlyList<RosterEntry>? roster)
    {
        if (body is not { } mine || mine == 0 || roster == null) return null;

        foreach (var entry in roster)
        {
            if (entry.Body == mine && !entry.IsHost) return entry.Name;
        }

        return null;
    }
}

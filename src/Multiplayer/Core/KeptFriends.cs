using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>A friend's character as the host's world has it at a save.</summary>
public abstract record InWorld
{
    private InWorld() { }

    /// <summary>The character and everything in its bag, saved as bytes.</summary>
    public sealed record Alive(byte[] Save) : InWorld;

    /// <summary>The character died, so its friend starts with a new one next time.</summary>
    public sealed record Dead : InWorld;
}

/// <summary>
/// Friends' characters from one run of a save, by the name each friend joins with. The run is the save's count of
/// restarts, so characters from an earlier run never come back in a new one. The stamp is a number put in the save
/// each time this file is written, so a save the game rolled back to an older day, which has an older stamp, doesn't
/// pick up characters saved on a later day.
/// </summary>
public sealed record Kept(int Run, int Stamp, IReadOnlyDictionary<string, byte[]> Characters)
{
    /// <summary>The characters kept for <paramref name="run"/> and <paramref name="stamp"/>, or none when they belong to another save.</summary>
    public IReadOnlyDictionary<string, byte[]> For(int run, int stamp) =>
        run == Run && stamp == Stamp ? Characters : new Dictionary<string, byte[]>();
}

/// <summary>
/// Friends' characters, kept in a file next to the host's save. The game saves one player, so without this a friend's
/// character and everything in its bag would be gone the next time the host loads the run.
/// </summary>
public static class KeptFriends
{
    // Version 1 had no stamp. It reads as NoStamp, which is what a save that never had one gives, so files from before
    // the stamp still match their save.
    private const byte NoStampVersion = 1;
    private const byte Version = 2;

    /// <summary>The stamp of a save this mod never stamped, and of a file written before stamps.</summary>
    public const int NoStamp = 0;

    /// <summary>A new stamp from <paramref name="random"/> that is neither <see cref="NoStamp"/> nor <paramref name="last"/>.</summary>
    public static int NextStamp(int last, Func<int> random)
    {
        var stamp = random();

        while (stamp == NoStamp || stamp == last) stamp = random();

        return stamp;
    }

    public static byte[] Encode(Kept kept)
    {
        var wire = new WireWriter(kept.Characters.Values.Sum(save => save.Length) + 16);

        wire.Byte(Version);
        wire.VarInt(kept.Run);
        wire.VarInt(kept.Stamp);
        wire.VarUInt((ulong)kept.Characters.Count);

        // Sorted, so the same characters always give the same file.
        foreach (var (name, save) in kept.Characters.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            wire.String(name);
            wire.Bytes(save);
        }

        return wire.ToArray();
    }

    /// <summary>What a file this mod wrote holds, or null when the bytes aren't one.</summary>
    public static Kept? Decode(byte[] bytes)
    {
        try
        {
            var wire = new WireReader(bytes);

            var version = wire.Byte();

            if (version is not (NoStampVersion or Version)) return null;

            var run = wire.VarInt();
            var stamp = version == Version ? wire.VarInt() : NoStamp;

            if (run is < int.MinValue or > int.MaxValue || stamp is < int.MinValue or > int.MaxValue) return null;

            var count = wire.Items(leastBytes: 2);
            var characters = new Dictionary<string, byte[]>(count, StringComparer.Ordinal);

            for (var i = 0; i < count; i++)
            {
                var name = wire.String();

                characters[name] = wire.Bytes();
            }

            return wire.IsAtEnd ? new Kept((int)run, (int)stamp, characters) : null;
        }
        catch (WireException)
        {
            return null;
        }
    }

    /// <summary>
    /// What to keep after a save: the characters kept before, with each one in the world now put over its old copy. A
    /// character that died is dropped. A friend missing from <paramref name="inWorld"/> keeps the old copy, which covers
    /// a friend who hasn't joined since the host loaded the run, and a character that couldn't be saved this time.
    /// </summary>
    public static Dictionary<string, byte[]> Merge(IReadOnlyDictionary<string, byte[]> kept, IReadOnlyDictionary<string, InWorld> inWorld)
    {
        var merged = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        foreach (var (name, save) in kept) merged[name] = save;

        foreach (var (name, character) in inWorld)
        {
            switch (character)
            {
                case InWorld.Alive alive:
                    merged[name] = alive.Save;
                    break;

                case InWorld.Dead:
                    merged.Remove(name);
                    break;

                default:
                    throw new InvalidOperationException($"no rule for {character.GetType().Name}");
            }
        }

        return merged;
    }
}

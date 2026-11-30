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
/// Which save of the host's a set of kept characters goes with. The run is the save's count of restarts, so characters
/// from an earlier run never come back in a new one. The stamp is a number put in the save each time the friends' file
/// is written, so a save the game rolled back to an older day finds the characters from that day.
/// </summary>
public readonly record struct KeptAt(int Run, int Stamp);

/// <summary>Friends' characters, by the name each friend joins with, as they were at one save.</summary>
public sealed record Kept(int Run, int Stamp, IReadOnlyDictionary<string, byte[]> Characters)
{
    public KeptAt At => new(Run, Stamp);
}

/// <summary>
/// A copy of the host's save the game keeps so it can load it again later. Each one holds the stamp the save had when
/// the game made it, so the friends' file has to keep the characters for that stamp while the copy is still there.
/// </summary>
public abstract record GameSnapshot
{
    private GameSnapshot() { }

    /// <summary>
    /// The start of a day, for going back to it. The game keeps a few of these and puts each day in slot day mod slot
    /// count, so a new day writes over the one that many days before it.
    /// </summary>
    public sealed record Day(int Slot) : GameSnapshot;

    /// <summary>The save at an ending, which a new save can be made from later. One per ending, kept until the save is deleted.</summary>
    public sealed record Ending(int Id) : GameSnapshot;
}

/// <summary>
/// Everything in a friends' file: the characters at each stamp the host's save may still have, which stamp the last
/// write gave the save, and which stamp each of the game's snapshots holds. A save that goes back to a snapshot gets
/// the characters from when the snapshot was made, not nothing and not the ones from a later day.
/// </summary>
public sealed class KeptHistory
{
    private static readonly IReadOnlyDictionary<string, byte[]> NoCharacters = new Dictionary<string, byte[]>();

    private readonly IReadOnlyDictionary<KeptAt, Kept> _entries;

    private KeptHistory(KeptAt current, IReadOnlyDictionary<KeptAt, Kept> entries, IReadOnlyDictionary<GameSnapshot, KeptAt> pins)
    {
        Current = current;
        _entries = entries;
        Pins = pins;
    }

    /// <summary>The stamp the last write gave the host's save.</summary>
    public KeptAt Current { get; }

    public IEnumerable<Kept> Entries => _entries.Values;

    /// <summary>The stamp each of the game's snapshots holds.</summary>
    public IReadOnlyDictionary<GameSnapshot, KeptAt> Pins { get; }

    /// <summary>A history with just <paramref name="only"/> in it, as the latest.</summary>
    public static KeptHistory Of(Kept only) =>
        new(only.At, new Dictionary<KeptAt, Kept> { [only.At] = only }, new Dictionary<GameSnapshot, KeptAt>());

    /// <summary>The characters kept for a save at <paramref name="run"/> and <paramref name="stamp"/>, or none when no write gave a save that stamp.</summary>
    public IReadOnlyDictionary<string, byte[]> For(int run, int stamp) =>
        _entries.TryGetValue(new KeptAt(run, stamp), out var kept) ? kept.Characters : NoCharacters;

    /// <summary>
    /// After a save: <paramref name="next"/> is the latest. Kept with it are the characters at <paramref name="was"/>,
    /// the stamp the save had before, and at every stamp a snapshot holds. The file is written before the game writes
    /// its save, so until the game is done the save on disk still has the stamp it had before.
    /// </summary>
    public KeptHistory Saved(Kept next, KeptAt was)
    {
        var entries = new Dictionary<KeptAt, Kept>(_entries) { [next.At] = next };

        return Pruned(next.At, entries, Pins, was);
    }

    /// <summary>
    /// After the game made <paramref name="snapshot"/> from a save at <paramref name="at"/>. A snapshot written over
    /// an older one in the same place no longer holds the older stamp, so characters only it needed are dropped.
    /// </summary>
    public KeptHistory Pinned(GameSnapshot snapshot, KeptAt at)
    {
        var pins = new Dictionary<GameSnapshot, KeptAt>(Pins) { [snapshot] = at };

        return Pruned(Current, _entries, pins, Current);
    }

    /// <summary>
    /// The file for a new save the game made from a save at <paramref name="at"/>: just those characters. The new save
    /// has none of the old one's snapshots, so nothing else is kept. Null when nothing was kept for <paramref name="at"/>.
    /// </summary>
    public KeptHistory? Only(KeptAt at) => _entries.TryGetValue(at, out var kept) ? Of(kept) : null;

    /// <summary>A history read back from a file, or null when it doesn't hold the characters for its latest stamp.</summary>
    internal static KeptHistory? Read(KeptAt current, IReadOnlyDictionary<KeptAt, Kept> entries, IReadOnlyDictionary<GameSnapshot, KeptAt> pins) =>
        entries.ContainsKey(current) ? new KeptHistory(current, entries, pins) : null;

    private static KeptHistory Pruned(KeptAt current, IReadOnlyDictionary<KeptAt, Kept> entries, IReadOnlyDictionary<GameSnapshot, KeptAt> pins, KeptAt was)
    {
        var needed = new HashSet<KeptAt>(pins.Values) { current, was };
        var kept = entries.Where(pair => needed.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);

        return new KeptHistory(current, kept, pins);
    }
}

/// <summary>
/// Friends' characters, kept in a file next to the host's save. The game saves one player, so without this a friend's
/// character and everything in its bag would be gone the next time the host loads the run.
/// </summary>
public static class KeptFriends
{
    // Version 1 had no stamp. It reads as NoStamp, which is what a save that never had one gives, so files from before
    // the stamp still match their save. Version 2 kept only the characters from the last write.
    private const byte NoStampVersion = 1;
    private const byte OneStampVersion = 2;
    private const byte Version = 3;

    private const byte DayKind = 1;
    private const byte EndingKind = 2;

    /// <summary>The stamp of a save this mod never stamped, and of a file written before stamps.</summary>
    public const int NoStamp = 0;

    /// <summary>A new stamp from <paramref name="random"/> that is neither <see cref="NoStamp"/> nor <paramref name="last"/>.</summary>
    public static int NextStamp(int last, Func<int> random)
    {
        var stamp = random();

        while (stamp == NoStamp || stamp == last) stamp = random();

        return stamp;
    }

    public static byte[] Encode(KeptHistory history)
    {
        var entries = history.Entries.OrderBy(kept => kept.Run).ThenBy(kept => kept.Stamp).ToList();
        var wire = new WireWriter(entries.Sum(kept => kept.Characters.Values.Sum(save => save.Length)) + 32);

        wire.Byte(Version);
        wire.VarInt(history.Current.Run);
        wire.VarInt(history.Current.Stamp);
        wire.VarUInt((ulong)entries.Count);

        // Sorted, so the same history always gives the same file.
        foreach (var kept in entries)
        {
            wire.VarInt(kept.Run);
            wire.VarInt(kept.Stamp);
            WriteCharacters(wire, kept.Characters);
        }

        var pins = history.Pins.Select(pair => (Kind: KindOf(pair.Key), Number: NumberOf(pair.Key), At: pair.Value))
            .OrderBy(pin => pin.Kind).ThenBy(pin => pin.Number).ToList();

        wire.VarUInt((ulong)pins.Count);

        foreach (var (kind, number, at) in pins)
        {
            wire.Byte(kind);
            wire.VarInt(number);
            wire.VarInt(at.Run);
            wire.VarInt(at.Stamp);
        }

        return wire.ToArray();
    }

    /// <summary>What a file this mod wrote holds, or null when the bytes aren't one.</summary>
    public static KeptHistory? Decode(byte[] bytes)
    {
        try
        {
            var wire = new WireReader(bytes);
            var history = wire.Byte() switch
            {
                NoStampVersion => KeptHistory.Of(new Kept(Int(wire.VarInt()), NoStamp, ReadCharacters(wire))),
                OneStampVersion => KeptHistory.Of(new Kept(Int(wire.VarInt()), Int(wire.VarInt()), ReadCharacters(wire))),
                Version => ReadHistory(wire),
                _ => null,
            };

            return wire.IsAtEnd ? history : null;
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

    private static KeptHistory? ReadHistory(WireReader wire)
    {
        var current = new KeptAt(Int(wire.VarInt()), Int(wire.VarInt()));
        var count = wire.Items(leastBytes: 3);
        var entries = new Dictionary<KeptAt, Kept>(WireReader.Presize(count));

        for (var i = 0; i < count; i++)
        {
            var kept = new Kept(Int(wire.VarInt()), Int(wire.VarInt()), ReadCharacters(wire));

            entries[kept.At] = kept;
        }

        var pinCount = wire.Items(leastBytes: 4);
        var pins = new Dictionary<GameSnapshot, KeptAt>(WireReader.Presize(pinCount));

        for (var i = 0; i < pinCount; i++)
        {
            var kind = wire.Byte();
            var number = Int(wire.VarInt());
            GameSnapshot snapshot = kind switch
            {
                DayKind => new GameSnapshot.Day(number),
                EndingKind => new GameSnapshot.Ending(number),
                _ => throw new WireException($"no snapshot kind {kind}"),
            };

            pins[snapshot] = new KeptAt(Int(wire.VarInt()), Int(wire.VarInt()));
        }

        return KeptHistory.Read(current, entries, pins);
    }

    private static void WriteCharacters(WireWriter wire, IReadOnlyDictionary<string, byte[]> characters)
    {
        wire.VarUInt((ulong)characters.Count);

        foreach (var (name, save) in characters.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            wire.String(name);
            wire.Bytes(save);
        }
    }

    private static Dictionary<string, byte[]> ReadCharacters(WireReader wire)
    {
        var count = wire.Items(leastBytes: 2);
        var characters = new Dictionary<string, byte[]>(WireReader.Presize(count), StringComparer.Ordinal);

        for (var i = 0; i < count; i++)
        {
            var name = wire.String();

            characters[name] = wire.Bytes();
        }

        return characters;
    }

    private static byte KindOf(GameSnapshot snapshot) => snapshot switch
    {
        GameSnapshot.Day => DayKind,
        GameSnapshot.Ending => EndingKind,
        _ => throw new InvalidOperationException($"no kind for {snapshot.GetType().Name}"),
    };

    private static int NumberOf(GameSnapshot snapshot) => snapshot switch
    {
        GameSnapshot.Day day => day.Slot,
        GameSnapshot.Ending ending => ending.Id,
        _ => throw new InvalidOperationException($"no number for {snapshot.GetType().Name}"),
    };

    private static int Int(long value) => value is >= int.MinValue and <= int.MaxValue ? (int)value : throw new WireException($"{value} is too big for a number here");
}

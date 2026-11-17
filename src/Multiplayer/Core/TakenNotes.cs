using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// What the host took from each friend's bag, by the name the friend joins with, kept until that friend joins and is
/// told. Belongs to one run of a save, like the kept characters, so notes from before a restart are never shown.
/// </summary>
public sealed class TakenNotes
{
    private const byte Version = 1;

    private readonly Dictionary<string, Dictionary<int, int>> _byName;

    public TakenNotes(int run) : this(run, new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal)) { }

    private TakenNotes(int run, Dictionary<string, Dictionary<int, int>> byName)
    {
        Run = run;
        _byName = byName;
    }

    public int Run { get; }

    public IEnumerable<string> Names => _byName.Keys;

    /// <summary>Notes that <paramref name="items"/> were taken from <paramref name="name"/>, adding to what was taken before.</summary>
    public void Add(string name, IEnumerable<TakenItem> items)
    {
        foreach (var item in items.Where(item => item.Count > 0))
        {
            if (!_byName.TryGetValue(name, out var counts)) _byName[name] = counts = new Dictionary<int, int>();

            counts[item.Config] = counts.TryGetValue(item.Config, out var count) ? count + item.Count : item.Count;
        }
    }

    /// <summary>What was taken from <paramref name="name"/>, which is then forgotten. Empty when nothing was.</summary>
    public IReadOnlyList<TakenItem> Take(string name)
    {
        if (!_byName.Remove(name, out var counts)) return Array.Empty<TakenItem>();

        return counts.OrderBy(pair => pair.Key).Select(pair => new TakenItem(pair.Key, pair.Value)).ToList();
    }

    public TakenNotes Copy() => new(Run, _byName.ToDictionary(pair => pair.Key, pair => new Dictionary<int, int>(pair.Value), StringComparer.Ordinal));

    public byte[] Encode()
    {
        var wire = new WireWriter();

        wire.Byte(Version);
        wire.VarInt(Run);
        wire.VarUInt((ulong)_byName.Count);

        // Sorted, so the same notes always give the same file.
        foreach (var (name, counts) in _byName.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            wire.String(name);
            wire.VarUInt((ulong)counts.Count);

            foreach (var (config, count) in counts.OrderBy(pair => pair.Key))
            {
                wire.VarInt(config);
                wire.VarInt(count);
            }
        }

        return wire.ToArray();
    }

    /// <summary>
    /// The notes for <paramref name="run"/> in a file this mod wrote. Notes from another run come back empty, and so
    /// do bytes that aren't such a file.
    /// </summary>
    public static TakenNotes Decode(byte[] bytes, int run)
    {
        var notes = Read(bytes);

        return notes is not null && notes.Run == run ? notes : new TakenNotes(run);
    }

    private static TakenNotes? Read(byte[] bytes)
    {
        try
        {
            var wire = new WireReader(bytes);

            if (wire.Byte() != Version) return null;

            var run = wire.VarInt();

            if (run is < int.MinValue or > int.MaxValue) return null;

            var notes = new TakenNotes((int)run);
            var names = wire.Items(leastBytes: 2);

            for (var i = 0; i < names; i++)
            {
                var name = wire.String();
                var items = new List<TakenItem>();
                var count = wire.Items(leastBytes: 2);

                for (var j = 0; j < count; j++) items.Add(new TakenItem(Int(wire.VarInt()), Int(wire.VarInt())));

                notes.Add(name, items);
            }

            return wire.IsAtEnd ? notes : null;
        }
        catch (WireException)
        {
            return null;
        }
    }

    private static int Int(long value) => value is >= int.MinValue and <= int.MaxValue ? (int)value : throw new WireException($"{value} is too big for a count");
}

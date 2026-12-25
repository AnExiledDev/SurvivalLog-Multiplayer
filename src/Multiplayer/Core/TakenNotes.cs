using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// What the host took from each friend's bag, one note per take, by the name the friend joins with. A note is kept until
/// the friend says they have it. Belongs to one run of a save, like the kept characters, so notes from before a restart
/// are never shown.
/// <para>
/// A saved note carries the stamp of the save it was written with, and the notes remember which stamp each save was
/// made over. A note is told only while the loaded save is that save or one made after it, so going back to a day
/// before the take never tells of a take the game undid.
/// </para>
/// </summary>
public sealed class TakenNotes
{
    private const byte OldVersion = 1;
    private const byte Version = 2;

    /// <summary>The fewest bytes a note takes in the file: its id, an empty name, the no-stamp flag and no items.</summary>
    private const int LeastNoteBytes = 11;

    private readonly List<Note> _notes;

    /// <summary>For each stamp, the stamp the save had before the save that gave it this one.</summary>
    private readonly Dictionary<int, int> _parents;

    private readonly Func<long> _newId;

    /// <param name="newId">Gives each new note its id. Defaults to a random one, so ids from different hosts don't meet.</param>
    public TakenNotes(int run, Func<long>? newId = null) : this(run, new List<Note>(), new Dictionary<int, int>(), newId) { }

    private TakenNotes(int run, List<Note> notes, Dictionary<int, int> parents, Func<long>? newId)
    {
        Run = run;
        _notes = notes;
        _parents = parents;
        _newId = newId ?? (() => Random.Shared.NextInt64(1, long.MaxValue));
    }

    public int Run { get; }

    public IEnumerable<string> Names => _notes.Select(note => note.Name).Distinct();

    public bool IsEmpty => _notes.Count == 0;

    /// <summary>How many saves the notes remember the stamp before. Each one costs a few bytes in the file.</summary>
    public int Links => _parents.Count;

    /// <summary>
    /// Notes that <paramref name="items"/> were taken from <paramref name="name"/>, as a new note with no stamp yet.
    /// Items with no count are left out, and a note left with no items isn't kept.
    /// </summary>
    public TakenNote Add(string name, IEnumerable<TakenItem> items)
    {
        var note = new Note(_newId(), name, Stamp: null, items.Where(item => item.Count > 0).ToList());

        if (note.Items.Count > 0) _notes.Add(note);

        return note.Told;
    }

    /// <summary>
    /// The notes for <paramref name="name"/> whose take is in a save at <paramref name="loadedStamp"/>: notes with no
    /// stamp, and notes saved at that stamp or one it was made after.
    /// </summary>
    public IReadOnlyList<TakenNote> For(string name, int loadedStamp)
    {
        var inSave = StampsBack(loadedStamp);

        return _notes
            .Where(note => note.Name == name && (note.Stamp is not { } stamp || inSave.Contains(stamp)))
            .Select(note => note.Told)
            .ToList();
    }

    /// <summary>Forgets <paramref name="name"/>'s notes with these ids. True when one was there.</summary>
    public bool Forget(string name, IReadOnlyCollection<long> ids)
    {
        var removed = _notes.RemoveAll(note => note.Name == name && ids.Contains(note.Id));

        if (removed > 0) Prune();

        return removed > 0;
    }

    /// <summary>Takes every note out, for writing into the file with a save.</summary>
    public IReadOnlyList<(string Name, TakenNote Note)> TakeAll()
    {
        var all = _notes.Select(note => (note.Name, note.Told)).ToList();

        _notes.Clear();
        _parents.Clear();

        return all;
    }

    /// <summary>
    /// After a save moved the stamp from <paramref name="was"/> to <paramref name="next"/>: <paramref name="added"/> are
    /// the takes since the last save, and now carry <paramref name="next"/>. Notes saved before stay told for saves made
    /// after this one.
    /// </summary>
    public void Saved(int was, int next, IEnumerable<(string Name, TakenNote Note)> added)
    {
        if (next != was) _parents[next] = was;

        foreach (var (name, note) in added) _notes.Add(new Note(note.Id, name, next, note.Items));

        Prune();
    }

    public byte[] Encode()
    {
        var wire = new WireWriter();

        wire.Byte(Version);
        wire.VarInt(Run);
        wire.VarUInt((ulong)_parents.Count);

        // Sorted, so the same notes always give the same file.
        foreach (var (stamp, parent) in _parents.OrderBy(pair => pair.Key))
        {
            wire.VarInt(stamp);
            wire.VarInt(parent);
        }

        wire.VarUInt((ulong)_notes.Count);

        foreach (var note in _notes)
        {
            wire.ULong((ulong)note.Id);
            wire.String(note.Name);
            wire.Bool(note.Stamp.HasValue);

            if (note.Stamp is { } stamp) wire.VarInt(stamp);

            wire.VarUInt((ulong)note.Items.Count);

            foreach (var item in note.Items)
            {
                wire.VarInt(item.Config);
                wire.VarInt(item.Count);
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

    /// <summary>Whether <paramref name="bytes"/> are a notes file this version can read, whatever run it is from.</summary>
    public static bool CanRead(byte[] bytes) => Read(bytes) is not null;

    /// <summary>The stamp and every stamp before it, back through the saves the notes remember.</summary>
    private HashSet<int> StampsBack(int stamp)
    {
        var back = new HashSet<int>();

        // A stamp can turn up again by chance, so a loop stops where it started over.
        while (back.Add(stamp) && _parents.TryGetValue(stamp, out var parent)) stamp = parent;

        return back;
    }

    /// <summary>Forgets each save's stamp before once no note is saved at it or before it, so the file stays small.</summary>
    private void Prune()
    {
        var stamps = _notes.Select(note => note.Stamp).OfType<int>().ToHashSet();
        var unneeded = _parents.Where(pair => !StampsBack(pair.Value).Overlaps(stamps)).Select(pair => pair.Key).ToList();

        foreach (var stamp in unneeded) _parents.Remove(stamp);
    }

    private static TakenNotes? Read(byte[] bytes)
    {
        try
        {
            var wire = new WireReader(bytes);

            var notes = wire.Byte() switch
            {
                OldVersion => ReadOld(wire),
                Version => ReadNew(wire),
                _ => null,
            };

            return notes is not null && wire.IsAtEnd ? notes : null;
        }
        catch (WireException)
        {
            return null;
        }
    }

    private static TakenNotes? ReadNew(WireReader wire)
    {
        if (ReadRun(wire) is not { } run) return null;

        var parents = new Dictionary<int, int>();
        var links = wire.Items(leastBytes: 2);

        for (var i = 0; i < links; i++) parents[Int(wire.VarInt())] = Int(wire.VarInt());

        var notes = new List<Note>();
        var count = wire.Items(LeastNoteBytes);

        for (var i = 0; i < count; i++)
        {
            var id = (long)wire.ULong();
            var name = wire.String();
            int? stamp = wire.Bool() ? Int(wire.VarInt()) : null;

            notes.Add(new Note(id, name, stamp, ReadItems(wire)));
        }

        return new TakenNotes(run, notes, parents, newId: null);
    }

    /// <summary>
    /// A file from before notes had ids and stamps: one note per friend, told whatever save is loaded. Its id comes from
    /// the run and the name, so it stays the same each time the file is read, until the friend says they have it.
    /// </summary>
    private static TakenNotes? ReadOld(WireReader wire)
    {
        if (ReadRun(wire) is not { } run) return null;

        var notes = new List<Note>();
        var names = wire.Items(leastBytes: 2);

        for (var i = 0; i < names; i++)
        {
            var name = wire.String();

            notes.Add(new Note(OldId(run, name), name, Stamp: null, ReadItems(wire)));
        }

        return new TakenNotes(run, notes, new Dictionary<int, int>(), newId: null);
    }

    private static int? ReadRun(WireReader wire)
    {
        var run = wire.VarInt();

        return run is < int.MinValue or > int.MaxValue ? null : (int)run;
    }

    private static List<TakenItem> ReadItems(WireReader wire)
    {
        var items = new List<TakenItem>();
        var count = wire.Items(leastBytes: 2);

        for (var i = 0; i < count; i++) items.Add(new TakenItem(Int(wire.VarInt()), Int(wire.VarInt())));

        return items;
    }

    /// <summary>A negative id, so it never meets a new note's id, made from the run and name with FNV-1a.</summary>
    private static long OldId(int run, string name)
    {
        var hash = 14695981039346656037UL;

        foreach (var c in $"{run}:{name}")
        {
            hash ^= c;
            hash *= 1099511628211UL;
        }

        return -1 - (long)(hash >> 1);
    }

    private static int Int(long value) => value is >= int.MinValue and <= int.MaxValue ? (int)value : throw new WireException($"{value} is too big for a count");

    private sealed record Note(long Id, string Name, int? Stamp, IReadOnlyList<TakenItem> Items)
    {
        public TakenNote Told => new(Id, Items);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using AgentSaves = Il2CppSystem.Collections.Generic.List<GameCore.HotUpdate.AgentSave>;
using AgentSavesByChapter = Il2CppSystem.Collections.Generic.Dictionary<int, Il2CppSystem.Collections.Generic.List<GameCore.HotUpdate.AgentSave>>;
using GameCounters = Il2CppSystem.Collections.Generic.Dictionary<string, int>;

namespace Multiplayer.Adapters;

/// <summary>One take of item <see cref="Config"/> from a kept bag, and how much of it went in.</summary>
internal sealed record KeptTake(int Config, BagMove Move);

/// <summary>
/// Keeps friends' characters and their bags in a file next to the host's save, and brings one back when its friend
/// joins after the host loaded the run again. The save leaves friends' characters out (see <see cref="Bodies"/>), and
/// the game saves bag items only for the characters in the save, so without this file both would be lost.
/// The host can also take items out of a kept bag while its friend is away; the next save leaves them out of the file,
/// and a second file next to the save lists what was taken, so the friend is told when they join.
/// </summary>
internal static class KeptCharacters
{
    private const string FriendsExtension = ".friends";
    private const string TakenExtension = ".taken";
    private const string BadExtension = ".bad";

    /// <summary>The key of the stamp in the save's counters. The game only looks up the counter names it knows, so it ignores this one.</summary>
    private const string StampKey = "multiplayer.kept";

    /// <summary>The chapter number used to save one character by itself. Any number works; the two calls only need the same one.</summary>
    private const int OnlyChapter = 0;

    private const string Keeping = "keeping friends' characters with the host's save";
    private const string Deleting = "deleting the friends' file of a deleted save";
    private const string Telling = "reading what the host took from a friend's bag";
    private const string Forking = "copying the friends' file to a new save made from this one";
    private const string Pinning = "noting which friends' characters a copy the game kept of the save needs";
    private const string Prepping = "keeping friends' characters with the save the game keeps at the end of a countdown";

    private static PatchKit? _hooks;
    private static Action<string> _log = _ => { };
    private static WorldBags? _bags;

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        hooks.Patch(typeof(KeptCharacters), typeof(BattleLogicWorld), nameof(BattleLogicWorld.SaveGame), new[] { typeof(GameSaveData) },
            postfix: nameof(KeepWithSave), done: "hooked BattleLogicWorld.SaveGame",
            consequence: "friends' characters and bags won't be there after the host loads the run again");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.DeleteGameSave), new[] { typeof(string) },
            postfix: nameof(DeleteWithSave), done: "hooked GameSaveManager.DeleteGameSave", consequence: "deleting a save leaves its friends' file behind");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.ForkCore), new[] { typeof(GameSaveData), typeof(BattleResult), typeof(bool) },
            prefix: nameof(NoteForkSource), postfix: nameof(KeepWithFork), done: "hooked GameSaveManager.ForkCore",
            consequence: "a new save made from this one after an ending starts without friends' characters");

        // Each copy the game keeps to go back to holds the stamp of the save it was made from. These note it, so the
        // friends' file keeps those characters until the copy is written over.
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.CaptureDaySnapshotCore), new[] { typeof(int) },
            postfix: nameof(PinDay), done: "hooked GameSaveManager.CaptureDaySnapshotCore",
            consequence: "going back to an earlier day gives friends their characters from the last save instead of that day");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.CaptureEndingSnapshot), new[] { typeof(BattleResult) },
            postfix: nameof(PinEnding), done: "hooked GameSaveManager.CaptureEndingSnapshot",
            consequence: "a new save made later from an ending may start without friends' characters");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.CapturePrepRecord), Type.EmptyTypes,
            postfix: nameof(KeepWithPrep), done: "hooked GameSaveManager.CapturePrepRecord",
            consequence: "a new save made from the end of a countdown starts without friends' characters");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.ForkFromPrepRecord), new[] { typeof(int), typeof(int), typeof(int) },
            postfix: nameof(KeepWithPrepFork), done: "hooked GameSaveManager.ForkFromPrepRecord",
            consequence: "a new save made from the end of a countdown starts without friends' characters");

        // A new world is also caught by its pointer and the title opening; this catches a restart that reuses the pointer.
        hooks.Patch(typeof(KeptCharacters), typeof(BattleLogicWorld), nameof(BattleLogicWorld.EndBattle), Type.EmptyTypes,
            postfix: nameof(ForgetBags), done: "hooked BattleLogicWorld.EndBattle",
            consequence: "after a restart that skips the title, items taken from a friend's bag before it may still count as taken");
    }

    /// <summary>
    /// Makes the character kept for <paramref name="name"/> in the host's run, bag and all. It stands where its save put
    /// it when that map is loaded now, and next to the host when it isn't. Null when no character is kept for that name,
    /// so the friend gets a new one.
    /// </summary>
    public static LeadingRole? Restore(AgentManager agents, string name, int map, Vector3 birth, Quaternion facing, WorldStateType state)
    {
        if (CurrentBags() is not { } bags || !bags.Originals.ContainsKey(name) || Game.World?._ItemManager is not { } items) return null;

        if (bags.Character(name) is not { } save)
        {
            _log($"The character kept for {name} can't be read, so they get a new one");

            return null;
        }

        var saved = WhereSaved(save, map);

        if (saved == null)
        {
            // With no spot in the save, the load below leaves the character where it was made, next to the host.
            _log($"{name}'s character can't go back to where it was saved on map {save._MapConfigId_k__BackingField}, so it comes back next to the host");
            save._MapConfigId_k__BackingField = map;
            save._Position_k__BackingField = null;
        }

        // Made on the map it ends up on, since the game puts the model on the map it is made on.
        var made = Bodies.Create(agents, save._AgentConfigId_k__BackingField, save._MapConfigId_k__BackingField, saved ?? birth, facing, state);

        if (made == null) return null;

        Game.LoadOnto(made, save);

        var count = AddBag(items, made.InstanceId, save, bags.Takes, name);

        _log($"{name} gets back their character from the last save as {made.InstanceId}, with {count} items in the bag");

        return made;
    }

    /// <summary>
    /// Where <paramref name="save"/> left its character, when that map is loaded now: the host's map, or another floor in
    /// the same group as it. Null for any other map, or when the save has no spot.
    /// </summary>
    private static Vector3? WhereSaved(AgentSave save, int hostMap)
    {
        var map = save._MapConfigId_k__BackingField;

        if (map <= 0 || save._Position_k__BackingField is not { Length: >= 3 } spot) return null;
        if (GameSingleton.Existing<ConfigManager>()?.IsSameFloorScope(map, hostMap) != true) return null;

        return new Vector3(spot[0], spot[1], spot[2]);
    }

    // ---- Kept bags ----

    /// <summary>The friends with a character kept in the host's save, in the world or not.</summary>
    public static IReadOnlyCollection<string> KeptNames => CurrentBags()?.Originals.Keys.ToList() ?? new List<string>();

    /// <summary>
    /// What is left in <paramref name="name"/>'s kept bag: each item with its place in the kept character and how many
    /// of it are still there.
    /// </summary>
    public static IReadOnlyList<(int Index, ItemSave Item, int Count)> KeptBag(string name)
    {
        var left = new List<(int, ItemSave, int)>();

        if (CurrentBags() is not { } bags || bags.Character(name)?._ItemList_k__BackingField is not { } bag) return left;

        for (var i = 0; i < bag.Count; i++)
        {
            if (bag[i] is not { } item) continue;

            var count = bags.Takes.Left(name, i, item._ItemCount_k__BackingField);

            if (count > 0) left.Add((i, item, count));
        }

        return left;
    }

    /// <summary>
    /// Moves what is left of the item at <paramref name="index"/> in <paramref name="name"/>'s kept bag into
    /// <paramref name="target"/>'s bag, as much as fits. Null when the item isn't there any more.
    /// </summary>
    public static KeptTake? TakeKept(ItemManager items, string name, int index, long target)
    {
        if (CurrentBags() is not { } bags) return null;
        if (bags.Character(name)?._ItemList_k__BackingField is not { } bag || index < 0 || index >= bag.Count) return null;
        if (bag[index] is not { } item) return null;

        var config = item._ItemConfigId_k__BackingField;
        var wanted = bags.Takes.Left(name, index, item._ItemCount_k__BackingField);

        if (wanted <= 0) return null;

        // The game's add can put some in and still say none went in, so the bag is counted before and after.
        var before = CountIn(items, target, config);
        var isAdded = AddWherever(items, target, item, wanted);
        var move = BagMove.Into(isAdded, before, CountIn(items, target, config), wanted);
        var moved = move switch
        {
            BagMove.All all => all.Moved,
            BagMove.Part part => part.Moved,
            _ => 0,
        };

        if (moved > 0)
        {
            bags.Takes.Take(name, index, moved);
            bags.Unsaved.Add(name, new[] { new TakenItem(config, moved) });
        }

        return new KeptTake(config, move);
    }

    /// <summary>How many of item <paramref name="config"/> are in <paramref name="owner"/>'s bag.</summary>
    private static int CountIn(ItemManager items, long owner, int config)
    {
        var count = 0;
        var list = items.GetItemDataList(owner);

        for (var i = 0; list != null && i < list.Count; i++)
        {
            if (list[i] is { } item && item.ItemConfigId == config) count += item.ItemCount;
        }

        return count;
    }

    /// <summary>
    /// Notes items taken from <paramref name="name"/>'s character, kept until they say they have it. Outside a host's
    /// save there is nowhere to keep it, and the note is only told now.
    /// </summary>
    public static TakenNote Note(string name, IEnumerable<TakenItem> items) =>
        CurrentBags() is { } bags ? bags.Unsaved.Add(name, items) : new TakenNotes(run: 0).Add(name, items);

    /// <summary>
    /// Every take from <paramref name="name"/> they haven't said they have, from this world and from the saves the loaded
    /// one was made after. A take the game undid by going back a day isn't in them. Each stays until <see cref="Seen"/>.
    /// </summary>
    public static IReadOnlyList<TakenNote> TakeNotes(string name)
    {
        if (CurrentBags() is not { } bags) return Array.Empty<TakenNote>();

        var notes = bags.Unsaved.For(name, bags.Stamp).ToList();

        try
        {
            notes.AddRange(ReadNotes(bags.File).For(name, bags.Stamp));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Telling, ex);
        }

        return notes;
    }

    /// <summary><paramref name="name"/> has the notes with these ids, so they are forgotten here and in the notes file.</summary>
    public static void Seen(string name, IReadOnlyList<long> ids)
    {
        try
        {
            if (CurrentBags() is not { } bags) return;

            bags.Unsaved.Forget(name, ids);

            var saved = ReadNotes(bags.File);

            if (saved.Forget(name, ids)) WriteNotes(bags.File, saved);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Telling, ex);
        }
    }

    // ---- Hooks ----

    /// <summary>
    /// After the host's world saved, writes every friend's character in it, bag included, over its old copy, and takes
    /// what the host took out of the kept bags of friends who aren't in it.
    /// </summary>
    private static void KeepWithSave(BattleLogicWorld __instance, GameSaveData gameSave)
    {
        try
        {
            if (HostFile(gameSave) is not { } file) return;

            var stamp = StampOf(gameSave);
            var names = Bodies.Names;
            var bags = _bags is { } current && current.IsFor(Game.WorldPointer, Saves.TitleOpenedAt, file, stamp) ? current : null;

            if (names.Count == 0 && bags == null) return;
            if (__instance._AgentManager is not { } agents || __instance._ItemManager is not { } items) return;

            var inWorld = new Dictionary<string, InWorld>(StringComparer.Ordinal);

            foreach (var (name, id) in names)
            {
                if (Snapshot(agents, items, id) is { } character) inWorld[name] = character;
            }

            // Built from the characters at the stamp the save has now, and written as a new one. What is kept for older
            // stamps never changes, so going back to an earlier day gives that day's bags, before anything was taken.
            var history = Read(file.Friends);
            var kept = new Dictionary<string, byte[]>(history?.For(file.Run, stamp) ?? new Dictionary<string, byte[]>(), StringComparer.Ordinal);
            var emptied = bags == null ? 0 : LeaveOutTaken(bags, kept, inWorld);

            // New notes need a new stamp too: a note is told only in saves with its stamp or one made after it.
            var hasNewNotes = bags is { Unsaved.IsEmpty: false };

            if (inWorld.Count > 0 || emptied > 0 || hasNewNotes)
            {
                // The save is written after this hook, so the new stamp goes into it and both match. When the game goes
                // back to an earlier day, that day's save has that day's stamp, and this file has its characters too.
                var next = NewStamp(gameSave, stamp);
                var saved = new Kept(file.Run, next, KeptFriends.Merge(kept, inWorld));

                Write(file.Friends, history?.Saved(saved, new KeptAt(file.Run, stamp)) ?? KeptHistory.Of(saved));
                SaveNotes(file, bags, stamp, next);

                if (bags != null) bags.Stamp = next;
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Keeping, ex);
        }
    }

    private static void DeleteWithSave(string fileName)
    {
        try
        {
            if (string.IsNullOrEmpty(fileName) || Path.GetFileName(fileName) != fileName) return;

            var save = TemporaryFile.GetFilePath(fileName);

            // The game won't delete the save that's being played, so its friends' file stays too.
            if (TemporaryFile.IsFileExists(save)) return;

            File.Delete(save + FriendsExtension);
            File.Delete(save + FriendsExtension + BadExtension);
            File.Delete(save + TakenExtension);
            File.Delete(save + TakenExtension + BadExtension);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Deleting, ex);
        }
    }

    /// <summary>Notes the source save's file name, since the game renames the save it is given to the new one's.</summary>
    private static void NoteForkSource(GameSaveData __0, out string? __state) => __state = __0?.FileName;

    /// <summary>
    /// After the game made a new save from the host's one at an ending, or from the copy it kept of that ending, gives
    /// the new save the characters kept for the stamp it was made with, and the notes file, so friends find their
    /// characters there too.
    /// </summary>
    private static void KeepWithFork(GameSaveData __0, string? __state)
    {
        try
        {
            var made = __0?.FileName;

            if (__0 == null || string.IsNullOrEmpty(__state) || string.IsNullOrEmpty(made) || made == __state || __state == Saves.JoinedFile) return;

            var from = TemporaryFile.GetFilePath(__state);
            var to = TemporaryFile.GetFilePath(made);

            // The game gives up without writing the new save in some cases, and then there is nothing to copy to.
            if (!TemporaryFile.IsFileExists(to)) return;

            CopyFor(new KeptAt(__0._TurnIndex_k__BackingField, StampOf(__0)), from, to);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Forking, ex);
        }
    }

    /// <summary>
    /// Writes the characters kept next to <paramref name="from"/> for a save at <paramref name="at"/> next to
    /// <paramref name="to"/>, with the notes file. Anything already next to <paramref name="to"/> goes, so a file
    /// left there from before never stands in for characters that weren't kept.
    /// </summary>
    private static void CopyFor(KeptAt at, string from, string to)
    {
        if (Read(from + FriendsExtension)?.Only(at) is { } only)
        {
            Write(to + FriendsExtension, only);
            CopyIfThere(from + TakenExtension, to + TakenExtension);

            return;
        }

        File.Delete(to + FriendsExtension);
        File.Delete(to + TakenExtension);
    }

    /// <summary>
    /// After the game kept the host's save at the end of the countdown, so it can start over from there later, puts
    /// the friends' characters for that save next to the copy. The copy is not named after the save, and the save
    /// may be gone by the time a new one is made from the copy.
    /// </summary>
    private static void KeepWithPrep(GameSaveManager __instance)
    {
        try
        {
            var save = __instance.GetGameSave();

            if (save == null || HostFile(save) is not { } file || PrepFile(__instance, save) is not { } prep) return;

            CopyFor(new KeptAt(file.Run, StampOf(save)), file.Save, prep);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Prepping, ex);
        }
    }

    /// <summary>
    /// The file the game just kept <paramref name="save"/> in at the end of the countdown, or null when it didn't
    /// keep one this time. The ids are evened out the way the game does before it looks the record up.
    /// </summary>
    private static string? PrepFile(GameSaveManager manager, GameSaveData save)
    {
        if (!save._IsPureEndless_k__BackingField || save._IsSubGame_k__BackingField) return null;

        var entry = manager.FindPrepEntry(Math.Max(save._PlayerSelectId_k__BackingField, 1), Math.Max(save._ChallengeTargetId_k__BackingField, 0), 0);

        // The game gives the save a new record id before it writes, and the record gets it only when the write worked.
        if (entry == null || entry._RecordId_k__BackingField != save._PrepRecordId_k__BackingField || string.IsNullOrEmpty(entry._FileName_k__BackingField)) return null;

        return TemporaryFile.GetFilePath(entry._FileName_k__BackingField);
    }

    /// <summary>After the game made a new save from what it kept at the end of a countdown, gives it the friends' characters kept with that.</summary>
    private static void KeepWithPrepFork(GameSaveManager __instance, int __0, int __1, int __2, string? __result)
    {
        try
        {
            if (string.IsNullOrEmpty(__result) || __instance.FindPrepEntry(__0, __1, __2)?._FileName_k__BackingField is not { Length: > 0 } name) return;

            var to = TemporaryFile.GetFilePath(__result);

            if (!TemporaryFile.IsFileExists(to)) return;

            var prep = TemporaryFile.GetFilePath(name);

            CopyIfThere(prep + FriendsExtension, to + FriendsExtension);
            CopyIfThere(prep + TakenExtension, to + TakenExtension);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Forking, ex);
        }
    }

    /// <summary>After the game kept a copy of the save at the start of a day, notes which characters that copy needs.</summary>
    private static void PinDay(GameSaveManager __instance, int __0)
    {
        try
        {
            var save = __instance.GetGameSave();

            if (save == null || save._IsSubGame_k__BackingField || save._DaySnapshotDays_k__BackingField is not { Length: > 0 } days || __0 < 0) return;

            var slot = __0 % days.Length;

            // The game notes the day in its slot only when the copy was written.
            if (days[slot] != __0) return;

            Pin(save, new GameSnapshot.Day(slot));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Pinning, ex);
        }
    }

    /// <summary>After the game kept a copy of the save at an ending, notes which characters that copy needs.</summary>
    private static void PinEnding(GameSaveManager __instance, BattleResult __0)
    {
        try
        {
            var save = __instance.GetGameSave();

            if (save == null || save._EndlessActive_k__BackingField || HostFile(save) is not { } file) return;

            var ending = (int)__0;

            if (!File.Exists(GameSaveManager.BuildEndingSnapshotPath(file.Save, ending))) return;

            Pin(save, new GameSnapshot.Ending(ending));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Pinning, ex);
        }
    }

    /// <summary>
    /// Notes in the friends' file that <paramref name="snapshot"/> holds the stamp <paramref name="save"/> has now, so
    /// those characters stay. A save with no friends' file has nothing to keep.
    /// </summary>
    private static void Pin(GameSaveData save, GameSnapshot snapshot)
    {
        if (HostFile(save) is not { } file || Read(file.Friends) is not { } history) return;

        Write(file.Friends, history.Pinned(snapshot, new KeptAt(file.Run, StampOf(save))));
    }

    private static void CopyIfThere(string from, string to)
    {
        if (File.Exists(from)) File.Copy(from, to, overwrite: true);
    }

    private static void ForgetBags() => _bags = null;

    // ---- Helpers ----

    private sealed record SaveFile(string Save, int Run)
    {
        public string Friends => Save + FriendsExtension;

        public string Taken => Save + TakenExtension;
    }

    /// <summary>
    /// The kept bags of the loaded world: the kept characters as they were when it loaded, what the host took from
    /// them since, and what was taken that the next save writes down.
    /// </summary>
    private sealed class WorldBags
    {
        private readonly IntPtr _world;
        private readonly double _titleOpenedAt;
        private readonly Dictionary<string, AgentSave> _characters = new(StringComparer.Ordinal);

        public WorldBags(IntPtr world, double titleOpenedAt, SaveFile file, int stamp)
        {
            _world = world;
            _titleOpenedAt = titleOpenedAt;
            File = file;
            Stamp = stamp;
            Unsaved = new TakenNotes(file.Run);

            // Read once, before anything is taken: every take counts places in these copies, and every save takes the
            // same places out of them again, so the file changing under them never moves an item.
            Originals = Read(file.Friends)?.For(file.Run, stamp) ?? new Dictionary<string, byte[]>();
        }

        public SaveFile File { get; }

        /// <summary>
        /// The stamp the loaded save has now. A save here moves it on. When the game goes back to an earlier day in the
        /// same world, the stamp goes back too, so these bags no longer count.
        /// </summary>
        public int Stamp { get; set; }

        public IReadOnlyDictionary<string, byte[]> Originals { get; }

        public BagTakes Takes { get; } = new();

        public TakenNotes Unsaved { get; }

        public bool IsFor(IntPtr world, double titleOpenedAt, SaveFile file, int stamp) =>
            world == _world && titleOpenedAt == _titleOpenedAt && file == File && stamp == Stamp;

        /// <summary>The kept character for <paramref name="name"/> as the file had it, read the first time it is asked for.</summary>
        public AgentSave? Character(string name)
        {
            if (_characters.TryGetValue(name, out var save)) return save;
            if (!Originals.TryGetValue(name, out var bytes) || Deserialize(bytes) is not { } read) return null;

            return _characters[name] = read;
        }
    }

    /// <summary>The kept bags of the world being played, starting fresh in a new world, run or save.</summary>
    private static WorldBags? CurrentBags()
    {
        var world = Game.WorldPointer;
        var save = GameSingleton.Existing<GameSaveManager>()?.GetGameSave();

        if (world == IntPtr.Zero || HostFile(save) is not { } file) return null;

        var stamp = StampOf(save);

        if (_bags is { } bags && bags.IsFor(world, Saves.TitleOpenedAt, file, stamp)) return bags;

        return _bags = new WorldBags(world, Saves.TitleOpenedAt, file, stamp);
    }

    /// <summary>
    /// The stamp in <paramref name="save"/>, which matches the stamp in the friends' file written with it. A save from
    /// before stamps, or one without its run data, has none.
    /// </summary>
    private static int StampOf(GameSaveData? save) =>
        save?.CurSave?.GameCounterDict is { } counters && counters.ContainsKey(StampKey) ? counters[StampKey] : KeptFriends.NoStamp;

    /// <summary>Puts a new stamp in <paramref name="save"/>, different from <paramref name="last"/>, and gives it.</summary>
    private static int NewStamp(GameSaveData save, int last)
    {
        if (save.CurSave is not { } run) return KeptFriends.NoStamp;

        var counters = run.GameCounterDict ??= new GameCounters();
        var stamp = KeptFriends.NextStamp(last, () => System.Random.Shared.Next());

        counters[StampKey] = stamp;

        return stamp;
    }

    /// <summary>
    /// Puts each friend's kept character, minus what the host took, in <paramref name="kept"/>, for friends who aren't in
    /// the world. Gives how many characters lost items.
    /// </summary>
    private static int LeaveOutTaken(WorldBags bags, Dictionary<string, byte[]> kept, IReadOnlyDictionary<string, InWorld> inWorld)
    {
        var emptied = 0;

        foreach (var (name, original) in bags.Originals)
        {
            if (!bags.Takes.HasTaken(name) || inWorld.ContainsKey(name) || Without(original, bags.Takes, name) is not { } left) continue;

            kept[name] = left;
            emptied++;
        }

        return emptied;
    }

    /// <summary>
    /// A copy of a kept character with what was taken gone from its bag: an item taken whole is removed, and one taken
    /// in part keeps what is left.
    /// </summary>
    private static byte[]? Without(byte[] original, BagTakes takes, string name)
    {
        if (Deserialize(original) is not { _ItemList_k__BackingField: { } bag } save) return null;

        // From the end, so removing an item doesn't move the ones still to check.
        for (var i = bag.Count - 1; i >= 0; i--)
        {
            if (bag[i] is not { } item) continue;

            var left = takes.Left(name, i, item._ItemCount_k__BackingField);

            if (left == item._ItemCount_k__BackingField) continue;

            if (left == 0) bag.RemoveAt(i);
            else item._ItemCount_k__BackingField = left;
        }

        var bytes = MemoryPackToolsExpand.SerializeObject<AgentSave>(save);

        return bytes == null ? null : bytes.AsSpan().ToArray();
    }

    /// <summary>
    /// After a save moved the stamp from <paramref name="was"/> to <paramref name="next"/>: adds this world's new notes
    /// to the notes file with the new stamp, and notes the move, so notes saved before stay told after it. They are
    /// written only with a save, like the takes they tell of.
    /// </summary>
    private static void SaveNotes(SaveFile file, WorldBags? bags, int was, int next)
    {
        var added = bags?.Unsaved.TakeAll() ?? Array.Empty<(string Name, TakenNote Note)>();

        if (added.Count == 0 && !File.Exists(file.Taken)) return;

        var notes = ReadNotes(file);

        notes.Saved(was, next, added);
        WriteNotes(file, notes);
    }

    /// <summary>Writes the notes file, or deletes it once every note is told, so the file is there only while one waits.</summary>
    private static void WriteNotes(SaveFile file, TakenNotes notes)
    {
        if (notes.IsEmpty) File.Delete(file.Taken);
        else WriteWhole(file.Taken, notes.Encode());
    }

    private static TakenNotes ReadNotes(SaveFile file)
    {
        if (!File.Exists(file.Taken)) return new TakenNotes(file.Run);

        var bytes = File.ReadAllBytes(file.Taken);

        if (!TakenNotes.CanRead(bytes)) KeepBadCopy(file.Taken, "the notes in it");

        return TakenNotes.Decode(bytes, file.Run);
    }

    private static AgentSave? Deserialize(byte[] bytes) => MemoryPackToolsExpand.DeserializeObject<AgentSave>(new Il2CppStructArray<byte>(bytes));

    /// <summary>
    /// The friends' file for <paramref name="save"/>, or null for a friend's copy of the host's save, which only the
    /// host keeps characters for.
    /// </summary>
    private static SaveFile? HostFile(GameSaveData? save)
    {
        var fileName = save?.FileName;

        if (save == null || string.IsNullOrEmpty(fileName) || fileName == Saves.JoinedFile) return null;

        return new SaveFile(TemporaryFile.GetFilePath(fileName), save._TurnIndex_k__BackingField);
    }

    /// <summary>One character saved with its bag, or null when it isn't in the world right now.</summary>
    private static InWorld? Snapshot(AgentManager agents, ItemManager items, long id)
    {
        // A dead friend's body is taken out of the world after a few seconds. It is still dead, so the old copy in the
        // file must not bring it back on the next load.
        if (Bodies.WasRemoved(id)) return new InWorld.Dead();
        if (agents.GetAgent(id)?.TryCast<LeadingRole>() is not { } role) return null;
        if (role.IsDead) return new InWorld.Dead();

        var save = new AgentSave();
        var holder = new SaveChildData();
        var chapter = new AgentSaves();
        var chapters = new AgentSavesByChapter();

        role.SaveGame(save);
        chapter.Add(save);
        chapters.Add(OnlyChapter, chapter);
        holder._ChapterAgentMap_k__BackingField = chapters;

        // The game saves bag items apart from the characters, for each character in the holder it is given. This
        // holder has just the one, so only that character's bag is filled in, and nothing else in the game changes.
        items.SaveGame(holder, OnlyChapter);

        var bytes = MemoryPackToolsExpand.SerializeObject<AgentSave>(save);

        return bytes == null ? null : new InWorld.Alive(bytes.AsSpan().ToArray());
    }

    /// <summary>
    /// Puts a saved bag back the way the game does when it loads a save, less what the host took from it. Gives how
    /// many items went in.
    /// </summary>
    private static int AddBag(ItemManager items, long owner, AgentSave save, BagTakes takes, string name)
    {
        if (save._ItemList_k__BackingField is not { } bag) return 0;

        var added = 0;

        for (var i = 0; i < bag.Count; i++)
        {
            if (bag[i] is not { } item) continue;

            var count = takes.Left(name, i, item._ItemCount_k__BackingField);

            if (count > 0 && Add(items, owner, item, count)) added++;
        }

        items.SyncSingleBag(owner);

        return added;
    }

    private static bool Add(ItemManager items, long owner, ItemSave item, int count)
    {
        if (item._BagPos_k__BackingField is not { Length: >= 2 } spot) return false;

        var scale = item._TimeScale_k__BackingField > 0 ? item._TimeScale_k__BackingField : 1f;
        var timeLeft = scale == 1f ? item._TimeLeft_k__BackingField : Mathf.RoundToInt(item._TimeLeft_k__BackingField / scale);
        var added = items.AddItem(owner, item._ItemConfigId_k__BackingField, count, item._StartTime_k__BackingField, timeLeft,
            new Vector2Int(spot[0], spot[1]), useTimes: item._UseTimes_k__BackingField, skipBagPos: false, timeScale: scale,
            instanceVD: item._InstanceVD_k__BackingField, instanceEffectEnd: item._InstanceEffectEnd_k__BackingField,
            maxUseTimes: item._MaxUseTimes_k__BackingField, instanceBurnValue: item._InstanceBurnValue_k__BackingField,
            polluted: item._Polluted_k__BackingField, isMapPreset: item._IsMapPreset_k__BackingField, noPackage: item._NoPackage_k__BackingField,
            instanceWeight: item._InstanceWeight_k__BackingField, animalState: item._AnimalState_k__BackingField,
            soaked: item._Soaked_k__BackingField, originalTimeLeft: item._OriginalTimeLeft_k__BackingField,
            plannedLoadPos: new Il2CppSystem.Nullable<Vector2Int>(), ownStack: item._Locked_k__BackingField);

        return added != null;
    }

    /// <summary>
    /// Adds <paramref name="count"/> of a saved item to <paramref name="owner"/>'s bag, on stacks already there or in
    /// free spots. True when all of it went in. False can still mean some went in: the game keeps what it put on
    /// stacks and in earlier spots when the rest has nowhere to go.
    /// </summary>
    private static bool AddWherever(ItemManager items, long owner, ItemSave item, int count)
    {
        var scale = item._TimeScale_k__BackingField > 0 ? item._TimeScale_k__BackingField : 1f;
        var timeLeft = scale == 1f ? item._TimeLeft_k__BackingField : Mathf.RoundToInt(item._TimeLeft_k__BackingField / scale);

        return items.TryAddItemToBag(owner, item._ItemConfigId_k__BackingField, count, item._StartTime_k__BackingField, timeLeft,
            item._UseTimes_k__BackingField, scale, null, item._MaxUseTimes_k__BackingField, item._InstanceVD_k__BackingField,
            item._InstanceEffectEnd_k__BackingField, item._OriginalTimeLeft_k__BackingField, item._InstanceBurnValue_k__BackingField,
            item._Polluted_k__BackingField, item._IsMapPreset_k__BackingField, item._NoPackage_k__BackingField, false, item._InstanceWeight_k__BackingField,
            item._AnimalState_k__BackingField, item._Soaked_k__BackingField);
    }

    private static KeptHistory? Read(string path)
    {
        if (!File.Exists(path)) return null;
        if (KeptFriends.Decode(File.ReadAllBytes(path)) is { } kept) return kept;

        KeepBadCopy(path, "the characters kept in it");

        return null;
    }

    /// <summary>
    /// Copies a file that can't be read to one beside it, since the next save writes a new one without
    /// <paramref name="lost"/>.
    /// </summary>
    private static void KeepBadCopy(string path, string lost)
    {
        var name = Path.GetFileName(path);

        try
        {
            File.Copy(path, path + BadExtension, overwrite: true);
            _log($"Couldn't read {name}, so it was copied to {name}{BadExtension}. The next save writes a new one without {lost}");
        }
        catch (Exception ex)
        {
            _log($"Couldn't read {name}, and couldn't copy it either: {ex.Message}");
        }
    }

    private static void Write(string path, KeptHistory history) => WriteWhole(path, KeptFriends.Encode(history));

    /// <summary>Writes the whole file next to the old one first, so a crash part way never leaves half a file.</summary>
    private static void WriteWhole(string path, byte[] bytes)
    {
        var next = path + ".new";

        File.WriteAllBytes(next, bytes);
        File.Move(next, path, overwrite: true);
    }
}

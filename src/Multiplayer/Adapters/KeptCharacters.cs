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

namespace Multiplayer.Adapters;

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

    /// <summary>The chapter number used to save one character by itself. Any number works; the two calls only need the same one.</summary>
    private const int OnlyChapter = 0;

    private const string Keeping = "keeping friends' characters with the host's save";
    private const string Deleting = "deleting the friends' file of a deleted save";
    private const string Telling = "reading what the host took from a friend's bag";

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

        var count = AddBag(items, made.InstanceId, save, bags.Takes.Taken(name));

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

    /// <summary>What is left in <paramref name="name"/>'s kept bag, each item with its place in the kept character.</summary>
    public static IReadOnlyList<(int Index, ItemSave Item)> KeptBag(string name)
    {
        var left = new List<(int, ItemSave)>();

        if (CurrentBags() is not { } bags || bags.Character(name)?._ItemList_k__BackingField is not { } bag) return left;

        for (var i = 0; i < bag.Count; i++)
        {
            if (bag[i] is { _ItemCount_k__BackingField: > 0 } item && !bags.Takes.IsTaken(name, i)) left.Add((i, item));
        }

        return left;
    }

    /// <summary>
    /// Moves the item at <paramref name="index"/> in <paramref name="name"/>'s kept bag into <paramref name="target"/>'s
    /// bag, all of it or none. Null when it isn't there any more or doesn't fit.
    /// </summary>
    public static TakenItem? TakeKept(ItemManager items, string name, int index, long target)
    {
        if (CurrentBags() is not { } bags || bags.Takes.IsTaken(name, index)) return null;
        if (bags.Character(name)?._ItemList_k__BackingField is not { } bag || index < 0 || index >= bag.Count) return null;
        if (bag[index] is not { _ItemCount_k__BackingField: > 0 } item || !AddWherever(items, target, item)) return null;

        var taken = new TakenItem(item._ItemConfigId_k__BackingField, item._ItemCount_k__BackingField);

        bags.Takes.Take(name, index);
        bags.Unsaved.Add(name, new[] { taken });

        return taken;
    }

    /// <summary>Notes items taken from <paramref name="name"/> while they weren't playing, for the next time they join.</summary>
    public static void Note(string name, IEnumerable<TakenItem> items) => CurrentBags()?.Unsaved.Add(name, items);

    /// <summary>
    /// Everything taken from <paramref name="name"/> that they haven't been told about, in this world and in saves before
    /// it, which then counts as told.
    /// </summary>
    public static IReadOnlyList<TakenItem> TakeNotes(string name)
    {
        if (CurrentBags() is not { } bags) return Array.Empty<TakenItem>();

        var told = new TakenNotes(bags.File.Run);

        told.Add(name, bags.Unsaved.Take(name));

        try
        {
            var saved = ReadNotes(bags.File);
            var fromSaves = saved.Take(name);

            if (fromSaves.Count > 0)
            {
                told.Add(name, fromSaves);
                WriteWhole(bags.File.Taken, saved.Encode());
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Telling, ex);
        }

        return told.Take(name);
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

            var names = Bodies.Names;
            var bags = _bags is { } current && current.IsFor(Game.WorldPointer, Saves.TitleOpenedAt, file) ? current : null;

            if (names.Count == 0 && bags == null) return;
            if (__instance._AgentManager is not { } agents || __instance._ItemManager is not { } items) return;

            var inWorld = new Dictionary<string, InWorld>(StringComparer.Ordinal);

            foreach (var (name, id) in names)
            {
                if (Snapshot(agents, items, id) is { } character) inWorld[name] = character;
            }

            var kept = new Dictionary<string, byte[]>(Read(file.Friends)?.For(file.Run) ?? new Dictionary<string, byte[]>(), StringComparer.Ordinal);
            var emptied = bags == null ? 0 : LeaveOutTaken(bags, kept, inWorld);

            if (inWorld.Count > 0 || emptied > 0) Write(file.Friends, new Kept(file.Run, KeptFriends.Merge(kept, inWorld)));
            if (bags != null) SaveNotes(bags);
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
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Deleting, ex);
        }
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

        public WorldBags(IntPtr world, double titleOpenedAt, SaveFile file)
        {
            _world = world;
            _titleOpenedAt = titleOpenedAt;
            File = file;
            Unsaved = new TakenNotes(file.Run);

            // Read once, before anything is taken: every take counts places in these copies, and every save takes the
            // same places out of them again, so the file changing under them never moves an item.
            Originals = Read(file.Friends)?.For(file.Run) ?? new Dictionary<string, byte[]>();
        }

        public SaveFile File { get; }

        public IReadOnlyDictionary<string, byte[]> Originals { get; }

        public BagTakes Takes { get; } = new();

        public TakenNotes Unsaved { get; }

        public bool IsFor(IntPtr world, double titleOpenedAt, SaveFile file) => world == _world && titleOpenedAt == _titleOpenedAt && file == File;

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

        if (world == IntPtr.Zero || HostFile(GameSingleton.Existing<GameSaveManager>()?.GetGameSave()) is not { } file) return null;
        if (_bags is { } bags && bags.IsFor(world, Saves.TitleOpenedAt, file)) return bags;

        return _bags = new WorldBags(world, Saves.TitleOpenedAt, file);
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
            var taken = bags.Takes.Taken(name);

            if (taken.Count == 0 || inWorld.ContainsKey(name) || Without(original, taken) is not { } left) continue;

            kept[name] = left;
            emptied++;
        }

        return emptied;
    }

    /// <summary>A copy of a kept character with the items at <paramref name="taken"/> gone from its bag.</summary>
    private static byte[]? Without(byte[] original, IReadOnlySet<int> taken)
    {
        if (Deserialize(original) is not { _ItemList_k__BackingField: { } bag } save) return null;

        foreach (var index in taken.Where(index => index < bag.Count).OrderByDescending(index => index)) bag.RemoveAt(index);

        var bytes = MemoryPackToolsExpand.SerializeObject<AgentSave>(save);

        return bytes == null ? null : bytes.AsSpan().ToArray();
    }

    /// <summary>Adds this world's notes to the notes file. They are written only with a save, like the takes they tell of.</summary>
    private static void SaveNotes(WorldBags bags)
    {
        var names = bags.Unsaved.Names.ToList();

        if (names.Count == 0) return;

        var notes = ReadNotes(bags.File);

        foreach (var name in names) notes.Add(name, bags.Unsaved.Take(name));

        WriteWhole(bags.File.Taken, notes.Encode());
    }

    private static TakenNotes ReadNotes(SaveFile file) =>
        File.Exists(file.Taken) ? TakenNotes.Decode(File.ReadAllBytes(file.Taken), file.Run) : new TakenNotes(file.Run);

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
    /// Puts a saved bag back the way the game does when it loads a save, less the places in <paramref name="taken"/>.
    /// Gives how many items went in.
    /// </summary>
    private static int AddBag(ItemManager items, long owner, AgentSave save, IReadOnlySet<int> taken)
    {
        if (save._ItemList_k__BackingField is not { } bag) return 0;

        var added = 0;

        for (var i = 0; i < bag.Count; i++)
        {
            if (!taken.Contains(i) && bag[i] is { _ItemCount_k__BackingField: > 0 } item && Add(items, owner, item)) added++;
        }

        items.SyncSingleBag(owner);

        return added;
    }

    private static bool Add(ItemManager items, long owner, ItemSave item)
    {
        if (item._BagPos_k__BackingField is not { Length: >= 2 } spot) return false;

        var scale = item._TimeScale_k__BackingField > 0 ? item._TimeScale_k__BackingField : 1f;
        var timeLeft = scale == 1f ? item._TimeLeft_k__BackingField : Mathf.RoundToInt(item._TimeLeft_k__BackingField / scale);
        var added = items.AddItem(owner, item._ItemConfigId_k__BackingField, item._ItemCount_k__BackingField, item._StartTime_k__BackingField, timeLeft,
            new Vector2Int(spot[0], spot[1]), useTimes: item._UseTimes_k__BackingField, skipBagPos: false, timeScale: scale,
            instanceVD: item._InstanceVD_k__BackingField, instanceEffectEnd: item._InstanceEffectEnd_k__BackingField,
            maxUseTimes: item._MaxUseTimes_k__BackingField, instanceBurnValue: item._InstanceBurnValue_k__BackingField,
            polluted: item._Polluted_k__BackingField, isMapPreset: item._IsMapPreset_k__BackingField, noPackage: item._NoPackage_k__BackingField,
            instanceWeight: item._InstanceWeight_k__BackingField);

        if (added == null) return false;

        added._OriginalTimeLeft_k__BackingField = item._OriginalTimeLeft_k__BackingField;

        return true;
    }

    /// <summary>Adds a saved item to any free spot in <paramref name="owner"/>'s bag, the whole stack or nothing.</summary>
    private static bool AddWherever(ItemManager items, long owner, ItemSave item)
    {
        var scale = item._TimeScale_k__BackingField > 0 ? item._TimeScale_k__BackingField : 1f;
        var timeLeft = scale == 1f ? item._TimeLeft_k__BackingField : Mathf.RoundToInt(item._TimeLeft_k__BackingField / scale);

        return items.TryAddItemToBag(owner, item._ItemConfigId_k__BackingField, item._ItemCount_k__BackingField, item._StartTime_k__BackingField, timeLeft,
            item._UseTimes_k__BackingField, scale, null, item._MaxUseTimes_k__BackingField, item._InstanceVD_k__BackingField,
            item._InstanceEffectEnd_k__BackingField, item._OriginalTimeLeft_k__BackingField, item._InstanceBurnValue_k__BackingField,
            item._Polluted_k__BackingField, item._IsMapPreset_k__BackingField, item._NoPackage_k__BackingField, false, item._InstanceWeight_k__BackingField);
    }

    private static Kept? Read(string path)
    {
        if (!File.Exists(path)) return null;
        if (KeptFriends.Decode(File.ReadAllBytes(path)) is { } kept) return kept;

        KeepBadCopy(path);

        return null;
    }

    /// <summary>
    /// Copies a friends' file that can't be read to one beside it, since the next save writes a new one without the
    /// characters kept in it.
    /// </summary>
    private static void KeepBadCopy(string path)
    {
        var name = Path.GetFileName(path);

        try
        {
            File.Copy(path, path + BadExtension, overwrite: true);
            _log($"Couldn't read {name}, so it was copied to {name}{BadExtension}. The next save writes a new one without the characters kept in it");
        }
        catch (Exception ex)
        {
            _log($"Couldn't read {name}, and couldn't copy it either: {ex.Message}");
        }
    }

    private static void Write(string path, Kept kept) => WriteWhole(path, KeptFriends.Encode(kept));

    /// <summary>Writes the whole file next to the old one first, so a crash part way never leaves half a file.</summary>
    private static void WriteWhole(string path, byte[] bytes)
    {
        var next = path + ".new";

        File.WriteAllBytes(next, bytes);
        File.Move(next, path, overwrite: true);
    }
}

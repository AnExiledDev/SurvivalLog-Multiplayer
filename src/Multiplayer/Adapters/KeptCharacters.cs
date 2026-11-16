using System;
using System.Collections.Generic;
using System.IO;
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
/// </summary>
internal static class KeptCharacters
{
    private const string Extension = ".friends";

    /// <summary>The chapter number used to save one character by itself. Any number works; the two calls only need the same one.</summary>
    private const int OnlyChapter = 0;

    private const string Keeping = "keeping friends' characters with the host's save";
    private const string Deleting = "deleting the friends' file of a deleted save";

    private static PatchKit? _hooks;
    private static Action<string> _log = _ => { };

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        hooks.Patch(typeof(KeptCharacters), typeof(BattleLogicWorld), nameof(BattleLogicWorld.SaveGame), new[] { typeof(GameSaveData) },
            postfix: nameof(KeepWithSave), done: "hooked BattleLogicWorld.SaveGame",
            consequence: "friends' characters and bags won't be there after the host loads the run again");
        hooks.Patch(typeof(KeptCharacters), typeof(GameSaveManager), nameof(GameSaveManager.DeleteGameSave), new[] { typeof(string) },
            postfix: nameof(DeleteWithSave), done: "hooked GameSaveManager.DeleteGameSave", consequence: "deleting a save leaves its friends' file behind");
    }

    /// <summary>
    /// Makes the character kept for <paramref name="name"/> in the host's run, bag and all, where its save put it. Null
    /// when no character is kept for that name, so the friend gets a new one.
    /// </summary>
    public static LeadingRole? Restore(AgentManager agents, string name, int map, Vector3 birth, Quaternion facing, WorldStateType state)
    {
        var file = HostFile(GameSingleton.Existing<GameSaveManager>()?.GetGameSave());
        var kept = file == null ? null : Read(file.Path)?.For(file.Run);

        if (kept == null || !kept.TryGetValue(name, out var bytes) || Game.World?._ItemManager is not { } items) return null;

        var save = MemoryPackToolsExpand.DeserializeObject<AgentSave>(new Il2CppStructArray<byte>(bytes));

        if (save == null)
        {
            _log($"The character kept for {name} can't be read, so they get a new one");

            return null;
        }

        var made = Bodies.Create(agents, save._AgentConfigId_k__BackingField, map, birth, facing, state);

        if (made == null) return null;

        Game.LoadOnto(made, save);

        var count = AddBag(items, made.InstanceId, save);

        _log($"{name} gets back their character from the last save as {made.InstanceId}, with {count} items in the bag");

        return made;
    }

    // ---- Hooks ----

    /// <summary>After the host's world saved, writes every friend's character in it, bag included, over its old copy.</summary>
    private static void KeepWithSave(BattleLogicWorld __instance, GameSaveData gameSave)
    {
        try
        {
            var names = Bodies.Names;

            if (names.Count == 0 || HostFile(gameSave) is not { } file) return;
            if (__instance._AgentManager is not { } agents || __instance._ItemManager is not { } items) return;

            var inWorld = new Dictionary<string, InWorld>(StringComparer.Ordinal);

            foreach (var (name, id) in names)
            {
                if (Snapshot(agents, items, id) is { } character) inWorld[name] = character;
            }

            var kept = Read(file.Path)?.For(file.Run) ?? new Dictionary<string, byte[]>();

            Write(file.Path, new Kept(file.Run, KeptFriends.Merge(kept, inWorld)));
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

            File.Delete(save + Extension);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Deleting, ex);
        }
    }

    // ---- Helpers ----

    private sealed record SaveFile(string Path, int Run);

    /// <summary>
    /// The friends' file for <paramref name="save"/>, or null for a friend's copy of the host's save, which only the
    /// host keeps characters for.
    /// </summary>
    private static SaveFile? HostFile(GameSaveData? save)
    {
        var fileName = save?.FileName;

        if (save == null || string.IsNullOrEmpty(fileName) || fileName == Saves.JoinedFile) return null;

        return new SaveFile(TemporaryFile.GetFilePath(fileName) + Extension, save._TurnIndex_k__BackingField);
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

    /// <summary>Puts a saved bag back the way the game does when it loads a save. Gives how many items went in.</summary>
    private static int AddBag(ItemManager items, long owner, AgentSave save)
    {
        if (save._ItemList_k__BackingField is not { } bag) return 0;

        var added = 0;

        foreach (var item in bag)
        {
            if (item != null && item._ItemCount_k__BackingField > 0 && Add(items, owner, item)) added++;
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

    private static Kept? Read(string path) => File.Exists(path) ? KeptFriends.Decode(File.ReadAllBytes(path)) : null;

    /// <summary>Writes the whole file next to the old one first, so a crash part way never leaves half a file.</summary>
    private static void Write(string path, Kept kept)
    {
        var next = path + ".new";

        File.WriteAllBytes(next, KeptFriends.Encode(kept));
        File.Move(next, path, overwrite: true);
    }
}

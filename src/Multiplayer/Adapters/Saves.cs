using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Multiplayer.Adapters;

/// <summary>
/// Getting the host's save to a friend. The host saves and sends the bytes; the friend's game writes them to a separate
/// file and opens it the way Continue opens a save. Every call catches its errors and says why in its answer or the log.
/// </summary>
internal static class Saves
{
    /// <summary>
    /// The file a friend plays the host's save from. A save stores its file name inside it, and the game writes autosaves
    /// and snapshots under that name, so the copy is renamed to this before it opens: nothing the game writes while
    /// joined can land on one of the friend's saves. It never shows in the friend's save list or becomes their
    /// Continue, since only a new game or loading from the menu sets that.
    /// </summary>
    public const string JoinedFile = "Multiplayer.bytes";

    /// <summary>What a call gives while the save manager hasn't loaded yet, which it does a moment after the mod.</summary>
    public const string NoManager = "the save manager isn't loaded";

    private static GameSaveManager? Manager => GameSingleton.Existing<GameSaveManager>();

    /// <summary>True when the mod can tell the title screen opened, which a friend needs to follow the host.</summary>
    public static bool IsTitleWatched { get; private set; }

    /// <summary>When the title screen last opened, in <see cref="Clock"/> seconds.</summary>
    public static double TitleOpenedAt { get; private set; } = double.NegativeInfinity;

    public static void Apply(PatchKit hooks) =>
        IsTitleWatched = hooks.Patch(typeof(Saves), typeof(Ac_MainUI_Open), nameof(Ac_MainUI_Open.SendAction), new[] { typeof(string) },
            postfix: nameof(TitleOpened), done: "hooked Ac_MainUI_Open.SendAction",
            consequence: "friends don't follow the host on trips or to another save, and join again by hand");

    // Leaving a run for the title ends with this, once the title screen is up.
    private static void TitleOpened() => TitleOpenedAt = Clock.Now;

    /// <summary>Leaves the loaded run for the title screen, the way the menu's Save and exit does. Gives null when it started, or why not.</summary>
    public static string? GoToTitle()
    {
        var entrance = GameSingleton.Existing<MainAction>()?.Entrance;

        if (entrance == null) return "the game can't leave the run yet";

        try
        {
            entrance.BattleToMain();
            return null;
        }
        catch (Exception e)
        {
            return $"the game can't leave the run: {e.Message}";
        }
    }

    /// <summary>True when the run loaded here is the copy of the host's save, false when it's another, null when the game can't say.</summary>
    public static bool? IsHostCopyLoaded()
    {
        try
        {
            if (Manager is not { IsInBattle: true } manager) return false;

            return manager.GetGameSave()?.FileName == JoinedFile;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// The host's run saved now, as bytes, or null when no run is loaded or the game isn't saving right now. It saves
    /// the host's file too, the same way quitting to the menu does.
    /// </summary>
    public static byte[]? HostSave(Action<string> log)
    {
        var manager = Manager;

        if (manager == null || !manager.IsInBattle)
        {
            log("Can't send the save: no run is loaded");
            return null;
        }

        try
        {
            // When the host dies or a round starts over, the game saves the day it goes back to, but the world stays as
            // it was until that day loads. It turns saving off for that stretch, so a save here would write the old
            // world over the one it goes back to. Quitting to the menu asks the game the same thing first.
            if (!manager.IsWorldSafeToPersist("Multiplayer"))
            {
                log("Can't send the save: the game isn't saving right now, since it's going back to an earlier day");
                return null;
            }

            manager.SaveGame();

            var save = manager.GetGameSave();
            var bytes = save == null ? null : MemoryPackToolsExpand.SerializeObject<GameSaveData>(save);

            if (bytes == null) log("Can't send the save: the game gave no save");

            return bytes?.AsSpan().ToArray();
        }
        catch (Exception e)
        {
            log($"Can't send the save: {e.Message}");
            return null;
        }
    }

    /// <summary>Opens the host's save from the title screen. Gives null when the game started loading it, or why not.</summary>
    public static string? PlayHostSave(byte[] bytes)
    {
        var manager = Manager;

        if (manager == null) return NoManager;
        if (manager.IsInBattle) return "a run is already loaded";

        var entrance = GameSingleton.Existing<MainAction>()?.Entrance;

        if (entrance == null) return "the game can't start a run yet";

        try
        {
            var save = MemoryPackToolsExpand.DeserializeObject<GameSaveData>(new Il2CppStructArray<byte>(bytes));

            if (save == null) return "the game can't read the host's save";

            save.FileName = JoinedFile;
            TemporaryFile.WritFile(TemporaryFile.GetFilePath(JoinedFile), MemoryPackToolsExpand.SerializeObject<GameSaveData>(save), false);

            // What the menu's Continue does, except setting the last played save, so the friend's Continue stays theirs.
            Ac_MainUI_Close.SendAction();
            entrance.EnterBattle(JoinedFile, true, false, true, false, 0, false);

            return null;
        }
        catch (Exception e)
        {
            return $"the host's save can't be opened here: {e.Message}";
        }
    }

    /// <summary>
    /// Deletes the copy of the host's save and every file the game made for it, once the friend is back at the title
    /// screen. Also clears one left behind by a crash. Gives null when it's gone, or why not.
    /// </summary>
    public static string? ForgetHostSave()
    {
        var manager = Manager;

        if (manager == null) return NoManager;

        try
        {
            var path = TemporaryFile.GetFilePath(JoinedFile);

            if (IsOnSaveList(manager)) return DeleteListed(manager);

            // The game's delete also writes the whole save list file, which holds the codex, endings and unlocks too.
            // A second copy of the game on the same PC shares that file and only reads it at startup, so writing it here
            // would undo what the host's copy saved since then. Deleting the files alone writes nothing else. This runs
            // even when the copy itself is gone, since its backup, snapshots and round files can still be there, and
            // the game's file delete skips the copy when it's missing and deletes those anyway.
            TemporaryFile.DeleteFile(path);

            return null;
        }
        catch (Exception e)
        {
            return $"it can't be deleted: {e.Message}";
        }
    }

    private static bool IsOnSaveList(GameSaveManager manager)
    {
        if (manager.historyData?.HistoryList is not { } list) return false;

        foreach (var entry in list)
        {
            if (entry?.FileName == JoinedFile) return true;
        }

        return false;
    }

    /// <summary>The game's delete, which also takes the copy off the save list, for when a snapshot put it there.</summary>
    private static string? DeleteListed(GameSaveManager manager)
    {
        var deleted = manager.DeleteGameSave(JoinedFile);

        return deleted.Item1 ? null : $"the game kept it: {deleted.Item2}";
    }
}

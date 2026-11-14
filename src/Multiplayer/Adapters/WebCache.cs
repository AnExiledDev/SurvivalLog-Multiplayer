using System;
using System.Diagnostics;
using System.IO;
using Multiplayer.Core;
using UnityEngine;
using Vuplex.WebView;

namespace Multiplayer.Adapters;

/// <summary>
/// Gives this copy of the game its own Chromium folder when another copy is running on the same PC, so a second copy for
/// testing gets its menus. The game never picks a folder, so Vuplex puts every copy in the same one. This has to run
/// before the game starts Chromium, so the plugin calls it first thing.
/// </summary>
internal static class WebCache
{
    public static void UseOwnFolderIfShared(Action<string> log)
    {
        try
        {
            var root = Path.Combine(Application.persistentDataPath, "Vuplex.WebView");
            var others = OtherCopies();

            if (!WebCacheFolder.NeedsOwn(root, others > 0, InUse))
                return;

            var folder = WebCacheFolder.FreeNumbered(root, InUse);
            if (folder == null)
            {
                log($"Every web page folder in {root} is in use, so this copy of the game may have no menus");
                return;
            }

            StandaloneWebView.SetCachePath(folder);
            log(others > 0
                ? $"Another copy of the game is running, so this one keeps its web pages in {folder}"
                : $"Another program is using the usual web page folder, so this copy keeps its web pages in {folder}");
        }
        catch (Exception ex)
        {
            log($"Couldn't give this copy of the game its own web page folder: {ex.Message}");
        }
    }

    private static int OtherCopies()
    {
        using var self = Process.GetCurrentProcess();
        var others = 0;

        foreach (var copy in Process.GetProcessesByName(self.ProcessName))
        {
            if (copy.Id != self.Id)
                others++;

            copy.Dispose();
        }

        return others;
    }

    /// <summary>
    /// Chromium keeps a file named lockfile open in its folder while it runs, and Windows deletes the file when Chromium
    /// closes. If the file opens anyway, nothing holds it and the folder is free.
    /// </summary>
    private static bool InUse(string folder)
    {
        var lockFile = Path.Combine(folder, "lockfile");
        if (!File.Exists(lockFile))
            return false;

        try
        {
            using var _ = new FileStream(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}

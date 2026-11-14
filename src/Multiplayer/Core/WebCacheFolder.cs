using System;
using System.IO;

namespace Multiplayer.Core;

/// <summary>
/// Picks the folder where this copy's Chromium keeps its files. Chromium lets one program use a folder at a time. A
/// second copy of the game on the same PC that starts Chromium on the shared folder sees it quit at once and gets no
/// menus, so a second copy takes a numbered folder of its own.
/// </summary>
public static class WebCacheFolder
{
    /// <summary>The folder Vuplex uses when nobody picks one, under persistentDataPath/Vuplex.WebView.</summary>
    public const string Usual = "chromium-cache";

    /// <summary>The highest folder number tried, more copies than anyone runs on one PC.</summary>
    public const int HighestNumber = 8;

    /// <summary>
    /// True when this copy needs its own folder: another copy is running (its Chromium may not have started yet), or
    /// something already holds the usual folder.
    /// </summary>
    public static bool NeedsOwn(string root, bool anotherCopyRuns, Func<string, bool> inUse) =>
        anotherCopyRuns || inUse(Path.Combine(root, Usual));

    /// <summary>The first numbered folder nobody holds, from 2 up, or null when every one is taken.</summary>
    public static string? FreeNumbered(string root, Func<string, bool> inUse)
    {
        for (var number = 2; number <= HighestNumber; number++)
        {
            var folder = Path.Combine(root, $"{Usual}-{number}");
            if (!inUse(folder))
                return folder;
        }

        return null;
    }
}

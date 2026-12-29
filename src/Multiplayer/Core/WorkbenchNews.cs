namespace Multiplayer.Core;

/// <summary>Whether a finished craft belongs in the workbench window a player has open.</summary>
public static class WorkbenchNews
{
    /// <summary>
    /// The game shows every finished craft in the open workbench window, since one player only has one open. With
    /// friends, a craft from another bench would replace what the window shows and get the window stuck. Zero is no bench.
    /// </summary>
    public static bool IsForWindow(long finishedBench, long openBench) => openBench == 0 || finishedBench == openBench;
}

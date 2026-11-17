using System;
using BepInEx.Logging;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// Copies the game's warnings and errors into this mod's log. BepInEx hears them but keeps them out of its log file,
/// so when the game turns down something a friend asked for (a bag it can't open, an action it doesn't know), nothing
/// on disk would say why. BepInEx calls this on whatever thread logged, and the mod's log takes lines from any thread.
/// </summary>
internal sealed class GameMessages : ILogListener
{
    /// <summary>The name BepInEx gives the game's messages.</summary>
    private const string GameSource = "Unity";

    private const int MostLogged = 100;

    private readonly Action<string> _write;
    private readonly FirstLines _first = new(MostLogged);
    private readonly object _lock = new();

    /// <param name="write">Writes a line to the mod's file only, since the BepInEx console shows the game's messages already.</param>
    public GameMessages(Action<string> write) => _write = write;

    public LogLevel LogLevelFilter => LogLevel.Fatal | LogLevel.Error | LogLevel.Warning;

    public void LogEvent(object sender, LogEventArgs eventArgs)
    {
        try
        {
            if ((eventArgs.Level & LogLevelFilter) == 0 || eventArgs.Source?.SourceName != GameSource) return;

            var kind = (eventArgs.Level & LogLevel.Warning) != 0 ? "warning" : "error";
            string? line;

            lock (_lock) line = _first.Pass($"The game logged a {kind}: {eventArgs.Data}");

            if (line != null) _write(line);
        }
        catch (Exception)
        {
            // Logging from here could call straight back into this, so the line is dropped instead.
        }
    }

    public void Dispose()
    {
    }
}

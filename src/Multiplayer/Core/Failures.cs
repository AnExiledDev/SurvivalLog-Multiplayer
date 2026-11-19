using System;

namespace Multiplayer.Core;

/// <summary>
/// Counts how often one kind of failure happened, for a step that runs again and again, like once a frame or once for
/// each character. The first failure is logged, then only every <see cref="LogEvery"/>th, since a step that fails once
/// usually fails every time after and would fill the log. Give each kind its own, so one that fails all the time can't
/// hide a different one.
/// </summary>
public sealed class Failures
{
    public const int LogEvery = 600;

    private readonly Action<string> _log;

    public Failures(Action<string> log) => _log = log;

    public int Count { get; private set; }

    /// <param name="doing">What failed, to finish "Couldn't ...".</param>
    public void Note(string doing, Exception ex) => Add(doing, ex);

    /// <summary>The same for a failure without an exception, like a call that answered with an error.</summary>
    public void Note(string doing, string why) => Add(doing, why);

    /// <summary>Starts counting again, so the next failure is logged like the first. For a new session or run.</summary>
    public void Reset() => Count = 0;

    // Takes an object so an exception becomes text only when its line is logged.
    private void Add(string doing, object why)
    {
        Count++;

        if (Count == 1) _log($"Couldn't {doing}: {why}");
        else if (Count % LogEvery == 0) _log($"Couldn't {doing} ({Count} failures so far): {why}");
    }
}

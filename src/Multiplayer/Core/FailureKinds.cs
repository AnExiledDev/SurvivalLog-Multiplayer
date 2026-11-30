using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Counts failures by kind, for code that can fail in many ways, many times a frame. The first of each kind is logged,
/// then only every <see cref="Failures.LogEvery"/>th with its count. One count for every kind would let a failure that
/// repeats early hide a different one that starts later.
/// </summary>
public sealed class FailureKinds
{
    /// <summary>Kinds past this many share one count, so kinds made from names can't grow the table forever.</summary>
    public const int MostKinds = 64;

    private const string OtherKinds = "";

    private readonly Dictionary<string, int> _counts = new();

    /// <summary>Counts one failure of <paramref name="kind"/> and returns how many there have been, when this one should be logged.</summary>
    public int? Note(string kind)
    {
        if (!_counts.ContainsKey(kind) && _counts.Count >= MostKinds) kind = OtherKinds;

        _counts.TryGetValue(kind, out var count);
        _counts[kind] = ++count;

        return count == 1 || count % Failures.LogEvery == 0 ? count : null;
    }

    /// <summary>Starts every count again, so the next failure of each kind is logged. For a new session.</summary>
    public void Reset() => _counts.Clear();
}

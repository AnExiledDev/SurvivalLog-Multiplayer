using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// The look each character should wear, by a row of <see cref="Skins.All"/>, and the looks that failed to go on. The
/// swap itself works on the game's objects; this decides when to try one.
/// </summary>
public sealed class SkinLooks
{
    private readonly Dictionary<long, int> _wanted = new();
    private readonly HashSet<(long Body, int Row)> _failed = new();

    /// <summary>
    /// Takes new picks, a row for each character by this copy's id. False when they match the last ones, so nothing
    /// needs doing and a look that failed isn't tried again every time the picks arrive.
    /// </summary>
    public bool Take(IReadOnlyDictionary<long, int> looks)
    {
        if (IsSame(looks)) return false;

        _wanted.Clear();

        foreach (var (body, row) in looks) _wanted[body] = row;

        return true;
    }

    /// <summary>True when the look shown on <paramref name="body"/> is no longer the one picked, so it comes off.</summary>
    public bool IsStale(long body, int shownRow) => !_wanted.TryGetValue(body, out var row) || row != shownRow;

    /// <summary>False once this look failed on this character's model, until the character gets a new model.</summary>
    public bool ShouldTry(long body, int row) => !_failed.Contains((body, row));

    public void Failed(long body, int row) => _failed.Add((body, row));

    /// <summary>
    /// The game made a new model for <paramref name="body"/>. Gives the look it should wear, or null for none. A look
    /// that failed on the old model gets another try on this one.
    /// </summary>
    public int? ForNewModel(long body)
    {
        if (!_wanted.TryGetValue(body, out var row)) return null;

        _failed.Remove((body, row));

        return row;
    }

    /// <summary>Forgets the picks and the failures, so the next session starts fresh.</summary>
    public void Clear()
    {
        _wanted.Clear();
        _failed.Clear();
    }

    private bool IsSame(IReadOnlyDictionary<long, int> looks)
    {
        if (looks.Count != _wanted.Count) return false;

        foreach (var (body, row) in looks)
        {
            if (!_wanted.TryGetValue(body, out var wanted) || wanted != row) return false;
        }

        return true;
    }
}

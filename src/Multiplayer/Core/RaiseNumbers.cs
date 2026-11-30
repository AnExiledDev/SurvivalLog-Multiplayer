using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Numbers the events the game raises, so every listener of one global event gets the same number and the event is
/// sent once. Numbers are kept by key and by how many tapped listeners were running when it was raised, so a listener
/// that raises its own key again doesn't give the outer raise's later listeners the inner raise's number. A raise made
/// from inside a listener that isn't tapped still shares its depth with the outer one.
/// </summary>
public sealed class RaiseNumbers
{
    private readonly Dictionary<(int Key, int Depth), long> _ofKey = new();
    private long _last;

    /// <summary>The game is about to call the listeners of global event <paramref name="key"/>.</summary>
    public void Raised(int key, int depth) => _ofKey[(key, depth)] = ++_last;

    /// <summary>
    /// The number of the event a listener hears now. A global listener gets the number of the last raise of its key at
    /// its depth; an entity's listener gets a new number for each call.
    /// </summary>
    public long Of(int key, int depth, bool isGlobal) =>
        isGlobal && _ofKey.TryGetValue((key, depth), out var raise) ? raise : ++_last;

    public void Clear() => _ofKey.Clear();
}

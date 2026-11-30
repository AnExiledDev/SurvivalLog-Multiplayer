namespace Multiplayer.Core;

/// <summary>
/// Where the game added a listener: the event key, the entity it listens on (0 for a global one) and whether it is global.
/// A tapped listener keeps the first of these. The game makes a new delegate for every listener it adds (build
/// 1.1.22055), so this only matters if a later build adds one delegate twice.
/// </summary>
public readonly record struct ListenerRegistration(int Key, long Entity, bool IsGlobal)
{
    /// <summary>
    /// What to log when a tapped delegate is added again somewhere else, or null when it is the same place. Its calls
    /// still go out under the first key, so a friend could get the wrong event.
    /// </summary>
    public string? MovedTo(ListenerRegistration again) =>
        again == this
            ? null
            : $"a listener tapped for event {Key} on {Entity} (global {IsGlobal}) was added again for event {again.Key} on {again.Entity} (global {again.IsGlobal}), and its calls still go out as the first";
}

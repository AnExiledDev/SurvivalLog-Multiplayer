using System;

namespace Multiplayer.Core;

/// <summary>How a move of one item out of a friend's bag went: all of it, part of it, or none.</summary>
public abstract record BagMove
{
    private BagMove() { }

    public sealed record All(int Moved) : BagMove;

    /// <summary>Some went and the rest didn't fit, so taking everything stops here.</summary>
    public sealed record Part(int Moved, int Wanted) : BagMove;

    public sealed record None : BagMove;

    /// <summary>
    /// A move out of a live bag, judged by what is left behind: <paramref name="before"/> were in the stack and
    /// <paramref name="left"/> still are. What the game says isn't trusted, since it can move some and still say no.
    /// </summary>
    public static BagMove OutOf(int before, int left) => Of(Math.Clamp(before - left, 0, Math.Max(before, 0)), before);

    /// <summary>
    /// A move out of a kept bag, judged by how much the place it went to grew. See <see cref="BagTakes.Landed"/> for
    /// why a no from the game can still mean some went in.
    /// </summary>
    public static BagMove Into(bool isAdded, int before, int after, int wanted) => Of(BagTakes.Landed(isAdded, before, after, wanted), wanted);

    private static BagMove Of(int moved, int wanted)
    {
        if (moved <= 0) return new None();
        if (moved < wanted) return new Part(moved, wanted);

        return new All(moved);
    }
}

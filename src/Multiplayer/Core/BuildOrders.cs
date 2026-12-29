using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// The slot a friend picked to move a piece of furniture to, sent just before the move goes in the queue. The game
/// keeps the slot apart from the queued move and reads it when the move runs, so the host needs it first.
/// <paramref name="Furniture"/> is the piece in the host's ids. <paramref name="IsTurned"/> is true for a Wire Mesh or a
/// Fuel Trench the friend turned with R.
/// </summary>
public sealed record PlanMove(long Furniture, string Node, bool IsTurned) : Order
{
    /// <summary>The longest slot name the host reads. The game's are short; this only stops a broken message early.</summary>
    public const int MostNodeChars = 256;
}

/// <summary>
/// The slot a friend picked for a package they are about to put in, and which way they turned it, sent just before the
/// work goes in the queue. The game keeps both apart from the queued work, like a move's slot.
/// <paramref name="Package"/> is in the host's ids.
/// </summary>
public sealed record PlanInstall(long Package, string Node, bool IsTurned) : Order;

/// <summary>
/// The defense squares a friend picked and bought. The picks are kept on the friend's copy, so they go with the buy,
/// and the host buys them from the shared wallet.
/// </summary>
public sealed record BuySlots(IReadOnlyList<string> Nodes) : Order
{
    /// <summary>The most squares one buy may hold. More makes the message unreadable.</summary>
    public const int MostNodes = 512;

    /// <summary>The longest square name the host reads.</summary>
    public const int MostNodeChars = 128;

    public bool Equals(BuySlots? other) => other is not null && Nodes.SequenceEqual(other.Nodes);

    public override int GetHashCode() => Nodes.Count;
}

/// <summary>
/// Defense squares and rings the host's world just opened, by the game's tags. A friend's copy adds the same tags, which
/// also redraws the squares on the friend's screen.
/// </summary>
public sealed record TagsAdded(IReadOnlyList<string> Tags) : Message
{
    /// <summary>The most tags one message may hold. More makes the message unreadable.</summary>
    public const int MostTags = 512;

    /// <summary>The longest tag a friend reads.</summary>
    public const int MostTagChars = 256;

    /// <summary>True for the tags that open defense squares and rings, the ones friends need to see them open.</summary>
    public static bool IsDefenseTag(string? tag) =>
        tag != null && (tag.StartsWith("TAG_TOWER_SLOT_", StringComparison.Ordinal) || tag.StartsWith("TAG_TOWER_RING_", StringComparison.Ordinal));

    public bool Equals(TagsAdded? other) => other is not null && Tags.SequenceEqual(other.Tags);

    public override int GetHashCode() => Tags.Count;
}

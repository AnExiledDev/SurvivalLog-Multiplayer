using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>Only the tags that open defense squares and rings go to friends; the host's other tags stay with the host.</summary>
public class BuildOrdersTests
{
    [Theory]
    [InlineData("TAG_TOWER_SLOT_Tower_R1_03", true)]
    [InlineData("TAG_TOWER_RING_2", true)]
    [InlineData("TAG_TOWER_SLOTS", false)]
    [InlineData("tag_tower_slot_Tower_R1_03", false)]
    [InlineData("TAG_COMPANION_MOVED_IN", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_defense_square_and_ring_tags_are_sent(string? tag, bool isSent)
    {
        Assert.Equal(isSent, TagsAdded.IsDefenseTag(tag));
    }
}

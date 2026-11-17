using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class CodeStartTests
{
    /// <summary>The first bytes of game methods Multiplayer hooks, from game build 1.1.21271.</summary>
    [Theory]
    [InlineData("48 89 5c 24 08 57 48 83 ec 20")] // BTEffectManager.RunBtNode
    [InlineData("48 89 5c 24 10 57 48 83 ec 20")] // EventDispatcher.GetSnapshotByKey
    [InlineData("48 89 5c 24 10 48 89 6c 24 20")] // BTEffectManager.UpdateNode
    public void A_game_method_nobody_hooked_is_free(string bytes)
    {
        Assert.False(CodeStart.IsHooked(Bytes(bytes)));
    }

    /// <summary>What the hook library writes over a method's start: a jump through the address in the next 8 bytes.</summary>
    [Fact]
    public void A_method_another_hook_jumps_away_from_is_hooked()
    {
        Assert.True(CodeStart.IsHooked(Bytes("ff 25 00 00 00 00 24 39 78 e8 fc 7f 00 00")));
    }

    [Fact]
    public void A_method_that_starts_with_a_near_jump_is_hooked()
    {
        Assert.True(CodeStart.IsHooked(Bytes("e9 0f 9d 5b 2c")));
    }

    /// <summary>FF with another second byte is a call or a push, which a hook doesn't write first.</summary>
    [Fact]
    public void Other_ff_instructions_are_free()
    {
        Assert.False(CodeStart.IsHooked(Bytes("ff 15 00 00 00 00")));
    }

    [Fact]
    public void Too_few_bytes_count_as_free()
    {
        Assert.False(CodeStart.IsHooked(Bytes("ff")));
    }

    private static byte[] Bytes(string hex) => hex.Split(' ').Select(b => Convert.ToByte(b, 16)).ToArray();
}

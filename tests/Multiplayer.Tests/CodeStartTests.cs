using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class CodeStartTests
{
    /// <summary>The first bytes of game methods Multiplayer hooks, from game build 1.1.22055.</summary>
    [Theory]
    [InlineData("48 89 5c 24 08 57 48 83 ec 20 80 3d 57 72")] // BTEffectManager.RunBtNode
    [InlineData("48 89 5c 24 10 57 48 83 ec 20 80 3d da b7")] // EventDispatcher.GetSnapshotByKey
    [InlineData("48 89 5c 24 10 48 89 6c 24 20 56 48 83 ec")] // BTEffectManager.UpdateNode
    public void A_game_method_nobody_hooked_is_free(string bytes)
    {
        Assert.Null(CodeStart.WhyCantHook(Bytes(bytes)));
    }

    /// <summary>
    /// What hooks write over a method's start: a jump through the address in the next 8 bytes, a near jump, and the
    /// short jump back into the padding before the method that a hot patch writes.
    /// </summary>
    [Theory]
    [InlineData("ff 25 00 00 00 00 24 39 78 e8 fc 7f 00 00")]
    [InlineData("e9 0f 9d 5b 2c")]
    [InlineData("eb f9")]
    public void A_method_another_hook_jumps_away_from_is_hooked(string bytes)
    {
        Assert.Equal(CodeStart.HookedAlready, CodeStart.WhyCantHook(Bytes(bytes)));
    }

    /// <summary>A call, a short conditional jump and a near conditional jump, each counted from where it sits.</summary>
    [Theory]
    [InlineData("e8 10 20 30 40")]
    [InlineData("74 08")]
    [InlineData("7f 08")]
    [InlineData("0f 84 10 20 30 40")]
    [InlineData("0f 8f 10 20 30 40")]
    public void A_method_that_starts_with_a_branch_gets_no_hook(string bytes)
    {
        Assert.Equal(CodeStart.StartsWithBranch, CodeStart.WhyCantHook(Bytes(bytes)));
    }

    /// <summary>FF and 0F with other second bytes are a call through memory, a push and a long nop, which a copy doesn't break.</summary>
    [Theory]
    [InlineData("ff 15 00 00 00 00")]
    [InlineData("ff f3")]
    [InlineData("0f 1f 44 00 00")]
    public void Other_ff_and_0f_instructions_are_free(string bytes)
    {
        Assert.Null(CodeStart.WhyCantHook(Bytes(bytes)));
    }

    [Fact]
    public void Too_few_bytes_count_as_free()
    {
        Assert.Null(CodeStart.WhyCantHook(Bytes("e9")));
    }

    private static byte[] Bytes(string hex) => hex.Split(' ').Select(b => Convert.ToByte(b, 16)).ToArray();
}

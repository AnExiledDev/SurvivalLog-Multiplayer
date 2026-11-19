using System;

namespace Multiplayer.Core;

/// <summary>
/// Tells whether a native hook can go on a game method, from the first instruction of its code. Another hook leaves a
/// jump there, and before BepInEx puts in a native hook it follows such a jump, so the hook would land on the other
/// hook's code instead of the game's, and the game crashes on the next call. A hook also copies the first instructions
/// somewhere else, and a call or a conditional jump counts from where it sits, so a copied one goes to the wrong place.
/// Only the first instruction is checked here; the update checklist checks the rest of the 14 bytes a hook writes over
/// against each game build.
/// </summary>
public static class CodeStart
{
    /// <summary>How many bytes <see cref="WhyCantHook"/> reads.</summary>
    public const int Length = 2;

    public const string HookedAlready = "another mod already hooks it";

    public const string StartsWithBranch = "its code starts with a jump or call that a hook can't move";

    /// <summary>
    /// Why a native hook can't go on code that starts with <paramref name="start"/>, or null when it can. A hook leaves
    /// <c>jmp rel32</c>, <c>jmp [rip+disp32]</c>, or the <c>jmp rel8</c> of a hot patch.
    /// </summary>
    public static string? WhyCantHook(ReadOnlySpan<byte> start)
    {
        if (start.Length < Length) return null;
        if (start[0] is 0xE9 or 0xEB || (start[0] == 0xFF && start[1] == 0x25)) return HookedAlready;
        if (start[0] is 0xE8 or >= 0x70 and <= 0x7F || (start[0] == 0x0F && start[1] is >= 0x80 and <= 0x8F)) return StartsWithBranch;

        return null;
    }
}

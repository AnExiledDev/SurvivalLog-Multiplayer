using System;

namespace Multiplayer.Core;

/// <summary>
/// Tells whether a game method's code already starts with a jump, which is what another hook leaves there. Before
/// BepInEx puts in a native hook it follows such a jump, so the hook would land on the other hook's code instead of
/// the game's, and the game crashes on the next call. A method that starts with a jump gets no native hook.
/// </summary>
public static class CodeStart
{
    /// <summary>How many bytes <see cref="IsHooked"/> reads.</summary>
    public const int Length = 2;

    /// <summary>True when the code starts with <c>jmp rel32</c> or <c>jmp [rip+disp32]</c>, the two jumps BepInEx follows.</summary>
    public static bool IsHooked(ReadOnlySpan<byte> start) =>
        start.Length >= Length && (start[0] == 0xE9 || (start[0] == 0xFF && start[1] == 0x25));
}

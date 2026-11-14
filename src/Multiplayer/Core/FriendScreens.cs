using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>What the host's game does when a friend's character reaches a step that only works for the host.</summary>
public enum HostOnlyStep
{
    /// <summary>The step works for any character, so it runs.</summary>
    None,

    /// <summary>The step would act on the host's character instead, and skipping it changes nothing the friend can see.</summary>
    Quiet,

    /// <summary>The step shows a story popup on the host's screen. It is skipped and the friend is told.</summary>
    Popup,

    /// <summary>
    /// The step opens a screen, like the oven's. The screen would open on the host's copy and the friend's character
    /// would stand there waiting for it to close, so it is skipped, the character is let go, and the friend is told.
    /// </summary>
    Screen,
}

/// <summary>
/// Which of the steps a furniture action runs only work for the host. The game names each step by its class: the ones
/// that start with AE_Open open a screen for the player, and the game only has one player.
/// </summary>
public static class FriendScreens
{
    private const string OpenPrefix = "AE_Open";

    /// <summary>The fade to black when changing maps. It always fades the host's screen.</summary>
    private const string FadeToBlack = "AE_OpenJumpBlack";

    private const string StoryPopup = "AE_TriggerUI";

    /// <summary>
    /// Steps named like screens that open nothing: the camp gate moves the character, and the item packages hand
    /// items to whoever opened them.
    /// </summary>
    private static readonly HashSet<string> WorkForAnyone = new(StringComparer.Ordinal)
    {
        "AE_OpenCampGate",
        "AE_OpenItemPackage",
        "AE_OpenItemPackageByConfig",
    };

    public static HostOnlyStep StepFor(string? className)
    {
        if (string.IsNullOrEmpty(className)) return HostOnlyStep.None;
        if (className == FadeToBlack) return HostOnlyStep.Quiet;
        if (className == StoryPopup) return HostOnlyStep.Popup;
        if (WorkForAnyone.Contains(className)) return HostOnlyStep.None;

        return className.StartsWith(OpenPrefix, StringComparison.Ordinal) ? HostOnlyStep.Screen : HostOnlyStep.None;
    }

    /// <summary>The notice the friend gets for a skipped step, or null when the friend doesn't need to hear about it.</summary>
    public static NoticeKind? NoticeFor(HostOnlyStep step) => step switch
    {
        HostOnlyStep.Screen => NoticeKind.ScreenNotShared,
        HostOnlyStep.Popup => NoticeKind.PopupNotShared,
        _ => null,
    };
}

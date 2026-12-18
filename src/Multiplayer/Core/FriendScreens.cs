using System;
using System.Collections.Generic;
using System.Linq;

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

/// <summary>A game method that runs one step of a furniture action, by its class and method name.</summary>
public readonly record struct StepHook(string Class, string Method);

/// <summary>
/// Which of the steps a furniture action runs only work for the host. The game names each step by its class: the ones
/// that start with AE_Open open a screen for the player, and the game only has one player.
/// </summary>
public static class FriendScreens
{
    public const string RunMethod = "Run";

    private const string OpenPrefix = "AE_Open";

    /// <summary>The fade to black when changing maps. It only looks at the host's character, never the friend's.</summary>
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

    /// <summary>The camp supply step hands over to the drone supply's RunEntry, which is hooked in its place.</summary>
    private const string CampSupply = "AE_OpenCampSupply";

    /// <summary>
    /// The steps hooked one by one. An action's steps are run from inside other steps, so the only place to catch one
    /// is the step itself.
    /// </summary>
    public static IReadOnlyList<StepHook> Hooks { get; } = new StepHook[]
    {
        Run("AE_OpenAddFertilizer"),
        Run("AE_OpenAidDispatch"),
        Run("AE_OpenBag"),
        Run("AE_OpenBartendPanel"),
        Run("AE_OpenBilliardsPanel"),
        Run("AE_OpenBrewPanel"),
        Run("AE_OpenBuildShop"),
        Run("AE_OpenCodeLockPanel"),
        Run("AE_OpenCompressorPanel"),
        Run("AE_OpenCookingPanel"),
        Run("AE_OpenDartsPanel"),
        Run("AE_OpenDroneHubPanel"),
        Run("AE_OpenDronePref"),
        Run("AE_OpenDroneUpgrade"),
        Run("AE_OpenDyePanel"),
        Run("AE_OpenFeedMillPanel"),
        Run("AE_OpenFuelGeneratorPanel"),
        Run("AE_OpenFurniturePlan"),
        Run("AE_OpenGreenhouseBuild"),
        Run("AE_OpenHandMade"),
        Run("AE_OpenHeaterPanel"),
        Run("AE_OpenHusbandryManual"),
        Run("AE_OpenHusbandryPanel"),
        Run("AE_OpenHusbandryUpgrade"),
        Run("AE_OpenMap"),
        Run("AE_OpenMaterialRackPanel"),
        Run("AE_OpenModWindow"),
        Run("AE_OpenMusicPanel"),
        Run("AE_OpenPhoneSMS"),
        Run("AE_OpenPlantPanel"),
        Run("AE_OpenRatCagePanel"),
        Run("AE_OpenRobotPanel"),
        Run("AE_OpenShop"),
        Run("AE_OpenShredderPanel"),
        Run("AE_OpenSignalStationPanel"),
        Run("AE_OpenStrangerTrade"),
        Run("AE_OpenSurvivalLogs"),
        Run("AE_OpenTVGamePanel"),
        Run("AE_OpenTillSoilFertSelect"),
        Run("AE_OpenTowerFuelPanel"),
        Run("AE_OpenTradeMap"),
        Run("AE_OpenTrashCanPanel"),
        Run("AE_OpenTruthRecorderPanel"),
        Run("AE_OpenVasePanel"),
        Run("AE_OpenWarehouseRescueFeed"),
        new("AE_OpenDroneSupply", "RunEntry"),
        Run(StoryPopup),
    };

    /// <summary>
    /// Steps that start with a jump, which a hook would break, so they aren't hooked. A friend using one of these
    /// still opens its screen on the host's game.
    /// </summary>
    public static IReadOnlyList<string> CantHook { get; } = new[]
    {
        "AE_OpenAidDepot",
        "AE_OpenFeedUI",
        FadeToBlack,
        "AE_OpenLiveStream",
        "AE_OpenLogisticsRadio",
        "AE_OpenPawnShop",
        "AE_OpenVehicleTrunk",
        "AE_OpenVeteranRescueFeed",
        "AE_OpenWorkbenchDrawer",
    };

    /// <summary>
    /// Steps that change the game before they open their screen, so skipping them would lose that change. Taking the
    /// vet's city map adds a story tag, scouting sends a drone out, and both vet steps count as a finished action for
    /// events. They aren't hooked, so a friend using one of these opens its screen on the host's game.
    /// </summary>
    public static IReadOnlyList<string> ChangeTheGame { get; } = new[]
    {
        "AE_OpenVetCityMap",
        "AE_OpenVetPlan",
        "AE_OpenVetScout",
    };

    public static HostOnlyStep StepFor(string? className)
    {
        if (string.IsNullOrEmpty(className)) return HostOnlyStep.None;
        if (className == FadeToBlack) return HostOnlyStep.Quiet;
        if (className == StoryPopup) return HostOnlyStep.Popup;
        if (WorkForAnyone.Contains(className)) return HostOnlyStep.None;

        return className.StartsWith(OpenPrefix, StringComparison.Ordinal) ? HostOnlyStep.Screen : HostOnlyStep.None;
    }

    /// <summary>
    /// True when the step is on one of the lists here: hooked, can't be hooked, changes the game, works for anyone, or
    /// the camp supply. A step that a game update adds is on none of them until someone sorts it into one.
    /// </summary>
    public static bool IsKnown(string className) =>
        className == CampSupply || WorkForAnyone.Contains(className) || CantHook.Contains(className) || ChangeTheGame.Contains(className)
        || Hooks.Any(hook => hook.Class == className);

    /// <summary>The notice the friend gets for a skipped step, or null when the friend doesn't need to hear about it.</summary>
    public static NoticeKind? NoticeFor(HostOnlyStep step) => step switch
    {
        HostOnlyStep.Screen => NoticeKind.ScreenNotShared,
        HostOnlyStep.Popup => NoticeKind.PopupNotShared,
        _ => null,
    };

    private static StepHook Run(string className) => new(className, RunMethod);
}

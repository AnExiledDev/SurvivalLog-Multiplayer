using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FriendScreensTests
{
    [Theory]
    [InlineData("AE_OpenCookingPanel")]
    [InlineData("AE_OpenBag")]
    [InlineData("AE_OpenWorkbenchDrawer")]
    [InlineData("AE_OpenShop")]
    public void Furniture_that_opens_a_screen_is_skipped_for_a_friend(string step)
    {
        Assert.Equal(HostOnlyStep.Screen, FriendScreens.StepFor(step));
        Assert.Equal(NoticeKind.ScreenNotShared, FriendScreens.NoticeFor(HostOnlyStep.Screen));
    }

    [Theory]
    [InlineData("AE_OpenCampGate")]
    [InlineData("AE_OpenItemPackage")]
    [InlineData("AE_OpenItemPackageByConfig")]
    public void Steps_named_like_screens_that_open_none_still_run(string step)
    {
        Assert.Equal(HostOnlyStep.None, FriendScreens.StepFor(step));
    }

    [Theory]
    [InlineData("AE_FloorMove")]
    [InlineData("AE_AddItem")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("ae_opencookingpanel")]
    public void Every_other_step_runs(string? step)
    {
        Assert.Equal(HostOnlyStep.None, FriendScreens.StepFor(step));
    }

    [Fact]
    public void The_fade_to_black_is_skipped_without_telling_the_friend()
    {
        Assert.Equal(HostOnlyStep.Quiet, FriendScreens.StepFor("AE_OpenJumpBlack"));
        Assert.Null(FriendScreens.NoticeFor(HostOnlyStep.Quiet));
    }

    [Fact]
    public void A_story_popup_is_skipped_and_the_friend_is_told()
    {
        Assert.Equal(HostOnlyStep.Popup, FriendScreens.StepFor("AE_TriggerUI"));
        Assert.Equal(NoticeKind.PopupNotShared, FriendScreens.NoticeFor(HostOnlyStep.Popup));
    }

    [Fact]
    public void A_step_that_runs_needs_no_notice()
    {
        Assert.Null(FriendScreens.NoticeFor(HostOnlyStep.None));
    }

    [Theory]
    [InlineData("AE_OpenBag")]
    [InlineData("AE_OpenCookingPanel")]
    [InlineData("AE_OpenTrashCanPanel")]
    [InlineData("AE_OpenHusbandryPanel")]
    [InlineData("AE_OpenHusbandryManual")]
    [InlineData("AE_OpenBartendPanel")]
    [InlineData("AE_OpenDroneUpgrade")]
    [InlineData("AE_OpenTowerFuelPanel")]
    [InlineData("AE_TriggerUI")]
    public void Screens_and_story_popups_are_caught_on_their_own_step(string step)
    {
        Assert.Contains(new StepHook(step, FriendScreens.RunMethod), FriendScreens.Hooks);
    }

    [Theory]
    [InlineData("AE_OpenBag")]
    [InlineData("AE_OpenDroneSupply")]
    [InlineData("AE_OpenWorkbenchDrawer")]
    [InlineData("AE_OpenCampGate")]
    [InlineData("AE_OpenCampSupply")]
    public void A_step_on_any_of_the_lists_is_known(string step)
    {
        Assert.True(FriendScreens.IsKnown(step));
    }

    [Theory]
    [InlineData("AE_OpenSomethingNew")]
    [InlineData("AE_FloorMove")]
    public void A_step_on_none_of_the_lists_is_not_known(string step)
    {
        Assert.False(FriendScreens.IsKnown(step));
    }

    [Fact]
    public void Every_hooked_step_is_one_a_friend_skips()
    {
        foreach (var hook in FriendScreens.Hooks) Assert.NotEqual(HostOnlyStep.None, FriendScreens.StepFor(hook.Class));
    }

    [Fact]
    public void A_step_that_starts_with_a_jump_is_never_hooked()
    {
        foreach (var hook in FriendScreens.Hooks) Assert.DoesNotContain(hook.Class, FriendScreens.CantHook);
    }

    [Theory]
    [InlineData("AE_OpenVetCityMap")]
    [InlineData("AE_OpenVetPlan")]
    [InlineData("AE_OpenVetScout")]
    public void A_step_that_changes_the_game_before_its_screen_opens_still_runs_on_the_host(string step)
    {
        Assert.True(FriendScreens.IsKnown(step));
        Assert.Contains(step, FriendScreens.ChangeTheGame);
        Assert.DoesNotContain(FriendScreens.Hooks, hook => hook.Class == step);
    }

    [Fact]
    public void Each_step_is_hooked_once()
    {
        Assert.Equal(FriendScreens.Hooks.Count, new HashSet<StepHook>(FriendScreens.Hooks).Count);
    }
}

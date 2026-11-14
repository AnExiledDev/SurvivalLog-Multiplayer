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
}

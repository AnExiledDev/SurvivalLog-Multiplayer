using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BusRulesTests
{
    private const long HostBody = 4_294_967_297;
    private const long Ann = 4_294_967_310;
    private const long Bob = 4_294_967_311;
    private const long Zombie = 8_589_934_600;

    /// <summary>OpenBox, a screen event the rules route by who it was for.</summary>
    private const int ScreenKey = 5004;

    /// <summary>A key a screen raises that the game's logic runs, with no special rule.</summary>
    private const int ScreenCall = 3007;

    private static readonly HashSet<long> Friends = new() { Ann, Bob };

    private static Route RouteOf(int key, Window window, params long[] bodies) =>
        BusRules.RouteOf(key, window, bodies, HostBody, Friends);

    [Fact]
    public void A_trip_a_friend_started_is_started_by_the_host_so_everyone_goes()
    {
        Assert.True(BusRules.IsTripStartedByFriend(BusKeys.ExploreGoResult, Window.Friend(Ann), isGoing: true));
    }

    [Theory]
    [InlineData(BusKeys.BlockInput)]
    [InlineData(BusKeys.HideScreens)]
    [InlineData(BusKeys.ShowScreens)]
    public void Locking_the_screen_for_a_cutscene_never_reaches_friends_who_would_not_get_the_unlock(int key)
    {
        Assert.Equal(Route.ToHost, RouteOf(key, Window.World));
        Assert.Equal(Route.ToFriend(Ann), RouteOf(key, Window.Friend(Ann)));
    }

    [Fact]
    public void A_friend_told_they_cant_go_sees_why_on_their_screen()
    {
        Assert.False(BusRules.IsTripStartedByFriend(BusKeys.ExploreGoResult, Window.Friend(Ann), isGoing: false));
        Assert.Equal(Route.ToFriend(Ann), RouteOf(BusKeys.ExploreGoResult, Window.Friend(Ann)));
    }

    [Fact]
    public void A_trip_the_host_started_runs_as_usual()
    {
        Assert.False(BusRules.IsTripStartedByFriend(BusKeys.ExploreGoResult, Window.Host, isGoing: true));
    }

    [Fact]
    public void Only_the_answer_to_go_starts_a_trip()
    {
        Assert.False(BusRules.IsTripStartedByFriend(ScreenKey, Window.Friend(Ann), isGoing: true));
        Assert.False(BusRules.IsTripStartedByFriend(BusKeys.ExploreGoResult, Window.Friend(Ann), isGoing: null));
    }

    [Fact]
    public void Leaving_a_trip_runs_from_the_hosts_seat_and_other_calls_dont()
    {
        Assert.True(BusKeys.IsRunFromHostSeat(BusKeys.ExploreExitConfirmed));
        Assert.False(BusKeys.IsRunFromHostSeat(ScreenCall));
    }

    [Fact]
    public void Leaving_a_trip_still_goes_from_a_friends_copy_to_the_host()
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(BusKeys.ExploreExitConfirmed, isNested: false, isMine: false, hasCallback: false));
    }

    [Fact]
    public void A_screen_opened_for_a_friend_shows_only_on_that_friends_screen()
    {
        Assert.Equal(Route.ToFriend(Ann), RouteOf(ScreenKey, Window.Friend(Ann)));
    }

    [Fact]
    public void A_screen_the_host_opened_shows_only_on_the_host()
    {
        Assert.Equal(Route.ToHost, RouteOf(ScreenKey, Window.Host));
    }

    [Theory]
    [InlineData(BusKeys.AddOrNotifyItem)]
    [InlineData(BusKeys.DelItem)]
    [InlineData(BusKeys.SyncBagItems)]
    public void What_the_boxes_and_the_cart_hold_goes_to_everyone_whoever_changed_it(int key)
    {
        Assert.Equal(Route.ToEveryone, RouteOf(key, Window.Friend(Ann)));
        Assert.Equal(Route.ToEveryone, RouteOf(key, Window.Host));
    }

    [Theory]
    [InlineData(BusKeys.AddOrNotifyItem, true)]
    [InlineData(BusKeys.DelItem, true)]
    [InlineData(BusKeys.SyncBagItems, true)]
    [InlineData(BusKeys.SetItemBag, false)]
    [InlineData(BusKeys.PlaySoundAt, false)]
    [InlineData(ScreenKey, false)]
    public void A_friends_screens_list_only_the_hosts_items_and_still_hear_the_rest_from_their_copy(int key, bool onlyFromHost)
    {
        Assert.Equal(onlyFromHost, BusKeys.IsOnlyFromHost(key));
    }

    [Fact]
    public void The_world_naming_a_friends_character_tells_only_that_friend()
    {
        Assert.Equal(Route.ToFriend(Bob), RouteOf(ScreenKey, Window.World, Zombie, Bob));
    }

    [Fact]
    public void The_world_naming_the_hosts_character_tells_only_the_host()
    {
        Assert.Equal(Route.ToHost, RouteOf(ScreenKey, Window.World, HostBody, Ann));
    }

    [Fact]
    public void The_world_naming_no_player_tells_everyone()
    {
        Assert.Equal(Route.ToEveryone, RouteOf(ScreenKey, Window.World, Zombie, 7));
    }

    [Fact]
    public void A_friends_queue_list_raised_in_the_world_goes_only_to_that_friend()
    {
        var byWindow = RouteOf(BusKeys.UpdateActionList, Window.World, 7);

        Assert.Equal(Route.ToFriend(Ann), BusRules.RouteOfQueueList(Ann, HostBody, byWindow));
    }

    [Fact]
    public void A_friends_queue_list_stays_off_the_hosts_screen_even_in_the_hosts_window()
    {
        Assert.Equal(Route.ToFriend(Bob), BusRules.RouteOfQueueList(Bob, HostBody, Route.ToHost));
    }

    [Fact]
    public void The_hosts_queue_list_stays_on_the_hosts_screen_even_in_a_friends_window()
    {
        Assert.Equal(Route.ToHost, BusRules.RouteOfQueueList(HostBody, HostBody, Route.ToFriend(Ann)));
    }

    [Fact]
    public void A_queue_list_with_no_seat_known_goes_by_its_window()
    {
        Assert.Equal(Route.ToFriend(Ann), BusRules.RouteOfQueueList(0, HostBody, Route.ToFriend(Ann)));
    }

    private static Route ShownRouteOf(int key, Window window, params long[] bodies) =>
        BusRules.RouteOf(BusSide.Show, key, window, bodies, HostBody, Friends, isActionSound: false);

    private static Route ActionSoundRouteOf(BusSide side, int key, Window window, params long[] bodies) =>
        BusRules.RouteOf(side, key, window, bodies, HostBody, Friends, isActionSound: true);

    [Theory]
    [InlineData(BusKeys.PlayBattleAction)]
    [InlineData(BusKeys.StopBattleAction)]
    public void An_actions_sound_and_its_stop_are_heard_by_everyone_whoever_acted(int key)
    {
        Assert.Equal(Route.ToEveryone, ActionSoundRouteOf(BusSide.Show, key, Window.Friend(Ann), Ann));
        Assert.Equal(Route.ToEveryone, ActionSoundRouteOf(BusSide.Show, key, Window.Host, HostBody));
        Assert.Equal(Route.ToEveryone, ActionSoundRouteOf(BusSide.Show, key, Window.World, Bob));
    }

    [Theory]
    [InlineData(BusKeys.PlayBattleAction)]
    [InlineData(BusKeys.StopBattleAction)]
    public void The_same_sound_from_a_model_plays_only_for_whoever_it_was_for(int key)
    {
        // Each copy already plays the sounds of the models it shows, so sending the host's too would play them twice.
        Assert.Equal(Route.ToFriend(Ann), ShownRouteOf(key, Window.Friend(Ann), Ann));
        Assert.Equal(Route.ToHost, ShownRouteOf(key, Window.Host, HostBody));
    }

    [Fact]
    public void Only_the_action_sound_keys_go_to_everyone_for_an_action()
    {
        Assert.Equal(Route.ToFriend(Ann), ActionSoundRouteOf(BusSide.Show, BusKeys.FirstSound + 1, Window.Friend(Ann), Ann));
        Assert.Equal(Route.ToFriend(Ann), ActionSoundRouteOf(BusSide.Screen, BusKeys.PlayBattleAction, Window.Friend(Ann), Ann));
    }

    [Fact]
    public void A_camera_change_in_the_world_moves_only_the_hosts_camera()
    {
        Assert.Equal(Route.ToHost, ShownRouteOf(BusKeys.SetCameraMode, Window.World, Zombie));
        Assert.Equal(Route.ToHost, ShownRouteOf(BusKeys.FloorChanged, Window.World));
    }

    [Fact]
    public void A_camera_change_made_for_a_friend_moves_only_that_friends_camera()
    {
        Assert.Equal(Route.ToFriend(Ann), ShownRouteOf(BusKeys.FloorChanged, Window.Friend(Ann)));
        Assert.Equal(Route.ToFriend(Bob), ShownRouteOf(BusKeys.SetCameraMode, Window.World, Bob));
    }

    [Fact]
    public void An_aim_started_for_a_friend_turns_only_that_friends_camera()
    {
        Assert.Equal(Route.ToFriend(Ann), ShownRouteOf(BusKeys.AimStateChanged, Window.Friend(Ann)));
        Assert.Equal(Route.ToHost, ShownRouteOf(BusKeys.AimStateChanged, Window.Host));
        Assert.Equal(Route.ToHost, ShownRouteOf(BusKeys.AimStateChanged, Window.World));
    }

    [Fact]
    public void A_sound_made_for_a_friend_plays_only_for_that_friend()
    {
        Assert.Equal(Route.ToFriend(Ann), ShownRouteOf(BusKeys.FirstSound, Window.Friend(Ann)));
    }

    [Fact]
    public void A_sound_at_a_place_in_the_world_is_heard_by_everyone()
    {
        Assert.Equal(Route.ToEveryone, ShownRouteOf(BusKeys.PlaySoundAt, Window.Friend(Ann)));
        Assert.Equal(Route.ToEveryone, ShownRouteOf(BusKeys.PlaySoundAt, Window.Host));
    }

    [Theory]
    [InlineData(BusKeys.FloorChanged, true)]
    [InlineData(BusKeys.SetCameraMode, true)]
    [InlineData(BusKeys.AimStateChanged, true)]
    [InlineData(BusKeys.FirstSound, true)]
    [InlineData(BusKeys.LastSound, true)]
    [InlineData(BusKeys.LastSound + 1, false)]
    [InlineData(ScreenKey, false)]
    public void Only_the_camera_and_sounds_are_shown_for_one_player(int key, bool isForOnePlayer)
    {
        Assert.Equal(isForOnePlayer, BusKeys.IsShownForOnePlayer(key));
    }

    [Theory]
    [InlineData(17004, LookKind.State)]
    [InlineData(1013, LookKind.State)]
    [InlineData(7007, LookKind.State)]
    [InlineData(2028, LookKind.Named)]
    [InlineData(1020, LookKind.Play)]
    public void What_the_rules_show_on_a_model_goes_to_friends(int key, LookKind kind)
    {
        Assert.Equal(kind, BusKeys.LookOf(key));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)]
    [InlineData(1014)]
    [InlineData(1021)]
    [InlineData(2016)]
    [InlineData(2026)]
    [InlineData(2060)]
    [InlineData(35010)]
    [InlineData(BusKeys.PlaySoundAt)]
    [InlineData(5006)]
    public void Looks_for_one_players_mouse_and_ones_each_copy_shows_by_itself_stay_home(int key)
    {
        Assert.Null(BusKeys.LookOf(key));
    }

    [Fact]
    public void Power_changing_is_told_to_every_model_at_once()
    {
        Assert.True(BusKeys.IsLookOnAll(5006));
        Assert.False(BusKeys.IsLookOnAll(17004));
    }

    [Fact]
    public void Only_the_mouse_coming_onto_or_leaving_a_thing_is_pointing()
    {
        Assert.True(BusKeys.IsPointedAt(BusKeys.ShowName));
        Assert.True(BusKeys.IsPointedAt(BusKeys.CloseName));
        Assert.False(BusKeys.IsPointedAt(1019));
    }

    [Fact]
    public void Only_a_friends_route_skips_the_hosts_screen()
    {
        Assert.True(Route.ToHost.IsForHost(isHostIdle: false));
        Assert.True(Route.ToEveryone.IsForHost(isHostIdle: false));
        Assert.False(Route.ToFriend(Ann).IsForHost(isHostIdle: true));
    }

    [Fact]
    public void An_emptied_queue_reaches_the_hosts_screen_only_while_the_host_has_nothing_queued()
    {
        Assert.True(Route.ToIdle.IsForHost(isHostIdle: true));
        Assert.False(Route.ToIdle.IsForHost(isHostIdle: false));
    }

    [Theory]
    [InlineData(BusKeys.ClearActionList)]
    [InlineData(BusKeys.UpdateItemActionMarks)]
    public void A_queue_the_worlds_update_empties_goes_to_every_player_with_nothing_queued(int key)
    {
        // The marks carry item ids, which say nothing about whose queue it was, even when one matches a character.
        Assert.Equal(Route.ToIdle, RouteOf(key, Window.World, 0));
        Assert.Equal(Route.ToIdle, RouteOf(key, Window.World, Ann));
    }

    [Theory]
    [InlineData(BusKeys.ClearActionList)]
    [InlineData(BusKeys.UpdateItemActionMarks)]
    public void A_queue_emptied_while_acting_for_one_player_goes_to_that_player(int key)
    {
        Assert.Equal(Route.ToFriend(Ann), RouteOf(key, Window.Friend(Ann)));
        Assert.Equal(Route.ToHost, RouteOf(key, Window.Host));
    }

    [Fact]
    public void With_nothing_open_the_game_runs_for_the_host()
    {
        Assert.Equal(Window.Host, new Windows().Current);
    }

    [Fact]
    public void A_friend_acting_inside_the_worlds_update_has_their_own_window_until_they_finish()
    {
        var windows = new Windows();
        windows.Open(Window.World);
        windows.Open(Window.Friend(Ann));

        Assert.Equal(Window.Friend(Ann), windows.Current);

        windows.Close();

        Assert.Equal(Window.World, windows.Current);
    }

    [Fact]
    public void A_hook_that_failed_part_way_closes_back_to_where_it_started()
    {
        var windows = new Windows();
        windows.Open(Window.World);
        var start = windows.Depth;
        windows.Open(Window.Friend(Ann));
        windows.Open(Window.Friend(Bob));

        windows.CloseTo(start);

        Assert.Equal(Window.World, windows.Current);
    }

    [Fact]
    public void Closing_with_nothing_open_is_harmless()
    {
        var windows = new Windows();

        windows.Close();

        Assert.Equal(Window.Host, windows.Current);
    }

    [Fact]
    public void A_friends_screen_asking_the_game_for_something_goes_to_the_host()
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(ScreenCall, isNested: false, isMine: false, hasCallback: false));
    }

    [Fact]
    public void Holding_tab_on_a_friends_copy_lists_the_items_near_them_on_the_host()
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(BusKeys.CtrlPickup, isNested: false, isMine: false, hasCallback: false));
    }

    [Fact]
    public void A_call_made_while_another_one_runs_here_also_runs_here()
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(ScreenCall, isNested: true, isMine: false, hasCallback: false));
    }

    [Fact]
    public void The_mods_own_calls_run_here()
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(ScreenCall, isNested: false, isMine: true, hasCallback: false));
    }

    [Fact]
    public void A_key_no_screen_raises_runs_here()
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(20003, isNested: false, isMine: false, hasCallback: false));
    }

    [Theory]
    [InlineData(BusKeys.PauseBattleLogic)]
    [InlineData(BusKeys.EnterPlanMode)]
    [InlineData(BusKeys.AddLeadingRoleAction)]
    [InlineData(BusKeys.EnqueueItemUse)]
    [InlineData(BusKeys.ChangeGameSpeed)]
    public void Pausing_plan_mode_and_what_already_goes_as_orders_run_here(int key)
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }

    [Fact]
    public void A_friend_closing_their_day_tips_commits_only_their_copys_day_never_the_hosts()
    {
        // The host's game finishes the day when the host's tips close; a friend's close sent to the host would finish it early.
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(BusKeys.DaySettlementCommitted, isNested: false, isMine: false, hasCallback: false));
    }

    [Fact]
    public void A_screen_waiting_on_an_answer_asks_the_host_because_the_answer_is_about_the_hosts_world()
    {
        Assert.Equal(CallPlan.AskHost, BusRules.PlanOf(ScreenCall, isNested: false, isMine: false, hasCallback: true));
    }

    [Fact]
    public void A_question_asked_while_another_call_runs_here_is_answered_here()
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(ScreenCall, isNested: true, isMine: false, hasCallback: true));
    }

    [Theory]
    [InlineData(BusKeys.HandMadeBatchCollect)]
    [InlineData(BusKeys.DyeTargetSelected)]
    public void A_call_the_host_answers_over_the_connection_goes_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: true));
    }

    [Theory]
    [InlineData(3062)] // SplitStackMove, which was the silent cooking move before 1.2
    [InlineData(3063)] // SplitStackMoves
    [InlineData(3071)] // CookingQuickMoveSilent, its number since 1.2
    [InlineData(1152)] // HusbandryPutItem
    [InlineData(1167)] // HusbandryMoveAnimal
    [InlineData(1168)] // HusbandryMoveEgg
    [InlineData(BusKeys.HusbandryMoveEggToPen)]
    [InlineData(1205)] // BartendStart
    [InlineData(12048)] // Logistics_Send
    [InlineData(60003)] // TowerModInstall
    public void A_friends_clicks_on_the_screens_added_in_1_2_go_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }

    [Theory]
    [InlineData(BusKeys.BatchLayoutBegin, false)]
    [InlineData(BusKeys.BatchLayoutCancel, false)]
    [InlineData(BusKeys.BatchLayoutQuery, true)]
    [InlineData(BusKeys.BatchLayoutConfirm, true)]
    [InlineData(BusKeys.BatchLayoutUndo, false)]
    [InlineData(BusKeys.BatchLayoutPlanSummary, true)]
    public void Moving_furniture_in_bulk_is_planned_on_the_friends_copy_and_reaches_the_host_as_queued_moves(int key, bool hasCallback)
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback));
    }

    [Theory]
    [InlineData(2126)] // CatPlayMenuRequest
    [InlineData(40011)] // SortieAimRequest
    [InlineData(40012)] // SortieRecallRequest
    [InlineData(40013)] // SortieRepairRequest
    [InlineData(48004)] // GunTargetAimRequest
    [InlineData(53012)] // ModThrowAimRequest
    [InlineData(BusKeys.AimPointSelected)]
    [InlineData(BusKeys.AimCancel)]
    public void A_friends_robot_gun_throw_and_cat_clicks_go_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }

    [Theory]
    [InlineData(1255)] // HusbandryPutItemToPen
    [InlineData(1321)] // HusbandryTakeDown
    [InlineData(1323)] // AquariumOp
    [InlineData(48009)] // SetGunPriority
    public void A_friends_clicks_on_the_screens_added_in_1_3_go_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }

    // The screens pick between two of these in a variable, so the search missed them and they ran on the friend's copy only.
    [Theory]
    [InlineData(4020)] // StartTrapDismantle
    [InlineData(7000)] // AddFertilizerConfirm
    [InlineData(7016)] // TillSoilFertConfirm
    [InlineData(8023)] // VeteranRescueFeedSend
    [InlineData(8029)] // PetFeedConfirm
    [InlineData(8034)] // PetMedicineConfirm
    [InlineData(8036)] // VetComradeSupplySend
    [InlineData(21012)] // DropOneFromBag
    [InlineData(25003)] // LoanSharkFeedSend
    public void Feeding_giving_fertilizing_and_dropping_one_item_go_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }

    [Theory]
    [InlineData(13028)] // QueryHomeShareSnapshot
    [InlineData(35061)] // QueryRepairAllPlan
    public void Sharing_the_home_and_the_cost_of_repair_all_ask_the_host(int key)
    {
        Assert.Equal(CallPlan.AskHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: true));
    }

    [Theory]
    [InlineData(BusKeys.SwitchPlanType, false)]
    [InlineData(BusKeys.EnterFromItem, false)]
    [InlineData(BusKeys.EnterFromDyeItem, false)]
    [InlineData(BusKeys.TowerSlotPickClear, false)]
    [InlineData(BusKeys.QueryTowerSlotPick, true)]
    [InlineData(BusKeys.RequestRepairAll, true)]
    public void The_plan_view_and_repair_all_run_on_the_friends_copy(int key, bool hasCallback)
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback));
    }

    // The friend's click on a spot runs on their copy and looks for the pick there. Sent to the host, the pick was lost
    // and the click did nothing, so a friend could put in or move no furniture at all.
    [Theory]
    [InlineData(BusKeys.SetPendingInstallBag, false)]
    [InlineData(BusKeys.SetPendingMoveFurniture, false)]
    [InlineData(BusKeys.InstallHoverReplaceQuery, true)]
    public void Picking_furniture_to_put_in_or_move_stays_on_the_friends_copy(int key, bool hasCallback)
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback));
    }

    // The host has none of the friend's picks, so a buy sent there bought nothing. It runs here and sends the picks.
    [Fact]
    public void Buying_defense_squares_runs_on_the_friends_copy_where_the_picks_are()
    {
        Assert.Equal(CallPlan.RunHere, BusRules.PlanOf(BusKeys.TowerSlotPickBuy, isNested: false, isMine: false, hasCallback: false));
    }

    [Theory]
    [InlineData(1002)] // CommitInstallTarget
    [InlineData(1038)] // SetPendingBagFurnitureItem
    [InlineData(13002)] // the screen's action for a new or moved piece
    public void Putting_a_piece_in_from_the_bag_or_a_spot_still_goes_to_the_host(int key)
    {
        Assert.Equal(CallPlan.SendToHost, BusRules.PlanOf(key, isNested: false, isMine: false, hasCallback: false));
    }
}

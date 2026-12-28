using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FriendSessionTests
{
    private const ulong HostId = 76561198000000009;
    private const ulong Stranger = 76561198000000005;
    private const long Body = 101;

    private static readonly Hello Hello = new("0.2.0", "1.1.21271", "Ann");
    private static readonly byte[] SaveBytes = Enumerable.Range(0, 70_000).Select(i => (byte)(i * 3)).ToArray();

    private readonly FakeLink _link = new();
    private readonly FakeFriendGame _game = new();

    private readonly ShownTakes _shownTakes = new();

    private FriendSession Ask(double now = 1000) => new(_link, _game, HostId, Hello, now, shownTakes: _shownTakes);

    private static byte[] Bytes(Message message) => Protocol.Encode(message);

    private static Welcome WelcomeFor(byte[] save) => new(Body, save.Length, Joining.Hash(save));

    private static void Receive(FriendSession friend, byte[] save, double now = 1000)
    {
        friend.Heard(HostId, Bytes(WelcomeFor(save)), now);

        foreach (var chunk in Joining.Split(save)) friend.Heard(HostId, Bytes(chunk), now);
    }

    private static FriendSession Playing(FriendSession friend)
    {
        Receive(friend, SaveBytes);
        friend.Loaded();

        return friend;
    }

    [Fact]
    public void Starting_asks_the_host_to_join_on_the_reliable_channel()
    {
        Ask();

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(HostId, sent.To);
        Assert.Equal(Hello, sent.Message);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_welcome_starts_the_save_and_names_the_friends_character()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);

        Assert.Equal(FriendState.Receiving, friend.State);
        Assert.Equal(Body, friend.Body);
    }

    [Fact]
    public void The_whole_save_arriving_hands_it_to_the_game_with_the_friends_character()
    {
        var friend = Ask();

        Receive(friend, SaveBytes);

        Assert.Equal(FriendState.Loading, friend.State);
        var load = Assert.Single(_game.Loads);
        Assert.Equal(SaveBytes, load.Save);
        Assert.Equal(Body, load.Body);
    }

    [Fact]
    public void Progress_follows_the_pieces_as_they_arrive()
    {
        var friend = Ask();
        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);

        friend.Heard(HostId, Bytes(Joining.Split(SaveBytes).First()), now: 1000);

        Assert.Equal((float)Joining.ChunkBytes / SaveBytes.Length, friend.SaveProgress);
        Assert.Empty(_game.Loads);
    }

    [Fact]
    public void The_game_finishing_the_load_starts_play()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Loaded();

        Assert.Equal(FriendState.Playing, friend.State);
    }

    [Fact]
    public void A_game_that_loads_at_once_still_ends_up_playing()
    {
        var friend = Ask();
        _game.OnLoad = friend.Loaded;

        Receive(friend, SaveBytes);

        Assert.Equal(FriendState.Playing, friend.State);
    }

    [Fact]
    public void A_message_that_breaks_something_is_dropped_and_the_messages_after_it_still_run()
    {
        var log = new List<string>();
        var friend = new FriendSession(_link, _game, HostId, Hello, now: 1000, log.Add);
        _game.OnLoad = () => throw new InvalidOperationException("the game broke");

        Receive(friend, SaveBytes);
        _link.Take();
        friend.Heard(HostId, Bytes(new Ping(7)), now: 1001);

        Assert.Equal(new Pong(7), Assert.Single(_link.To<Pong>(HostId)));
        Assert.Contains(log, line => line.Contains("Couldn't handle a message from the host"));
    }

    [Fact]
    public void Loaded_before_any_save_does_nothing()
    {
        var friend = Ask();

        friend.Loaded();

        Assert.Equal(FriendState.Asking, friend.State);
    }

    [Fact]
    public void A_refusal_ends_the_session_and_keeps_the_hosts_reason()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new Refuse(RefuseReason.DifferentGameBuild, "1.1.30000")), now: 1000);

        Assert.Equal(EndReason.Refused, friend.Ended);
        Assert.Equal(new Refuse(RefuseReason.DifferentGameBuild, "1.1.30000"), friend.Refusal);
    }

    [Fact]
    public void A_welcome_announcing_an_empty_save_ends_the_session()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new Welcome(Body, 0, 0)), now: 1000);

        Assert.Equal(EndReason.BrokenWelcome, friend.Ended);
    }

    [Fact]
    public void A_piece_out_of_place_ends_the_session_without_loading_anything()
    {
        var friend = Ask();
        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);

        friend.Heard(HostId, Bytes(Joining.Split(SaveBytes).Skip(1).First()), now: 1000);

        Assert.Equal(EndReason.BrokenSave, friend.Ended);
        Assert.Empty(_game.Loads);
    }

    [Fact]
    public void A_save_that_does_not_match_its_hash_is_never_loaded()
    {
        var friend = Ask();
        var other = SaveBytes.ToArray();
        other[^1] ^= 0xFF;
        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);

        foreach (var chunk in Joining.Split(other)) friend.Heard(HostId, Bytes(chunk), now: 1000);

        Assert.Equal(EndReason.BrokenSave, friend.Ended);
        Assert.Empty(_game.Loads);
    }

    [Fact]
    public void Save_pieces_before_a_welcome_are_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(Joining.Split(SaveBytes).First()), now: 1000);

        Assert.Equal(FriendState.Asking, friend.State);
    }

    [Fact]
    public void Messages_from_anyone_but_the_host_are_ignored()
    {
        var friend = Ask();

        friend.Heard(Stranger, Bytes(WelcomeFor(SaveBytes)), now: 1000);
        friend.Heard(Stranger, Bytes(new Bye()), now: 1000);

        Assert.Equal(FriendState.Asking, friend.State);
    }

    [Fact]
    public void Positions_reach_the_world_once_playing()
    {
        var friend = Playing(Ask());
        var pose = new Pose(1, 2, 3, 0, 0, 0, 1);

        friend.Heard(HostId, Bytes(new Poses(2000, new[] { new AgentPose(7, 0, pose) })), now: 1001);

        Assert.Equal(new Placed(0, pose), friend.World.Track(7)?.At(2.0));
    }

    [Fact]
    public void Positions_and_animations_sent_while_loading_are_skipped()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new Poses(2000, new[] { new AgentPose(7, 0, Pose.Origin) })), now: 1001);
        friend.Heard(HostId, Bytes(new Shows(2000, new ShowEvent[] { new RestoreIdle(7) })), now: 1001);
        friend.Loaded();

        Assert.Empty(friend.World.Agents);
        Assert.Equal(0, friend.World.Shows.Count);
    }

    [Fact]
    public void The_host_saying_bye_ends_the_session()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new Bye()), now: 1001);

        Assert.Equal(EndReason.HostLeft, friend.Ended);
    }

    [Fact]
    public void The_host_dropping_a_friend_it_stopped_hearing_ends_the_session_as_one_to_rejoin()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new Dropped()), now: 1001);

        // The host shuts the connection after this, so the friend never says bye and can't know it was cut off.
        Assert.Equal(EndReason.HostSilent, friend.Ended);
        Assert.True(Rejoin.IsDrop(friend.Ended!.Value, wasPlaying: true, isCutOff: false));
    }

    [Fact]
    public void The_host_moving_to_another_place_ends_the_session_so_the_friend_joins_again()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new Moving()), now: 1001);

        Assert.Equal(EndReason.HostMoved, friend.Ended);
    }

    [Fact]
    public void Nothing_is_taken_in_once_the_session_ended()
    {
        var friend = Playing(Ask());
        friend.Heard(HostId, Bytes(new Bye()), now: 1001);

        friend.Heard(HostId, Bytes(new Poses(2000, new[] { new AgentPose(7, 0, Pose.Origin) })), now: 1002);

        Assert.Empty(friend.World.Agents);
    }

    [Fact]
    public void Pings_go_out_once_a_second_on_the_unreliable_channel()
    {
        var friend = Ask(now: 1000);
        _link.Take();

        friend.Tick(1000.5);
        friend.Tick(1001);
        friend.Tick(1001.5);
        friend.Tick(1002);

        var pings = _link.Take();
        Assert.Equal(2, pings.Count);
        Assert.All(pings, p => Assert.IsType<Ping>(p.Message));
        Assert.All(pings, p => Assert.False(p.IsReliable));
    }

    [Fact]
    public void A_pong_measures_the_round_trip()
    {
        var friend = Ask(now: 1000);
        friend.Tick(1001);
        var ping = Assert.IsType<Ping>(_link.Sent.Last().Message);

        friend.Heard(HostId, Bytes(new Pong(ping.Stamp)), now: 1001.08);

        Assert.Equal(0.08, friend.RoundTripSeconds!.Value, precision: 3);
    }

    [Fact]
    public void The_round_trip_is_right_when_the_stamp_wraps_around()
    {
        // 4294967.296 seconds is where a millisecond stamp in a uint wraps to zero.
        var sentAt = 4294967.2;
        var friend = Ask(now: sentAt - 1);
        friend.Tick(sentAt);
        var ping = Assert.IsType<Ping>(_link.Sent.Last().Message);

        friend.Heard(HostId, Bytes(new Pong(ping.Stamp)), now: sentAt + 0.2);

        Assert.Equal(0.2, friend.RoundTripSeconds!.Value, precision: 3);
    }

    [Fact]
    public void A_host_heard_from_recently_is_still_there()
    {
        var friend = Playing(Ask(now: 1000));

        friend.Heard(HostId, Bytes(new Pong(0)), now: 1020);
        friend.Tick(1000 + FriendSession.SilentSeconds + 5);

        Assert.Null(friend.Ended);
    }

    [Fact]
    public void A_host_silent_too_long_ends_the_session()
    {
        var friend = Playing(Ask(now: 1000));

        friend.Tick(1000 + FriendSession.SilentSeconds + 0.1);

        Assert.Equal(EndReason.HostSilent, friend.Ended);
    }

    [Fact]
    public void Quitting_says_bye_and_ends_the_session()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.Quit();

        var sent = Assert.Single(_link.Sent);
        Assert.IsType<Bye>(sent.Message);
        Assert.True(sent.IsReliable);
        Assert.Equal(EndReason.Quit, friend.Ended);
    }

    [Fact]
    public void An_ended_session_sends_nothing_more()
    {
        var friend = Ask();
        friend.Heard(HostId, Bytes(new Bye()), now: 1000);
        _link.Take();

        friend.Tick(1005);
        friend.Quit();

        Assert.Empty(_link.Sent);
        Assert.Equal(EndReason.HostLeft, friend.Ended);
    }

    [Fact]
    public void Characters_sent_while_the_save_loads_wait_for_the_game_to_make_them()
    {
        var friend = Ask();
        var body = new AgentBytes(Body, new byte[] { 1, 2, 3 });

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(body), now: 1000);

        Assert.Equal(FriendState.Loading, friend.State);
        Assert.Equal(body.Save, Assert.Single(friend.World.TakeNewBodies()).Save);
        Assert.Empty(friend.World.TakeNewBodies());
    }

    [Fact]
    public void Characters_before_the_save_is_in_are_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);
        friend.Heard(HostId, Bytes(new AgentBytes(Body, new byte[] { 1 })), now: 1000);

        Assert.Empty(friend.World.TakeNewBodies());
    }

    [Fact]
    public void What_the_host_made_and_took_away_while_the_save_loads_waits_in_order()
    {
        var friend = Ask();

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(new AgentMade(40, MadeKind.Robot, new byte[] { 5 })), now: 1000);
        friend.Heard(HostId, Bytes(new AgentGone(12)), now: 1000);

        Assert.Equal(40, Assert.IsType<AgentMade>(friend.World.TakeChange()).Agent);
        Assert.Equal(new AgentGone(12), friend.World.TakeChange());
        Assert.Null(friend.World.TakeChange());
    }

    [Fact]
    public void A_system_the_host_unlocked_waits_in_line_with_what_it_made()
    {
        // The friend's copy does what the host's world did in the order it did it.
        var friend = Ask();

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(new SystemSwitched(7, true)), now: 1000);
        friend.Heard(HostId, Bytes(new AgentMade(40, MadeKind.Robot, new byte[] { 5 })), now: 1000);

        Assert.Equal(new SystemSwitched(7, true), friend.World.TakeChange());
        Assert.Equal(40, Assert.IsType<AgentMade>(friend.World.TakeChange()).Agent);
    }

    [Fact]
    public void Defense_squares_the_host_opened_reach_a_friend_already_playing()
    {
        // Squares opened after the save went out are only on the friend's copy if the host sends them.
        var friend = Ask();
        var opened = new TagsAdded(new[] { "TAG_TOWER_SLOT_Tower_R1_03" });

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(opened), now: 1000);

        Assert.Equal(opened, friend.World.TakeChange());
    }

    [Fact]
    public void Ground_items_from_the_host_wait_in_line_with_what_it_made()
    {
        var friend = Ask();
        var ground = Assert.Single(GroundDiff.All(Array.Empty<GroundItem>()));

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(ground), now: 1000);
        friend.Heard(HostId, Bytes(new AgentGone(12)), now: 1000);

        Assert.True(Assert.IsType<GroundItems>(friend.World.TakeChange()).IsAll);
        Assert.Equal(new AgentGone(12), friend.World.TakeChange());
    }

    [Fact]
    public void Furniture_the_host_moved_waits_in_line_with_what_it_made()
    {
        var friend = Ask();

        Receive(friend, SaveBytes);
        friend.Heard(HostId, Bytes(new AgentMade(40, MadeKind.Robot, new byte[] { 5 })), now: 1000);
        friend.Heard(HostId, Bytes(new FurnitureMoved(40, "Slot_3", new Pose(1, 2, 3, 0, 0, 0, 1))), now: 1000);

        Assert.Equal(40, Assert.IsType<AgentMade>(friend.World.TakeChange()).Agent);
        var moved = Assert.IsType<FurnitureMoved>(friend.World.TakeChange());
        Assert.Equal(40, moved.Agent);
        Assert.Equal("Slot_3", moved.Node);
    }

    [Fact]
    public void What_the_host_made_reaches_a_friend_who_is_playing()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new AgentGone(12)), now: 1000);

        Assert.Equal(new AgentGone(12), friend.World.TakeChange());
    }

    [Fact]
    public void A_change_heard_before_the_whole_save_arrived_is_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(WelcomeFor(SaveBytes)), now: 1000);
        friend.Heard(HostId, Bytes(new AgentGone(12)), now: 1000);

        Assert.Null(friend.World.TakeChange());
    }

    [Fact]
    public void Orders_go_to_the_host_on_the_reliable_channel_once_playing()
    {
        var friend = Playing(Ask());
        var steps = new Order[] { new QueueAction(1, -1, Pose.Origin), new StartQueued() };

        _link.Take();
        friend.SendOrders(steps);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(steps, Assert.IsType<Orders>(sent.Message).Steps);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void Orders_before_the_world_is_ready_are_not_sent()
    {
        var friend = Ask();

        Receive(friend, SaveBytes);
        _link.Take();
        friend.SendOrders(new Order[] { new StartQueued() });

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void No_orders_means_no_message()
    {
        var friend = Playing(Ask());

        _link.Take();
        friend.SendOrders(Array.Empty<Order>());

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void The_time_and_the_friends_own_needs_reach_the_world_once_playing()
    {
        var friend = Playing(Ask());
        var needs = new Needs(Body, new[] { new Need(1, 50_000, 0) });

        friend.Heard(HostId, Bytes(new TimeOfDay(4, 3_600, 2)), now: 1001);
        friend.Heard(HostId, Bytes(needs), now: 1001);

        Assert.Equal(new TimeOfDay(4, 3_600, 2), friend.World.TakeTime());
        Assert.Equal(needs.Values, friend.World.TakeNeeds()?.Values);
    }

    [Fact]
    public void The_hosts_zombies_reach_the_world_once_playing_but_not_while_loading()
    {
        var zombies = new Zombies(new[] { new ZombieSeen(9, 9001, 1, Pose.Origin, 50, 100) });
        var loading = Ask();
        Receive(loading, SaveBytes);

        loading.Heard(HostId, Bytes(zombies), now: 1001);
        loading.Loaded();

        Assert.Null(loading.World.TakeZombies());

        var playing = Playing(Ask());

        playing.Heard(HostId, Bytes(zombies), now: 1001);

        Assert.Equal(zombies.Alive, playing.World.TakeZombies()?.Alive);
    }

    [Fact]
    public void Needs_for_someone_elses_character_are_ignored()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new Needs(Body + 1, new[] { new Need(1, 50_000, 0) })), now: 1001);

        Assert.Null(friend.World.TakeNeeds());
    }

    [Fact]
    public void The_time_and_needs_sent_while_loading_are_skipped()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new TimeOfDay(4, 3_600, 2)), now: 1001);
        friend.Heard(HostId, Bytes(new Needs(Body, new[] { new Need(1, 50_000, 0) })), now: 1001);
        friend.Loaded();

        Assert.Null(friend.World.TakeTime());
        Assert.Null(friend.World.TakeNeeds());
    }

    [Fact]
    public void The_hosts_speed_end_of_day_log_and_notices_reach_the_world_once_playing()
    {
        var friend = Playing(Ask());
        var speed = new Speed(new GameSpeed(2, 2, false), true);
        var log = new DailyLog(4, 4, 10, 100, 300, "", new[] { 1 }, 0, Array.Empty<int>(), "", "");

        friend.Heard(HostId, Bytes(speed), now: 1000);
        friend.Heard(HostId, Bytes(log), now: 1000);
        friend.Heard(HostId, Bytes(new Notice(NoticeKind.PopupNotShared)), now: 1000);

        Assert.Equal(speed, friend.World.LastSpeed);
        Assert.Equal(log.Day, friend.World.DailyLog?.Day);
        Assert.Equal(log.Points, friend.World.DailyLog?.Points);
        Assert.Equal(NoticeKind.PopupNotShared, friend.World.TakeNotice());

        friend.Heard(HostId, Bytes(new DailyLogClosed()), now: 1000);

        Assert.Null(friend.World.DailyLog);
    }

    [Fact]
    public void The_speed_and_end_of_day_log_sent_while_loading_are_skipped()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new Speed(new GameSpeed(0, 0.0001f, true), true)), now: 1000);
        friend.Heard(HostId, Bytes(new DailyLog(4, 4, 10, 100, 300, "", new[] { 1 }, 0, Array.Empty<int>(), "", "")), now: 1000);

        Assert.Null(friend.World.LastSpeed);
        Assert.Null(friend.World.DailyLog);
    }

    [Fact]
    public void A_speed_button_goes_to_the_host_on_the_reliable_channel_once_playing()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.SendSpeedRequest(GameSpeed.Paused);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new SpeedRequest(GameSpeed.Paused), sent.Message);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_speed_button_before_the_world_is_ready_is_not_sent()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);
        _link.Take();

        friend.SendSpeedRequest(GameSpeed.Paused);

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void A_skin_pick_goes_to_the_host_on_the_reliable_channel_once_playing()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.SendSkin(1004);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new SkinPick(1004), sent.Message);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_skin_pick_before_the_world_is_ready_is_not_sent()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);
        _link.Take();

        friend.SendSkin(1004);

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void The_host_sharing_its_screens_is_kept_even_when_it_says_so_while_the_save_loads()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new ScreenSharing(true)), now: 1001);

        Assert.True(friend.HostSharesScreens);

        friend.Loaded();
        friend.Heard(HostId, Bytes(new ScreenSharing(false)), now: 1002);

        Assert.False(friend.HostSharesScreens);
    }

    [Fact]
    public void Screens_still_showing_when_the_host_stops_and_starts_sharing_in_one_frame_ask_their_questions_again()
    {
        var friend = Playing(Ask());
        friend.Heard(HostId, Bytes(new ScreenSharing(true)), now: 1001);
        var question = new BusCall(3059, 0, "QuickStore", new BusValue[] { new IntValue(0), new CallbackValue(0) });
        var answers = new HostAnswers();
        answers.FollowSharing(friend.SharingStarts);
        answers.Ask(question);
        answers.Heard(new BusAnswer(question, new BusValue[] { new IntValue(4) }));

        // Both land before the next frame, so this copy never stops showing the host's screens.
        friend.Heard(HostId, Bytes(new ScreenSharing(false)), now: 1002);
        friend.Heard(HostId, Bytes(new ScreenSharing(true)), now: 1002);

        Assert.True(friend.HostSharesScreens);
        Assert.True(answers.FollowSharing(friend.SharingStarts));
        Assert.Equal(new HostAnswer(null, IsNew: true), answers.Ask(question));
    }

    [Fact]
    public void The_host_sharing_screens_before_the_save_starts_is_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new ScreenSharing(true)), now: 1001);

        Assert.False(friend.HostSharesScreens);
    }

    [Fact]
    public void The_host_hears_once_each_time_this_copy_starts_or_stops_showing_its_screens()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.ShowScreens(false);
        friend.ShowScreens(true);
        friend.ShowScreens(true);
        friend.ShowScreens(false);

        Assert.Equal(new[] { true, false }, _link.To<ScreenSharing>(HostId).Select(sharing => sharing.IsOn));
        Assert.All(_link.Sent, sent => Assert.True(sent.IsReliable));
    }

    [Fact]
    public void Showing_screens_is_not_told_before_playing()
    {
        var friend = Ask();
        _link.Take();

        friend.ShowScreens(true);

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void Screen_events_and_answers_reach_the_screens_in_the_order_the_host_sent_them()
    {
        var friend = Playing(Ask());
        var first = new BusEvents(new[] { new BusEvent(BusSide.Screen, 5004, 0, Array.Empty<BusValue>()) });
        var answer = new BusReply(3, new BusValue[] { new IntValue(1) });
        var second = new BusEvents(new[] { new BusEvent(BusSide.Show, 20003, Body, Array.Empty<BusValue>()) });

        friend.Heard(HostId, Bytes(first), now: 1001);
        friend.Heard(HostId, Bytes(answer), now: 1001);
        friend.Heard(HostId, Bytes(second), now: 1001);

        Assert.Equal(5004, Assert.IsType<BusEvents>(friend.World.TakeBus()).Events[0].Key);
        Assert.Equal(3, Assert.IsType<BusReply>(friend.World.TakeBus()).Token);
        Assert.Equal(20003, Assert.IsType<BusEvents>(friend.World.TakeBus()).Events[0].Key);
        Assert.Null(friend.World.TakeBus());
    }

    [Fact]
    public void Screen_events_a_copy_doesnt_show_are_dropped()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new BusEvents(new[] { new BusEvent(BusSide.Screen, 5004, 0, Array.Empty<BusValue>()) })), now: 1001);
        friend.Heard(HostId, Bytes(new BusReply(3, Array.Empty<BusValue>())), now: 1001);
        friend.World.DropBus();

        Assert.Null(friend.World.TakeBus());
    }

    [Fact]
    public void Screen_events_sent_while_the_save_loads_are_skipped()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new BusEvents(new[] { new BusEvent(BusSide.Screen, 5004, 0, Array.Empty<BusValue>()) })), now: 1001);
        friend.Loaded();

        Assert.Null(friend.World.TakeBus());
    }

    [Fact]
    public void Screen_calls_go_to_the_host_on_the_reliable_channel()
    {
        var friend = Playing(Ask());
        _link.Take();
        var call = new BusCall(3007, 0, "Take", new BusValue[] { new IntValue(7) });

        friend.SendCalls(new[] { call });

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(HostId, sent.To);
        Assert.True(sent.IsReliable);
        Assert.Equal(BusTests.Describe(call), BusTests.Describe(Assert.Single(Assert.IsType<BusCalls>(sent.Message).Calls)));
    }

    [Fact]
    public void Screen_calls_before_the_world_is_ready_are_not_sent()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);
        _link.Take();

        friend.SendCalls(new[] { new BusCall(3007, 0, "Take", Array.Empty<BusValue>()) });

        Assert.Empty(_link.Sent);
    }

    private static readonly ModMessage SomeMod = new("AnExiledDev.PackRat.moves", new byte[] { 4, 5, 6 });

    [Fact]
    public void A_mod_message_while_the_save_loads_waits_for_the_world_and_comes_out_in_order()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(SomeMod), now: 1001);
        friend.Heard(HostId, Bytes(new ModMessage("second", Array.Empty<byte>())), now: 1001);
        friend.Loaded();

        Assert.Equal(SomeMod.Body, friend.World.TakeMod()!.Body);
        Assert.Equal("second", friend.World.TakeMod()!.Channel);
        Assert.Null(friend.World.TakeMod());
    }

    [Fact]
    public void A_mod_message_before_the_save_starts_is_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(SomeMod), now: 1000);

        Assert.Null(friend.World.TakeMod());
    }

    [Fact]
    public void A_mod_message_to_the_host_goes_on_the_reliable_channel_once_the_world_is_in()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);
        _link.Take();

        Assert.False(friend.SendMod("early", new byte[] { 1 }));

        friend.Loaded();

        Assert.True(friend.SendMod(SomeMod.Channel, SomeMod.Body));
        var sent = Assert.Single(_link.Sent);
        Assert.Equal(HostId, sent.To);
        Assert.True(sent.IsReliable);
        Assert.Equal(SomeMod.Channel, Assert.IsType<ModMessage>(sent.Message).Channel);
    }

    [Fact]
    public void A_mod_message_to_the_host_bigger_than_the_limit_is_not_sent()
    {
        var friend = Playing(Ask());
        _link.Take();

        Assert.False(friend.SendMod("big", new byte[ModMessage.MostBodyBytes + 1]));
        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void A_mod_message_to_the_host_on_a_channel_too_long_to_read_is_not_sent()
    {
        var friend = Playing(Ask());
        _link.Take();

        // The host would find it unreadable, and enough of those get the friend sent away.
        Assert.False(friend.SendMod(new string('c', ModMessage.MostChannelChars + 1), new byte[] { 1 }));
        Assert.Empty(_link.Sent);

        Assert.True(friend.SendMod(new string('c', ModMessage.MostChannelChars), new byte[] { 1 }));
        Assert.Single(_link.Sent);
    }

    // ---- Password, mods, kicking and pings ----

    private static readonly JoinDetails Details = new("fox", new[] { new ModEntry("AnExiledDev.PackRat", "Pack Rat", "0.5.1") });

    [Fact]
    public void Details_go_out_just_before_the_hello_on_the_reliable_channel()
    {
        _ = new FriendSession(_link, _game, HostId, Hello, now: 1000, details: Details);

        Assert.Collection(_link.Sent,
            sent => Assert.Equal(Details.Password, Assert.IsType<JoinDetails>(sent.Message).Password),
            sent => Assert.Equal(Hello, sent.Message));
        Assert.All(_link.Sent, sent => Assert.True(sent.IsReliable));
    }

    [Fact]
    public void A_wrong_password_ends_the_session_with_the_reason()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new Refuse(RefuseReason.WrongPassword, "")), now: 1001);

        Assert.Equal(EndReason.Refused, friend.Ended);
        Assert.Equal(RefuseReason.WrongPassword, friend.Refusal?.Reason);
    }

    [Fact]
    public void The_hosts_mods_are_kept_even_when_the_host_turns_the_friend_away()
    {
        var friend = Ask();
        var mods = new[] { new ModEntry("AnExiledDev.Multiplayer", "Multiplayer", "0.10.0") };

        friend.Heard(HostId, Bytes(new HostMods(mods)), now: 1001);
        friend.Heard(HostId, Bytes(new Refuse(RefuseReason.WrongPassword, "")), now: 1001);

        Assert.Equal(mods, friend.HostModList);
    }

    [Fact]
    public void The_hosts_mods_are_unknown_until_it_says()
    {
        var friend = Ask();

        Assert.Null(friend.HostModList);
    }

    [Fact]
    public void Being_kicked_ends_the_session_as_kicked()
    {
        var friend = Playing(Ask());

        friend.Heard(HostId, Bytes(new Kick()), now: 1001);

        Assert.Equal(FriendState.Ended, friend.State);
        Assert.Equal(EndReason.Kicked, friend.Ended);
    }

    [Fact]
    public void A_ping_from_the_host_is_answered_with_its_stamp_on_the_fast_channel()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.Heard(HostId, Bytes(new Ping(4242)), now: 1001);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new Pong(4242), sent.Message);
        Assert.False(sent.IsReliable);
    }

    [Fact]
    public void A_ping_from_someone_else_is_not_answered()
    {
        var friend = Playing(Ask());
        _link.Take();

        friend.Heard(Stranger, Bytes(new Ping(4242)), now: 1001);

        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void A_note_of_items_taken_waits_for_the_game_once_the_save_is_in()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);
        var taken = new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }) });

        friend.Heard(HostId, Bytes(taken), now: 1001);

        Assert.Equal(taken.Items, friend.World.TakeItemsTaken()?.Items);
        Assert.Null(friend.World.TakeItemsTaken());
    }

    [Fact]
    public void A_note_of_items_taken_before_the_save_is_ignored()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }) })), now: 1001);

        Assert.Null(friend.World.TakeItemsTaken());
    }

    [Fact]
    public void Showing_a_take_tells_the_host_on_the_reliable_channel_so_it_can_forget_the_note()
    {
        var friend = Playing(Ask());
        friend.Heard(HostId, Bytes(new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }) })), now: 1001);
        _link.Take();

        friend.World.TakeItemsTaken();

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new long[] { 7 }, Assert.IsType<TakenSeen>(sent.Message).Notes);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_take_sent_again_is_not_shown_twice_but_the_host_still_hears_it_arrived()
    {
        var friend = Playing(Ask());
        var taken = Bytes(new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }) }));
        friend.Heard(HostId, taken, now: 1001);
        friend.World.TakeItemsTaken();
        _link.Take();

        friend.Heard(HostId, taken, now: 1002);

        Assert.Null(friend.World.TakeItemsTaken());
        Assert.Equal(new long[] { 7 }, Assert.IsType<TakenSeen>(Assert.Single(_link.Sent).Message).Notes);
    }

    [Fact]
    public void Only_the_new_takes_in_a_note_are_shown()
    {
        var friend = Playing(Ask());
        friend.Heard(HostId, Bytes(new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }) })), now: 1001);
        friend.World.TakeItemsTaken();

        friend.Heard(HostId, Bytes(new ItemsTaken(new[] { new TakenNote(7, new[] { new TakenItem(1001, 3) }), new TakenNote(8, new[] { new TakenItem(20345, 1) }) })), now: 1002);

        Assert.Equal(new[] { new TakenItem(20345, 1) }, friend.World.TakeItemsTaken()?.Items);
    }

    [Fact]
    public void Who_is_in_comes_with_the_save_and_each_change_replaces_it()
    {
        var friend = Ask();
        Receive(friend, SaveBytes);

        friend.Heard(HostId, Bytes(new Roster(new[] { new RosterEntry(0, "Ann", IsHost: true, -1, 3) })), now: 1001);
        friend.Heard(HostId, Bytes(new Roster(new[] { new RosterEntry(0, "Ann", IsHost: true, -1, 3), new RosterEntry(76561198000000001, "Bo", IsHost: false, 40, 3) })), now: 1002);

        Assert.Equal(new[] { "Ann", "Bo" }, friend.Roster?.Select(player => player.Name));
    }

    [Fact]
    public void Who_is_in_is_unknown_before_the_save()
    {
        var friend = Ask();

        friend.Heard(HostId, Bytes(new Roster(new[] { new RosterEntry(0, "Ann", IsHost: true, -1, 3) })), now: 1001);

        Assert.Null(friend.Roster);
    }
}

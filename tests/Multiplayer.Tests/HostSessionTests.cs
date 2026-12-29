using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostSessionTests
{
    private const string ModVersion = "0.2.0";
    private const string GameBuild = "1.1.21271";
    private const ulong Ann = 76561198000000001;
    private const ulong Bob = 76561198000000002;

    private readonly FakeLink _link = new();
    private readonly FakeHostGame _game = new();
    private readonly List<string> _log = new();

    private HostSession Host(int mostFriends = 3) => new(_link, _game, ModVersion, GameBuild, mostFriends, now: 1000, _log.Add);

    private static byte[] Bytes(Message message) => Protocol.Encode(message);

    private static byte[] HelloFrom(string name, string modVersion = ModVersion) => Bytes(new Hello(modVersion, GameBuild, name));

    private static readonly BusCalls SomeCalls = new(new[] { new BusCall(3009, 0, "Take", new BusValue[] { new IntValue(7) }) });

    /// <summary>Lets a friend in and sends them the whole save.</summary>
    private static void Join(HostSession host, ulong player, string name, double now = 1000)
    {
        host.Heard(player, HelloFrom(name), now);

        while (host.Friends.Any(f => f.Player == player && !f.HasSave)) host.Tick(now);
    }

    [Fact]
    public void A_friend_on_the_same_versions_is_welcomed_with_their_character_and_the_saves_size_and_hash()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        var welcome = Assert.Single(_link.To<Welcome>(Ann));
        Assert.Equal(_game.Bodies[Ann], welcome.YourBody);
        Assert.Equal(_game.SaveBytes!.Length, welcome.SaveLength);
        Assert.Equal(Joining.Hash(_game.SaveBytes!), welcome.SaveHash);
        Assert.True(_link.Sent.Single().IsReliable);
    }

    [Fact]
    public void A_friend_on_another_mod_version_is_refused_and_not_added()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann", modVersion: "0.1.0"), now: 1000);

        Assert.Equal(new Refuse(RefuseReason.DifferentModVersion, ModVersion), Assert.Single(_link.To<Refuse>(Ann)));
        Assert.Empty(host.Friends);
        Assert.Empty(_game.Bodies);
    }

    [Fact]
    public void A_second_friend_with_a_name_already_in_is_turned_away_so_each_keeps_their_character()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Bob, HelloFrom("Ann"), now: 1001);

        Assert.Equal(RefuseReason.NameTaken, Assert.Single(_link.To<Refuse>(Bob)).Reason);
        Assert.Equal(Ann, Assert.Single(host.Friends).Player);
    }

    [Fact]
    public void A_friend_who_types_their_name_in_small_letters_gets_the_character_kept_for_them()
    {
        var host = Host();
        _game.Known.Add("Ann");

        Join(host, Ann, "ann");

        Assert.Equal("Ann", Assert.Single(_game.AskedFor));
        Assert.Equal("Ann", Assert.Single(host.Friends).Name);
    }

    [Fact]
    public void A_second_friend_cannot_join_with_the_same_name_in_small_letters()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _game.Known.Add("Ann");

        host.Heard(Bob, HelloFrom("ann"), now: 1001);

        Assert.Equal(RefuseReason.NameTaken, Assert.Single(_link.To<Refuse>(Bob)).Reason);
    }

    [Fact]
    public void A_name_is_free_again_once_its_friend_left()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Ann, Bytes(new Bye()), now: 1001);

        host.Heard(Bob, HelloFrom("Ann"), now: 1002);

        Assert.Single(_link.To<Welcome>(Bob));
    }

    [Fact]
    public void A_friend_joining_again_on_the_same_connection_keeps_their_name()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, HelloFrom("Ann"), now: 1001);

        Assert.Empty(_link.To<Refuse>(Ann));
        Assert.Equal(2, _link.To<Welcome>(Ann).Count);
    }

    [Fact]
    public void A_full_game_refuses_the_next_friend()
    {
        var host = Host(mostFriends: 1);

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);

        Assert.Equal(RefuseReason.Full, Assert.Single(_link.To<Refuse>(Bob)).Reason);
        Assert.Single(host.Friends);
    }

    [Fact]
    public void The_save_goes_out_one_piece_per_tick_in_order_and_on_the_reliable_channel()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        _link.Take();

        host.Tick(1000);
        var first = Assert.Single(_link.Take());
        host.Tick(1000);
        host.Tick(1000);

        var pieces = new[] { first }.Concat(_link.Take()).ToList();
        var chunks = pieces.Select(p => Assert.IsType<SaveChunk>(p.Message)).ToList();
        Assert.All(pieces, p => Assert.True(p.IsReliable));
        Assert.Equal(new[] { 0, Joining.ChunkBytes, 2 * Joining.ChunkBytes }, chunks.Select(c => c.Offset));
        Assert.Equal(_game.SaveBytes, chunks.SelectMany(c => c.Bytes).ToArray());
    }

    [Fact]
    public void A_friend_has_the_save_only_once_the_last_piece_went_out()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1000);
        host.Tick(1000);
        Assert.False(host.Friends.Single().HasSave);

        host.Tick(1000);
        Assert.True(host.Friends.Single().HasSave);
    }

    [Fact]
    public void How_much_of_the_save_went_out_grows_with_each_piece()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        var parts = new List<float> { host.Friends.Single().SavePart };

        for (var i = 0; i < 3; i++)
        {
            host.Tick(1000);
            parts.Add(host.Friends.Single().SavePart);
        }

        Assert.Equal(new[] { 0f, 1f / 3, 2f / 3, 1f }, parts, new FloatNear());
    }

    private sealed class FloatNear : IEqualityComparer<float>
    {
        public bool Equals(float a, float b) => Math.Abs(a - b) < 0.001f;

        public int GetHashCode(float value) => 0;
    }

    /// <summary>The friend's copy saying it shows the host's screens.</summary>
    private static void ShowsScreens(HostSession host, ulong player, bool isOn = true) =>
        host.Heard(player, Bytes(new ScreenSharing(isOn)), now: 1001);

    [Fact]
    public void Only_friends_whose_copies_show_the_hosts_screens_are_listed_for_them()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        host.Heard(76561198000000003, HelloFrom("Cy"), now: 1000);
        ShowsScreens(host, Ann);
        var bodies = new HashSet<long> { 99 };

        host.FriendsShowingScreens(bodies);

        Assert.Equal(new[] { _game.Bodies[Ann] }, bodies);
    }

    [Fact]
    public void A_friends_screens_are_filled_each_time_their_copy_starts_showing_them()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        // Off then on in one go still empties the friend's screens, so they need filling again.
        ShowsScreens(host, Ann);
        ShowsScreens(host, Ann);
        ShowsScreens(host, Ann, isOn: false);
        ShowsScreens(host, Ann);

        Assert.Equal(new[] { _game.Bodies[Ann], _game.Bodies[Ann] }, _game.ScreensStarted);
    }

    [Fact]
    public void A_friend_without_the_whole_save_gets_no_screens_filled()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        ShowsScreens(host, Ann);

        Assert.Empty(_game.ScreensStarted);
    }

    [Fact]
    public void A_friend_whose_copy_stopped_showing_screens_is_no_longer_listed()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        ShowsScreens(host, Ann);
        ShowsScreens(host, Ann, isOn: false);
        var bodies = new HashSet<long>();

        host.FriendsShowingScreens(bodies);

        Assert.Empty(bodies);
        Assert.Contains(_log, line => line.Contains("Ann's copy stopped showing"));
    }

    [Fact]
    public void A_friend_saying_it_shows_screens_before_the_whole_save_went_is_not_listed()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        ShowsScreens(host, Ann);
        var bodies = new HashSet<long>();

        host.FriendsShowingScreens(bodies);

        Assert.Empty(bodies);
    }

    [Fact]
    public void Friends_hear_once_that_the_host_shares_its_screens_and_again_when_it_stops()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Tick(1000);
        _link.Take();

        host.SharesScreens = true;
        host.Tick(1000.1);
        host.Tick(1000.2);
        host.SharesScreens = false;
        host.Tick(1000.3);

        Assert.Equal(new[] { true, false }, _link.To<ScreenSharing>(Ann).Select(sharing => sharing.IsOn));
        Assert.All(_link.Sent.Where(sent => sent.Message is ScreenSharing), sent => Assert.True(sent.IsReliable));
    }

    [Fact]
    public void A_friends_screens_are_filled_again_when_the_host_shares_its_screens_again()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.SharesScreens = true;
        host.Tick(1001);
        ShowsScreens(host, Ann);

        // The friend heard off and on in one frame, so it never says again that it shows the host's screens.
        host.SharesScreens = false;
        host.Tick(1001.1);
        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.ScreensStarted);

        host.SharesScreens = true;
        host.Tick(1001.2);

        Assert.Equal(new[] { _game.Bodies[Ann], _game.Bodies[Ann] }, _game.ScreensStarted);
    }

    [Fact]
    public void A_friend_still_getting_the_save_hears_about_shared_screens_only_once_it_has_it()
    {
        var host = Host();
        host.SharesScreens = true;
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1000);

        Assert.Empty(_link.To<ScreenSharing>(Ann));

        while (!host.Friends.Single().HasSave) host.Tick(1000);
        host.Tick(1000);

        Assert.True(Assert.Single(_link.To<ScreenSharing>(Ann)).IsOn);
    }

    [Fact]
    public void A_host_that_never_shares_its_screens_never_says_so()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Tick(1000);

        Assert.Empty(_link.To<ScreenSharing>(Ann));
    }

    [Fact]
    public void Updates_go_only_to_friends_who_have_the_whole_save()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);
        _link.Take();

        host.ToEveryone(new Poses(5, Array.Empty<AgentPose>()), isReliable: false);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(Ann, sent.To);
        Assert.False(sent.IsReliable);
    }

    [Fact]
    public void A_friends_screen_calls_run_as_their_character_in_order()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        ShowsScreens(host, Ann);
        var open = new BusCall(19003, 0, "Open", Array.Empty<BusValue>());
        var take = new BusCall(3009, 0, "Take", new BusValue[] { new IntValue(7) });

        host.Heard(Ann, Bytes(new BusCalls(new[] { open, take })), now: 1001);

        var body = _game.Bodies[Ann];
        Assert.Equal(new[] { (body, BusTests.Describe(open)), (body, BusTests.Describe(take)) }, _game.Ran.Select(ran => (ran.Body, BusTests.Describe(ran.Call))));
    }

    [Fact]
    public void A_friends_screen_questions_go_to_the_hosts_game_to_answer_for_their_character()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        ShowsScreens(host, Ann);
        var question = new BusCall(3059, 0, "QuickStore", new BusValue[] { new CallbackValue(0) });

        host.Heard(Ann, Bytes(new BusQuestions(new[] { question })), now: 1001);

        var asked = Assert.Single(_game.Questions);
        Assert.Equal(_game.Bodies[Ann], asked.Body);
        Assert.Equal(BusTests.Describe(question), BusTests.Describe(asked.Question));
    }

    [Fact]
    public void Questions_from_a_friend_whose_copy_does_not_show_the_hosts_screens_are_not_answered()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        var question = new BusCall(3059, 0, "QuickStore", new BusValue[] { new CallbackValue(0) });

        host.Heard(Ann, Bytes(new BusQuestions(new[] { question })), now: 1001);

        Assert.Empty(_game.Questions);
    }

    [Fact]
    public void A_call_from_a_friend_whose_copy_does_not_show_the_hosts_screens_is_skipped()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(SomeCalls), now: 1001);

        Assert.Empty(_game.Ran);
        Assert.Contains(_log, line => line.Contains("Skipped screen calls from Ann (1)"));
    }

    [Fact]
    public void A_call_from_a_friend_still_getting_the_save_is_ignored()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Heard(Ann, Bytes(SomeCalls), now: 1000);

        Assert.Empty(_game.Ran);
    }

    [Fact]
    public void A_call_from_someone_who_never_joined_is_ignored()
    {
        var host = Host();

        host.Heard(Bob, Bytes(SomeCalls), now: 1000);

        Assert.Empty(_game.Ran);
        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void A_ping_is_answered_with_the_same_stamp_on_the_unreliable_channel()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        host.Heard(Ann, Bytes(new Ping(123456)), now: 1001);

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new Pong(123456), sent.Message);
        Assert.False(sent.IsReliable);
    }

    [Fact]
    public void A_friend_who_says_bye_is_removed_and_the_game_is_told()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(new Bye()), now: 1001);

        Assert.Empty(host.Friends);
        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.LeftBodies);
    }

    [Fact]
    public void A_friend_heard_from_recently_stays()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(new Ping(1)), now: 1020);
        host.Tick(1000 + HostSession.SilentSeconds + 5);

        Assert.Single(host.Friends);
        Assert.Empty(_game.LeftBodies);
    }

    [Fact]
    public void A_friend_silent_too_long_is_dropped_and_the_game_is_told()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        _link.Take();
        var dropped = 1000 + HostSession.SilentSeconds + 0.1;

        host.Tick(dropped);

        Assert.Empty(host.Friends);
        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.LeftBodies);

        // A bye would tell Ann's copy the host left, and it would not join again.
        Assert.Single(_link.To<Dropped>(Ann));
        Assert.Empty(_link.To<Bye>(Ann));

        // The connection is shut once the message had time to get there, not before.
        host.Tick(dropped + 1);
        Assert.Empty(_link.Closed);
        host.Tick(dropped + 1 + HostSession.CloseAfterSeconds);
        Assert.Equal(new[] { Ann }, _link.Closed);
    }

    [Fact]
    public void A_friend_who_joins_again_starts_over_with_the_same_character()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        var body = _game.Bodies[Ann];
        _link.Take();

        host.Heard(Ann, HelloFrom("Ann"), now: 1010);

        Assert.Equal(new[] { body }, _game.LeftBodies);
        Assert.Equal(body, Assert.Single(_link.To<Welcome>(Ann)).YourBody);
        Assert.False(Assert.Single(host.Friends).HasSave);
    }

    [Fact]
    public void A_friend_joining_again_does_not_count_against_the_limit()
    {
        var host = Host(mostFriends: 1);
        Join(host, Ann, "Ann");
        _link.Take();

        host.Heard(Ann, HelloFrom("Ann"), now: 1010);

        Assert.Empty(_link.To<Refuse>(Ann));
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void A_message_that_cannot_be_read_is_dropped_and_logged()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        host.Heard(Ann, new byte[] { 0xEE, 1, 2 }, now: 1001);

        Assert.Empty(_link.Sent);
        Assert.Single(host.Friends);
        Assert.Contains(_log, line => line.Contains("can't be read"));
    }

    [Fact]
    public void Stopping_says_bye_to_everyone_and_leaves_their_characters_alone()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);
        _link.Take();

        host.Stop();

        Assert.Equal(new[] { Ann, Bob }, _link.Sent.Where(s => s.Message is Bye).Select(s => s.To).Order());
        Assert.Empty(host.Friends);
        Assert.Empty(_game.LeftBodies);
    }

    [Fact]
    public void Moving_tells_every_friend_to_join_again_and_lets_nobody_in_until_the_new_world_is_ready()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        host.Move();
        host.Heard(Bob, HelloFrom("Bob"), now: 1001);

        Assert.Single(_link.To<Moving>(Ann));
        Assert.Empty(_link.To<Welcome>(Bob));
        Assert.Empty(host.Friends);
    }

    [Fact]
    public void Friends_who_asked_while_the_new_world_loaded_get_in_with_it()
    {
        var host = Host();
        var trip = new FakeHostGame { SaveBytes = new byte[] { 1, 2, 3 } };
        Join(host, Ann, "Ann");
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1001);
        _link.Take();

        host.Moved(trip, now: 1005);

        var welcome = Assert.Single(_link.To<Welcome>(Ann));
        Assert.Equal(trip.Bodies[Ann], welcome.YourBody);
        Assert.Equal(3, welcome.SaveLength);
        Assert.Equal("Ann", Assert.Single(host.Friends).Name);
    }

    [Fact]
    public void A_friend_waiting_for_the_new_world_is_answered_so_they_dont_give_up()
    {
        var host = Host();
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Heard(Ann, Bytes(new Ping(5)), now: 1020);
        host.Tick(1045);
        host.Moved(new FakeHostGame(), now: 1046);

        Assert.Equal(new Pong(5), Assert.Single(_link.To<Pong>(Ann)));
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void A_friend_who_goes_quiet_while_waiting_is_let_go()
    {
        var host = Host();
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1000 + HostSession.SilentSeconds + 1);
        host.Moved(new FakeHostGame(), now: 1040);

        Assert.Empty(_link.To<Welcome>(Ann));
        Assert.Empty(host.Friends);
    }

    [Fact]
    public void The_closed_world_is_never_read_while_the_next_one_loads()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Move();
        var readsBefore = _game.TimeReads;

        host.Tick(1000 + 10 * HostSession.StatusSeconds);

        Assert.Equal(readsBefore, _game.TimeReads);
    }

    [Fact]
    public void Stopping_while_the_new_world_loads_says_bye_to_friends_still_waiting()
    {
        var host = Host();
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Stop();
        host.Moved(new FakeHostGame(), now: 1001);

        Assert.Single(_link.To<Bye>(Ann));
        Assert.Empty(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void Host_time_counts_milliseconds_from_when_hosting_started()
    {
        var host = Host();

        Assert.Equal(0, host.HostMs(1000));
        Assert.Equal(2500, host.HostMs(1002.5));
    }

    [Fact]
    public void A_friends_orders_go_to_their_character_in_the_order_given()
    {
        var host = Host();
        var steps = new Order[] { new ClearQueued(), new QueueAction(1, -1, Pose.Origin), new StartQueued() };

        Join(host, Ann, "Ann");
        host.Heard(Ann, Bytes(new Orders(steps)), now: 1000);

        Assert.Equal(steps.Select(step => (_game.Bodies[Ann], step)), _game.Ordered);
    }

    [Fact]
    public void A_map_jump_action_from_a_friend_is_never_run_since_it_would_move_the_host()
    {
        var host = Host();
        var walk = new QueueAction(1, -1, Pose.Origin);

        Join(host, Ann, "Ann");
        host.Heard(Ann, Bytes(new Orders(new Order[] { new QueueAction(QueueAction.MapJump, -1, Pose.Origin), walk })), now: 1000);

        Assert.Equal(new[] { (_game.Bodies[Ann], (Order)walk) }, _game.Ordered);
    }

    [Fact]
    public void Orders_from_a_friend_still_getting_the_save_are_ignored()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.Heard(Ann, Bytes(new Orders(new Order[] { new StartQueued() })), now: 1000);

        Assert.Empty(_game.Ordered);
    }

    [Fact]
    public void A_message_that_breaks_something_on_the_host_is_dropped_and_the_messages_after_it_still_run()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        _game.ThrowingBodies.Add(_game.Bodies[Ann]);
        _link.Take();

        host.Heard(Ann, Bytes(new Orders(new Order[] { new StartQueued() })), now: 1001);
        host.Heard(Ann, Bytes(new Ping(5)), now: 1001);

        Assert.Equal(new Pong(5), Assert.Single(_link.To<Pong>(Ann)));
        Assert.Contains(_log, line => line.Contains("Couldn't handle a message from"));
    }

    [Fact]
    public void Once_the_save_is_sent_a_friend_gets_their_own_character_since_saves_leave_it_out()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        _link.Take();
        host.Tick(1000);

        var body = Assert.Single(_link.To<AgentBytes>(Ann));
        Assert.Equal(_game.Bodies[Ann], body.Agent);
        Assert.Equal(FakeHostGame.BodyBytes(body.Agent), body.Save);
        Assert.True(_link.Sent.Single().IsReliable);
    }

    [Fact]
    public void Each_character_is_sent_once()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        host.Tick(1000);
        _link.Take();
        host.Tick(1000);
        host.Tick(1000);

        Assert.Empty(_link.To<AgentBytes>(Ann));
    }

    [Fact]
    public void Friends_get_each_others_characters_whoever_joined_first()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        host.Tick(1000);
        Join(host, Bob, "Bob");
        host.Tick(1000);

        Assert.Equal(new[] { _game.Bodies[Ann], _game.Bodies[Bob] }, _link.To<AgentBytes>(Ann).Select(a => a.Agent).OrderBy(a => a));
        Assert.Equal(new[] { _game.Bodies[Ann], _game.Bodies[Bob] }, _link.To<AgentBytes>(Bob).Select(a => a.Agent).OrderBy(a => a));
    }

    [Fact]
    public void A_character_that_fails_to_save_is_skipped_and_the_rest_still_go()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _game.BrokenBodies.Add(_game.Bodies[Ann]);
        host.Tick(1000);

        Assert.Equal(new[] { _game.Bodies[Bob] }, _link.To<AgentBytes>(Bob).Select(a => a.Agent));
        Assert.Contains(_log, line => line.Contains("Couldn't save Ann's character"));
    }

    [Fact]
    public void Something_the_host_made_goes_straight_to_a_friend_who_has_the_save()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        _link.Take();
        host.WorldChanged(new AgentGone(40));

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(new AgentGone(40), sent.Message);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_friend_still_getting_the_save_gets_what_changed_after_it_in_order()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentMade(40, MadeKind.Package, new byte[] { 1 }));
        host.WorldChanged(new AgentGone(40));

        Assert.Empty(_link.To<AgentGone>(Ann));

        while (!host.Friends.Single().HasSave) host.Tick(1000);
        host.Tick(1000);

        var order = _link.To<Message>(Ann).Where(m => m is SaveChunk or AgentMade or AgentGone).ToList();
        Assert.All(order.SkipLast(2), m => Assert.IsType<SaveChunk>(m));
        Assert.IsType<AgentMade>(order[^2]);
        Assert.Equal(new AgentGone(40), order[^1]);
    }

    [Fact]
    public void A_change_right_after_the_last_piece_of_the_save_still_comes_after_the_ones_held_for_it()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentMade(40, MadeKind.Furniture, new byte[] { 1 }));

        while (!host.Friends.Single().HasSave) host.Tick(1000);
        host.WorldChanged(new AgentGone(40));

        var changes = _link.To<Message>(Ann).Where(m => m is AgentMade or AgentGone).ToList();
        Assert.Equal(2, changes.Count);
        Assert.IsType<AgentMade>(changes[0]);
        Assert.Equal(new AgentGone(40), changes[1]);
    }

    [Fact]
    public void A_new_friend_gets_what_the_save_leaves_out_after_the_save_and_before_later_changes()
    {
        var host = Host();
        var ground = Assert.Single(GroundDiff.All(new[] { new GroundItem(40, 1, 0f, 0f, 0f, 0f, false, true, 1001, 1, new byte[] { 1 }) }));

        _game.Unsaved.Add(ground);
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentGone(41));

        Assert.Empty(_link.To<GroundItems>(Ann));

        while (!host.Friends.Single().HasSave) host.Tick(1000);
        host.Tick(1000);

        var order = _link.To<Message>(Ann).Where(m => m is SaveChunk or GroundItems or AgentGone).ToList();
        Assert.All(order.SkipLast(2), m => Assert.IsType<SaveChunk>(m));
        Assert.True(Assert.IsType<GroundItems>(order[^2]).IsAll);
        Assert.Equal(new AgentGone(41), order[^1]);
    }

    [Fact]
    public void What_the_save_leaves_out_goes_only_to_the_friend_who_joined()
    {
        var host = Host();

        Join(host, Ann, "Ann");
        _game.Unsaved.AddRange(GroundDiff.All(Array.Empty<GroundItem>()));
        Join(host, Bob, "Bob");
        host.Tick(1000);

        Assert.Empty(_link.To<GroundItems>(Ann));
        Assert.Single(_link.To<GroundItems>(Bob));
    }

    [Fact]
    public void What_was_held_for_a_friend_goes_out_only_once()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentGone(40));

        while (!host.Friends.Single().HasSave) host.Tick(1000);
        host.Tick(1000);
        host.Tick(1000);

        Assert.Single(_link.To<AgentGone>(Ann));
    }

    [Fact]
    public void A_host_that_cannot_make_a_character_refuses_the_friend()
    {
        var host = Host();

        _game.CanMakeBodies = false;
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        Assert.Equal(RefuseReason.NoCharacter, Assert.Single(_link.To<Refuse>(Ann)).Reason);
        Assert.Empty(host.Friends);
    }

    [Fact]
    public void A_host_that_cannot_save_refuses_the_friend()
    {
        var host = Host();

        _game.SaveBytes = null;
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        Assert.Equal(RefuseReason.NoSave, Assert.Single(_link.To<Refuse>(Ann)).Reason);
        Assert.Empty(host.Friends);

        // The game made a character for them, and hears they left so it doesn't stay in the world.
        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.LeftBodies);
    }

    [Fact]
    public void Each_second_every_friend_gets_the_time_and_their_own_characters_needs()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        host.Tick(1000);
        _link.Take();

        host.Tick(1000 + HostSession.StatusSeconds);

        foreach (var player in new[] { Ann, Bob })
        {
            Assert.Equal(_game.TimeNow, Assert.Single(_link.To<TimeOfDay>(player)));

            var needs = Assert.Single(_link.To<Needs>(player));
            Assert.Equal(_game.Bodies[player], needs.Agent);
            Assert.Equal(FakeHostGame.NeedsOf(_game.Bodies[player]), needs.Values);
        }

        Assert.All(_link.Sent, sent => Assert.False(sent.IsReliable));
    }

    [Fact]
    public void The_time_and_needs_go_out_once_a_second_not_every_tick()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Tick(1001);
        _link.Take();

        host.Tick(1001.5);
        Assert.Empty(_link.To<Needs>(Ann));

        host.Tick(1002);
        Assert.Single(_link.To<Needs>(Ann));
        Assert.Single(_link.To<TimeOfDay>(Ann));
    }

    [Fact]
    public void A_friend_still_getting_the_save_gets_no_time_or_needs()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1001);

        Assert.Empty(_link.To<TimeOfDay>(Ann));
        Assert.Empty(_link.To<Needs>(Ann));
    }

    [Fact]
    public void What_the_game_cannot_read_is_left_out_and_the_rest_still_goes()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _game.TimeNow = null;
        _game.UnreadableNeeds.Add(_game.Bodies[Ann]);
        _link.Take();

        host.Tick(1001);

        Assert.Empty(_link.To<TimeOfDay>(Ann));
        Assert.Empty(_link.To<Needs>(Ann));
        Assert.Equal(_game.Bodies[Bob], Assert.Single(_link.To<Needs>(Bob)).Agent);
    }

    [Fact]
    public void One_friend_whose_update_breaks_does_not_stop_the_others_getting_theirs()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        host.Tick(1000);
        _link.Take();
        _game.ThrowingBodies.Add(_game.Bodies[Ann]);

        host.Tick(1000 + HostSession.StatusSeconds);

        Assert.Equal(_game.Bodies[Bob], Assert.Single(_link.To<Needs>(Bob)).Agent);
        Assert.Single(_link.To<TimeOfDay>(Bob));
        Assert.Contains(_log, line => line.Contains("Couldn't send Ann their updates"));
    }

    private static readonly GameSpeed Fast = new(3, 2.5f, false);

    [Fact]
    public void A_speed_change_reaches_every_friend_on_the_reliable_channel_in_the_same_frame()
    {
        var host = Host();
        _game.SpeedNow = new GameSpeed(GameSpeed.Normal, 1, false);
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        host.Tick(1000);
        _link.Take();

        _game.SpeedNow = Fast;
        host.Tick(1000.2);

        foreach (var player in new[] { Ann, Bob }) Assert.Equal(new Speed(Fast, true), Assert.Single(_link.To<Speed>(player)));

        Assert.All(_link.Sent.Where(s => s.Message is Speed), sent => Assert.True(sent.IsReliable));
    }

    [Fact]
    public void An_unchanged_speed_goes_out_once_a_second_for_friends_who_joined_since()
    {
        var host = Host();
        _game.SpeedNow = Fast;
        Join(host, Ann, "Ann");
        host.Tick(1000);
        _link.Take();

        host.Tick(1000.5);
        Assert.Empty(_link.To<Speed>(Ann));

        host.Tick(1001);
        var sent = Assert.Single(_link.Sent, s => s.Message is Speed);
        Assert.False(sent.IsReliable);
    }

    [Fact]
    public void Turning_off_friends_changing_the_speed_tells_them_at_once()
    {
        var host = Host();
        _game.SpeedNow = Fast;
        Join(host, Ann, "Ann");
        host.Tick(1000);
        _link.Take();

        host.FriendsChangeSpeed = false;
        host.Tick(1000.1);

        Assert.False(Assert.Single(_link.To<Speed>(Ann)).FriendsMayChange);
    }

    [Fact]
    public void A_friend_still_getting_the_save_gets_no_speed()
    {
        var host = Host();
        _game.SpeedNow = Fast;
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1001);

        Assert.Empty(_link.To<Speed>(Ann));
    }

    [Fact]
    public void A_friend_may_press_a_speed_button_by_default()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(new SpeedRequest(GameSpeed.Paused)), now: 1000);

        Assert.Equal(new[] { GameSpeed.Paused }, _game.SpeedChanges);
    }

    [Fact]
    public void A_speed_button_from_a_friend_is_ignored_when_the_host_turned_it_off()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.FriendsChangeSpeed = false;

        host.Heard(Ann, Bytes(new SpeedRequest(3)), now: 1000);

        Assert.Empty(_game.SpeedChanges);
        Assert.Contains(_log, line => line.Contains("Ann") && line.Contains("speed"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void A_speed_the_game_does_not_have_is_ignored(int level)
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(new SpeedRequest(level)), now: 1000);

        Assert.Empty(_game.SpeedChanges);
    }

    [Fact]
    public void A_friend_s_skin_pick_is_kept_for_the_player_list()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Heard(Ann, Bytes(new SkinPick(1004)), now: 1000);

        Assert.Equal(1004, host.Friends.Single().Skin);
    }

    [Fact]
    public void A_friend_going_back_to_normal_drops_their_skin()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Ann, Bytes(new SkinPick(1004)), now: 1000);

        host.Heard(Ann, Bytes(new SkinPick(Skins.Normal)), now: 1001);

        Assert.Equal(Skins.Normal, host.Friends.Single().Skin);
    }

    [Fact]
    public void A_skin_this_copy_does_not_have_leaves_the_friend_looking_normal_and_says_so()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Ann, Bytes(new SkinPick(1004)), now: 1000);

        host.Heard(Ann, Bytes(new SkinPick(2)), now: 1001);

        Assert.Equal(Skins.Normal, host.Friends.Single().Skin);
        Assert.Contains(_log, line => line.Contains("Ann") && line.Contains("skin 2"));
    }

    [Fact]
    public void A_speed_button_from_a_friend_still_getting_the_save_is_ignored()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Heard(Ann, Bytes(new SpeedRequest(GameSpeed.Paused)), now: 1000);

        Assert.Empty(_game.SpeedChanges);
    }

    [Fact]
    public void A_message_for_one_friend_goes_only_to_the_friend_playing_that_character()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _link.Take();

        host.ToFriend(_game.Bodies[Bob], new Notice(NoticeKind.ScreenNotShared));

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(Bob, sent.To);
        Assert.Equal(new Notice(NoticeKind.ScreenNotShared), sent.Message);
        Assert.True(sent.IsReliable);
    }

    [Fact]
    public void A_message_for_a_character_nobody_plays_goes_nowhere()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        host.ToFriend(_game.Bodies[Ann] + 50, new Notice(NoticeKind.ScreenNotShared));

        Assert.Empty(_link.Sent);
    }

    private static readonly ModMessage SomeMod = new("AnExiledDev.PackRat.moves", new byte[] { 4, 5, 6 });

    [Fact]
    public void The_game_hears_a_friend_joined_once_they_have_the_whole_save_and_not_before()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        while (!host.Friends.Single().HasSave) host.Tick(1000);

        Assert.Empty(_game.JoinedBodies);

        host.Tick(1000);
        host.Tick(1000);

        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.JoinedBodies);
    }

    [Fact]
    public void A_friend_who_joins_again_is_announced_again_so_mods_send_them_what_they_keep()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Tick(1000);

        Join(host, Ann, "Ann", now: 1001);
        host.Tick(1001);

        Assert.Equal(new[] { _game.Bodies[Ann], _game.Bodies[Ann] }, _game.JoinedBodies);
    }

    [Fact]
    public void A_mod_message_from_a_friend_goes_to_the_game_with_their_character()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");

        host.Heard(Bob, Bytes(SomeMod), now: 1001);

        var heard = Assert.Single(_game.ModsHeard);
        Assert.Equal(_game.Bodies[Bob], heard.Body);
        Assert.Equal(SomeMod.Channel, heard.Message.Channel);
        Assert.Equal(SomeMod.Body, heard.Message.Body);
    }

    [Fact]
    public void A_mod_message_from_a_friend_still_getting_the_save_is_ignored()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Heard(Ann, Bytes(SomeMod), now: 1000);

        Assert.Empty(_game.ModsHeard);
    }

    [Fact]
    public void A_mod_message_goes_only_to_the_friend_who_plays_that_character_on_the_reliable_channel()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _link.Take();

        Assert.True(host.SendMod(_game.Bodies[Bob], SomeMod));

        var sent = Assert.Single(_link.Sent);
        Assert.Equal(Bob, sent.To);
        Assert.True(sent.IsReliable);
        Assert.Equal(SomeMod.Body, Assert.IsType<ModMessage>(sent.Message).Body);
    }

    [Fact]
    public void A_mod_message_for_nobody_here_or_someone_still_getting_the_save_is_not_sent()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);
        _link.Take();

        Assert.False(host.SendMod(_game.Bodies[Ann] + 50, SomeMod));
        Assert.False(host.SendMod(_game.Bodies[Bob], SomeMod));
        Assert.Empty(_link.Sent);
    }

    [Fact]
    public void A_mod_message_bigger_than_the_limit_is_not_sent()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();
        var big = new ModMessage("big", new byte[ModMessage.MostBodyBytes + 1]);

        Assert.False(host.SendMod(_game.Bodies[Ann], big));
        Assert.False(host.SendModToEveryone(big));
        Assert.True(host.SendMod(_game.Bodies[Ann], new ModMessage("fits", new byte[ModMessage.MostBodyBytes])));
        Assert.Single(_link.Sent);
    }

    [Fact]
    public void A_mod_message_on_a_channel_too_long_to_read_is_not_sent()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();
        var longChannel = new ModMessage(new string('c', ModMessage.MostChannelChars + 1), new byte[] { 1 });

        // Ann's copy would find it unreadable, and enough of those make it look broken.
        Assert.False(host.SendMod(_game.Bodies[Ann], longChannel));
        Assert.False(host.SendModToEveryone(longChannel));
        Assert.Empty(_link.Sent);

        Assert.True(host.SendModToEveryone(new ModMessage(new string('c', ModMessage.MostChannelChars), new byte[] { 1 })));
        Assert.Single(_link.Sent);
    }

    [Fact]
    public void A_mod_message_to_everyone_reaches_each_friend_with_the_save()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _link.Take();

        Assert.True(host.SendModToEveryone(SomeMod));

        Assert.Equal(new[] { Ann, Bob }, _link.Sent.Select(s => s.To).OrderBy(p => p));
    }

    [Fact]
    public void A_mod_message_to_everyone_with_nobody_in_says_nobody_got_it()
    {
        var host = Host();

        Assert.False(host.SendModToEveryone(SomeMod));
    }

    [Fact]
    public void What_the_world_did_while_the_save_went_out_reaches_the_friend_before_a_mod_message()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentGone(77));
        while (!host.Friends.Single().HasSave) host.Tick(1000);
        _link.Take();

        host.SendMod(_game.Bodies[Ann], SomeMod);

        Assert.Collection(_link.Sent.Select(s => s.Message), m => Assert.IsType<AgentGone>(m), m => Assert.IsType<ModMessage>(m));
    }

    // ---- Password, mods, kicking and pings ----

    private static readonly ModEntry[] HostsMods = { new("AnExiledDev.Multiplayer", "Multiplayer", ModVersion), new("AnExiledDev.PackRat", "Pack Rat", "0.5.1") };
    private static readonly ModEntry[] AnnsMods = { new("AnExiledDev.Multiplayer", "Multiplayer", ModVersion), new("AnExiledDev.SmoothMaps", "Smooth Maps", "0.3.0") };

    private static void AskWith(HostSession host, ulong player, string name, string password, double now = 1000)
    {
        host.Heard(player, Bytes(new JoinDetails(password, AnnsMods)), now);
        host.Heard(player, HelloFrom(name), now);
    }

    [Fact]
    public void With_a_password_set_a_friend_who_gives_another_one_is_turned_away()
    {
        var host = Host();
        host.Password = "fox";

        AskWith(host, Ann, "Ann", "wolf");

        Assert.Equal(new Refuse(RefuseReason.WrongPassword, ""), Assert.Single(_link.To<Refuse>(Ann)));
        Assert.Empty(host.Friends);
        Assert.Empty(_game.Bodies);
    }

    [Fact]
    public void A_crowd_of_wrong_passwords_forgets_the_oldest_address_and_keeps_the_newest()
    {
        var host = Host();
        host.Password = "fox";

        void Guess(ulong player, string address, double now)
        {
            _link.Addresses[player] = address;
            host.Heard(player, Bytes(new JoinDetails("wolf", Array.Empty<ModEntry>())), now);
            host.Heard(player, HelloFrom("Guest"), now);
        }

        for (var i = 0; i < HostSession.FreePasswordTries; i++) Guess((ulong)(10 + i), "first", 1000);
        for (var i = 0; i < HostSession.MostTries - 1; i++) Guess((ulong)(100 + i), $"filler {i}", 1001);
        for (var i = 0; i < HostSession.FreePasswordTries; i++) Guess((ulong)(5000 + i), "last", 1002);

        Guess(6000, "last", 1003);
        Guess(6001, "first", 1003);

        Assert.Equal(RefuseReason.TooManyTries, Assert.Single(_link.To<Refuse>(6000)).Reason);
        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(6001)).Reason);
    }

    [Fact]
    public void With_a_password_set_a_friend_who_sent_no_details_is_turned_away()
    {
        var host = Host();
        host.Password = "fox";

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Ann)).Reason);
    }

    [Fact]
    public void With_a_password_set_a_friend_who_gives_it_gets_in()
    {
        var host = Host();
        host.Password = "fox";

        AskWith(host, Ann, "Ann", "fox");

        Assert.Single(_link.To<Welcome>(Ann));
        Assert.Empty(_link.To<Refuse>(Ann));
    }

    [Fact]
    public void A_password_given_once_is_not_reused_for_a_later_hello()
    {
        var host = Host();
        host.Password = "fox";
        AskWith(host, Ann, "Ann", "fox");
        host.Heard(Ann, Bytes(new Bye()), now: 1001);

        host.Heard(Ann, HelloFrom("Ann"), now: 1002);

        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Ann)).Reason);
    }

    [Fact]
    public void Setting_a_password_keeps_friends_already_in()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        host.Password = "fox";
        host.Tick(1001);

        Assert.Equal(Ann, Assert.Single(host.Friends).Player);
    }

    [Fact]
    public void A_friend_who_asked_while_the_host_moved_still_needs_the_password_they_gave()
    {
        var host = Host();
        host.Password = "fox";
        host.Move();

        AskWith(host, Ann, "Ann", "fox");
        AskWith(host, Bob, "Bob", "wolf");
        host.Moved(_game, now: 1001);

        Assert.Single(_link.To<Welcome>(Ann));
        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Bob)).Reason);
    }

    [Fact]
    public void A_friend_who_sent_details_hears_the_hosts_mods_before_the_answer()
    {
        var host = Host();
        host.Mods = HostsMods;

        AskWith(host, Ann, "Ann", "");

        Assert.Collection(_link.Sent.Where(s => s.To == Ann).Select(s => s.Message).Take(2),
            m => Assert.Equal(HostsMods, Assert.IsType<HostMods>(m).Mods),
            m => Assert.IsType<Welcome>(m));
    }

    [Fact]
    public void A_friend_turned_away_still_hears_the_hosts_mods_so_they_can_see_what_differs()
    {
        var host = Host();
        host.Mods = HostsMods;
        host.Password = "fox";

        host.Heard(Ann, Bytes(new JoinDetails("fox", AnnsMods)), now: 1000);
        host.Heard(Ann, HelloFrom("Ann", modVersion: "0.1.0"), now: 1000);

        Assert.Single(_link.To<HostMods>(Ann));
        Assert.Equal(RefuseReason.DifferentModVersion, Assert.Single(_link.To<Refuse>(Ann)).Reason);
    }

    [Fact]
    public void A_friend_with_a_wrong_password_never_hears_the_hosts_mods()
    {
        var host = Host();
        host.Mods = HostsMods;
        host.Password = "fox";

        AskWith(host, Ann, "Ann", "wolf");
        host.Heard(Bob, Bytes(new JoinDetails("wolf", AnnsMods)), now: 1000);
        host.Heard(Bob, HelloFrom("Bob", modVersion: "0.1.0"), now: 1000);

        Assert.Empty(_link.To<HostMods>(Ann));
        Assert.Empty(_link.To<HostMods>(Bob));
    }

    [Fact]
    public void A_friend_who_sent_no_details_hears_nothing_about_mods()
    {
        var host = Host();
        host.Mods = HostsMods;

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        Assert.Empty(_link.To<HostMods>(Ann));
    }

    [Fact]
    public void The_host_knows_each_friends_mods_from_their_details()
    {
        var host = Host();

        AskWith(host, Ann, "Ann", "");
        Join(host, Bob, "Bob");

        Assert.Equal(AnnsMods, host.Friends.Single(f => f.Player == Ann).Mods);
        Assert.Null(host.Friends.Single(f => f.Player == Bob).Mods);
    }

    [Fact]
    public void A_kicked_friend_is_told_and_dropped_and_their_character_is_left_to_the_game()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        Join(host, Bob, "Bob");
        _link.Take();

        Assert.True(host.Kick(Ann));

        Assert.Single(_link.To<Kick>(Ann));
        Assert.True(_link.Sent.Single().IsReliable);
        Assert.Equal(Bob, Assert.Single(host.Friends).Player);
        Assert.Equal(new[] { _game.Bodies[Ann] }, _game.LeftBodies);
    }

    [Fact]
    public void Kicking_someone_who_is_not_in_does_nothing()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        Assert.False(host.Kick(Bob));

        Assert.Empty(_link.Sent);
        Assert.Single(host.Friends);
    }

    [Fact]
    public void A_kicked_friend_can_join_again()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Kick(Ann);
        host.Tick(1000);
        host.Tick(1000 + HostSession.CloseAfterSeconds);
        _link.Take();

        host.Heard(Ann, HelloFrom("Ann"), now: 1003);

        Assert.Equal(new[] { Ann }, _link.Closed);
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void What_a_kicked_friend_still_sends_is_ignored()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        host.Kick(Ann);
        _link.Take();

        host.Heard(Ann, Bytes(SomeCalls), now: 1001);
        host.Heard(Ann, Bytes(new Ping(3)), now: 1001);

        Assert.Empty(_link.Sent);
        Assert.Empty(_game.Ran);
    }

    [Fact]
    public void A_friend_with_the_save_gets_a_ping_once_a_second()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        host.Tick(1001);
        host.Tick(1001.5);
        host.Tick(1002);

        var pings = _link.Sent.Where(s => s.To == Ann && s.Message is Ping).ToList();
        Assert.Equal(2, pings.Count);
        Assert.All(pings, ping => Assert.False(ping.IsReliable));
    }

    [Fact]
    public void A_friend_still_getting_the_save_gets_no_ping()
    {
        var host = Host();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Tick(1001);

        Assert.Empty(_link.To<Ping>(Ann));
    }

    [Fact]
    public void A_friends_answer_to_a_ping_gives_how_long_it_took()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();
        host.Tick(1001);
        var ping = Assert.Single(_link.To<Ping>(Ann));

        host.Heard(Ann, Bytes(new Pong(ping.Stamp)), now: 1001.085);

        Assert.Equal(0.085, host.Friends.Single().RoundTripSeconds!.Value, precision: 3);
    }

    [Fact]
    public void A_friend_has_no_ping_time_before_answering_one()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        Assert.Null(host.Friends.Single().RoundTripSeconds);
    }

    // ---- Players who don't join the way the mod does ----

    private const ulong Cy = 76561198000000003;
    private const ulong Dee = 76561198000000004;

    private static readonly byte[] Junk = { 0xEE, 1, 2 };

    /// <summary>Asks to join, then lets the host shut the connection the way it does after a refusal.</summary>
    private static void TryPassword(HostSession host, ulong player, string password, double now)
    {
        AskWith(host, player, "Ann", password, now);
        host.Tick(now);
        host.Tick(now + HostSession.CloseAfterSeconds);
    }

    [Fact]
    public void A_message_too_big_for_someone_not_in_yet_is_dropped_unread()
    {
        var host = Host();
        var longPassword = new string('f', HostSession.MostStrangerBytes + 10);
        host.Password = longPassword;

        AskWith(host, Ann, "Ann", longPassword);

        // The details never counted, so the right password inside them didn't either.
        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Ann)).Reason);
        Assert.Contains(_log, line => line.Contains($"is more than the {HostSession.MostStrangerBytes} allowed"));
    }

    [Fact]
    public void A_friend_who_is_in_may_send_bigger_messages_up_to_their_own_limit()
    {
        var host = Host();
        Join(host, Ann, "Ann");

        // The biggest body a mod may send, plus its channel, is over what a stranger may send.
        host.Heard(Ann, Bytes(new ModMessage("big", new byte[ModMessage.MostBodyBytes])), now: 1001);
        host.Heard(Ann, Bytes(new ModMessage("huge", new byte[HostSession.MostFriendBytes + 10])), now: 1001);

        Assert.Equal("big", Assert.Single(_game.ModsHeard).Message.Channel);
        Assert.Single(host.Friends);
    }

    [Fact]
    public void A_friend_who_keeps_sending_what_cant_be_read_is_sent_away_and_their_connection_shut()
    {
        var host = Host();
        Join(host, Ann, "Ann");
        _link.Take();

        for (var i = 1; i < HostSession.MostUnreadable; i++) host.Heard(Ann, Junk, now: 1001);

        Assert.Single(host.Friends);

        host.Heard(Ann, Junk, now: 1001);

        Assert.Empty(host.Friends);
        Assert.Single(_link.To<Bye>(Ann));

        host.Tick(1001);
        host.Tick(1001 + HostSession.CloseAfterSeconds);

        Assert.Equal(new[] { Ann }, _link.Closed);
    }

    [Fact]
    public void Someone_not_in_who_keeps_sending_what_cant_be_read_is_ignored_and_their_connection_shut()
    {
        var host = Host();

        for (var i = 0; i < HostSession.MostUnreadable; i++) host.Heard(Bob, Junk, now: 1000);
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);

        Assert.Empty(_link.Sent);

        host.Tick(1000);
        host.Tick(1000 + HostSession.CloseAfterSeconds);

        Assert.Equal(new[] { Bob }, _link.Closed);
    }

    [Fact]
    public void Details_followed_by_a_bye_are_forgotten()
    {
        var host = Host();
        host.Password = "fox";

        host.Heard(Ann, Bytes(new JoinDetails("fox", AnnsMods)), now: 1000);
        host.Heard(Ann, Bytes(new Bye()), now: 1000);
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Ann)).Reason);
    }

    [Fact]
    public void The_host_keeps_details_for_a_limited_number_of_players_and_forgets_the_oldest_first()
    {
        var host = Host();
        host.Password = "fox";

        for (ulong player = 1; player <= HostSession.MostWaiting + 1; player++) host.Heard(player, Bytes(new JoinDetails("fox", AnnsMods)), now: 1000);

        host.Heard(HostSession.MostWaiting + 1, HelloFrom("Last"), now: 1000);
        host.Heard(1, HelloFrom("First"), now: 1000);

        Assert.Single(_link.To<Welcome>(HostSession.MostWaiting + 1));
        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(1)).Reason);
    }

    [Fact]
    public void The_host_keeps_a_limited_number_of_friends_waiting_for_a_move_and_lets_go_of_the_oldest_first()
    {
        var host = Host(mostFriends: 30);
        host.Move();

        for (ulong player = 1; player <= HostSession.MostWaiting + 1; player++) host.Heard(player, HelloFrom($"P{player}"), now: 1000);

        host.Moved(_game, now: 1001);

        Assert.Empty(_link.To<Welcome>(1));
        Assert.Equal(HostSession.MostWaiting, host.Friends.Count);
    }

    [Fact]
    public void A_wrong_password_shuts_the_connection_soon_after_and_nothing_is_heard_from_it_meanwhile()
    {
        var host = Host();
        host.Password = "fox";

        AskWith(host, Ann, "Ann", "wolf");
        _link.Take();
        AskWith(host, Ann, "Ann", "fox", now: 1000.5);

        Assert.Empty(_link.Sent);

        host.Tick(1001);
        host.Tick(1001 + HostSession.CloseAfterSeconds - 0.1);
        Assert.Empty(_link.Closed);

        host.Tick(1001 + HostSession.CloseAfterSeconds);
        Assert.Equal(new[] { Ann }, _link.Closed);

        AskWith(host, Ann, "Ann", "fox", now: 1004);
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void After_three_wrong_passwords_the_player_waits_and_even_the_right_one_is_not_checked()
    {
        var host = Host();
        host.Password = "fox";
        TryPassword(host, Ann, "wolf", 1000);
        TryPassword(host, Ann, "wolf", 1010);
        TryPassword(host, Ann, "wolf", 1020);
        _link.Take();

        TryPassword(host, Ann, "fox", 1030);

        Assert.Equal(new Refuse(RefuseReason.TooManyTries, "20"), Assert.Single(_link.To<Refuse>(Ann)));
        Assert.Empty(_link.To<Welcome>(Ann));
        Assert.Equal(Ann, _link.Closed.Last());

        TryPassword(host, Ann, "fox", 1020 + HostSession.FirstLockSeconds + 1);
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void Wrong_passwords_count_by_address_when_each_guess_comes_on_a_new_connection()
    {
        // On a local network every try is a new connection with a new number, so only the address ties them together.
        var host = Host();
        host.Password = "fox";
        foreach (var player in new ulong[] { 1, 2, 3, 4 }) _link.Addresses[player] = "192.168.1.30";
        TryPassword(host, 1, "wolf", 1000);
        TryPassword(host, 2, "wolf", 1010);
        TryPassword(host, 3, "wolf", 1020);
        _link.Take();

        TryPassword(host, 4, "fox", 1030);

        Assert.Equal(new Refuse(RefuseReason.TooManyTries, "20"), Assert.Single(_link.To<Refuse>(4)));
        Assert.Empty(_link.To<Welcome>(4));
    }

    [Fact]
    public void Wrong_passwords_from_one_address_do_not_hold_up_another()
    {
        var host = Host();
        host.Password = "fox";
        foreach (var player in new ulong[] { 1, 2, 3 }) _link.Addresses[player] = "192.168.1.30";
        _link.Addresses[4] = "192.168.1.31";
        TryPassword(host, 1, "wolf", 1000);
        TryPassword(host, 2, "wolf", 1010);
        TryPassword(host, 3, "wolf", 1020);
        _link.Take();

        TryPassword(host, 4, "fox", 1030);

        Assert.Single(_link.To<Welcome>(4));
    }

    [Fact]
    public void Each_wrong_password_after_the_wait_doubles_it_up_to_ten_minutes()
    {
        var host = Host();
        host.Password = "fox";
        TryPassword(host, Ann, "wolf", 1000);
        TryPassword(host, Ann, "wolf", 1010);
        TryPassword(host, Ann, "wolf", 1020);
        TryPassword(host, Ann, "wolf", 1051);
        _link.Take();

        TryPassword(host, Ann, "fox", 1060);

        Assert.Equal(new Refuse(RefuseReason.TooManyTries, "51"), Assert.Single(_link.To<Refuse>(Ann)));

        // Each wait is over before the next try, so every try counts. The last wait would be 16 minutes without the cap.
        TryPassword(host, Ann, "wolf", 2000);
        TryPassword(host, Ann, "wolf", 2700);
        TryPassword(host, Ann, "wolf", 3400);
        TryPassword(host, Ann, "wolf", 4100);
        _link.Take();

        TryPassword(host, Ann, "fox", 4110);

        Assert.Equal(new Refuse(RefuseReason.TooManyTries, "590"), Assert.Single(_link.To<Refuse>(Ann)));
    }

    [Fact]
    public void A_right_password_clears_the_wrong_ones_before_it()
    {
        var host = Host();
        host.Password = "fox";
        TryPassword(host, Ann, "wolf", 1000);
        TryPassword(host, Ann, "wolf", 1010);
        TryPassword(host, Ann, "fox", 1020);
        host.Heard(Ann, Bytes(new Bye()), now: 1023);

        TryPassword(host, Ann, "wolf", 1030);
        TryPassword(host, Ann, "wolf", 1040);
        _link.Take();
        TryPassword(host, Ann, "fox", 1050);

        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void Wrong_passwords_are_forgotten_after_a_long_quiet_time()
    {
        var host = Host();
        host.Password = "fox";
        TryPassword(host, Ann, "wolf", 1000);
        TryPassword(host, Ann, "wolf", 1010);
        TryPassword(host, Ann, "wolf", 1020);

        var later = 1020 + HostSession.FirstLockSeconds + HostSession.ForgetTriesSeconds + 1;
        host.Tick(later);
        TryPassword(host, Ann, "wolf", later + 10);
        _link.Take();
        TryPassword(host, Ann, "fox", later + 20);

        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void Someone_who_doesnt_join_soon_after_their_first_message_has_their_connection_shut_and_their_details_forgotten()
    {
        var host = Host();
        host.Password = "fox";
        AskWith(host, Ann, "Ann", "fox");
        host.Heard(Bob, Bytes(new JoinDetails("fox", AnnsMods)), now: 1000);

        host.Tick(1000 + HostSession.JoinWithinSeconds);
        Assert.Empty(_link.Closed);

        host.Tick(1000 + HostSession.JoinWithinSeconds + 0.5);
        Assert.Equal(new[] { Bob }, _link.Closed);

        host.Heard(Bob, HelloFrom("Bob"), now: 1011);
        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.To<Refuse>(Bob)).Reason);
    }

    [Fact]
    public void A_friend_waiting_for_the_new_world_keeps_their_connection_however_long_it_takes()
    {
        var host = Host();
        host.Heard(Ann, Bytes(new JoinDetails("", AnnsMods)), now: 1000);
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);

        host.Heard(Ann, Bytes(new Ping(1)), now: 1020);
        host.Tick(1025);
        host.Moved(_game, now: 1025);
        host.Tick(1025);

        Assert.Empty(_link.Closed);
        Assert.Single(_link.To<Welcome>(Ann));
    }

    [Fact]
    public void Lines_about_one_player_are_logged_a_few_seconds_apart_and_the_next_says_how_many_were_left_out()
    {
        var host = Host();

        host.Heard(Bob, Junk, now: 1000);
        host.Heard(Bob, Junk, now: 1001);
        host.Heard(Bob, Junk, now: 1002);
        host.Heard(Bob, Junk, now: 1000 + HostSession.LogGapSeconds);

        var lines = _log.Where(line => line.Contains("can't be read")).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Contains("(2 earlier lines about this player not logged)", lines[1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("This name is far too long to show")]
    [InlineData("Ann\nHost: fake line")]
    public void A_name_the_mod_never_sends_is_refused(string name)
    {
        var host = Host();

        host.Heard(Ann, HelloFrom(name), now: 1000);

        Assert.Equal(RefuseReason.NameNotAllowed, Assert.Single(_link.To<Refuse>(Ann)).Reason);
        Assert.Empty(host.Friends);
        Assert.Empty(_game.Bodies);
    }

    [Fact]
    public void A_name_with_a_line_break_cant_add_a_line_to_the_log()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann\nHost: fake line"), now: 1000);

        Assert.Contains(_log, line => line.Contains("Ann?Host: fake line"));
        Assert.All(_log, line => Assert.DoesNotContain("\n", line));
    }

    [Fact]
    public void A_friend_whose_join_breaks_is_told_no_and_can_try_again()
    {
        var host = Host();
        _game.BreakingNames.Add("Bob");

        host.Heard(Bob, HelloFrom("Bob"), now: 1000);

        Assert.Equal(RefuseReason.NoCharacter, Assert.Single(_link.To<Refuse>(Bob)).Reason);

        _game.BreakingNames.Clear();
        host.Heard(Bob, HelloFrom("Bob"), now: 1001);

        Assert.Single(_link.To<Welcome>(Bob));
    }

    [Fact]
    public void A_friend_whose_join_breaks_after_a_move_is_turned_away_and_the_others_still_get_in()
    {
        var host = Host();
        host.Move();
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);
        host.Heard(Cy, HelloFrom("Cy"), now: 1000);
        _game.BreakingNames.Add("Bob");

        host.Moved(_game, now: 1001);

        Assert.Single(_link.To<Welcome>(Ann));
        Assert.Single(_link.To<Welcome>(Cy));
        Assert.Equal(RefuseReason.NoCharacter, Assert.Single(_link.To<Refuse>(Bob)).Reason);
        Assert.Contains(_log, line => line.Contains("Couldn't let Bob in"));
    }

    [Fact]
    public void Friends_who_join_together_share_one_save()
    {
        var host = Host();

        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.Heard(Bob, HelloFrom("Bob"), now: 1000);
        host.Heard(Cy, HelloFrom("Cy"), now: 1000);

        Assert.Equal(1, _game.SaveCalls);
        Assert.Equal(3, host.Friends.Count);
    }

    [Fact]
    public void A_friend_who_joins_after_the_shared_save_is_too_old_gets_a_new_one_without_the_older_changes()
    {
        var host = Host();
        var later = 1000 + HostSession.ShareSaveSeconds + 1;
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentGone(41));

        host.Heard(Dee, HelloFrom("Dee"), now: later);
        while (host.Friends.Any(f => !f.HasSave)) host.Tick(later);
        host.Tick(later);

        Assert.Equal(2, _game.SaveCalls);
        Assert.Empty(_link.To<AgentGone>(Dee));
    }

    [Fact]
    public void A_friend_on_a_shared_save_gets_what_changed_since_it_then_what_the_save_leaves_out()
    {
        var host = Host();
        var ground = Assert.Single(GroundDiff.All(new[] { new GroundItem(40, 1, 0f, 0f, 0f, 0f, false, true, 1001, 1, new byte[] { 1 }) }));
        _game.Unsaved.Add(ground);
        host.Heard(Ann, HelloFrom("Ann"), now: 1000);
        host.WorldChanged(new AgentGone(41));

        host.Heard(Bob, HelloFrom("Bob"), now: 1001);
        while (host.Friends.Any(f => !f.HasSave)) host.Tick(1001);
        host.Tick(1001);

        Assert.Equal(1, _game.SaveCalls);
        Assert.Collection(_link.To<Message>(Bob).Where(m => m is AgentGone or GroundItems),
            m => Assert.Equal(new AgentGone(41), m),
            m => Assert.True(Assert.IsType<GroundItems>(m).IsAll));
    }
}

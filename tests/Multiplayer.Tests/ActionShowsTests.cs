using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ActionShowsTests
{
    [Fact]
    public void A_buff_ending_on_the_host_does_not_go_to_friends()
    {
        // The game ends buffs through the same call as actions. Friends never got the buff, so its end is only a wasted send.
        var sent = new HostActionShows();
        sent.Started(41);

        Assert.False(sent.Ended(42));
    }

    [Fact]
    public void An_action_that_went_out_sends_its_end_once()
    {
        var sent = new HostActionShows();
        sent.Started(41);

        Assert.True(sent.Ended(41));
        Assert.False(sent.Ended(41));
    }

    [Fact]
    public void A_friend_shows_the_hosts_action_under_its_own_new_id()
    {
        // The friend's counter can already have used the host's id, and the game throws on a show id that is taken.
        var played = new FriendActionShows();

        var local = played.Started(hostShowId: 7, () => 900);

        Assert.Equal(900, local);
        Assert.Equal((long?)900, played.Ended(7));
    }

    [Fact]
    public void A_friend_ends_the_show_it_made_and_never_one_of_its_own()
    {
        // An end for an id the host never started here would cut off whatever show of the friend's has that number.
        var played = new FriendActionShows();
        played.Started(hostShowId: 7, () => 900);

        Assert.Null(played.Ended(900));
        Assert.Null(played.Ended(8));
        Assert.Equal((long?)900, played.Ended(7));
        Assert.Null(played.Ended(7));
    }

    [Fact]
    public void A_new_world_forgets_every_action_from_before()
    {
        var played = new FriendActionShows();
        played.Started(hostShowId: 7, () => 900);

        played.Clear();

        Assert.Null(played.Ended(7));
    }

    [Fact]
    public void Actions_that_never_end_do_not_pile_up()
    {
        // An agent taken away mid action never gets its end, so its id would stay kept forever.
        var ids = new RecentIds<bool>(4);

        for (long id = 1; id <= 100; id++) ids.Put(id, true);

        Assert.Equal(4, ids.Count);
        Assert.False(ids.Remove(96, out _));
        Assert.True(ids.Remove(97, out _));
        Assert.True(ids.Remove(100, out _));
    }

    [Fact]
    public void Making_room_drops_the_oldest_still_kept()
    {
        var ids = new RecentIds<bool>(3);
        ids.Put(1, true);
        ids.Put(2, true);
        ids.Put(3, true);
        ids.Remove(1, out _);

        ids.Put(4, true);
        ids.Put(5, true);

        Assert.False(ids.Remove(2, out _));
        Assert.True(ids.Remove(3, out _));
        Assert.True(ids.Remove(4, out _));
        Assert.True(ids.Remove(5, out _));
    }

    [Fact]
    public void Many_started_and_ended_actions_keep_everything_still_running()
    {
        // The order list holds ended ids too until it is trimmed, and trimming must keep the running ones in order.
        var ids = new RecentIds<long>(8);
        ids.Put(-1, 11);

        for (long id = 1; id <= 1000; id++)
        {
            ids.Put(id, id);
            ids.Remove(id, out _);
        }

        Assert.Equal(1, ids.Count);
        Assert.True(ids.Remove(-1, out var kept));
        Assert.Equal(11, kept);
    }
}

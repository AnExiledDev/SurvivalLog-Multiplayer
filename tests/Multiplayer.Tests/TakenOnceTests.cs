using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// A host and a friend through fake links, with the host keeping its notes of takes the way the mod does: a note is
/// sent while the friend plays and on each join, and forgotten when the friend says it has it. The friend hears about
/// each take exactly once.
/// </summary>
public class TakenOnceTests
{
    private const ulong HostId = 76561198000000009;
    private const ulong AnnId = 76561198000000001;
    private const int Run = 1;

    private readonly FakeLink _toFriend = new();
    private readonly FakeLink _toHost = new();
    private readonly FakeHostGame _hostGame = new();
    private readonly FakeFriendGame _friendGame = new();
    private readonly ShownTakes _shownOnFriend = new();
    private readonly TakenNotes _notes = new(Run);
    private readonly HostSession _host;

    /// <summary>Each toast the friend's copy showed, as the items it listed.</summary>
    private readonly List<IReadOnlyList<TakenItem>> _toasts = new();

    public TakenOnceTests()
    {
        _host = new HostSession(_toFriend, _hostGame, "0.2.0", "1.1.21271", mostFriends: 3, now: 1000)
        {
            TakesSeen = (name, ids) => _notes.Forget(name, ids),
        };
    }

    private FriendSession Join(double now)
    {
        var friend = new FriendSession(_toHost, _friendGame, HostId, new Hello("0.2.0", "1.1.21271", "Ann"), now, shownTakes: _shownOnFriend);
        _friendGame.OnLoad = friend.Loaded;

        Pump(friend, now);

        // What the mod does as a friend gets in: every note it still keeps for them.
        var waiting = _notes.For("Ann", KeptFriends.NoStamp);

        if (waiting.Count > 0) _host.ToFriend(BodyOf(), new ItemsTaken(waiting));

        Pump(friend, now);

        return friend;
    }

    private long BodyOf() => _host.Friends.Single(friend => friend.Name == "Ann").Body;

    /// <summary>The friend's copy shows every take waiting, one toast each time something new came.</summary>
    private void ShowToasts(FriendSession friend)
    {
        while (friend.World.TakeItemsTaken() is { } taken) _toasts.Add(taken.Items);
    }

    private void Pump(FriendSession friend, double now)
    {
        for (var round = 0; round < 100; round++)
        {
            var forHost = _toHost.Take();
            var forFriend = _toFriend.Take();

            if (forHost.Count == 0 && forFriend.Count == 0 && round > 0) return;

            foreach (var sent in forHost) _host.Heard(AnnId, sent.Bytes, now);
            foreach (var sent in forFriend) friend.Heard(HostId, sent.Bytes, now);

            _host.Tick(now);
            friend.Tick(now);
        }

        throw new InvalidOperationException("the two sides never went quiet");
    }

    private void Leave(FriendSession friend, double now)
    {
        friend.Quit();
        Pump(friend, now);
    }

    private TakenNote TakeWhilePlaying(FriendSession friend, double now)
    {
        var note = _notes.Add("Ann", new[] { new TakenItem(1001, 3) });

        _host.ToFriend(BodyOf(), new ItemsTaken(new[] { note }));
        Pump(friend, now);

        return note;
    }

    [Fact]
    public void A_take_while_the_friend_plays_shows_one_toast_and_the_host_forgets_the_note()
    {
        var friend = Join(now: 1000);

        TakeWhilePlaying(friend, now: 1001);
        ShowToasts(friend);
        Pump(friend, now: 1002);

        Assert.Equal(new[] { new TakenItem(1001, 3) }, Assert.Single(_toasts));
        Assert.True(_notes.IsEmpty);
    }

    [Fact]
    public void A_take_whose_message_was_lost_is_told_on_the_next_join()
    {
        var friend = Join(now: 1000);
        var note = _notes.Add("Ann", new[] { new TakenItem(1001, 3) });
        _host.ToFriend(BodyOf(), new ItemsTaken(new[] { note }));

        // The friend dropped before the message got through.
        _toFriend.Take();
        Leave(friend, now: 1001);
        var again = Join(now: 1002);
        ShowToasts(again);
        Pump(again, now: 1003);

        Assert.Equal(new[] { new TakenItem(1001, 3) }, Assert.Single(_toasts));
        Assert.True(_notes.IsEmpty);
    }

    [Fact]
    public void A_take_shown_whose_answer_was_lost_is_not_shown_again_after_a_rejoin()
    {
        var friend = Join(now: 1000);
        TakeWhilePlaying(friend, now: 1001);
        ShowToasts(friend);

        // The friend dropped before its "got it" reached the host, so the host still keeps the note.
        _toHost.Take();
        Leave(friend, now: 1002);
        Assert.False(_notes.IsEmpty);

        var again = Join(now: 1003);
        ShowToasts(again);
        Pump(again, now: 1004);

        Assert.Single(_toasts);
        Assert.True(_notes.IsEmpty);
    }

    [Fact]
    public void A_friend_who_hasnt_got_the_save_yet_cant_make_the_host_forget_a_note()
    {
        var note = _notes.Add("Ann", new[] { new TakenItem(1001, 3) });

        _host.Heard(AnnId, Protocol.Encode(new Hello("0.2.0", "1.1.21271", "Ann")), now: 1000);
        _host.Heard(AnnId, Protocol.Encode(new TakenSeen(new[] { note.Id })), now: 1000);

        Assert.False(_notes.IsEmpty);
    }
}

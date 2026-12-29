using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class EventDialogsTests
{
    private const long Ann = 4_294_967_310;
    private const long Bob = 4_294_967_311;
    private const int Quest = 5012;
    private const int OtherCall = 26001;

    private readonly EventDialogs _events = new();

    [Fact]
    public void Nothing_comes_back_while_any_friend_still_has_an_event_open()
    {
        _events.Heard(Ann, BusKeys.EventWindowOpened);
        _events.Heard(Bob, BusKeys.EventWindowOpened);
        _events.Heard(Ann, BusKeys.EventWindowClosed);

        Assert.False(_events.CanBringBack);

        _events.Heard(Bob, BusKeys.EventWindowClosed);

        Assert.True(_events.CanBringBack);
    }

    [Fact]
    public void A_friend_who_leaves_with_an_event_open_holds_nothing_back()
    {
        _events.Heard(Ann, BusKeys.EventWindowOpened);
        _events.Left(Ann);

        Assert.True(_events.CanBringBack);
    }

    [Fact]
    public void Only_the_window_calls_are_taken()
    {
        Assert.True(_events.Heard(Ann, BusKeys.EventWindowOpened));
        Assert.False(_events.Heard(Ann, OtherCall));
    }

    [Fact]
    public void An_answered_event_is_done_until_the_game_shows_it_anew()
    {
        _events.Answered(Quest);
        _events.Showing(Quest, isTrackingOnly: true);

        Assert.Contains(Quest, _events.Done);

        _events.Showing(Quest, isTrackingOnly: false);

        Assert.DoesNotContain(Quest, _events.Done);
    }
}

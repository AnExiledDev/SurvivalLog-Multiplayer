namespace Multiplayer.Core;

/// <summary>Runs a friend's side over Steam, once a frame: hands what the host sends to the <see cref="FriendSession"/>.</summary>
public sealed class Visiting
{
    private readonly ISteamLink _link;

    public Visiting(ISteamLink link, FriendSession session)
    {
        _link = link;
        Session = session;
    }

    public FriendSession Session { get; }

    public void Frame(double now)
    {
        // Reading before the tick means a frame that took long (like the one loading the save) doesn't make a host
        // whose messages are waiting look silent.
        _link.Receive((player, bytes) => Session.Heard(player, bytes, now));
        Session.Tick(now);
    }
}

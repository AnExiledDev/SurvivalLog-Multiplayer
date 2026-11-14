using System;

namespace Multiplayer.Core;

/// <summary>Runs a friend's side once a frame: hands what the host sends to the <see cref="FriendSession"/>.</summary>
public sealed class Visiting
{
    private readonly IPlayerLink _link;
    private readonly Action<ulong, byte[]> _heard;
    private double _now;

    public Visiting(IPlayerLink link, FriendSession session)
    {
        _link = link;
        Session = session;
        _heard = (player, bytes) => Session.Heard(player, bytes, _now);
    }

    public FriendSession Session { get; }

    public void Frame(double now)
    {
        // Reading before the tick means a frame that took long (like the one loading the save) doesn't make a host
        // whose messages are waiting look silent.
        _now = now;
        _link.Receive(_heard);
        Session.Tick(now);
    }
}

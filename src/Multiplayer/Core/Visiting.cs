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

    /// <summary>
    /// Throws away every message waiting on <paramref name="link"/> and says how many there were. Steam keeps one link
    /// for every join, so a Bye or Kick left over from the last host would otherwise end the next join on its first frame.
    /// </summary>
    public static int DropWaiting(IPlayerLink link)
    {
        var count = 0;

        link.Receive((_, _) => count++);

        return count;
    }

    public void Frame(double now)
    {
        // Reading before the tick means a frame that took long (like the one loading the save) doesn't make a host
        // whose messages are waiting look silent.
        _now = now;
        _link.Receive(_heard);
        Session.Tick(now);
    }
}

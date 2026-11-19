using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// Runs a host over Steam, once a frame: lets in friends who are playing this game and hands what they send to the
/// <see cref="HostSession"/>.
/// </summary>
public sealed class Hosting : IHosting
{
    /// <summary>How often the friends list is read again. Each read is a few calls into Steam per friend.</summary>
    public const double FriendsSeconds = 5;

    /// <summary>
    /// How often friends in this game are let in. Steam holds a new player's messages until the host accepts them, and
    /// tells the host only through a callback this mod can't get, so the host keeps accepting everyone who might write.
    /// </summary>
    public const double AcceptSeconds = 1;

    private readonly IHostLink _link;
    private readonly Action<ulong, byte[]> _heard;
    private List<ulong> _inGame = new();
    private double _now;
    private double _nextFriends;
    private double _nextAccept;

    public Hosting(IHostLink link, HostSession session, string modVersion, double now)
    {
        _link = link;
        Session = session;
        _nextFriends = now;
        _nextAccept = now;
        _heard = (player, bytes) => Session.Heard(player, bytes, _now);

        link.StartHosting(modVersion);
    }

    public HostSession Session { get; }

    public void Frame(double now)
    {
        if (now >= _nextFriends)
        {
            // Set first, so a read that throws is tried again in a few seconds, and the frames between still let
            // friends in and hear them.
            _nextFriends = now + FriendsSeconds;
            _inGame = Hosts.MightJoin(_link.Friends(), _link.App).ToList();
        }

        // Letting friends in before reading means a friend's first message is handled the frame it is let through.
        if (now >= _nextAccept)
        {
            foreach (var player in _inGame) _link.Accept(player);

            _nextAccept = now + AcceptSeconds;
        }

        _now = now;
        _link.Receive(_heard);
        Session.Tick(now);
    }

    /// <summary>Says goodbye to every friend and stops showing this player as hosting.</summary>
    public void Stop()
    {
        Session.Stop();
        _link.StopHosting();
    }
}

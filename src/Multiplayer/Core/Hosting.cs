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
    /// <summary>
    /// How often the friends list is read again while hosting. Each read is a few calls into Steam per friend. Steam
    /// tells about a friend starting the game only through a callback, which has the same problem as the one below.
    /// </summary>
    public const double FriendsSeconds = 5;

    /// <summary>
    /// How often friends in this game are let in. Steam holds a new player's messages until the host accepts them. It
    /// also says who asked, but that callback isn't proven to reach the mod under the game's Steam setup, so the host
    /// keeps accepting every friend in this game who might write.
    /// </summary>
    public const double AcceptSeconds = 1;

    /// <summary>How many strangers are named in the log, so a crowd of them can't fill it.</summary>
    private const int MostLeftOut = 20;

    private readonly IHostLink _link;
    private readonly Action<ulong, byte[]> _heard;
    private readonly Action<string>? _log;
    private readonly List<ulong> _asking = new();
    private readonly HashSet<ulong> _leftOut = new();
    private HashSet<ulong> _friends = new();
    private List<ulong> _inGame = new();
    private double _now;
    private double _nextFriends;
    private double _nextAccept;

    public Hosting(IHostLink link, HostSession session, string modVersion, double now, Action<string>? log = null)
    {
        _link = link;
        Session = session;
        _log = log;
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

            var friends = _link.Friends();

            _friends = friends.Select(friend => friend.Player).ToHashSet();
            _inGame = Hosts.MightJoin(friends, _link.App).ToList();
        }

        // Letting players in before reading means a first message is handled the frame it is let through. A Steam
        // friend who asked is let in. Anyone else on Steam is let in only while a password is set, which their Hello has
        // to pass, since a Steam id is no secret.
        _asking.Clear();
        _link.TakeAsking(_asking);

        foreach (var player in _asking)
        {
            if (_friends.Contains(player) || Session.Password.Length > 0) _link.Accept(player);
            else if (_leftOut.Count < MostLeftOut && _leftOut.Add(player)) _log?.Invoke($"Steam player {player} asked to join and was left out: they aren't a Steam friend, and no password is set");
        }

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

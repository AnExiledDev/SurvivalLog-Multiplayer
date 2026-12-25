using System;
using System.Collections.Generic;
using System.Globalization;

namespace Multiplayer.Core;

/// <summary>
/// The connection to other players. A player is a number the connection picks: the Steam id over Steam, or the
/// connection's number over a local network.
/// </summary>
public interface ILink
{
    /// <summary>
    /// Sends a message's bytes. Reliable ones arrive once each and in order. Unreliable ones are for what is sent again
    /// soon anyway, like poses and pings, and may be lost or arrive late.
    /// </summary>
    void Send(ulong player, byte[] bytes, bool isReliable);

    /// <summary>
    /// Shuts one player's connection, so nothing more is read from them until they connect again. Does nothing on a
    /// connection that can't shut out one player.
    /// </summary>
    void Close(ulong player) { }

    /// <summary>
    /// Where <paramref name="player"/> connects from, the same on every try: the Steam id over Steam, the address over a
    /// local network. Wrong passwords are counted by it, since each try on a local network is a new player number.
    /// </summary>
    string AddressOf(ulong player) => player.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A connection that can also be read from.</summary>
public interface IPlayerLink : ILink
{
    /// <summary>Hands every message that arrived since the last call to <paramref name="heard"/>, as who sent it and its bytes.</summary>
    void Receive(Action<ulong, byte[]> heard);
}

/// <summary>What both a host and a friend need from Steam besides sending and reading messages.</summary>
public interface ISteamLink : IPlayerLink
{
    /// <summary>This game's Steam app.</summary>
    uint App { get; }

    List<SteamFriend> Friends();
}

/// <summary>What only a host needs from Steam.</summary>
public interface IHostLink : ISteamLink
{
    /// <summary>Lets through the messages a player already sent. Does nothing for a player who hasn't sent any yet.</summary>
    void Accept(ulong player);

    /// <summary>
    /// Adds the players who asked to send this host messages since the last call to <paramref name="into"/>. Steam
    /// says so for anyone, so this finds joiners the friends list hides: friends set to Invisible or Offline, and
    /// people who are no longer friends, who need the password. Does nothing on a connection that doesn't say.
    /// </summary>
    void TakeAsking(List<ulong> into) { }

    /// <summary>Tells friends this player is hosting, on <paramref name="modVersion"/>.</summary>
    void StartHosting(string modVersion);

    void StopHosting();
}

/// <summary>A host running over some connection, once a frame.</summary>
public interface IHosting
{
    HostSession Session { get; }

    void Frame(double now);

    /// <summary>Says goodbye to every friend.</summary>
    void Stop();
}

/// <summary>
/// Runs a host over a connection that needs no letting in, like the local network one: hands what friends send to the
/// <see cref="HostSession"/>, then ticks it.
/// </summary>
public sealed class DirectHosting : IHosting
{
    private readonly IPlayerLink _link;
    private readonly Action<ulong, byte[]> _heard;
    private double _now;

    public DirectHosting(IPlayerLink link, HostSession session)
    {
        _link = link;
        Session = session;
        _heard = (player, bytes) => Session.Heard(player, bytes, _now);
    }

    public HostSession Session { get; }

    public void Frame(double now)
    {
        _now = now;
        _link.Receive(_heard);
        Session.Tick(now);
    }

    public void Stop() => Session.Stop();
}

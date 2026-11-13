using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>The connection to other players. Players are named by their Steam id.</summary>
public interface ILink
{
    /// <summary>
    /// Sends a message's bytes. Reliable ones arrive once each and in order. Unreliable ones are for what is sent again
    /// soon anyway, like poses and pings, and may be lost or arrive late.
    /// </summary>
    void Send(ulong player, byte[] bytes, bool isReliable);
}

/// <summary>What both a host and a friend need from Steam besides sending messages.</summary>
public interface ISteamLink : ILink
{
    /// <summary>This game's Steam app.</summary>
    uint App { get; }

    /// <summary>Hands every message that arrived since the last call to <paramref name="heard"/>, as who sent it and its bytes.</summary>
    void Receive(Action<ulong, byte[]> heard);

    List<SteamFriend> Friends();
}

/// <summary>What only a host needs from Steam.</summary>
public interface IHostLink : ISteamLink
{
    /// <summary>Lets through the messages a player already sent. Does nothing for a player who hasn't sent any yet.</summary>
    void Accept(ulong player);

    /// <summary>Tells friends this player is hosting, on <paramref name="modVersion"/>.</summary>
    void StartHosting(string modVersion);

    void StopHosting();
}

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

namespace Multiplayer.Core;

/// <summary>How big one message over Steam may be.</summary>
public static class SteamSize
{
    /// <summary>
    /// Steam refuses to send one message bigger than this (k_cbMaxSteamNetworkingSocketsMessageSizeSend). The local
    /// network takes bigger ones, so a message that works there can still fail over Steam.
    /// </summary>
    public const int MostMessageBytes = 512 * 1024;
}

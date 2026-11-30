using System;
using System.Runtime.InteropServices;

namespace Multiplayer.Adapters;

/// <summary>
/// The parts of Steam's flat C API this mod uses, called straight into the game's steam_api64.dll. The game's
/// Steamworks.NET had its friends, matchmaking and networking wrappers stripped from the build, so these are bound by
/// hand. The interface versions are the ones that DLL exports on game build 1.1.21271.
/// </summary>
internal static unsafe class SteamApi
{
    private const string Dll = "steam_api64";

    /// <summary>Real friends, not people the player only blocked, ignored or played with once.</summary>
    public const int FriendFlagImmediate = 4;

    public const int SendNoNagle = 1;
    public const int SendReliable = 8;

    /// <summary>Opens the session again on its own after it broke, instead of failing every send after.</summary>
    public const int SendAutoRestartBrokenSession = 32;

    public const int ResultOk = 1;

    /// <summary>Too much already waits to go to that player: Steam keeps about half a megabyte for each.</summary>
    public const int ResultLimitExceeded = 25;

    /// <summary>Where Steam puts the parts of a received SteamNetworkingMessage_t this mod reads, in bytes.</summary>
    public const int MessageDataOffset = 0;
    public const int MessageSizeOffset = 8;
    public const int MessagePeerOffset = 16;

    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_IsSteamRunning();

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_SteamNetworkingMessages_SteamAPI_v002();

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_SteamNetworkingUtils_SteamAPI_v004();

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_SteamFriends_v018();

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_SteamUser_v023();

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_SteamUtils_v010();

    [DllImport(Dll)]
    public static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr self);

    [DllImport(Dll)]
    public static extern uint SteamAPI_ISteamUtils_GetAppID(IntPtr self);

    [DllImport(Dll)]
    public static extern void SteamAPI_ISteamNetworkingUtils_InitRelayNetworkAccess(IntPtr self);

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_ISteamFriends_GetPersonaName(IntPtr self);

    [DllImport(Dll)]
    public static extern int SteamAPI_ISteamFriends_GetFriendCount(IntPtr self, int flags);

    [DllImport(Dll)]
    public static extern ulong SteamAPI_ISteamFriends_GetFriendByIndex(IntPtr self, int index, int flags);

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_ISteamFriends_GetFriendPersonaName(IntPtr self, ulong friend);

    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamFriends_GetFriendGamePlayed(IntPtr self, ulong friend, out FriendGameInfo game);

    [DllImport(Dll)]
    public static extern IntPtr SteamAPI_ISteamFriends_GetFriendRichPresence(IntPtr self, ulong friend, [MarshalAs(UnmanagedType.LPUTF8Str)] string key);

    [DllImport(Dll)]
    public static extern void SteamAPI_ISteamFriends_RequestFriendRichPresence(IntPtr self, ulong friend);

    /// <summary>An empty value removes the key, and leaves the game's other presence keys alone.</summary>
    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamFriends_SetRichPresence(IntPtr self, [MarshalAs(UnmanagedType.LPUTF8Str)] string key, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    /// <summary>A 64 by 64 picture: 0 when the friend has none, -1 while Steam is still fetching it.</summary>
    [DllImport(Dll)]
    public static extern int SteamAPI_ISteamFriends_GetMediumFriendAvatar(IntPtr self, ulong friend);

    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUtils_GetImageSize(IntPtr self, int image, out uint width, out uint height);

    /// <summary>Copies a picture out as 4 bytes a pixel, red, green, blue and alpha, rows from the top.</summary>
    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUtils_GetImageRGBA(IntPtr self, int image, byte* dest, int size);

    /// <summary>False when the player turned the Steam overlay off, so nothing Steam opens over the game would show.</summary>
    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamUtils_IsOverlayEnabled(IntPtr self);

    /// <summary>Opens Steam's invite window. A friend who accepts starts the game with <paramref name="connect"/> on its command line.</summary>
    [DllImport(Dll)]
    public static extern void SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialogConnectString(IntPtr self, [MarshalAs(UnmanagedType.LPUTF8Str)] string connect);

    [DllImport(Dll)]
    public static extern void SteamAPI_SteamNetworkingIdentity_SetSteamID64(ref Identity self, ulong steamId);

    [DllImport(Dll)]
    public static extern ulong SteamAPI_SteamNetworkingIdentity_GetSteamID64(IntPtr self);

    [DllImport(Dll)]
    public static extern int SteamAPI_ISteamNetworkingMessages_SendMessageToUser(IntPtr self, ref Identity remote, byte* data, uint size, int flags, int channel);

    [DllImport(Dll)]
    public static extern int SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(IntPtr self, int channel, IntPtr* messages, int most);

    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamNetworkingMessages_AcceptSessionWithUser(IntPtr self, ref Identity remote);

    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamNetworkingMessages_CloseSessionWithUser(IntPtr self, ref Identity remote);

    [DllImport(Dll)]
    public static extern void SteamAPI_SteamNetworkingMessage_t_Release(IntPtr self);

    /// <summary>
    /// Has Steam call <paramref name="callback"/> with a SteamNetworkingMessagesSessionRequest_t each time a player who
    /// isn't accepted yet sends this player a message. The struct holds only who asked, as a SteamNetworkingIdentity.
    /// </summary>
    [DllImport(Dll)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SteamAPI_ISteamNetworkingUtils_SetGlobalCallback_MessagesSessionRequest(IntPtr self, IntPtr callback);

    /// <summary>
    /// The state of the session with a player, as an ESteamNetworkingConnectionState, with its send queue written to
    /// <paramref name="status"/> (a SteamNetConnectionRealTimeStatus_t) when it isn't null.
    /// </summary>
    [DllImport(Dll)]
    public static extern int SteamAPI_ISteamNetworkingMessages_GetSessionConnectionInfo(IntPtr self, ref Identity remote, IntPtr info, byte* status);

    public const int ConnectionConnecting = 1;
    public const int ConnectionFindingRoute = 2;
    public const int ConnectionConnected = 3;

    /// <summary>
    /// SteamNetConnectionRealTimeStatus_t is 120 bytes. Room for more, so a newer Steam that writes more can't
    /// write past the end.
    /// </summary>
    public const int StatusBytes = 256;

    /// <summary>Where the status holds the bytes of reliable messages not sent yet, and sent but not confirmed yet.</summary>
    public const int StatusPendingReliableOffset = 40;
    public const int StatusSentUnackedReliableOffset = 44;

    /// <summary>A UTF-8 string Steam owns, copied out. Null reads as empty.</summary>
    public static string Text(IntPtr utf8) => Marshal.PtrToStringUTF8(utf8) ?? "";
}

/// <summary>Steam's SteamNetworkingIdentity: who a message goes to. Filled in by Steam, so only its size matters here.</summary>
[StructLayout(LayoutKind.Sequential, Size = 136)]
internal struct Identity
{
    private int _type;
    private int _size;
    private ulong _id;

    public static Identity For(ulong player)
    {
        var identity = new Identity();

        SteamApi.SteamAPI_SteamNetworkingIdentity_SetSteamID64(ref identity, player);

        return identity;
    }
}

/// <summary>Steam's FriendGameInfo_t: the game a friend is in.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct FriendGameInfo
{
    public ulong GameId;
    public uint Ip;
    public ushort Port;
    public ushort QueryPort;
    public ulong Lobby;

    /// <summary>A Steam game id holds the app in its low 24 bits.</summary>
    public uint App => (uint)(GameId & 0xFFFFFF);
}

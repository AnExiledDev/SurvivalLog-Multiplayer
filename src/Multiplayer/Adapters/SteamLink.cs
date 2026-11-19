using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Multiplayer.Core;
using static Multiplayer.Adapters.SteamApi;

namespace Multiplayer.Adapters;

/// <summary>
/// Messages to and from other players through Steam's relay, and the friends list for finding hosts. Steam picks the
/// route and gets through home routers, so nobody opens a port.
/// </summary>
internal sealed unsafe class SteamLink : IHostLink
{
    private const int Channel = 0;
    private const int MostAtOnce = 64;

    private readonly IntPtr _messages;
    private readonly IntPtr _friends;
    private readonly IntPtr _utils;
    private readonly Action<string> _log;
    private readonly IntPtr[] _received = new IntPtr[MostAtOnce];
    private readonly HeldSends _held;
    private readonly Failures _failedSends;

    private SteamLink(IntPtr messages, IntPtr friends, IntPtr utils, ulong me, string myName, uint app, Action<string> log)
    {
        _messages = messages;
        _friends = friends;
        _utils = utils;
        Me = me;
        MyName = myName;
        App = app;
        _log = log;
        _held = new HeldSends(TrySend, log);
        _failedSends = new Failures(log);
    }

    public ulong Me { get; }

    public string MyName { get; }

    /// <summary>This game's Steam app.</summary>
    public uint App { get; }

    /// <summary>The link, or null when Steam isn't running or the game hasn't started it yet. Says which in the log.</summary>
    public static SteamLink? Open(Action<string> log)
    {
        try
        {
            return Connect(log);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            log($"Can't reach Steam: {e.Message}");

            return null;
        }
    }

    /// <summary>Seconds on this link's clock, for how long refused messages have waited.</summary>
    private static double Now => Environment.TickCount64 / 1000.0;

    public void Send(ulong player, byte[] bytes, bool isReliable) => _held.Send(player, bytes, isReliable, Now);

    public void Receive(Action<ulong, byte[]> heard)
    {
        foreach (var (from, bytes) in TakeArrived()) heard(from, bytes);
    }

    /// <summary>
    /// Sends what Steam refused earlier because too much waited to go to that player. Runs every frame, in a game or
    /// not, so the goodbyes sent as a game ends still go out.
    /// </summary>
    public void SendHeld() => _held.Frame(Now);

    /// <summary>
    /// Lets <paramref name="player"/>'s messages through. Steam holds back messages from a player who wrote first until
    /// their session is accepted, and false here only means they haven't written yet.
    /// </summary>
    public void Accept(ulong player)
    {
        var from = Identity.For(player);

        SteamAPI_ISteamNetworkingMessages_AcceptSessionWithUser(_messages, ref from);
    }

    public void Close(ulong player)
    {
        var with = Identity.For(player);

        SteamAPI_ISteamNetworkingMessages_CloseSessionWithUser(_messages, ref with);
    }

    /// <summary>
    /// The player's Steam friends as Steam knows them now. Hosting is read only for friends in this game; when it is
    /// missing for one, <see cref="AskPresence"/> asks Steam for it.
    /// </summary>
    public List<SteamFriend> Friends()
    {
        var count = SteamAPI_ISteamFriends_GetFriendCount(_friends, FriendFlagImmediate);
        var friends = new List<SteamFriend>(Math.Max(count, 0));

        for (var i = 0; i < count; i++) friends.Add(Friend(SteamAPI_ISteamFriends_GetFriendByIndex(_friends, i, FriendFlagImmediate)));

        return friends;
    }

    /// <summary>Asks Steam for a friend's presence now, for a friend whose hosting hasn't shown up yet.</summary>
    public void AskPresence(ulong player) => SteamAPI_ISteamFriends_RequestFriendRichPresence(_friends, player);

    /// <summary>
    /// Shows friends this game can be joined. "connect" is what Steam's Join Game button and invites start the game
    /// with, so a friend who uses either lands in this world.
    /// </summary>
    public void StartHosting(string modVersion)
    {
        SteamAPI_ISteamFriends_SetRichPresence(_friends, Hosts.PresenceKey, modVersion);
        SteamAPI_ISteamFriends_SetRichPresence(_friends, "connect", LaunchJoin.Argument(Me));
    }

    public void StopHosting()
    {
        SteamAPI_ISteamFriends_SetRichPresence(_friends, Hosts.PresenceKey, "");
        SteamAPI_ISteamFriends_SetRichPresence(_friends, "connect", "");
    }

    /// <summary>Whether Steam's invite window can open: it shows over the game, so it needs the overlay on.</summary>
    public bool CanInvite => SteamAPI_ISteamUtils_IsOverlayEnabled(_utils);

    public void Invite() => SteamAPI_ISteamFriends_ActivateGameOverlayInviteDialogConnectString(_friends, LaunchJoin.Argument(Me));

    /// <summary>
    /// A player's Steam picture as width, height and 4 bytes a pixel, or null when they have none or Steam is still
    /// fetching it. Steam fetches it once asked, so asking again later finds it.
    /// </summary>
    public (int Width, int Height, byte[] Rgba)? Avatar(ulong player)
    {
        var image = SteamAPI_ISteamFriends_GetMediumFriendAvatar(_friends, player);

        if (image <= 0 || !SteamAPI_ISteamUtils_GetImageSize(_utils, image, out var width, out var height)) return null;
        if (width == 0 || height == 0 || width > 256 || height > 256) return null;

        var rgba = new byte[width * height * 4];
        bool isCopied;

        fixed (byte* dest = rgba) isCopied = SteamAPI_ISteamUtils_GetImageRGBA(_utils, image, dest, rgba.Length);

        return isCopied ? ((int)width, (int)height, rgba) : null;
    }

    /// <summary>The name a player shows on Steam, or "" when Steam doesn't know them.</summary>
    public string NameOf(ulong player) => player == Me ? MyName : Text(SteamAPI_ISteamFriends_GetFriendPersonaName(_friends, player));

    private static SteamLink? Connect(Action<string> log)
    {
        if (!SteamAPI_IsSteamRunning())
        {
            log("Steam isn't running");

            return null;
        }

        var messages = SteamAPI_SteamNetworkingMessages_SteamAPI_v002();
        var relay = SteamAPI_SteamNetworkingUtils_SteamAPI_v004();
        var friends = SteamAPI_SteamFriends_v018();
        var user = SteamAPI_SteamUser_v023();
        var utils = SteamAPI_SteamUtils_v010();

        if (messages == IntPtr.Zero || relay == IntPtr.Zero || friends == IntPtr.Zero || user == IntPtr.Zero || utils == IntPtr.Zero)
        {
            log("The game hasn't started Steam yet");

            return null;
        }

        // Finding the relays takes a few seconds, so it starts now rather than on the first message.
        SteamAPI_ISteamNetworkingUtils_InitRelayNetworkAccess(relay);

        return new SteamLink(messages, friends, utils, SteamAPI_ISteamUser_GetSteamID(user), Text(SteamAPI_ISteamFriends_GetPersonaName(friends)), SteamAPI_ISteamUtils_GetAppID(utils), log);
    }

    private SteamFriend Friend(ulong player)
    {
        var app = SteamAPI_ISteamFriends_GetFriendGamePlayed(_friends, player, out var game) ? game.App : 0;
        var hosting = app == App ? Text(SteamAPI_ISteamFriends_GetFriendRichPresence(_friends, player, Hosts.PresenceKey)) : "";

        return new SteamFriend(player, Text(SteamAPI_ISteamFriends_GetFriendPersonaName(_friends, player)), app, hosting);
    }

    /// <summary>
    /// Copies out and frees everything waiting, before any of it is handled, so a message that breaks something
    /// downstream can't leave the rest unfreed.
    /// </summary>
    private List<(ulong From, byte[] Bytes)> TakeArrived()
    {
        var arrived = new List<(ulong, byte[])>();
        int count;

        do
        {
            fixed (IntPtr* received = _received) count = SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(_messages, Channel, received, MostAtOnce);

            for (var i = 0; i < count; i++) arrived.Add(CopyAndRelease(_received[i]));
        }
        while (count == MostAtOnce);

        return arrived;
    }

    private static (ulong From, byte[] Bytes) CopyAndRelease(IntPtr message)
    {
        try
        {
            var data = Marshal.ReadIntPtr(message, MessageDataOffset);
            var bytes = new byte[Marshal.ReadInt32(message, MessageSizeOffset)];

            Marshal.Copy(data, bytes, 0, bytes.Length);

            return (SteamAPI_SteamNetworkingIdentity_GetSteamID64(message + MessagePeerOffset), bytes);
        }
        finally
        {
            SteamAPI_SteamNetworkingMessage_t_Release(message);
        }
    }

    private SendResult TrySend(ulong player, byte[] bytes, bool isReliable)
    {
        var to = Identity.For(player);
        // Every message goes out at once instead of waiting a moment to share a packet, so moves and animations arrive on time.
        var flags = (isReliable ? SendReliable : 0) | SendNoNagle | SendAutoRestartBrokenSession;
        int result;

        fixed (byte* data = bytes) result = SteamAPI_ISteamNetworkingMessages_SendMessageToUser(_messages, ref to, data, (uint)bytes.Length, flags, Channel);

        if (result == ResultOk) return SendResult.Sent;

        if (result == ResultLimitExceeded) return SendResult.Full;

        _failedSends.Note($"send a message to {player}", $"Steam answered with result {result}");

        return SendResult.Failed;
    }
}

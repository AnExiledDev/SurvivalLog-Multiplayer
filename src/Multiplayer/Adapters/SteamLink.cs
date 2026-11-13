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
internal sealed unsafe class SteamLink : ILink
{
    private const int Channel = 0;
    private const int MostAtOnce = 64;

    private readonly IntPtr _messages;
    private readonly IntPtr _friends;
    private readonly Action<string> _log;
    private readonly IntPtr[] _received = new IntPtr[MostAtOnce];
    private int _failedSends;

    private SteamLink(IntPtr messages, IntPtr friends, ulong me, string myName, uint app, Action<string> log)
    {
        _messages = messages;
        _friends = friends;
        Me = me;
        MyName = myName;
        App = app;
        _log = log;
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

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        var to = Identity.For(player);
        var flags = (isReliable ? SendReliable : SendNoNagle) | SendAutoRestartBrokenSession;
        int result;

        fixed (byte* data = bytes) result = SteamAPI_ISteamNetworkingMessages_SendMessageToUser(_messages, ref to, data, (uint)bytes.Length, flags, Channel);

        if (result != ResultOk) NoteFailedSend(player, result);
    }

    /// <summary>Hands every message that arrived since the last call to <paramref name="heard"/>, as who sent it and its bytes.</summary>
    public void Receive(Action<ulong, byte[]> heard)
    {
        foreach (var (from, bytes) in TakeArrived()) heard(from, bytes);
    }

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

    /// <summary>Tells friends this player is hosting, on <paramref name="modVersion"/>.</summary>
    public void StartHosting(string modVersion) => SteamAPI_ISteamFriends_SetRichPresence(_friends, Hosts.PresenceKey, modVersion);

    public void StopHosting() => SteamAPI_ISteamFriends_SetRichPresence(_friends, Hosts.PresenceKey, "");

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

        return new SteamLink(messages, friends, SteamAPI_ISteamUser_GetSteamID(user), Text(SteamAPI_ISteamFriends_GetPersonaName(friends)), SteamAPI_ISteamUtils_GetAppID(utils), log);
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

    /// <summary>Logs the first few failed sends and then every hundredth, so a dead connection can't flood the log.</summary>
    private void NoteFailedSend(ulong player, int result)
    {
        _failedSends++;

        if (_failedSends <= 5 || _failedSends % 100 == 0) _log($"Steam refused a message to {player} (result {result}, {_failedSends} so far)");
    }
}

using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Hosting on the local network and over Steam at the same time. The local network numbers its players from 1, and
/// every Steam id is far above that, so a player's number says which connection they came in on.
/// </summary>
public sealed class BothLinks : IHostLink
{
    /// <summary>Every local network player number is below this, and every Steam id is above it.</summary>
    public const ulong FirstSteamPlayer = 1UL << 32;

    private readonly IPlayerLink _lan;
    private readonly IHostLink _steam;

    public BothLinks(IPlayerLink lan, IHostLink steam)
    {
        _lan = lan;
        _steam = steam;
    }

    public uint App => _steam.App;

    public static bool IsLan(ulong player) => player < FirstSteamPlayer;

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        if (IsLan(player)) _lan.Send(player, bytes, isReliable);
        else _steam.Send(player, bytes, isReliable);
    }

    public void Close(ulong player)
    {
        if (IsLan(player)) _lan.Close(player);
        else _steam.Close(player);
    }

    public string AddressOf(ulong player) => IsLan(player) ? _lan.AddressOf(player) : _steam.AddressOf(player);

    public void Receive(Action<ulong, byte[]> heard)
    {
        _lan.Receive(heard);
        _steam.Receive(heard);
    }

    public List<SteamFriend> Friends() => _steam.Friends();

    /// <summary>Only Steam holds messages back. The local network lets everyone through.</summary>
    public void Accept(ulong player)
    {
        if (!IsLan(player)) _steam.Accept(player);
    }

    public void TakeAsking(List<ulong> into) => _steam.TakeAsking(into);

    public void StartHosting(string modVersion) => _steam.StartHosting(modVersion);

    public void StopHosting() => _steam.StopHosting();
}

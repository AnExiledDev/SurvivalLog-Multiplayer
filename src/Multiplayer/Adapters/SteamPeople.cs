using System;
using System.Collections.Generic;
using System.Linq;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// Steam for the whole mod: one link, opened the first time something needs it, plus the hosts list and the pictures
/// the window shows.
/// </summary>
internal sealed class SteamPeople
{
    /// <summary>The game starts Steam a little after the mods load, so a failed open is tried again after this long.</summary>
    private const double RetrySeconds = 10;

    /// <summary>Steam fetches a picture once asked, so one that wasn't ready is asked for again after this long.</summary>
    private const double AvatarRetrySeconds = 2;

    private readonly Action<string> _log;
    private readonly Dictionary<ulong, string> _avatars = new();
    private readonly Dictionary<ulong, double> _avatarAsked = new();
    private readonly HashSet<ulong> _askedPresence = new();
    private SteamLink? _link;
    private double _nextTry;
    private string? _lastProblem;
    private HostList? _hosts;

    public SteamPeople(Action<string> log) => _log = log;

    /// <summary>The Steam link, or null while Steam can't be reached. Tries again every few seconds.</summary>
    public SteamLink? Link(double now)
    {
        if (_link is not null || now < _nextTry) return _link;

        _nextTry = now + RetrySeconds;
        _link = SteamLink.Open(LogOnce);

        if (_link is not null) _log($"Steam is ready: {_link.MyName}, app {_link.App}");

        return _link;
    }

    /// <summary>Sends what Steam refused earlier because too much waited to go out. Runs every frame.</summary>
    public void SendHeld() => _link?.SendHeld();

    /// <summary>True once Steam confirmed every reliable message arrived, or when Steam was never opened.</summary>
    public bool IsAllSent() => _link?.IsAllSent() ?? true;

    /// <summary>The friends hosting in this game, read again every few seconds while <see cref="WatchHosts"/> is on.</summary>
    public IReadOnlyList<SteamFriend> Hosts => _hosts?.Joinable ?? Array.Empty<SteamFriend>();

    /// <summary>
    /// Reads the hosts list while the window shows it. Steam sends a friend's presence only when asked, so friends in
    /// this game who don't show as hosting yet are asked once.
    /// </summary>
    public void WatchHosts(double now)
    {
        if (Link(now) is not { } link) return;

        if (_hosts is null)
        {
            _hosts = new HostList(link, now);
            AskPresence(link);
        }

        _hosts.Frame(now);
    }

    /// <summary>Stops reading the hosts list once the window closes. Asking again next time finds new hosts.</summary>
    public void StopWatchingHosts()
    {
        _hosts = null;
        _askedPresence.Clear();
    }

    /// <summary>A Steam player's picture as a data address, or null while Steam hasn't got it.</summary>
    public string? Avatar(ulong player, double now)
    {
        if (_avatars.TryGetValue(player, out var url)) return url;
        if (_link is null || _avatarAsked.TryGetValue(player, out var asked) && now < asked + AvatarRetrySeconds) return null;

        _avatarAsked[player] = now;

        if (_link.Avatar(player) is not var (width, height, rgba)) return null;

        url = AvatarPng.DataUrl(width, height, rgba);
        _avatars[player] = url;

        return url;
    }

    private void AskPresence(SteamLink link)
    {
        foreach (var friend in link.Friends().Where(f => f.PlayingApp == link.App && f.Hosting.Length == 0))
        {
            if (_askedPresence.Add(friend.Player)) link.AskPresence(friend.Player);
        }
    }

    /// <summary>Opening is tried every few seconds, so the same reason is logged once instead of every time.</summary>
    private void LogOnce(string problem)
    {
        if (problem == _lastProblem) return;

        _lastProblem = problem;
        _log(problem);
    }
}

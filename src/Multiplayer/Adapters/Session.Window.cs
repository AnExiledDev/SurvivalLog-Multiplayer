using System;
using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Game;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>The Multiplayer window's side of the session: what it shows, and what its buttons do.</summary>
internal sealed partial class Session
{
    private string? _joinError;
    private string? _openBag;

    public WindowTab DefaultTab
    {
        get
        {
            if (_hosted != null) return _hosted.Session.Friends.Count > 0 ? WindowTab.Players : WindowTab.Host;

            if (_joined is { } joined && joined.Visiting.Session.State == FriendState.Playing) return WindowTab.Players;

            if (_joined != null || _following != null || !Game.IsInRun) return WindowTab.Join;

            return WindowTab.Host;
        }
    }

    public WindowView View(WindowTab tab)
    {
        var now = Clock.Now;
        var hasSteam = _steam.Link(now) != null;
        var hotkey = _window.Key == KeyCode.None ? "" : _window.Key.ToString();

        var isChinese = GameLanguage.IsChinese();

        var host = WindowView.Part(_windowFailures, "show the host panel", () => HostPanel(hasSteam), Core.HostPanel.Empty);
        var join = WindowView.Part(_windowFailures, "show the join panel", () => JoinPanel(hasSteam), Core.JoinPanel.Empty);
        var players = WindowView.Part<IReadOnlyList<PlayerRow>>(_windowFailures, "show the players", Players, Array.Empty<PlayerRow>());
        var bags = WindowView.Part<BagsPanel?>(_windowFailures, "show friends' bags", Bags, null);
        var skin = WindowView.Part(_windowFailures, "show the skin panel", () => SkinPanel.For(_settings.Skin.Value, isChinese), SkinPanel.Empty);

        return new WindowView(tab, Role, isChinese, hotkey, host, join, players, bags, skin);
    }

    public string? Avatar(ulong player) => _steam.Avatar(player, Clock.Now);

    public void Handle(WindowCommand command)
    {
        var now = Clock.Now;

        switch (command)
        {
            case WindowCommand.StartHosting:
                StartHosting(now);
                break;
            case WindowCommand.StopHosting:
                StopHostingByHand();
                break;
            case WindowCommand.SetPassword set:
                _settings.Password.Value = Cut(set.Password.Trim(), LongestPassword);
                break;
            case WindowCommand.SetName set:
                _settings.Name.Value = Cut(set.Name.Trim(), LongestName);
                break;
            case WindowCommand.SetPort set:
                SetPort(set.Port);
                break;
            case WindowCommand.LookUpPublic:
                _publicIp.LookUp();
                break;
            case WindowCommand.Join join:
                JoinAddress(join.Address, join.Password, now);
                break;
            case WindowCommand.JoinSteam join:
                JoinSteam(join.Host, join.Password, now);
                break;
            case WindowCommand.Forget forget:
                _recent.Forget(forget.Address);
                break;
            case WindowCommand.Leave:
                Leave();
                break;
            case WindowCommand.Invite:
                Invite(now);
                break;
            case WindowCommand.Kick kick:
                Kick(kick.Player);
                break;
            case WindowCommand.OpenBag open:
                _openBag = open.Name;
                break;
            case WindowCommand.Take take:
                TakeFromBag(name => _bags.Take(name, take.Item, take.Target));
                break;
            case WindowCommand.TakeAll take:
                TakeFromBag(name => _bags.TakeAll(name, take.Target));
                break;
            // The setting's watch shows the new skin.
            case WindowCommand.ChooseSkin choose:
                _settings.Skin.Value = Skins.SettingFor(Skins.Checked(choose.Skin));
                break;
            default:
                _log($"The window sent {command}, which nothing here handles");
                break;
        }
    }

    // ---- What the buttons do ----

    private void SetPort(int port)
    {
        if (port < HostAddress.LeastPort || port > HostAddress.MostPort)
        {
            _window.Notice(Text.T($"Pick a port from {HostAddress.LeastPort} to {HostAddress.MostPort}.", $"请选择 {HostAddress.LeastPort} 到 {HostAddress.MostPort} 之间的端口。"), isError: true);
            return;
        }

        _settings.Port.Value = port;

        // Moving the port would drop every friend on the local network, so a running game keeps the one it opened.
        if (_hosted != null) _window.Notice(Text.T("The new port is used the next time you host.", "新端口会在下次开主机时使用。"));
    }

    private void JoinAddress(string text, string password, double now)
    {
        if (HostAddress.Parse(text, _settings.Port.Value) is not { } address)
        {
            var typed = text.Trim();

            _window.Notice(Text.T($"\"{typed}\" isn't an address. Type it like 192.168.1.20:{_settings.Port.Value}.", $"「{typed}」不是地址。请按 192.168.1.20:{_settings.Port.Value} 这样的格式输入。"), isError: true);
            return;
        }

        _settings.Address.Value = address.ToString();
        StartJoin(new JoinTarget.Lan(address), password, now);
    }

    private void JoinSteam(ulong host, string password, double now)
    {
        if (_steam.Link(now) is not { } link)
        {
            _window.Notice(NoSteam, isError: true);
            return;
        }

        var name = _steam.Hosts.FirstOrDefault(friend => friend.Player == host)?.Name ?? link.NameOf(host);

        StartJoin(new JoinTarget.Steam(host, name), password, now);
    }

    private void Invite(double now)
    {
        if (_hosted is not { IsOverSteam: true })
        {
            _window.Notice(Text.T("Invites only work while you host with Steam running. Start hosting again with Steam open.", "只有在 Steam 运行时开主机才能发邀请。请打开 Steam 后重新开主机。"), isError: true);
            return;
        }

        if (_steam.Link(now) is not { CanInvite: true } link)
        {
            _window.Notice(Text.T("Turn on the Steam overlay to invite friends.", "请打开 Steam 游戏内界面才能邀请好友。"), isError: true);
            return;
        }

        link.Invite();
    }

    private void Kick(ulong player)
    {
        if (_hosted is not { } hosted) return;

        var name = hosted.Session.Friends.FirstOrDefault(friend => friend.Player == player)?.Name;

        if (name == null || !hosted.Session.Kick(player))
        {
            _window.Notice(Text.T("They already left.", "对方已经离开了。"));
            return;
        }

        // The notice says it, so there is no "left" message on top.
        _toldFriends.Remove(player);
        _window.Notice(Text.T($"{name} was kicked.", $"{name} 已被踢出。"));
    }

    /// <summary>Moves items out of the open bag, and tells the friend: now if they are playing, else on their next join.</summary>
    private void TakeFromBag(Func<string, BagTake> take)
    {
        if (_openBag is not { } name || !CanSeeBags) return;

        if (_hosted?.Session.Friends.FirstOrDefault(friend => friend.Name == name) is { HasSave: false })
        {
            _window.Notice(Text.T("Wait until they've finished joining.", "请等对方加入完成。"), isError: true);
            return;
        }

        var result = take(name);

        if (result.Taken.Count > 0) TellTaken(name, result);

        if (result.Problem != null) _window.Notice(result.Problem, isError: true);
        else if (result.Taken.Count > 0) _window.Notice(Text.T($"Took {ShownNames.Items(result.Taken)}.", $"已拿走 {ShownNames.Items(result.Taken)}。"));
    }

    /// <summary>
    /// Notes a take from a character in the world, and tells the friend now if they are playing. The note stays until
    /// the friend says they have it, so a message lost on the way is told again on their next join.
    /// </summary>
    private void TellTaken(string name, BagTake result)
    {
        // A take from a kept bag was noted as it was made.
        if (result.FromBody == null) return;

        var note = KeptCharacters.Note(name, result.Taken);
        var playing = _hosted?.Session.Friends.FirstOrDefault(friend => friend.HasSave && friend.Body == result.FromBody);

        if (playing != null && note.Items.Count > 0) _hosted?.Session.ToFriend(playing.Body, new ItemsTaken(new[] { note }));
    }

    // ---- What the window shows ----

    private WindowRole Role
    {
        get
        {
            if (_hosted != null) return WindowRole.Hosting;

            if (_following != null) return WindowRole.Joining;

            if (_joined is { } joined) return joined.Visiting.Session.State == FriendState.Playing ? WindowRole.Joined : WindowRole.Joining;

            return WindowRole.Alone;
        }
    }

    private HostPanel HostPanel(bool hasSteam)
    {
        var hosted = _hosted;
        var why = hosted == null ? WhyCantHost() : null;
        var lan = hosted is { Lan: null } ? Array.Empty<string>() : LanAddresses;

        return new HostPanel(
            CanHost: hosted == null && why == null,
            Why: why,
            Port: hosted?.Lan?.Port ?? _settings.Port.Value,
            Lan: lan,
            Public: _publicIp.State,
            Password: _settings.Password.Value,
            HasSteam: hosted?.IsOverSteam ?? hasSteam,
            Friends: hosted?.Session.Friends.Count(friend => friend.HasSave) ?? 0,
            MostFriends: _settings.MostFriends.Value);
    }

    private JoinPanel JoinPanel(bool hasSteam)
    {
        var hosts = _steam.Hosts.Select(host => new SteamHostRow(host.Player, host.Name, null, host.Hosting == _version, host.Hosting)).ToList();

        return new JoinPanel(_settings.Address.Value, PlayerName(), _recent.Hosts, hasSteam, hosts, Progress(), _joinError);
    }

    private JoinProgress? Progress()
    {
        if (_following is { } following) return new JoinProgress(JoinStep.Rejoining, 0, following.Target.Where);

        if (_joined is not { } joined) return null;

        var session = joined.Visiting.Session;
        JoinStep? step = session.State switch
        {
            FriendState.Asking => joined.RejoinUntil != null ? JoinStep.Rejoining : JoinStep.Asking,
            FriendState.Receiving => JoinStep.Receiving,
            FriendState.Loading => JoinStep.Loading,
            _ => null,
        };

        return step is { } shown ? new JoinProgress(shown, session.SaveProgress, joined.Target.Where) : null;
    }

    private IReadOnlyList<PlayerRow> Players()
    {
        if (_hosted is { } hosted) return HostedPlayers(hosted);

        if (_joined is { } joined && joined.Visiting.Session.State == FriendState.Playing) return JoinedPlayers(joined);

        return Array.Empty<PlayerRow>();
    }

    /// <summary>The host first, then each friend with the mods they have that the host doesn't, and the other way round.</summary>
    private List<PlayerRow> HostedPlayers(Hosted hosted)
    {
        var mine = ModList.Loaded;
        var rows = new List<PlayerRow>(hosted.Session.Friends.Count + 1)
        {
            // A friend on the local network is numbered from 1, so the host off Steam is 0.
            new(hosted.SteamId, PlayerName(), IsHost: true, IsMe: true, PingMs: null, ShownNames.Place(MapOf(Bodies.SavedPlayer)), PlayerState.Playing, 1, null, null),
        };

        foreach (var friend in hosted.Session.Friends)
        {
            var where = friend.HasSave ? ShownNames.Place(MapOf(friend.Body)) : "";
            var state = friend.HasSave ? PlayerState.Playing : PlayerState.Joining;
            var mods = friend.Mods is { } theirs ? ModDiff.Compare(mine, theirs) : null;

            rows.Add(new PlayerRow(friend.Player, friend.Name, IsHost: false, IsMe: false, PingMs(friend.RoundTripSeconds), where, state, friend.SavePart, null, mods));
        }

        return rows;
    }

    /// <summary>The list the host sends. The friend's own ping is the one they measure, which is newer than the host's.</summary>
    private static List<PlayerRow> JoinedPlayers(Joined joined)
    {
        var session = joined.Visiting.Session;
        var roster = session.Roster ?? Array.Empty<RosterEntry>();
        var rows = new List<PlayerRow>(roster.Count);

        for (var i = 0; i < roster.Count; i++)
        {
            var entry = roster[i];
            var isMe = !entry.IsHost && entry.Name == joined.Name;
            var ping = isMe ? PingMs(session.RoundTripSeconds) : entry.PingMs >= 0 ? entry.PingMs : null;
            var mods = entry.IsHost && session.HostModList is { } theirs ? ModDiff.Compare(ModList.Loaded, theirs) : null;
            var isJoining = !entry.IsHost && entry.Map == 0;

            // Players off Steam have no id, and only need one that differs from the rest of the list.
            var id = entry.Player != 0 ? entry.Player : (ulong)i + 1;

            rows.Add(new PlayerRow(id, entry.Name, entry.IsHost, isMe, ping, ShownNames.Place(entry.Map), isJoining ? PlayerState.Joining : PlayerState.Playing, isJoining ? 0 : 1, null, mods));
        }

        return rows;
    }

    /// <summary>Friends' bags, for a player in their own run. A friend in the host's world has no say over its bags.</summary>
    private BagsPanel? Bags()
    {
        if (!CanSeeBags) return null;

        var online = _hosted?.Session.Friends.Select(friend => friend.Body).Where(body => body != 0).ToList() ?? new List<long>();

        return _bags.Panel(_openBag, online);
    }

    private bool CanSeeBags => Game.IsInRun && _joined == null && _following == null && (_leftWorld == IntPtr.Zero || Game.WorldPointer != _leftWorld);
}

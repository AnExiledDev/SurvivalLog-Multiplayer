using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ExiledToolkit;
using GameCore.HotUpdate.ReduxUI;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>
/// Hosting and joining over the local network: the menu buttons, the messages the player sees, and running whichever
/// side is on once a frame.
/// </summary>
internal sealed class Session
{
    private const string Source = "Multiplayer";
    private const string JoinToast = "multiplayer.join";
    private const int LongestName = 32;
    private const double FriendsEvery = 1;
    private const double ProgressEvery = 0.5;
    private const double ForgetEvery = 1;

    // How long hosting waits for a new run after the last one closed, and how long a friend waits to follow the host.
    private const double LongestMove = 300;

    // The title screen takes a moment to settle after it opens before a save can be opened from it.
    private const double TitleSettleSeconds = 1;

    private readonly Settings _settings;
    private readonly string _version;
    private readonly Action<string> _log;
    private readonly Action<string, string> _tellInfo;
    private readonly Dictionary<ulong, string> _toldFriends = new();
    private readonly HashSet<ulong> _currentFriends = new();
    private readonly List<ulong> _goneFriends = new();
    private readonly PlayerLink _players = PlayerLink.Connect();
    private Hosted? _hosted;
    private Joined? _joined;
    private Following? _following;
    private IntPtr _leftWorld;
    private bool? _ranInBackground;
    private bool _isForgetDue = true;
    private double _nextForget;

    public Session(Settings settings, string version, Action<string> log)
    {
        _settings = settings;
        _version = version;
        _log = log;
        _tellInfo = (title, body) => Tell(ToastKind.Info, title, body);
    }

    private bool IsIdle => _hosted == null && _joined == null && _following == null;

    public void AddButtons()
    {
        GameMenu.Add(new GameMenuButton("multiplayer.host", "Host on local network", GameMenuPlace.PauseTop, Closing(StartHosting))
        {
            ChineseLabel = "在局域网开主机",
            IsShown = () => IsIdle && Game.IsInRun && Game.WorldPointer != _leftWorld,
        });
        GameMenu.Add(new GameMenuButton("multiplayer.stophost", "Stop hosting", GameMenuPlace.PauseTop, Closing(() => StopHosting(Text.T("Stopped hosting", "已停止开主机"), Text.T("Friends are no longer connected to your game.", "朋友们已和你的游戏断开连接。"))))
        {
            ChineseLabel = "停止开主机",
            IsShown = () => _hosted != null,
        });
        GameMenu.Add(new GameMenuButton("multiplayer.join", "Join by IP", GameMenuPlace.Title, Join)
        {
            ChineseLabel = "通过 IP 加入",
            IsShown = () => IsIdle,
        });

        // A host can wait at the title for the next run, and a friend for the host's next world.
        GameMenu.Add(new GameMenuButton("multiplayer.stophost.title", "Stop hosting", GameMenuPlace.Title, () => StopHosting(Text.T("Stopped hosting", "已停止开主机"), Text.T("Friends are no longer connected to your game.", "朋友们已和你的游戏断开连接。")))
        {
            ChineseLabel = "停止开主机",
            IsShown = () => _hosted != null,
        });
        GameMenu.Add(new GameMenuButton("multiplayer.leave.title", "Leave multiplayer", GameMenuPlace.Title, LeaveFromTitle)
        {
            ChineseLabel = "离开联机",
            IsShown = () => _joined != null || _following != null,
        });
        GameMenu.Add(new GameMenuButton("multiplayer.leave", "Leave multiplayer", GameMenuPlace.PauseTop, Closing(Leave))
        {
            ChineseLabel = "离开联机",
            IsShown = () => _joined != null,
        });
    }

    public void WatchSettings()
    {
        LiveSettings.Watch(_settings.MostFriends, most =>
        {
            if (_hosted != null) _hosted.Direct.Session.MostFriends = most;
        });
        LiveSettings.Watch(_settings.FriendsChangeSpeed, isAllowed =>
        {
            if (_hosted != null) _hosted.Direct.Session.FriendsChangeSpeed = isAllowed;
        });
        LiveSettings.Watch(_settings.ShareScreens, isOn =>
        {
            if (_hosted != null) _hosted.Game.SharesScreens = isOn;
            if (_joined != null) _joined.Game.SharesScreens = isOn;
        });
    }

    public void Frame(double now)
    {
        Game.Tick(now);

        if (_hosted != null)
        {
            Host(_hosted, now);
            return;
        }

        if (_joined != null)
        {
            Visit(_joined, now);
            return;
        }

        KeepLeftWorldStopped();

        if (_following != null) Follow(_following, now);

        if (_isForgetDue && now >= _nextForget) ForgetHostSave(now);
    }

    // ---- Hosting ----

    private void StartHosting()
    {
        if (!IsIdle) return;

        if (!HostGame.CanHost)
        {
            Tell(ToastKind.Error, Text.T("Can't host", "无法开主机"), Text.T("Multiplayer doesn't work with this version of the game. multiplayer.log in the BepInEx folder says why.", "多人联机不支持这个版本的游戏。BepInEx 文件夹里的 multiplayer.log 写明了原因。"));
            return;
        }

        var game = HostGame.Start(_log, _tellInfo, _players);

        if (game == null)
        {
            Tell(ToastKind.Error, Text.T("Can't host", "无法开主机"), Text.T("Load a run first.", "请先载入一局游戏。"));
            return;
        }

        game.SharesScreens = _settings.ShareScreens.Value;

        var link = LanHost.Open(_settings.Port.Value, out var problem);

        if (link == null)
        {
            game.Stop();
            _log($"Can't host: {problem}");
            Tell(ToastKind.Error, Text.T("Can't host", "无法开主机"), Text.T($"Port {_settings.Port.Value} can't be used. Another program may have it; try another Port in Multiplayer's settings.", $"端口 {_settings.Port.Value} 无法使用，可能被其他程序占用。请在多人联机的设置里换一个端口。"));
            return;
        }

        var session = new HostSession(link, game, _version, Application.version, _settings.MostFriends.Value, Clock.Now, _log)
        {
            FriendsChangeSpeed = _settings.FriendsChangeSpeed.Value,
        };

        _hosted = new Hosted(link, new DirectHosting(link, session), game);
        _players.Host(session);
        _toldFriends.Clear();
        KeepRunningInBackground();

        var addresses = Addresses();

        _log($"Hosting on port {link.Port}, at {addresses}");
        Tell(ToastKind.Success, Text.T("Hosting", "正在开主机"), Text.T($"Friends join at {addresses}, port {link.Port}. A second copy on this PC joins at 127.0.0.1.", $"朋友通过 {addresses} 加入，端口 {link.Port}。这台电脑上的第二个游戏用 127.0.0.1 加入。"));
    }

    private void Host(Hosted hosted, double now)
    {
        if (hosted.Direct.Session.IsMoving)
        {
            WaitForNewWorld(hosted, now);
            return;
        }

        if (!hosted.Game.IsCurrent)
        {
            StartMoving(hosted, now);
            return;
        }

        // Before anything reads the world, since a trip a friend started closes it.
        if (hosted.Game.Depart()) return;

        hosted.Direct.Frame(now);
        hosted.Game.Frame(hosted.Direct.Session, now);

        if (now < hosted.NextFriends) return;

        hosted.NextFriends = now + FriendsEvery;
        TellFriendChanges(hosted.Direct.Session);
    }

    /// <summary>
    /// The run closed for a trip, the way home or another save. The game saved friends' characters as it closed, so
    /// hosting stays on: friends go back to the title and join again, and get in once the new world has loaded.
    /// </summary>
    private void StartMoving(Hosted hosted, double now)
    {
        _players.StopHosting();
        hosted.Game.Stop();
        hosted.Direct.Session.Move();
        hosted.MoveStarted = now;
        hosted.SawLoading = false;
        _toldFriends.Clear();
        Tell(ToastKind.Info, Text.T("Still hosting", "仍在开主机"), Text.T("Friends join you again once the next place has loaded.", "下一个地点载入后，朋友们会重新加入你。"));
    }

    private void WaitForNewWorld(Hosted hosted, double now)
    {
        // Friends waiting to join are answered meanwhile, so they don't give up.
        hosted.Direct.Frame(now);

        if (now - hosted.MoveStarted > LongestMove)
        {
            StopHosting(Text.T("Stopped hosting", "已停止开主机"), Text.T("No run was loaded for 5 minutes after the last one closed.", "上一局关闭后 5 分钟内没有载入新的一局。"));
            return;
        }

        // Every load marks the world unfinished first, so a finished mark left from the old world doesn't count for the new one.
        if (!Game.IsLoadingFinished)
        {
            hosted.SawLoading = true;
            return;
        }

        if (!hosted.SawLoading || HostGame.Start(_log, _tellInfo, _players) is not { } game) return;

        game.SharesScreens = _settings.ShareScreens.Value;
        hosted.Game = game;
        hosted.Direct.Session.Moved(game, now);
        _players.Host(hosted.Direct.Session);
        _log("The new world loaded; friends can join again");
    }

    /// <summary>Says when a friend got the save and is in, and when one left.</summary>
    private void TellFriendChanges(HostSession session)
    {
        _currentFriends.Clear();

        foreach (var friend in session.Friends)
        {
            _currentFriends.Add(friend.Player);

            if (!friend.HasSave || _toldFriends.ContainsKey(friend.Player)) continue;

            _toldFriends[friend.Player] = friend.Name;
            Tell(ToastKind.Info, Text.T($"{friend.Name} joined", $"{friend.Name} 已加入"), Text.T("Their character is next to yours.", "他们的角色就在你旁边。"));
        }

        _goneFriends.Clear();

        foreach (var player in _toldFriends.Keys)
        {
            if (!_currentFriends.Contains(player)) _goneFriends.Add(player);
        }

        foreach (var player in _goneFriends)
        {
            Tell(ToastKind.Info, Text.T($"{_toldFriends[player]} left", $"{_toldFriends[player]} 已离开"), Text.T("Their character stays where it is.", "他们的角色留在原地。"));
            _toldFriends.Remove(player);
        }
    }

    private void StopHosting(string title, string body)
    {
        if (_hosted is not { } hosted) return;

        _hosted = null;
        _players.StopHosting();
        hosted.Direct.Stop();
        hosted.Game.Stop();
        hosted.Link.Dispose();
        StopRunningInBackground();
        _log("Stopped hosting");
        Tell(ToastKind.Info, title, body);
    }

    /// <summary>This PC's local network addresses, the ones friends type into Address.</summary>
    private string Addresses()
    {
        var found = new StringBuilder();

        try
        {
            foreach (var address in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) continue;

                if (found.Length > 0) found.Append(", ");

                found.Append(address);
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't read this PC's addresses: {ex.Message}");
        }

        return found.Length > 0 ? found.ToString() : "127.0.0.1";
    }

    // ---- Joining ----

    private void Join()
    {
        if (!IsIdle) return;

        var address = LanFriend.Address(_settings.Address.Value);

        if (address == null)
        {
            Tell(ToastKind.Error, Text.T("Can't join", "无法加入"), Text.T($"\"{_settings.Address.Value}\" isn't an IP address. Set Address in Multiplayer's settings.", $"「{_settings.Address.Value}」不是 IP 地址。请在多人联机的设置里填写地址。"));
            return;
        }

        JoinAt(address, _settings.Port.Value);
    }

    private void JoinAt(IPAddress address, int port)
    {
        var link = new LanFriend(address, port);
        var game = new FriendGame(_log, _tellInfo) { SharesScreens = _settings.ShareScreens.Value };
        var hello = new Hello(_version, Application.version, PlayerName());
        var session = new FriendSession(link, game, LanFriend.Host, hello, Clock.Now, _log);

        game.Attach(session, _players);
        _joined = new Joined(link, new Visiting(link, session), game, address, port);
        _isForgetDue = false;
        KeepRunningInBackground();
        _log($"Joining {address}:{port} as {hello.Name}");
        Tell(ToastKind.Info, Text.T("Joining", "正在加入"), Text.T($"Connecting to {address}:{port}.", $"正在连接 {address}:{port}。"), JoinToast);
    }

    private void Visit(Joined joined, double now)
    {
        var session = joined.Visiting.Session;

        joined.Visiting.Frame(now);
        joined.Game.Frame(now);

        if (session.State == FriendState.Ended)
        {
            EndJoin(joined, session);
            return;
        }

        if (session.State == FriendState.Receiving && now >= joined.NextProgress)
        {
            joined.NextProgress = now + ProgressEvery;

            var percent = (int)(session.SaveProgress * 100);

            Tell(ToastKind.Info, Text.T("Joining", "正在加入"), Text.T($"Getting the host's save: {percent}%", $"正在接收主机的存档：{percent}%"), JoinToast);
        }

        if (session.State == joined.LastState) return;

        joined.LastState = session.State;

        if (session.State == FriendState.Loading) Tell(ToastKind.Info, Text.T("Joining", "正在加入"), Text.T("Opening the host's save.", "正在打开主机的存档。"), JoinToast);
    }

    private void Leave() => _joined?.Visiting.Session.Quit();

    private void LeaveFromTitle()
    {
        if (_following == null)
        {
            Leave();
            return;
        }

        _following = null;
        StopRunningInBackground();
        _log("Stopped following the host");
        Tell(ToastKind.Info, Text.T("Left multiplayer", "已离开联机"), Text.T("You stopped following the host.", "你已不再跟随主机。"), JoinToast);
    }

    private void EndJoin(Joined joined, FriendSession session)
    {
        _joined = null;
        _isForgetDue = true;
        _players.StopJoining();
        joined.Game.Stop();
        joined.Link.Dispose();

        var isInCopy = Game.IsInRun && joined.Game.World != IntPtr.Zero && joined.Game.World == Game.WorldPointer;

        _log($"The join ended: {session.Ended}, {joined.Link.Problem ?? "no connection problem"}");

        if (session.Ended == EndReason.HostMoved && Saves.IsTitleWatched)
        {
            Follow(joined, isInCopy);
            return;
        }

        StopRunningInBackground();

        // Back in their own run, a friend's copy would play on by itself; it waits for them to quit to the title.
        if (isInCopy) _leftWorld = Game.WorldPointer;

        var why = Why(joined, session);
        var title = session.Ended == EndReason.Quit ? Text.T("Left the host's game", "已离开主机的游戏") : Text.T("Multiplayer ended", "联机已结束");
        var body = _leftWorld != IntPtr.Zero ? why + Text.T(" Quit to the title to play your own saves.", " 退回标题画面即可玩你自己的存档。") : why;

        Tell(session.Ended == EndReason.Quit ? ToastKind.Info : ToastKind.Warning, title, body, JoinToast);
    }

    private string Why(Joined joined, FriendSession session)
    {
        switch (session.Ended)
        {
            case EndReason.Refused when session.Refusal is { } refusal:
                return refusal.Reason switch
                {
                    RefuseReason.DifferentModVersion => Text.T($"The host has Multiplayer {refusal.HostHas} and you have {_version}. Both need the same version.", $"主机的多人联机是 {refusal.HostHas}，你的是 {_version}。双方需要同一个版本。"),
                    RefuseReason.DifferentGameBuild => Text.T($"The host's game is version {refusal.HostHas} and yours is {Application.version}.", $"主机的游戏版本是 {refusal.HostHas}，你的是 {Application.version}。"),
                    RefuseReason.Full => Text.T("The host's game is full.", "主机的游戏已满。"),
                    RefuseReason.NoCharacter => Text.T("The host's game couldn't make a character for you.", "主机的游戏无法为你创建角色。"),
                    RefuseReason.NoSave => Text.T("The host's game couldn't save, so there was nothing to send.", "主机的游戏无法存档，所以没有可发送的存档。"),
                    RefuseReason.NameTaken => Text.T($"Someone named {PlayerName()} is already in the host's game. Set a different Name in Multiplayer's settings, or try again in a moment if you just lost your connection.", $"主机的游戏里已经有名叫「{PlayerName()}」的玩家。请在多人联机的设置里换一个名字；如果你刚刚掉线，请稍后再试。"),
                    _ => Text.T("The host turned you away.", "主机拒绝了你。"),
                };

            case EndReason.BrokenWelcome or EndReason.BrokenSave:
                return Text.T("The host's save arrived broken. Try joining again.", "主机的存档收到时已损坏。请重新加入。");

            case EndReason.HostLeft when joined.LastState == FriendState.Asking:
                return Text.T($"Nobody answered at {joined.Where}. Check the host is hosting, and that Address and Port match.", $"{joined.Where} 没有回应。请确认主机已开主机，并且地址和端口一致。");

            case EndReason.HostLeft:
                return Text.T("The host stopped hosting, or the connection closed.", "主机已停止开主机，或连接已断开。");

            case EndReason.HostSilent:
                return Text.T("The host stopped answering.", "主机没有回应了。");

            case EndReason.HostMoved:
                return Text.T("The host went somewhere else. Join again once their next place has loaded.", "主机去了别处。等主机的下一个地点载入后再重新加入。");

            default:
                return Text.T("You left the host's game.", "你离开了主机的游戏。");
        }
    }

    private string PlayerName()
    {
        var name = _settings.Name.Value.Trim();

        if (name.Length == 0) name = Environment.UserName;

        return name.Length > LongestName ? name.Substring(0, LongestName) : name;
    }

    // ---- Following the host ----

    /// <summary>
    /// The host is loading a new world. A friend in the host's copy, or still opening it, goes back to the title
    /// first (a save only opens from there), then joins again; the host lets them in once the new world has loaded.
    /// Two copies on one PC keep running in the background meanwhile.
    /// </summary>
    private void Follow(Joined joined, bool isInCopy)
    {
        var isLeavingRun = isInCopy || joined.LastState == FriendState.Loading;

        _following = new Following(joined.Address, joined.Port, isInCopy, isLeavingRun, Clock.Now);
        Tell(ToastKind.Info, Text.T("Following the host", "正在跟随主机"), Text.T("Everyone is going somewhere else. You'll go back to the title and join again once the next place has loaded.", "大家正在前往别处。你会回到标题画面，等下一个地点载入后重新加入。"), JoinToast);
    }

    private void Follow(Following following, double now)
    {
        if (now - following.Since > LongestMove)
        {
            StopFollowing(Text.T("Couldn't follow the host. Quit to the title and join again.", "无法跟随主机。请退回标题画面后重新加入。"));
            return;
        }

        if (following.IsLeavingRun && !following.AskedForTitle)
        {
            LeaveCopy(following);
            return;
        }

        if (Game.IsInRun || now - following.TitleSince() < TitleSettleSeconds) return;

        _following = null;
        _log("Following the host: joining again");
        JoinAt(following.Address, following.Port);
    }

    private void LeaveCopy(Following following)
    {
        // The friend went to the title by hand.
        if (!Game.IsInRun && following.WasLoaded)
        {
            following.AskedForTitle = true;
            following.AskedAt = following.Since;
            return;
        }

        // Every load marks the world unfinished first; a copy still opening is left to finish before it closes.
        if (!Game.IsLoadingFinished) following.SawLoading = true;

        var isLoaded = following.WasLoaded || following.SawLoading && Game.IsLoadingFinished;

        if (!Game.IsInRun || !isLoaded) return;

        following.AskedForTitle = true;
        following.AskedAt = Clock.Now;

        var problem = Saves.GoToTitle();

        if (problem == null) return;

        _log($"Couldn't go back to the title to follow the host: {problem}");
        StopFollowing(Text.T("Couldn't go back to the title to follow the host. Quit to the title and join again.", "无法回到标题画面跟随主机。请退回标题画面后重新加入。"));
    }

    private void StopFollowing(string why)
    {
        _following = null;
        StopRunningInBackground();
        Tell(ToastKind.Warning, Text.T("Multiplayer ended", "联机已结束"), why, JoinToast);
    }

    // ---- After joining ----

    private void KeepLeftWorldStopped()
    {
        if (_leftWorld == IntPtr.Zero) return;

        if (Game.WorldPointer != _leftWorld || Game.World is not { } world)
        {
            _leftWorld = IntPtr.Zero;
            return;
        }

        world._IsUpdate_k__BackingField = false;
    }

    /// <summary>The copy of the host's save goes once the friend is back at the title, and once at startup in case a crash left one.</summary>
    private void ForgetHostSave(double now)
    {
        _nextForget = now + ForgetEvery;

        if (Game.IsInRun || _leftWorld != IntPtr.Zero) return;

        var problem = Saves.ForgetHostSave();

        // The save manager loads a moment after the mod does.
        if (problem == Saves.NoManager) return;

        _isForgetDue = false;

        if (problem != null) _log($"Couldn't delete the copy of the host's save: {problem}");
    }

    /// <summary>
    /// A game that stops while its window is in the background would freeze everyone in the session, and with two
    /// copies on one PC only one window can be in front.
    /// </summary>
    private void KeepRunningInBackground()
    {
        _ranInBackground ??= Application.runInBackground;
        Application.runInBackground = true;
    }

    private void StopRunningInBackground()
    {
        if (_ranInBackground is not { } ran) return;

        Application.runInBackground = ran;
        _ranInBackground = null;
    }

    private void Tell(ToastKind kind, string title, string body, string? key = null) =>
        Toasts.Show(new ToastRequest(Source, title) { Body = body, Kind = kind, Key = key });

    /// <summary>A pause menu button's click: closes the menu, then does <paramref name="click"/>.</summary>
    private static Action Closing(Action click) => () =>
    {
        Ac_OutSetting_Close.SendAction();
        click();
    };

    private sealed class Hosted
    {
        public Hosted(LanHost link, DirectHosting direct, HostGame game)
        {
            Link = link;
            Direct = direct;
            Game = game;
        }

        public LanHost Link { get; }

        public DirectHosting Direct { get; }

        /// <summary>The run being hosted. A new one takes over after a trip, the way home or another save.</summary>
        public HostGame Game { get; set; }

        public double NextFriends { get; set; }

        public double MoveStarted { get; set; }

        public bool SawLoading { get; set; }
    }

    private sealed class Joined
    {
        public Joined(LanFriend link, Visiting visiting, FriendGame game, IPAddress address, int port)
        {
            Link = link;
            Visiting = visiting;
            Game = game;
            Address = address;
            Port = port;
        }

        public LanFriend Link { get; }

        public Visiting Visiting { get; }

        public FriendGame Game { get; }

        public IPAddress Address { get; }

        public int Port { get; }

        public string Where => $"{Address}:{Port}";

        public FriendState LastState { get; set; } = FriendState.Asking;

        public double NextProgress { get; set; }
    }

    private sealed class Following
    {
        public Following(IPAddress address, int port, bool wasLoaded, bool isLeavingRun, double since)
        {
            Address = address;
            Port = port;
            WasLoaded = wasLoaded;
            IsLeavingRun = isLeavingRun;
            Since = since;
        }

        public IPAddress Address { get; }

        public int Port { get; }

        /// <summary>The friend was playing the host's copy, so it had finished loading.</summary>
        public bool WasLoaded { get; }

        /// <summary>The friend was in the host's copy or opening it, and goes back to the title before joining again.</summary>
        public bool IsLeavingRun { get; }

        public double Since { get; }

        public bool SawLoading { get; set; }

        public bool AskedForTitle { get; set; }

        public double AskedAt { get; set; }

        /// <summary>When the title opened after the copy left: infinity while it hasn't yet, minus infinity for a friend who never left it.</summary>
        public double TitleSince()
        {
            if (!AskedForTitle) return double.NegativeInfinity;

            return Saves.TitleOpenedAt >= AskedAt ? Saves.TitleOpenedAt : double.PositiveInfinity;
        }
    }
}

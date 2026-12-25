using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using ExiledToolkit;
using GameCore.HotUpdate.ReduxUI;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>
/// Hosting and joining, over the local network and over Steam: the Multiplayer window and its menu buttons, the
/// messages the player sees, and running whichever side is on once a frame. The window's side is in Session.Window.cs.
/// </summary>
internal sealed partial class Session : IWindowOwner
{
    private const string Source = "Multiplayer";
    private const string JoinToast = "multiplayer.join";
    private const int LongestName = 32;
    private const int LongestPassword = 64;
    /// <summary>
    /// How often friends get the player list with pings, places and health. Pings change with no event, so this is a
    /// network send on a clock. The join and leave messages ride on the same beat, since they only compare the mod's
    /// own short list of friends.
    /// </summary>
    private const double FriendsEvery = 1;

    /// <summary>How often the message about a save coming in shows its new size. It only slows down how often it shows.</summary>
    private const double ProgressEvery = 0.5;

    // How long hosting waits for a new run after the last one closed, and how long a friend waits to follow the host.
    private const double LongestMove = 300;

    // The title screen takes a moment to settle after it opens before a save can be opened from it.
    private const double TitleSettleSeconds = 1;

    // How long a game started from a Steam invite waits at the title for Steam before it gives up on the join.
    private const double LaunchWaitSeconds = 30;

    private readonly Settings _settings;
    private readonly string _version;
    private readonly Action<string> _log;
    private readonly Action<string, string> _tellInfo;
    private readonly Dictionary<ulong, string> _toldFriends = new();
    private readonly HashSet<ulong> _currentFriends = new();
    private readonly List<ulong> _goneFriends = new();
    private readonly PlayerLink _players = PlayerLink.Connect();
    private readonly SteamPeople _steam;
    private readonly PublicIp _publicIp;
    private readonly RecentHostsFile _recent;
    private readonly BagAccess _bags;
    private readonly MultiplayerWindow _window;
    private readonly PlayerPlates _plates;
    private readonly FrameStep[] _steps;
    private readonly Failures _hostGameFailures;
    private readonly Failures _friendGameFailures;
    private readonly Failures _windowFailures;
    private readonly CopyCleanup _copyCleanup;
    private Hosted? _hosted;
    private Joined? _joined;
    private Following? _following;
    private ClosingCopy? _closingCopy;
    private IntPtr _leftWorld;
    private bool? _ranInBackground;
    private ulong? _launchHost;
    private bool _isWatchingHosts;
    private bool _hasAskedSkin;
    private IReadOnlyList<string>? _lanAddresses;

    public Session(Settings settings, string version, Action<string> log)
    {
        _settings = settings;
        _version = version;
        _log = log;
        _tellInfo = (title, body) => Tell(ToastKind.Info, title, body);
        _steam = new SteamPeople(log);
        _publicIp = new PublicIp(log);
        _recent = new RecentHostsFile(log);
        _bags = new BagAccess(log);
        _window = new MultiplayerWindow(this, log);
        _plates = new PlayerPlates(log);
        _launchHost = LaunchJoin.Find(Environment.GetCommandLineArgs());
        _hostGameFailures = new Failures(log);
        _friendGameFailures = new Failures(log);
        _windowFailures = new Failures(log);
        _copyCleanup = new CopyCleanup(log);
        _steps = new[]
        {
            new FrameStep("point the camera at the player", Game.Tick, log),
            new FrameStep("run the shared game", RunSide, log),
            new FrameStep("join from a Steam invite", JoinFromLaunch, log),
            new FrameStep("send what Steam held back", _ => _steam.SendHeld(), log),
            new FrameStep("update the window", KeepWindowFed, log),
            new FrameStep("run the window", _window.Frame, log),
        };

        if (_launchHost is { } host) log($"Started from a Steam invite to {host}");
    }

    private bool IsIdle => _hosted == null && _joined == null && _following == null;

    public void AddButtons()
    {
        GameMenu.Add(new GameMenuButton("multiplayer.window.title", Texts.Window.Button.En, GameMenuPlace.Title, () => _window.Open()) { ChineseLabel = Texts.Window.Button.Zh });
        GameMenu.Add(new GameMenuButton("multiplayer.window", Texts.Window.Button.En, GameMenuPlace.PauseTop, Closing(() => _window.Open())) { ChineseLabel = Texts.Window.Button.Zh });
    }

    public void WatchSettings()
    {
        LiveSettings.Watch(_settings.MostFriends, most =>
        {
            if (_hosted != null) _hosted.Session.MostFriends = most;
        });
        LiveSettings.Watch(_settings.FriendsChangeSpeed, isAllowed =>
        {
            if (_hosted != null) _hosted.Session.FriendsChangeSpeed = isAllowed;
        });
        LiveSettings.Watch(_settings.ShareScreens, isOn =>
        {
            if (_hosted != null) _hosted.Game.SharesScreens = isOn;
            if (_joined != null) _joined.Game.SharesScreens = isOn;
        });
        LiveSettings.Watch(_settings.Password, password =>
        {
            if (_hosted != null) _hosted.Session.Password = Cut(password.Trim(), Joining.LongestPassword);
        });
        LiveSettings.Watch(_settings.WindowKey, key => _window.Key = key);
        LiveSettings.Watch(_settings.NamePlates, isOn =>
        {
            if (!isOn) _plates.Clear();
        });
        LiveSettings.Watch(_settings.Skin, _ => SkinChanged());
    }

    private int MySkin => Skins.FromSetting(_settings.Skin.Value);

    /// <summary>Shows the new skin on the next frame, to everyone in the game.</summary>
    private void SkinChanged()
    {
        // The host's player list carries everyone's skin, so it goes out now instead of in up to a second.
        if (_hosted != null) _hosted.NextFriends = 0;

        if (_joined is not { } joined) return;

        joined.Visiting.Session.SendSkin(MySkin);
        joined.ShownFrom = null;
    }

    public void Frame(double now)
    {
        // Each step is guarded on its own, so one that breaks every frame can't stop the ones after it. The window
        // above all has to keep working, since it is how the player stops hosting or leaves.
        foreach (var step in _steps) step.Run(now);
    }

    /// <summary>
    /// Logs what the player was doing when the game closed. <paramref name="button"/> is the quit button the game named,
    /// or null when no button closed it, like the window's close button.
    /// </summary>
    public void LogQuit(string? button)
    {
        var doing = _hosted != null ? "hosting"
            : _joined != null ? "joined to a host"
            : _following != null ? "waiting for the host's next run"
            : _leftWorld != IntPtr.Zero ? "stopped in a host's world after leaving it"
            : "not in a shared game";

        _log($"The game is closing while {doing}. Quit button: {button ?? "none"}");
    }

    /// <summary>
    /// Runs as the game closes. Says goodbye the way the Stop hosting and Leave buttons do, so friends see the game end
    /// at once and Steam stops showing this player as hosting, then holds the close a moment for the goodbyes to go out.
    /// </summary>
    public void Quit(string? button)
    {
        LogQuit(button);

        var hadSomeone = _hosted != null || _joined != null;

        Try("stop hosting as the game closes", StopHostingForQuit);
        Try("leave the host as the game closes", LeaveForQuit);

        if (!hadSomeone) return;

        var isSent = QuitWait.Run(() => _steam.IsAllSent() && Connection.IsDoneClosing, () => Clock.Now, System.Threading.Thread.Sleep);

        _log(isSent ? "The goodbyes went out before the game closed" : "The game closed before every goodbye was confirmed");
    }

    private void StopHostingForQuit()
    {
        if (_hosted is not { } hosted) return;

        _hosted = null;
        hosted.Run.Stop();
        hosted.Lan?.Dispose();
    }

    private void LeaveForQuit()
    {
        if (_joined is not { } joined) return;

        _joined = null;
        joined.Visiting.Session.Quit();
        joined.Lan?.Dispose();
    }

    private void Try(string doing, Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            _log($"Couldn't {doing}: {ex}");
        }
    }

    private void RunSide(double now)
    {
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

        if (_closingCopy != null) CloseOpeningCopy(_closingCopy, now);

        if (_following != null) Follow(_following, now);

        if (_copyCleanup.IsTime(now)) ForgetHostSave(now);
    }

    /// <summary>Reads the Steam hosts list only while the window shows it, and shows the internet address once it arrives.</summary>
    private void KeepWindowFed(double now)
    {
        var isShowingHosts = _window.IsOpen && _window.Tab == WindowTab.Join && IsIdle;

        if (isShowingHosts)
        {
            _steam.WatchHosts(now);
            _isWatchingHosts = true;
        }
        else if (_isWatchingHosts)
        {
            _steam.StopWatchingHosts();
            _isWatchingHosts = false;
        }

        if (_publicIp.Frame()) _window.Refresh();
    }

    // ---- Hosting ----

    /// <summary>Why hosting can't start right now, or null when it can.</summary>
    private string? WhyCantHost()
    {
        if (_joined != null || _following != null || _closingCopy != null) return Text.Say(Texts.Host.LeaveFirst);

        if (!HostGame.CanHost) return Text.Say(Texts.Host.WrongGameVersion);

        if (!Game.IsInRun) return Text.Say(Texts.Host.LoadRunFirst);

        if (_leftWorld != IntPtr.Zero && Game.WorldPointer == _leftWorld) return Text.Say(Texts.Host.InHostsWorld);

        return null;
    }

    private void StartHosting(double now)
    {
        if (_hosted != null) return;

        if (WhyCantHost() is { } why)
        {
            _window.Notice(why, isError: true);
            return;
        }

        if (HostGame.Start(_log, _tellInfo, _players) is not { } game)
        {
            _window.Notice(Text.Say(Texts.Bags.LoadRunFirst), isError: true);
            return;
        }

        game.SharesScreens = _settings.ShareScreens.Value;

        var port = _settings.Port.Value;
        var lan = LanHost.Open(port, out var problem);
        var steam = _steam.Link(now);

        if (lan == null) _log($"The local network can't be used: {problem}");

        if (StartRun(lan, steam, game, now) is not { } run)
        {
            game.Stop();
            _window.Notice(PortProblem(port), isError: true);
            return;
        }

        _hosted = new Hosted(lan, steam?.Me ?? 0, run, game);
        _hostGameFailures.Reset();
        ResetStepFailures();
        _lanAddresses = null;
        _players.Host(run.Session);
        _toldFriends.Clear();
        BagWindows.LogAgain();
        KeepRunningInBackground();
        _log($"Hosting {(lan == null ? "without the local network" : $"on port {lan.Port}")}, {(steam == null ? "without Steam" : "over Steam too")}");

        if (lan == null) _window.Notice(Text.Sentences(PortProblem(port), Text.Say(Texts.Host.SteamStillWorks)), isError: true);

        Tell(ToastKind.Success, Text.Say(Texts.Host.Hosting), HostingNote(lan, steam != null));
    }

    /// <summary>Hosting over Steam, with the local network as well when its port opened, or over the local network alone.</summary>
    private IHosting? StartRun(LanHost? lan, SteamLink? steam, HostGame game, double now)
    {
        IHostLink? overSteam = steam == null ? null : lan == null ? steam : new BothLinks(lan, steam);

        if (overSteam != null) return new Hosting(overSteam, NewHostSession(overSteam, game, now), _version, now, _log);

        return lan == null ? null : new DirectHosting(lan, NewHostSession(lan, game, now));
    }

    private HostSession NewHostSession(ILink link, HostGame game, double now) =>
        new(link, game, _version, Application.version, _settings.MostFriends.Value, now, _log)
        {
            FriendsChangeSpeed = _settings.FriendsChangeSpeed.Value,
            Password = Cut(_settings.Password.Value.Trim(), Joining.LongestPassword),
            Mods = ModList.Loaded,
            TakesSeen = KeptCharacters.Seen,
        };

    private string HostingNote(LanHost? lan, bool isOverSteam)
    {
        var steam = Text.Say(Texts.Host.SteamFriendsSeeIt);

        if (lan == null) return steam;

        var addresses = Text.List(LanAddresses);
        var local = Text.Say(Texts.Host.JoinAt, addresses, lan.Port);

        return isOverSteam ? Text.Sentences(local, steam) : local;
    }

    private static string PortProblem(int port) => Text.Say(Texts.Host.PortInUse, port);

    private void Host(Hosted hosted, double now)
    {
        if (hosted.Session.IsMoving)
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

        hosted.Run.Frame(now);

        try
        {
            hosted.Game.Frame(hosted.Session, now);
        }
        catch (Exception ex)
        {
            // Friends still hear who joined and left below, and the next frame tries again.
            _hostGameFailures.Note("send friends what changed in the host's game", ex);
        }

        if (now < hosted.NextFriends) return;

        hosted.NextFriends = now + FriendsEvery;
        TellFriendChanges(hosted.Session);

        // Pings change without any event to wait for, so the list goes out on the same once a second beat.
        SendRoster(hosted);
    }

    /// <summary>
    /// The run closed for a trip, the way home or another save. The game saved friends' characters as it closed, so
    /// hosting stays on: friends go back to the title and join again, and get in once the new world has loaded.
    /// </summary>
    private void StartMoving(Hosted hosted, double now)
    {
        _players.StopHosting();
        _plates.Clear();
        SkinSwap.Clear();
        hosted.Game.Stop();
        hosted.Session.Move();
        hosted.MoveStarted = now;
        hosted.SawLoading = false;
        _toldFriends.Clear();
        Tell(ToastKind.Info, Text.Say(Texts.Host.StillHosting), Text.Say(Texts.Host.FriendsRejoin));
    }

    private void WaitForNewWorld(Hosted hosted, double now)
    {
        // Friends waiting to join are answered meanwhile, so they don't give up.
        hosted.Run.Frame(now);

        if (now - hosted.MoveStarted > LongestMove)
        {
            StopHosting(Text.Say(Texts.Host.Stopped), Text.Say(Texts.Host.NoRunLoaded));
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
        hosted.Session.Moved(game, now);
        _players.Host(hosted.Session);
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
            Tell(ToastKind.Info, Text.Say(Texts.Host.FriendJoined, friend.Name), Text.Say(Texts.Host.NextToYou));
            TellWhatWasTaken(session, friend);
        }

        _goneFriends.Clear();

        foreach (var player in _toldFriends.Keys)
        {
            if (!_currentFriends.Contains(player)) _goneFriends.Add(player);
        }

        foreach (var player in _goneFriends)
        {
            Tell(ToastKind.Info, Text.Say(Texts.Host.FriendLeft, _toldFriends[player]), Text.Say(Texts.Host.StaysPut));
            _toldFriends.Remove(player);
        }
    }

    /// <summary>Tells a friend who just got in what the host took from their bag while they were away.</summary>
    private static void TellWhatWasTaken(HostSession session, Friend friend)
    {
        var taken = KeptCharacters.TakeNotes(friend.Name);

        if (taken.Count > 0) session.ToFriend(friend.Body, new ItemsTaken(taken));
    }

    /// <summary>
    /// Who is in the game, for friends' Players tab, the plates over each character and everyone's skin: the host
    /// first, then each friend. The host shows plates and skins from the same list.
    /// </summary>
    private void SendRoster(Hosted hosted)
    {
        var session = hosted.Session;
        var hostBody = Bodies.SavedPlayer;
        var players = new List<RosterEntry>(session.Friends.Count + 1)
        {
            new(hosted.SteamId, PlayerName(), IsHost: true, -1, MapOf(hostBody), hostBody, PlateStats.Read(hostBody), MySkin),
        };

        foreach (var friend in session.Friends)
        {
            var steamId = BothLinks.IsLan(friend.Player) ? 0 : friend.Player;
            var body = friend.HasSave ? friend.Body : 0;

            players.Add(new RosterEntry(steamId, friend.Name, IsHost: false, PingMs(friend.RoundTripSeconds) ?? -1, friend.HasSave ? MapOf(body) : 0, body, PlateStats.Read(body), friend.Skin));
        }

        session.ToEveryone(new Roster(players), isReliable: false);
        ShowPlates(Plates.ForHost(players));
        SkinSwap.Show(Skins.ForHost(players));
    }

    private void ShowPlates(IReadOnlyList<Plate> plates)
    {
        if (_settings.NamePlates.Value) _plates.Show(plates, _settings.NamePlateSize.Value);
        else _plates.Clear();
    }

    private static int MapOf(long body) => body != 0 && Game.World?._AgentManager?.GetAgent(body) is { } agent ? Game.MapOf(agent) : -1;

    private static int? PingMs(double? roundTrip) => roundTrip is { } seconds ? (int)Math.Round(seconds * 1000) : null;

    private void StopHosting(string title, string body)
    {
        if (_hosted is not { } hosted) return;

        _hosted = null;
        _players.StopHosting();
        _plates.Clear();
        SkinSwap.Clear();

        // Steam's link stays open: closing it would drop the goodbyes still waiting to go out.
        hosted.Run.Stop();
        hosted.Game.Stop();
        hosted.Lan?.Dispose();
        _lanAddresses = null;
        StopRunningInBackground();
        _log("Stopped hosting");
        Tell(ToastKind.Info, title, body);
    }

    private void StopHostingByHand() =>
        StopHosting(Text.Say(Texts.Host.Stopped), Text.Say(Texts.Host.FriendsDisconnected));

    /// <summary>This PC's local network addresses, read when hosting starts or the window first needs them.</summary>
    private IReadOnlyList<string> LanAddresses => _lanAddresses ??= ReadLanAddresses();

    /// <summary>
    /// IPv4 addresses, or IPv6 ones on a network without IPv4. A PC with IPv6 often has several that change, so they'd
    /// only crowd the list when IPv4 works anyway. Link-local ones are left out: their zone is a number on this PC
    /// only, so a friend's PC can't use it.
    /// </summary>
    private IReadOnlyList<string> ReadLanAddresses()
    {
        var found = new List<string>();
        var foundV6 = new List<string>();

        try
        {
            foreach (var address in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (IPAddress.IsLoopback(address)) continue;

                if (address.AddressFamily == AddressFamily.InterNetwork) found.Add(address.ToString());
                else if (address.AddressFamily == AddressFamily.InterNetworkV6 && !address.IsIPv6LinkLocal && !address.IsIPv6Teredo) foundV6.Add(address.ToString());
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't read this PC's addresses: {ex.Message}");
        }

        if (found.Count == 0) found.AddRange(foundV6);
        if (found.Count == 0) found.Add("127.0.0.1");

        return found;
    }

    // ---- Joining ----

    /// <summary>Why a join can't start right now, or null when it can.</summary>
    private string? WhyCantJoin()
    {
        if (_hosted != null) return Text.Say(Texts.Join.StopHostingFirst);

        if (!IsIdle) return Text.Say(Texts.Join.AlreadyInGame);

        // The game doesn't count a save as open until it has finished loading, so this is the only sign of one opening.
        if (_closingCopy != null) return Text.Say(Texts.Join.LastSaveOpening);

        if (Game.IsInRun) return Text.Say(Texts.Join.QuitToTitle);

        return null;
    }

    /// <summary>Starts a join the player asked for in the window, or says there why it can't.</summary>
    private void StartJoin(JoinTarget target, string password, double now)
    {
        var problem = WhyCantJoin() ?? JoinTo(target, password.Trim(), now, rejoinUntil: null);

        if (problem != null) _window.Notice(problem, isError: true);
    }

    /// <summary>Asks the host to let this player in. Gives null once the join started, or why it couldn't.</summary>
    private string? JoinTo(JoinTarget target, string password, double now, double? rejoinUntil)
    {
        IPlayerLink link;
        LanFriend? lan = null;
        ulong host;

        switch (target)
        {
            case JoinTarget.Lan at:
                lan = LanFriend.Address(at.Address.Host) is { } ip ? new LanFriend(ip, at.Address.Port) : new LanFriend(at.Address.Host, at.Address.Port);
                link = lan;
                host = LanFriend.Host;
                break;

            case JoinTarget.Steam steam when _steam.Link(now) is { } overSteam:
                link = overSteam;
                host = steam.Host;
                StartFresh(overSteam, host);
                break;

            case JoinTarget.Steam:
                return NoSteam;

            default:
                throw new InvalidOperationException($"no way to join {target}");
        }

        var game = new FriendGame(_log, _tellInfo) { SharesScreens = _settings.ShareScreens.Value };
        var hello = new Hello(_version, Application.version, PlayerName());
        var session = new FriendSession(link, game, host, hello, now, _log, new JoinDetails(password, ModList.Loaded));

        game.Attach(session, _players);
        _joined = new Joined(target, password, lan, new Visiting(link, session), game) { Name = hello.Name, RejoinUntil = rejoinUntil };
        _joinError = null;
        _copyCleanup.Stop();
        _friendGameFailures.Reset();
        ResetStepFailures();
        _closingCopy = null;
        BagWindows.LogAgain();
        KeepRunningInBackground();
        _log($"Joining {target.Where} as {hello.Name}");
        Tell(ToastKind.Info, Text.Say(Texts.Join.Joining), Text.Say(Texts.Join.Connecting, target.Where), JoinToast);

        return null;
    }

    private static string NoSteam => Text.Say(Texts.Join.NoSteam);

    /// <summary>A game started from a Steam invite or Join Game joins that host once the title has settled.</summary>
    private void JoinFromLaunch(double now)
    {
        if (_launchHost is not { } host) return;

        if (!IsIdle || Game.IsInRun || !Saves.IsTitleWatched)
        {
            _launchHost = null;
            _log("Dropped the join from the Steam invite: the player was busy, or the title can't be watched");
            return;
        }

        var openedAt = Saves.TitleOpenedAt;

        if (double.IsNegativeInfinity(openedAt) || now - openedAt < TitleSettleSeconds) return;

        if (_steam.Link(now) is not { } link)
        {
            if (now - openedAt < LaunchWaitSeconds) return;

            _launchHost = null;
            Tell(ToastKind.Warning, Text.Say(Texts.Join.CantJoin), NoSteam, JoinToast);
            return;
        }

        _launchHost = null;
        _log($"Joining {host} from the Steam invite");

        if (JoinTo(new JoinTarget.Steam(host, link.NameOf(host)), "", now, rejoinUntil: null) is { } problem) Tell(ToastKind.Warning, Text.Say(Texts.Join.CantJoin), problem, JoinToast);
    }

    private void Visit(Joined joined, double now)
    {
        var session = joined.Visiting.Session;

        joined.Visiting.Frame(now);

        try
        {
            joined.Game.Frame(now);
        }
        catch (Exception ex)
        {
            // The checks below still run, so the player still leaves once the host ends the game.
            _friendGameFailures.Note("show the host's game here", ex);
        }

        if (session.State == FriendState.Ended)
        {
            EndJoin(joined, session, now);
            return;
        }

        if (session.State == FriendState.Playing) WhilePlaying(joined, session);

        if (session.State == FriendState.Receiving && now >= joined.NextProgress)
        {
            joined.NextProgress = now + ProgressEvery;

            var percent = (int)(session.SaveProgress * 100);

            Tell(ToastKind.Info, Text.Say(Texts.Join.Joining), Text.Say(Texts.Join.GettingSave, percent), JoinToast);
        }

        if (session.State == joined.LastState) return;

        joined.LastState = session.State;

        if (session.State == FriendState.Loading) Tell(ToastKind.Info, Text.Say(Texts.Join.Joining), Text.Say(Texts.Join.OpeningSave), JoinToast);
    }

    private void WhilePlaying(Joined joined, FriendSession session)
    {
        if (!joined.WasPlaying)
        {
            joined.WasPlaying = true;
            joined.RejoinUntil = null;
            SendSkinOnJoin(session);
        }

        RememberHost(joined, session);
        ShowFromRoster(joined, session);

        if (session.World.TakeItemsTaken() is { } taken) Tell(ToastKind.Warning, Text.Say(Texts.Bags.HostTookItems), ShownNames.Items(taken.Items));
    }

    /// <summary>
    /// Tells the host this player's skin. The first time they join a friend since the game started, with the skin
    /// setting on Ask, the Skin tab opens so they can pick one.
    /// </summary>
    private void SendSkinOnJoin(FriendSession session)
    {
        session.SendSkin(MySkin);

        if (_hasAskedSkin || !Skins.IsAsking(_settings.Skin.Value)) return;

        _hasAskedSkin = true;
        _window.Open(WindowTab.Skin);
    }

    /// <summary>Puts the host at the top of the recent list, under the name from the player list once it has come.</summary>
    private void RememberHost(Joined joined, FriendSession session)
    {
        var name = session.Roster?.Where(player => player.IsHost).Select(player => player.Name).FirstOrDefault() ?? (joined.Target is JoinTarget.Steam steam ? steam.Name : "");

        if (name == joined.SavedRecentName) return;

        joined.SavedRecentName = name;
        _recent.Add(joined.Target.Recent(name));
    }

    /// <summary>Puts plates over the other players and shows everyone's skin each time a new player list comes from the host, once a second.</summary>
    private void ShowFromRoster(Joined joined, FriendSession session)
    {
        if (session.Roster is not { } roster || ReferenceEquals(roster, joined.ShownFrom)) return;

        joined.ShownFrom = roster;
        ShowPlates(Plates.ForFriend(roster, session.Body, PingMs(session.RoundTripSeconds), joined.Game.LocalOf));
        SkinSwap.Show(Skins.ForFriend(roster, session.Body, MySkin, joined.Game.LocalOf));
    }

    /// <summary>
    /// Steam keeps one link for every join. This shuts the last session with the host and drops what it left waiting,
    /// so an old goodbye or kick can't end the new join, and an old cut off can't make a later end look like a drop.
    /// </summary>
    private void StartFresh(SteamLink link, ulong host)
    {
        link.Close(host);

        var dropped = Visiting.DropWaiting(link);

        if (dropped > 0) _log($"Dropped {dropped} messages left over from the last join");
    }

    private void Leave()
    {
        if (_following != null)
        {
            _following = null;
            StopRunningInBackground();
            _log("Stopped following the host");
            Tell(ToastKind.Info, Text.Say(Texts.Join.LeftMultiplayer), Text.Say(Texts.Join.StoppedFollowing), JoinToast);
            return;
        }

        _joined?.Visiting.Session.Quit();
    }

    private void EndJoin(Joined joined, FriendSession session, double now)
    {
        _joined = null;
        _copyCleanup.Start();
        _players.StopJoining();
        _plates.Clear();
        SkinSwap.Clear();

        var isOpening = joined.Game.IsOpening;

        joined.Game.Stop();
        joined.Lan?.Dispose();

        var ended = session.Ended ?? EndReason.Quit;
        var isInCopy = Game.IsInRun && joined.Game.World != IntPtr.Zero && joined.Game.World == Game.WorldPointer;

        _log($"The join ended: {ended}, {joined.Lan?.Problem ?? "no connection problem"}");

        if (KeepsGoing(joined, session, ended, isInCopy, now)) return;

        StopRunningInBackground();

        // Without the host, a friend's copy would play on by itself, so the friend goes back to the title.
        if (isInCopy) LeaveEndedCopy();
        else if (isOpening) _closingCopy = new ClosingCopy(now);

        var why = Why(joined, session, ended);

        if (ended == EndReason.Refused && session.Refusal?.Reason == RefuseReason.WrongPassword)
        {
            _joinError = why;
            _window.Open(WindowTab.Join);
        }

        var title = ended == EndReason.Quit ? Text.Say(Texts.Ended.LeftTitle) : Text.Say(Texts.Ended.EndedTitle);
        var next = _leftWorld != IntPtr.Zero ? Text.Say(Texts.Ended.QuitForOwnSaves) : _closingCopy != null ? Text.Say(Texts.Ended.BackToTitleSoon) : "";
        var body = Text.Sentences(why, next);

        Tell(ended == EndReason.Quit ? ToastKind.Info : ToastKind.Warning, title, body, JoinToast);
    }

    /// <summary>Goes back to the title from the host's world. When the game can't, the world stays stopped until the friend quits to the title.</summary>
    private void LeaveEndedCopy()
    {
        var problem = Saves.GoToTitle();

        if (problem == null)
        {
            _log("Going back to the title from the host's world");
            return;
        }

        _log($"Couldn't go back to the title from the host's world: {problem}");
        _leftWorld = Game.WorldPointer;
    }

    /// <summary>
    /// Follows a host who moved, joins again after a drop, or tries again after a try that failed. True when one of
    /// them started, so the join isn't over yet.
    /// </summary>
    private bool KeepsGoing(Joined joined, FriendSession session, EndReason ended, bool isInCopy, double now)
    {
        if (!Saves.IsTitleWatched) return false;

        if (ended == EndReason.HostMoved)
        {
            Follow(joined, isInCopy, now + LongestMove, isRejoin: false);
            return true;
        }

        if (_settings.Rejoin.Value && Rejoin.IsDrop(ended, joined.WasPlaying, IsCutOff(joined, now)))
        {
            Follow(joined, isInCopy, now + Rejoin.TrySeconds, isRejoin: true);
            return true;
        }

        var gotAnswer = joined.LastState != FriendState.Asking || session.Refusal != null;

        if (joined.RejoinUntil is not { } until || now >= until || !Rejoin.IsWorthAnother(ended, session.Refusal?.Reason, gotAnswer)) return false;

        _following = new Following(joined.Target, joined.Password, wasLoaded: false, isLeavingRun: false, now, until, isRejoin: true) { NotBefore = now + Rejoin.WaitSeconds };
        _log("Trying the host again");

        return true;
    }

    /// <summary>Whether this side shut the connection because messages to the host were dropped, which counts as a drop.</summary>
    private bool IsCutOff(Joined joined, double now) =>
        joined.Lan?.IsCutOff
        ?? (joined.Target is JoinTarget.Steam steam && _steam.Link(now) is { } link && link.IsCutOff(steam.Host));

    private string Why(Joined joined, FriendSession session, EndReason ended)
    {
        switch (ended)
        {
            case EndReason.Refused when session.Refusal is { } refusal:
                return refusal.Reason switch
                {
                    RefuseReason.DifferentModVersion => Text.Say(Texts.Ended.DifferentModVersion, refusal.HostHas, _version),
                    RefuseReason.DifferentGameBuild => Text.Say(Texts.Ended.DifferentGameBuild, refusal.HostHas, Application.version),
                    RefuseReason.Full => Text.Say(Texts.Ended.Full),
                    RefuseReason.NoCharacter => Text.Say(Texts.Ended.NoCharacter),
                    RefuseReason.NoSave => Text.Say(Texts.Ended.NoSave),
                    RefuseReason.NameTaken => Text.Say(Texts.Ended.NameTaken, PlayerName()),
                    RefuseReason.WrongPassword => Text.Say(Texts.Ended.WrongPassword),
                    RefuseReason.NameNotAllowed => Text.Say(Texts.Ended.NameNotAllowed),
                    RefuseReason.TooManyTries => int.TryParse(refusal.HostHas, NumberStyles.None, CultureInfo.InvariantCulture, out var wait)
                        ? Text.Say(Texts.Ended.TooManyTries, wait)
                        : Text.Say(Texts.Ended.TooManyTries.Many, refusal.HostHas),
                    _ => Text.Say(Texts.Ended.TurnedAway),
                };

            case EndReason.BrokenWelcome or EndReason.BrokenSave:
                return Text.Say(Texts.Ended.BrokenSave);

            // Someone is hosting there, but they closed the connection before answering. "Nobody answered" would send
            // the friend to check an address that is right.
            case EndReason.HostLeft when joined.LastState == FriendState.Asking && joined.Lan is { WasClosedUnanswered: true }:
                return Text.Say(Texts.Ended.ClosedUnanswered);

            case EndReason.HostLeft or EndReason.HostSilent when joined.LastState == FriendState.Asking:
                return joined.Target is JoinTarget.Steam
                    ? Text.Say(Texts.Ended.SteamNoAnswer, joined.Target.Where)
                    : Text.Say(Texts.Ended.AddressNoAnswer, joined.Target.Where);

            case EndReason.HostLeft:
                return Text.Say(Texts.Ended.HostLeft);

            // A friend the host stopped hearing ends this way too, so the text doesn't say the host went quiet.
            case EndReason.HostSilent:
                return Text.Say(Texts.Ended.HostSilent);

            case EndReason.HostMoved:
                return Text.Say(Texts.Ended.HostMoved);

            case EndReason.Kicked:
                return Text.Say(Texts.Ended.Kicked);

            default:
                return Text.Say(Texts.Ended.YouLeft);
        }
    }

    /// <summary>The name friends see: the one set in the window, else the Steam name, else the Windows user name.</summary>
    private string PlayerName()
    {
        var name = _settings.Name.Value.Trim();

        if (name.Length == 0) name = _steam.Link(Clock.Now)?.MyName.Trim() ?? "";

        if (name.Length == 0) name = Environment.UserName;

        return Cut(name, LongestName);
    }

    private static string Cut(string text, int most) => ShortText.Cut(text, most);

    // ---- Following the host ----

    /// <summary>
    /// The host is loading a new world, or the link dropped. A friend in the host's copy, or still opening it, goes back
    /// to the title first (a save only opens from there), then joins again; after a move, the host lets them in once the
    /// new world has loaded. Two copies on one PC keep running in the background meanwhile.
    /// </summary>
    private void Follow(Joined joined, bool isInCopy, double deadline, bool isRejoin)
    {
        var isLeavingRun = isInCopy || joined.LastState == FriendState.Loading;

        _following = new Following(joined.Target, joined.Password, isInCopy, isLeavingRun, Clock.Now, deadline, isRejoin);

        if (isRejoin) Tell(ToastKind.Warning, Text.Say(Texts.Follow.LostTitle), Text.Say(Texts.Follow.Rejoining), JoinToast);
        else Tell(ToastKind.Info, Text.Say(Texts.Follow.FollowingTitle), Text.Say(Texts.Follow.Following), JoinToast);
    }

    private void Follow(Following following, double now)
    {
        if (now > following.Deadline)
        {
            // A copy still opening would play on by itself once it opens.
            if (following.IsLeavingRun && !following.AskedForTitle && !following.WasLoaded) _closingCopy = new ClosingCopy(following.Since, following.SawLoading);

            StopFollowing(following.IsRejoin
                ? Text.Say(Texts.Follow.CouldntRejoin)
                : Text.Say(Texts.Follow.CouldntFollow));
            return;
        }

        if (following.IsLeavingRun && !following.AskedForTitle)
        {
            LeaveCopy(following);
            return;
        }

        if (Game.IsInRun || now - following.TitleSince() < TitleSettleSeconds || now < following.NotBefore) return;

        _following = null;
        _log("Following the host: joining again");

        if (JoinTo(following.Target, following.Password, now, following.Deadline) is { } problem) StopFollowing(problem);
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

        // The copy stays open, so it's stopped until the friend quits to the title.
        _leftWorld = Game.WorldPointer;
        StopFollowing(Text.Say(Texts.Follow.CouldntGoToTitle));
    }

    private void StopFollowing(string why)
    {
        _following = null;
        StopRunningInBackground();
        Tell(ToastKind.Warning, Text.Say(Texts.Ended.EndedTitle), why, JoinToast);
    }

    // ---- After joining ----

    /// <summary>
    /// Runs every frame for the same reason as the friend's copy: the game can turn the world back on through a
    /// setter no hook can catch alone.
    /// </summary>
    private void KeepLeftWorldStopped()
    {
        if (_leftWorld == IntPtr.Zero) return;

        if (Game.WorldPointer != _leftWorld || Game.World is not { } world)
        {
            _leftWorld = IntPtr.Zero;
            ExiledToolkit.Game.OtherPlayers.Clear();
            return;
        }

        world._IsUpdate_k__BackingField = false;

        // Still the host's world, so other mods keep seeing a guest. One that does more when alone (saves, spawns)
        // would otherwise do it in a world that isn't the friend's own.
        ExiledToolkit.Game.OtherPlayers.Report(0, isGuest: true, isAnyBusy: false);
    }

    private void CloseOpeningCopy(ClosingCopy closing, double now)
    {
        var step = closing.Next(now, Game.IsInRun, Game.IsLoadingFinished, Saves.TitleOpenedAt);

        if (step == CopyStep.Wait) return;

        _closingCopy = null;

        if (step == CopyStep.Done) return;

        // The friend might have opened one of their own saves instead, if the host's never opened.
        if (Saves.IsHostCopyLoaded() is not { } isHostCopy)
        {
            _log("A run opened after the join ended, but the game can't say whose save it is, so it stays open");
            return;
        }

        if (!isHostCopy) return;

        var problem = Saves.GoToTitle();

        if (problem == null)
        {
            _log("The host's save opened after the join ended: going back to the title");
            return;
        }

        _log($"Couldn't go back to the title from the host's save: {problem}");
        _leftWorld = Game.WorldPointer;
        Tell(ToastKind.Warning, Text.Say(Texts.Ended.LeftTitle), Text.Say(Texts.Ended.SaveOpenedLate), JoinToast);
    }

    /// <summary>The copy of the host's save goes once the friend is back at the title, and once at startup in case a crash left one.</summary>
    private void ForgetHostSave(double now)
    {
        if (Game.IsInRun || _leftWorld != IntPtr.Zero || _closingCopy != null)
        {
            _copyCleanup.Wait(now);
            return;
        }

        var problem = Saves.ForgetHostSave();

        // The save manager loads a moment after the mod does.
        if (problem == Saves.NoManager) _copyCleanup.Wait(now);
        else if (problem == null) _copyCleanup.Deleted();
        else _copyCleanup.Failed(problem, now);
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
        public Hosted(LanHost? lan, ulong steamId, IHosting run, HostGame game)
        {
            Lan = lan;
            SteamId = steamId;
            Run = run;
            Game = game;
        }

        /// <summary>The local network side, or null when its port couldn't open and friends join over Steam only.</summary>
        public LanHost? Lan { get; }

        /// <summary>The host's Steam id, or 0 when hosting isn't over Steam.</summary>
        public ulong SteamId { get; }

        public bool IsOverSteam => SteamId != 0;

        public IHosting Run { get; }

        public HostSession Session => Run.Session;

        /// <summary>The run being hosted. A new one takes over after a trip, the way home or another save.</summary>
        public HostGame Game { get; set; }

        public double NextFriends { get; set; }

        public double MoveStarted { get; set; }

        public bool SawLoading { get; set; }
    }

    private sealed class Joined
    {
        public Joined(JoinTarget target, string password, LanFriend? lan, Visiting visiting, FriendGame game)
        {
            Target = target;
            Password = password;
            Lan = lan;
            Visiting = visiting;
            Game = game;
        }

        public JoinTarget Target { get; }

        /// <summary>The name this join sent, which is how the host's player list names this player.</summary>
        public string Name { get; init; } = "";

        /// <summary>The password this join sent, kept for joining again after a move or a drop.</summary>
        public string Password { get; }

        /// <summary>The local network connection, or null for a join over Steam.</summary>
        public LanFriend? Lan { get; }

        public Visiting Visiting { get; }

        public FriendGame Game { get; }

        public FriendState LastState { get; set; } = FriendState.Asking;

        public double NextProgress { get; set; }

        public bool WasPlaying { get; set; }

        /// <summary>The host's name as last put in the recent list, or null before it was.</summary>
        public string? SavedRecentName { get; set; }

        /// <summary>
        /// When this join is a try at getting back in after a drop or a move: the time to give up. A try that fails
        /// before then is tried again.
        /// </summary>
        public double? RejoinUntil { get; set; }

        /// <summary>The player list the plates and skins were last shown from, or null to show them again on the next frame.</summary>
        public IReadOnlyList<RosterEntry>? ShownFrom { get; set; }
    }

    private sealed class Following
    {
        public Following(JoinTarget target, string password, bool wasLoaded, bool isLeavingRun, double since, double deadline, bool isRejoin)
        {
            Target = target;
            Password = password;
            WasLoaded = wasLoaded;
            IsLeavingRun = isLeavingRun;
            Since = since;
            Deadline = deadline;
            IsRejoin = isRejoin;
        }

        public JoinTarget Target { get; }

        public string Password { get; }

        /// <summary>The friend was playing the host's copy, so it had finished loading.</summary>
        public bool WasLoaded { get; }

        /// <summary>The friend was in the host's copy or opening it, and goes back to the title before joining again.</summary>
        public bool IsLeavingRun { get; }

        public double Since { get; }

        public double Deadline { get; }

        /// <summary>Joining again after the link dropped or a try failed, as opposed to after the host moved. It picks what the player is told on giving up.</summary>
        public bool IsRejoin { get; }

        /// <summary>The next try waits until then, so a host that is restarting isn't asked many times a second.</summary>
        public double NotBefore { get; init; } = double.NegativeInfinity;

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

    // A new session logs its first failure of each kind again, so a new bug isn't hidden behind the count of an old one.
    private void ResetStepFailures()
    {
        foreach (var step in _steps) step.ResetFailures();
    }

    /// <summary>One part of <see cref="Frame"/>, with a guard of its own.</summary>
    private sealed class FrameStep
    {
        private readonly string _doing;
        private readonly Action<double> _run;
        private readonly Failures _failures;

        public FrameStep(string doing, Action<double> run, Action<string> log)
        {
            _doing = doing;
            _run = run;
            _failures = new Failures(log);
        }

        public void Run(double now)
        {
            try
            {
                _run(now);
            }
            catch (Exception ex)
            {
                _failures.Note(_doing, ex);
            }
        }

        public void ResetFailures() => _failures.Reset();
    }
}

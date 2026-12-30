using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using BattleShowWorld = GameCore.HotUpdate.Battle.Show.BattleShowWorld;
using DailyLogClose = GameCore.HotUpdate.ReduxUI.Ac_DailySettlement_WebClose;
using DailyLogConfirm = GameCore.HotUpdate.ReduxUI.Ac_DailySettlement_WebConfirm;
using DailyLogOpen = GameCore.HotUpdate.ReduxUI.Ac_DailySettlement_WebOpen;
using DailyLogScreen = GameCore.HotUpdate.ReduxUI.Reducer_Web_DailySettlement;
using DailyLogState = GameCore.HotUpdate.ReduxUI.State_Web_DailySettlement;
using DayTips = GameCore.HotUpdate.ReduxUI.Ac_TipsPopup_OpenDay;
using GameInts = Il2CppSystem.Collections.Generic.List<int>;
using LightType = GameCore.HotUpdate.LightType;
using LogicAdapter = GameCore.HotUpdate.ReduxUI.LogicAdapter;
using Pose = Multiplayer.Core.Pose;
using WebGm = GameCore.HotUpdate.WebGm;
using MapSearcher = Il2CppSystem.Collections.Generic.Dictionary<long, long>;
using RewardSaves = Il2CppSystem.Collections.Generic.List<GameCore.HotUpdate.ItemRewardSave>;
using SlotTypes = Il2CppSystem.Collections.Generic.List<int>;

namespace Multiplayer.Adapters;

/// <summary>
/// A friend's game while joined. It loads the host's save, then stops that world from running: the host's game
/// decides everything, and this copy only puts characters where the host says and plays what the host's models
/// played. The friend's clicks don't move anyone here; they go to the host as orders for the friend's character.
/// </summary>
internal sealed class FriendGame : IFriendGame
{
    /// <summary>
    /// How long a host character with no match here waits before it is looked for again. It stops once the character
    /// is found, and the host's ids for new characters and zombies clear the wait at once.
    /// </summary>
    private const double RetryEvery = 1;

    /// <summary>How often moves already shown are dropped from the mod's own list. It only cleans up, and reads no game state.</summary>
    private const double DropEvery = 1;

    /// <summary>How many times in a row a character is moved to a new floor before it is left where it is.</summary>
    private const int MostMapTries = 5;

    private const string FillingIds = "matching the host's ids to this copy's";
    private const string SendingInput = "sending the friend's click to the host";
    private const string TellingClickLost = "telling the friend a click didn't reach the host";
    private const string AskingForSpeed = "sending the friend's speed change to the host";
    private const string KeepingLog = "keeping the Daily Log open until the host closes it";
    private const string OpeningLogOnce = "opening the host's Daily Log only once";
    private const string PickingUp = "sending the friend's pick up to the host";

    /// <summary>The same message shows at most once in this many seconds, so pressing a key again and again shows it once.</summary>
    private const double TellEvery = 3;

    /// <summary>The most lines logged about clicks that couldn't go to the host, so one that keeps failing can't fill the log.</summary>
    private const int MostUnsentLogged = 20;

    /// <summary>How often, in seconds, the log says how far the host's save got while it's still opening.</summary>
    private const double OpeningLineEvery = 20;

    private static FriendGame? _joined;
    private static PatchKit? _hooks;

    private readonly Action<string> _log;
    private readonly Action<string, string> _tell;
    private readonly IdTable _ids = new();
    private readonly OrderOutbox _outbox = new();
    private readonly FriendReport _report = new();
    private readonly Dictionary<long, Puppet> _puppets = new();
    private readonly Dictionary<long, double> _missing = new();
    private readonly List<ShowEvent> _due = new();
    private readonly List<long> _fading = new();
    private readonly List<long> _leaving = new();
    private readonly List<long> _strays = new();
    private readonly List<BusEvent> _items = new();
    private readonly List<nint> _itemListeners = new();
    private readonly List<nint> _countdownListeners = new();
    private readonly Dictionary<string, double> _told = new();
    private readonly Func<long, long?> _localId;
    private readonly Func<bool> _isMine;
    private FriendSession? _session;
    private PlayerLink? _players;
    private byte[]? _save;
    private bool _isLoading;
    private IntPtr _world;
    private double _openedAt;
    private double _nextOpeningLine;
    private OpeningCopy _opening = new();
    private long _mine;
    private UserComponent? _myUser;
    private double _nextDrop;
    private readonly Failures _showFailures;
    private readonly Failures _moveFailures;
    private readonly Failures _statusFailures;
    private readonly Failures _zombieFailures;
    private readonly Failures _speedFailures;
    private readonly Failures _seatFailures;
    private readonly Failures _screenFailures;
    private readonly Failures _noticeFailures;
    private readonly Failures _fadeFailures;
    private int _zombiesMade;
    private int _unsentLogged;
    private bool _isMirroring;

    /// <summary>True while this copy matches its ground to the host's. Nothing else may change the ground here.</summary>
    private bool _isCopyingGround;
    private bool _isPlaying;
    private FriendBus? _bus;
    private bool _isBusBroken;
    private DailyLog? _shownLog;
    private SpeedFollower _speed = new();
    private Daylight? _daylight;
    private HostWeather _weather = new();
    private ZombieMirror _zombies = new();

    /// <param name="tell">Shows the player a message: a title and a line under it.</param>
    public FriendGame(Action<string> log, Action<string, string> tell)
    {
        _log = log;
        _tell = tell;
        _localId = _ids.Local;
        _isMine = IsMine;
        _showFailures = new Failures(log);
        _moveFailures = new Failures(log);
        _statusFailures = new Failures(log);
        _zombieFailures = new Failures(log);
        _speedFailures = new Failures(log);
        _seatFailures = new Failures(log);
        _screenFailures = new Failures(log);
        _noticeFailures = new Failures(log);
        _fadeFailures = new Failures(log);
    }

    /// <summary>True when this copy shows the host's screens, so the friend uses screens and furniture the way the host does.</summary>
    public bool SharesScreens { get; set; } = true;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(FriendGame), typeof(PowerManager), nameof(PowerManager.RemapInstanceIds), new[] { typeof(MapSearcher) },
            prefix: nameof(FillIds), done: "hooked PowerManager.RemapInstanceIds", consequence: "a friend's copy can't tell which agent the host means");
        hooks.Patch(typeof(FriendGame), typeof(ActionCacheComponent), nameof(ActionCacheComponent.AddAction),
            new[] { typeof(int), typeof(long), typeof(Vector3), typeof(Quaternion), typeof(int), typeof(long), typeof(int), typeof(Vector3), typeof(int) },
            prefix: nameof(SendAction), done: "hooked ActionCacheComponent.AddAction", consequence: "a friend's clicks do nothing");
        hooks.Patch(typeof(FriendGame), typeof(ActionCacheComponent), nameof(ActionCacheComponent.DoActionCache),
            new[] { typeof(ActionSourceType), typeof(bool).MakeByRefType() },
            prefix: nameof(SendStart), done: "hooked ActionCacheComponent.DoActionCache", consequence: "a friend's clicks do nothing");
        hooks.Patch(typeof(FriendGame), typeof(ActionCacheComponent), nameof(ActionCacheComponent.ClearActionCache), Type.EmptyTypes,
            prefix: nameof(SendClear), done: "hooked ActionCacheComponent.ClearActionCache", consequence: "a friend's character may finish what it was doing before a new click");
        hooks.Patch(typeof(FriendGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnMapJumpRequest), new[] { typeof(int) },
            prefix: nameof(SendMapJump), done: "hooked BattleLogicWorld.OnMapJumpRequest", consequence: "a friend can't change map from the map view");
        hooks.Patch(typeof(FriendGame), typeof(InputPositionComponent), nameof(InputPositionComponent.TryUpdateMoveTargetInPlace),
            new[] { typeof(BaseAgent), typeof(TransformComponent), typeof(Vector3) },
            prefix: nameof(NeverMoveHere), done: "hooked InputPositionComponent.TryUpdateMoveTargetInPlace", consequence: "a friend's second click while walking may not reach the host");
        hooks.Patch(typeof(FriendGame), typeof(GameTimeManager), nameof(GameTimeManager.ChangeGameSpeed), new[] { typeof(int) },
            prefix: nameof(AskHostForSpeed), done: "hooked GameTimeManager.ChangeGameSpeed", consequence: "a friend's speed buttons only change their own copy");
        hooks.Patch(typeof(FriendGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnPause), new[] { typeof(string) },
            prefix: nameof(KeepHostsPause), done: "hooked BattleLogicWorld.OnPause", consequence: "a screen on a friend's copy can pause it while the host plays on");
        hooks.Patch(typeof(FriendGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnPauseByEvent), Type.EmptyTypes,
            prefix: nameof(KeepHostsPause), done: "hooked BattleLogicWorld.OnPauseByEvent", consequence: "a screen on a friend's copy can pause it while the host plays on");
        hooks.Patch(typeof(FriendGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnResume), Type.EmptyTypes,
            prefix: nameof(KeepHostsPause), done: "hooked BattleLogicWorld.OnResume", consequence: "a screen on a friend's copy can unpause it while the host is paused");
        hooks.Patch(typeof(FriendGame), typeof(LogicAdapter), nameof(LogicAdapter.OnSendInitialState),
            new[] { typeof(long), typeof(WorldStateType), typeof(int), typeof(int), typeof(GameMode), typeof(int) },
            prefix: nameof(KeepScreensOnMine), done: "hooked LogicAdapter.OnSendInitialState", consequence: "after a map change a friend's bag button may open the host's bag");
        hooks.Patch(typeof(FriendGame), typeof(DailyLogScreen), nameof(DailyLogScreen.RA_Confirm), new[] { typeof(DailyLogConfirm), typeof(DailyLogState) },
            prefix: nameof(KeepHostsLog), done: "hooked Reducer_Web_DailySettlement.RA_Confirm", consequence: "a friend can close the Daily Log before the host does");
        hooks.Patch(typeof(FriendGame), typeof(LogicAdapter), nameof(LogicAdapter.OpenDaySettlementUI),
            new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(string), typeof(Il2CppStructArray<int>), typeof(int), typeof(GameInts) },
            prefix: nameof(SkipLogFromDayChange), finalizer: nameof(PutBackLogSkip), done: "hooked LogicAdapter.OpenDaySettlementUI",
            consequence: "a friend's Daily Log may open twice");

        ApplyGround(hooks);
        MovePlans.Apply(hooks);
    }

    /// <summary>
    /// Items on the ground are the host's. A friend's pick up goes to the host, and the game's rules here never put an
    /// item down or take one away, so nothing lies on this copy's ground that isn't on the host's.
    /// </summary>
    private static void ApplyGround(PatchKit hooks)
    {
        const string Ghosts = "an item may lie on a friend's ground that isn't on the host's";

        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.TryPickupItem),
            new[] { typeof(long), typeof(long), typeof(int).MakeByRefType(), typeof(bool) },
            prefix: nameof(AskHostToPickUp), done: "hooked DropItemManager.TryPickupItem", consequence: "a friend picking up an item next to them only gets it on their copy");
        hooks.Patch(typeof(FriendGame), typeof(ItemManager), nameof(ItemManager.TryAddGroundItemSplit),
            new[] { typeof(long), typeof(ItemData), typeof(long), typeof(int).MakeByRefType() },
            prefix: nameof(KeepHostsGroundBool), done: "hooked ItemManager.TryAddGroundItemSplit", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.SpawnGroundLootCore),
            new[] { typeof(Vector3), typeof(float), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool) },
            prefix: nameof(KeepHostsGroundLong), done: "hooked DropItemManager.SpawnGroundLootCore", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropItemFromBag),
            new[] { typeof(long), typeof(bool), typeof(bool), typeof(long).MakeByRefType() },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.DropItemFromBag", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropItemFromBagAt),
            new[] { typeof(long), typeof(Vector3), typeof(int), typeof(long).MakeByRefType(), typeof(bool) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.DropItemFromBagAt", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropItemAtPosition),
            new[] { typeof(Vector3), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(float), typeof(bool) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.DropItemAtPosition", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropItemAtPosition),
            new[] { typeof(Vector3), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(long).MakeByRefType(), typeof(bool), typeof(float), typeof(bool) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.DropItemAtPosition with a drop id", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropItemAtPosition),
            new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(Vector3) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.DropItemAtPosition", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.TryDropOverflowItemData), new[] { typeof(ItemData), typeof(long) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.TryDropOverflowItemData", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.CutGroundItem), new[] { typeof(long) },
            prefix: nameof(KeepHostsGroundBool), done: "hooked DropItemManager.CutGroundItem", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.DropAllFromBag), new[] { typeof(long) },
            prefix: nameof(KeepHostsGroundInt), done: "hooked DropItemManager.DropAllFromBag", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.PickupNearbyOnEvacuate), Type.EmptyTypes,
            prefix: nameof(KeepHostsGroundList), done: "hooked DropItemManager.PickupNearbyOnEvacuate", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.RotConvertDropItem),
            new[] { typeof(long), typeof(Config_Item), typeof(int), typeof(int) },
            prefix: nameof(KeepHostsGround), done: "hooked DropItemManager.RotConvertDropItem", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.RemoveWaveLoot), new[] { typeof(Il2CppSystem.Collections.Generic.List<long>) },
            prefix: nameof(KeepHostsGround), done: "hooked DropItemManager.RemoveWaveLoot", consequence: Ghosts);
        hooks.Patch(typeof(FriendGame), typeof(DropItemManager), nameof(DropItemManager.ClearGroundLootItems), Type.EmptyTypes,
            prefix: nameof(KeepHostsGround), done: "hooked DropItemManager.ClearGroundLootItems", consequence: Ghosts);
    }

    /// <summary>The world the host's save opened in here, or zero before it opened.</summary>
    public IntPtr World => _world;

    /// <summary>The id this copy has for the host's agent <paramref name="host"/>, or null when it has none yet.</summary>
    public long? LocalOf(long host) => _ids.Local(host);

    /// <summary>The host's save was handed to the game here and hasn't finished opening.</summary>
    public bool IsOpening => _isLoading;

    /// <summary>Plays <paramref name="session"/> here, and lets other mods reach the host through <paramref name="players"/>.</summary>
    public void Attach(FriendSession session, PlayerLink players)
    {
        _session = session;
        _players = players;
        _joined = this;
        players.Join(session, _ids);
    }

    public void Load(byte[] save, long body) => _save = save;

    /// <summary>Over when the session ended; the world stays stopped until the friend quits to the title.</summary>
    public void Stop()
    {
        if (_joined == this) _joined = null;

        StopShowingScreens();
        _puppets.Clear();
        _isLoading = false;
        OtherPlayers.Clear();
    }

    public void Frame(double now)
    {
        if (_session == null || _joined != this) return;

        // While joined, someone else always plays in this game: the host.
        OtherPlayers.Report(0, isGuest: true, isAnyBusy: false);

        if (_save != null)
        {
            Open(_save, now);
            return;
        }

        switch (_session.State)
        {
            case FriendState.Loading when _isLoading:
                WaitForWorld(_session, now);
                break;

            case FriendState.Playing:
                PlayAsMod(_session, now);
                ShowScreens(_session);
                break;
        }
    }

    /// <summary>
    /// Runs <see cref="Play"/>. Whatever a screen asks the game for meanwhile is the mod's doing: the player's clicks are
    /// handled at another point in the frame.
    /// </summary>
    private void PlayAsMod(FriendSession session, double now)
    {
        _isPlaying = true;

        try
        {
            Play(session, now);
        }
        finally
        {
            _isPlaying = false;
        }
    }

    private bool IsMine() => _isPlaying || _isMirroring;

    /// <summary>
    /// Shows the host's screens here while both sides want that and the friend plays their character, and stops
    /// otherwise. The host hears which it is before any call the screens make.
    /// </summary>
    private void ShowScreens(FriendSession session)
    {
        try
        {
            KeepShowingScreens(session);
        }
        catch (Exception ex)
        {
            _screenFailures.Note("show the host's screens", ex);
        }
    }

    private void KeepShowingScreens(FriendSession session)
    {
        var shouldShow = SharesScreens && session.HostSharesScreens && _mine != 0 && session.State == FriendState.Playing;

        if (!shouldShow) StopShowingScreens();
        if (shouldShow && _bus == null && !_isBusBroken) StartShowingScreens(session);

        session.ShowScreens(_bus != null);

        if (_bus is { } bus)
        {
            bus.Frame();

            return;
        }

        // What the host sent before it heard this copy stopped showing its screens has nowhere to go.
        session.World.DropBus();
    }

    private void StartShowingScreens(FriendSession session)
    {
        try
        {
            _bus = FriendBus.Start(session, _ids, _isMine, _log);
        }
        catch (Exception ex)
        {
            // Trying again every frame would fail the same way.
            _log($"Starting to show the host's screens failed: {ex}");
            _bus = null;
        }

        _isBusBroken = _bus == null;

        if (_isBusBroken)
        {
            _log("Can't show the host's screens here, so screens stay closed for this player and they get a message instead");

            return;
        }

        // The host sends every item it has once it hears that this copy shows its screens.
        if (!ScreenItems.Clear()) _log("Can't empty the screens' list of items, so bags may show this copy's items next to the host's");
    }

    private void StopShowingScreens()
    {
        if (_bus is not { } bus) return;

        // Gone either way, so a stop that fails isn't tried again every frame, and the end of a session still runs.
        _bus = null;

        try
        {
            bus.Stop();
        }
        catch (Exception ex)
        {
            _log($"Couldn't stop showing the host's screens: {ex}");
        }

        ShowItemsHere();
    }

    /// <summary>Puts this copy's items back on its screens, which listed the host's while they were shared.</summary>
    private void ShowItemsHere()
    {
        try
        {
            if (!ScreenItems.Clear() || !ScreenItems.Read(_items)) return;

            BusTap.FindListeners(BusKeys.AddOrNotifyItem, 0, ListenerSide.Screen, _itemListeners);

            foreach (var added in _items) BusTap.CallEach(_itemListeners, added.Args, null);
        }
        catch (Exception ex)
        {
            _log($"Couldn't put this copy's items back on its screens: {ex.Message}");
        }
        finally
        {
            _items.Clear();
        }
    }

    private void Open(byte[] save, double now)
    {
        _save = null;
        _ids.Clear();
        _daylight = null;
        _weather = new HostWeather();
        _zombies = new ZombieMirror();
        _speed = new SpeedFollower();
        _shownLog = null;
        _isLoading = true;
        _world = IntPtr.Zero;
        _openedAt = now;
        _nextOpeningLine = now + OpeningLineEvery;
        _opening = new OpeningCopy();

        var problem = Saves.PlayHostSave(save);

        if (problem == null)
        {
            _log($"Opening the host's save ({save.Length} bytes)");
            return;
        }

        _isLoading = false;
        _tell(Text.Say(Texts.Ended.CouldntOpenSave), problem);
        _log($"Couldn't open the host's save: {problem}");
        _session?.Quit();
    }

    /// <summary>
    /// Waits until the game has loaded the host's save and started its clock. The copy stops its world once it plays,
    /// so the game must get that far on its own first.
    /// </summary>
    private void WaitForWorld(FriendSession session, double now)
    {
        _world = Game.WorldPointer;

        var world = Game.World;
        var agents = world?._AgentManager;
        var time = world?._GameTimeManager;
        var isLoaded = Game.IsLoadingFinished;
        var isHostThere = IsHostThere(agents);
        var isClockStarted = time?.IsGameStart == true;
        var step = _opening.Next(now, isLoaded, isHostThere, isClockStarted);

        if (step == OpenStep.Wait || agents == null || time == null)
        {
            if (now >= _nextOpeningLine) LogStillOpening(now, isLoaded, isHostThere, isClockStarted);

            return;
        }

        if (step == OpenStep.StartClock)
        {
            time.StartGameTime();
            _log($"The game didn't start its clock {OpeningCopy.LongestClockStart:0} s after loading, so Multiplayer started it");
        }

        _isLoading = false;
        Bodies.Use(agents);
        session.Loaded();

        var loadedAfter = (_opening.LoadedAt ?? now) - _openedAt;

        _log($"The host's world is in: {_ids.Count} agents matched to the host's, loaded after {loadedAfter:0.0} s, clock started {now - _openedAt - loadedAfter:0.0} s later");
    }

    private void LogStillOpening(double now, bool isLoaded, bool isHostThere, bool isClockStarted)
    {
        _nextOpeningLine = now + OpeningLineEvery;
        _log($"Still opening the host's save after {now - _openedAt:0} s: loading {(isLoaded ? "done" : "not done")}, " +
            $"the host's character {(isHostThere ? "is" : "isn't")} on a map, the clock {(isClockStarted ? "started" : "hasn't started")}");
    }

    private static bool IsHostThere(AgentManager? agents) =>
        agents?.GetLeadingRole() is { _transformComponent: not null } host && Game.MapOf(host) > 0;

    private void Play(FriendSession session, double now)
    {
        if (Game.WorldPointer != _world || Game.World is not { } world || world._AgentManager is not { } agents)
        {
            _log("The host's world was closed here");
            _tell(Text.Say(Texts.Ended.LeftTitle), Text.Say(Texts.Ended.LeftWorld));
            session.Quit();
            return;
        }

        // The host's game runs everything, so this copy's world never runs on its own. The game turns the world back
        // on through a setter that shares its code with over a hundred other setters, so no hook can catch just that.
        // Writing one field each frame is cheaper than any check would be.
        world._IsUpdate_k__BackingField = false;

        if (session.World.HasNewBodies) MakeBodies(session, agents);

        // Asked once a frame, so the changes, the zombies and the characters are all shown at the same moment.
        var showTime = session.World.ShowTime(now);

        CopyChanges(session.World, agents, showTime);

        if (_mine == 0) TakeSeat(session, agents);
        if (_mine != 0) FollowHost(session.World, world, agents);
        if (session.World.TakeZombies(showTime) is { } zombies) FollowZombies(session.World, zombies, agents, now);

        FollowSpeed(session.World, world);
        FollowDailyLog(session.World);
        TellNotices(session.World);
        PassOnModMessages(session.World);

        FadeBodies(now);

        if (showTime is { } shown)
        {
            PlacePuppets(session.World, agents, shown, now);
            PlayShows(session.World, shown);

            if (now >= _nextDrop)
            {
                _nextDrop = now + DropEvery;
                session.World.DropBefore(shown);
            }
        }

        if (!_outbox.IsEmpty) SendOrders(session);
        if (_report.Line(now, session.World.Agents, _puppets.ContainsKey, session.World.Timing, session.RoundTripSeconds) is { } report) _log(report);
    }

    private void SendOrders(FriendSession session)
    {
        var orders = _outbox.Take();

        _report.Sent(orders.Count);
        session.SendOrders(orders);
    }

    /// <summary>Friends' characters aren't in the host's save, so each comes on its own and is made here.</summary>
    private void MakeBodies(FriendSession session, AgentManager agents)
    {
        foreach (var body in session.World.TakeNewBodies())
        {
            try
            {
                MakeBody(agents, body);
            }
            catch (Exception ex)
            {
                _log($"Couldn't make character {body.Agent} from the host: {ex}");
            }
        }
    }

    private void MakeBody(AgentManager agents, AgentBytes body)
    {
        var save = MemoryPackToolsExpand.DeserializeObject<AgentSave>(new Il2CppStructArray<byte>(body.Save));

        if (save == null)
        {
            _log($"Character {body.Agent} from the host can't be read");
            return;
        }

        if (_ids.Local(body.Agent) is { } known && agents.GetAgent(known) is { } existing)
        {
            Game.LoadOnto(existing, save);
            return;
        }

        if (agents.GetLeadingRole() is not { _transformComponent: { } near } host || Game.World?._GameTimeManager is not { } time) return;

        var made = Bodies.Create(agents, save._AgentConfigId_k__BackingField, Game.MapOf(host), near.Position, near.Rotation, time.WorldStateType);

        if (made == null)
        {
            _log($"The game made no character for {body.Agent} from the host");
            return;
        }

        Game.LoadOnto(made, save);
        _ids.Add(body.Agent, made.InstanceId);
        _missing.Remove(body.Agent);
        _log($"Made the host's character {body.Agent} here as {made.InstanceId}");
    }

    /// <summary>
    /// Makes, moves or takes away what the host's world did after its save went out, each once the world here is shown
    /// at the moment it happened. The game's events that go with it run here and are never sent to the host, which did
    /// all this already.
    /// </summary>
    private void CopyChanges(FriendWorld world, AgentManager agents, double? showTime)
    {
        while (world.TakeChange(showTime) is { } change)
        {
            _isMirroring = true;

            try
            {
                Copy(world, agents, change);
            }
            catch (Exception ex)
            {
                _log($"Couldn't copy {change.GetType().Name} from the host: {ex}");
            }
            finally
            {
                _isMirroring = false;
            }
        }
    }

    private void Copy(FriendWorld world, AgentManager agents, Message change)
    {
        switch (change)
        {
            case AgentMade made:
                Make(agents, made);
                break;
            case AgentGone gone:
                TakeAway(world, agents, gone.Agent);
                break;
            case SystemSwitched switched:
                Switch(switched);
                break;
            case GroundItems ground:
                CopyGround(ground);
                break;
            case FurnitureMoved moved:
                Relocate(agents, moved);
                break;
            case TagsAdded added:
                SlotWatch.Open(added.Tags);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, "not a change to the host's world");
        }
    }

    /// <summary>Puts down, updates or takes away items here until the ground matches what the host sent.</summary>
    private void CopyGround(GroundItems ground)
    {
        if (Game.World?._DropItemManager is not { } drops) throw new InvalidOperationException("the world isn't loaded");

        var here = new Dictionary<long, GroundItem>();

        foreach (var item in Ground.Read(drops)) here[item.Drop] = item;

        _isCopyingGround = true;

        try
        {
            foreach (var step in GroundPlan.For(ground, here, _ids)) CopyStep(drops, step);
        }
        finally
        {
            _isCopyingGround = false;
        }
    }

    /// <summary>One item that can't be copied is logged, and the rest of the ground still is.</summary>
    private void CopyStep(DropItemManager drops, GroundStep step)
    {
        try
        {
            switch (step.Kind)
            {
                case GroundStepKind.TakeAway:
                    Ground.TakeAway(drops, step.Local);
                    break;
                case GroundStepKind.Make:
                    _ids.Add(step.Item.Drop, Ground.Make(drops, step.Item));
                    break;
                case GroundStepKind.Update:
                    Ground.Update(drops, step.Local, step.Item);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(step), step.Kind, "not a step for the ground");
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't match item {step.Item.Config} to the host's ground ({step.Kind}): {ex}");
        }
    }

    /// <summary>Unlocks or locks what the host's world did. The game shows the unlock on this screen as it does it.</summary>
    private static void Switch(SystemSwitched switched)
    {
        if (Game.World?._PermissionsManager is not { } permissions) throw new InvalidOperationException("the world isn't loaded");

        permissions.SetFuncSwitch((FuncSwitch)switched.System, switched.IsOpen);
    }

    /// <summary>
    /// Moves a piece the way the host's world did, with the same call the game moves it with, so its slot, floor and model
    /// all follow. Only the host watches moves, so this one is never sent back.
    /// </summary>
    private void Relocate(AgentManager agents, FurnitureMoved moved)
    {
        if (Game.World?._InstallPlanManager is not { } plans) throw new InvalidOperationException("the world isn't loaded");

        if (_ids.Local(moved.Agent) is not { } local || agents.GetAgent(local)?.TryCast<Furniture>() is not { } furniture)
        {
            _log($"The host moved furniture {moved.Agent}, which isn't here");
            return;
        }

        var spot = Game.SpotOf(moved.Place);
        var facing = Game.FacingOf(moved.Place);

        plans.RelocateFurniture(furniture, moved.Node, spot, facing);
        MovePlans.ReadTurn(furniture, moved.Node, spot, facing);
    }

    /// <summary>Makes what the host made, or loads it over the one here when the save already had it.</summary>
    private void Make(AgentManager agents, AgentMade made)
    {
        var save = MemoryPackToolsExpand.DeserializeObject<AgentSave>(new Il2CppStructArray<byte>(made.Save));

        if (save == null)
        {
            _log($"{made.Kind} {made.Agent} from the host can't be read");
            return;
        }

        var here = _ids.Local(made.Agent) is { } known && agents.GetAgent(known) is { } existing ? existing : AgentCopies.Make(agents, made.Kind, save);

        if (here == null)
        {
            _log($"The game made no {made.Kind} for {made.Agent} from the host");
            return;
        }

        Game.LoadOnto(here, save, _ids.HostToLocal);
        _ids.Add(made.Agent, here.InstanceId);
        _missing.Remove(made.Agent);
    }

    /// <summary>The host took something away. Its id stays known, so an animation for it that comes later still finds it.</summary>
    private void TakeAway(FriendWorld world, AgentManager agents, long host)
    {
        _puppets.Remove(host);
        _missing.Remove(host);
        world.Forget(host);

        if (_ids.Local(host) is not { } local || agents.GetAgent(local) is not { } here) return;

        if (!AgentCopies.Remove(agents, here)) _log($"The host took away {host}, which is something else here, so it stays");
    }

    /// <summary>Once the friend's character is here, the friend plays it instead of the host's character.</summary>
    private void TakeSeat(FriendSession session, AgentManager agents)
    {
        try
        {
            SitIn(session, agents);
        }
        catch (Exception ex)
        {
            // It is tried again next frame. Meanwhile everything else still runs, so the player can still leave.
            _seatFailures.Note("hand the player their character", ex);
        }
    }

    private void SitIn(FriendSession session, AgentManager agents)
    {
        if (session.Body is not { } body || _ids.Local(body) is not { } local) return;
        if (agents.GetAgent(local)?.TryCast<LeadingRole>() is not { } mine || agents.GetLeadingRole() is not { } host) return;

        // A try that threw partway may have handed the character over already. Handing it over again would take the
        // player's own events away and stop its bars from updating.
        if (host.InstanceId == local)
        {
            mine.SyncAttr2UI();
            Game.StartCameraFix();
        }
        else
        {
            Game.HandPlayerEvents(agents, host, mine);
        }

        _mine = local;
        _myUser = mine.GetAgentComponent<UserComponent>();
        _log($"Playing as character {local} (the host's {body})");

        if (!Game.ShowScreensFor(local)) _log("Can't point the screens at this player's character, so the bag button may open the host's bag");
        _tell(Text.Say(Texts.Join.Joined), Text.Say(Texts.Join.InHostsGame));
    }

    /// <summary>Shows the time and weather the host sent, and the friend's needs.</summary>
    private void FollowHost(FriendWorld world, BattleLogicWorld game, AgentManager agents)
    {
        try
        {
            if (world.TakeNeeds() is { } needs && agents.GetAgent(_mine) is { } mine) NeedBars.Write(mine, needs.Values);
            if (world.TakeTime() is { } time && game._GameTimeManager is { } clock)
            {
                SetClock(clock, time);
                SetWeather(game, time.Weather);
            }
        }
        catch (Exception ex)
        {
            _statusFailures.Note("follow the host's time, weather and needs", ex);
        }
    }

    /// <summary>
    /// Keeps this copy at the host's speed, so the models move at the host's pace and the speed buttons show the one
    /// the host picked. The world here never runs, so only the speed shown and the pace of the models change.
    /// </summary>
    private void FollowSpeed(FriendWorld world, BattleLogicWorld game)
    {
        if (world.LastSpeed is not { } host || game._GameTimeManager is not { } time) return;

        try
        {
            var steps = _speed.Next(host.Now, Game.SpeedOf(game, time));

            if (steps.IsNothing) return;

            _isMirroring = true;
            Follow(game, time, steps);
        }
        catch (Exception ex)
        {
            _speedFailures.Note("match the host's speed", ex);
        }
        finally
        {
            _isMirroring = false;
        }
    }

    private static void Follow(BattleLogicWorld game, GameTimeManager time, SpeedSteps steps)
    {
        if (steps.Press is { } level) time.ChangeGameSpeed(level);
        if (steps.Scale is { } scale) TimeScale.Hold(time, scale);

        if (steps.IsWorldPaused == true) game.OnPause(nameof(Follow));
        else if (steps.IsWorldPaused == false) game.OnResume();
    }

    /// <summary>Opens the host's Daily Log here when the host's game opens it, and closes it when the host closes it.</summary>
    private void FollowDailyLog(FriendWorld world)
    {
        if (ReferenceEquals(world.DailyLog, _shownLog)) return;

        var shown = _shownLog;
        var log = world.DailyLog;

        // Set first, so a log that fails to open isn't tried again every frame.
        _shownLog = log;

        try
        {
            if (log is not null) Show(log);
            else if (shown is not null) Close(shown);
        }
        catch (Exception ex)
        {
            _log($"Couldn't {(log is null ? "close" : "show")} the host's Daily Log: {ex}");
        }
    }

    private static void Show(DailyLog log)
    {
        var points = new Il2CppStructArray<int>(log.Points.Count);
        var plans = new GameInts();

        for (var i = 0; i < log.Points.Count; i++) points[i] = log.Points[i];
        foreach (var plan in log.SurvivalPlans) plans.Add(plan);

        DailyLogOpen.SendAction(log.Day, log.HistoryMaxDay, log.MoraleBeforeConvert, log.MaxMorale, log.DailyPoints, log.Description, points,
            log.WishesDone, plans, log.CampContributors, log.AllyContributors);
    }

    /// <summary>
    /// Closes the log and shows the new day, like the host's game does once the host closes it. A log that offered plans
    /// means the host is picking one, and the world stays stopped until they do.
    /// </summary>
    private void Close(DailyLog shown)
    {
        DailyLogClose.SendAction();
        DayTips.SendAction(shown.Day);

        if (shown.SurvivalPlans.Count > 0) _tell(Text.Say(Texts.Friend.HostPickingPlan), Text.Say(Texts.Friend.DayStartsAfterPlan));
    }

    /// <summary>Other mods' messages from the host, held while the save loaded so none is lost.</summary>
    private void PassOnModMessages(FriendWorld world)
    {
        while (world.TakeMod() is { } message) _players?.HeardFromHost(message);
    }

    private void TellNotices(FriendWorld world)
    {
        while (world.TakeNotice() is { } kind)
        {
            try
            {
                TellNotice(kind);
            }
            catch (Exception ex)
            {
                _noticeFailures.Note($"tell the player {kind}", ex);
            }
        }
    }

    private void TellNotice(NoticeKind kind)
    {
        switch (kind)
        {
            case NoticeKind.ScreenNotShared:
                TellSometimes(Text.Say(Texts.Friend.ScreenNotShared),
                    Text.Say(Texts.Friend.ScreenNotSharedWhy));
                break;

            case NoticeKind.PopupNotShared:
                TellSometimes(Text.Say(Texts.Friend.StorySkipped), Text.Say(Texts.Friend.StorySkippedWhy));
                break;

            case NoticeKind.WaitingForTurn:
                TellSometimes(Text.Say(Texts.Friend.WaitingForTurn), Text.Say(Texts.Friend.SomeoneUsingIt));
                break;

            case NoticeKind.CharacterDied:
                _tell(Text.Say(Texts.Friend.Died),
                    Text.Say(Texts.Friend.DiedWhy));
                break;

            case NoticeKind.RunOver:
                _tell(Text.Say(Texts.Friend.RunOver),
                    Text.Say(Texts.Friend.RunOverWhy));
                break;

            default:
                throw new InvalidOperationException($"notice {kind} has no text");
        }
    }

    /// <summary>
    /// A click that failed on its way to the host does nothing on screen, so the player is told, or they would think the
    /// game ignored them. It runs inside a hook, so it never throws.
    /// </summary>
    private void TellClickLost()
    {
        _report.ClickLost();

        try
        {
            TellSometimes(Text.Say(Texts.Friend.ClickLost),
                Text.Say(Texts.Friend.ClickLostWhy));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(TellingClickLost, ex);
        }
    }

    private void TellSometimes(string title, string line)
    {
        var now = Clock.Now;

        if (_told.TryGetValue(title, out var last) && now - last < TellEvery) return;

        _told[title] = now;
        _tell(title, line);
    }

    /// <summary>
    /// Sets the time without running the clock, since running it here would also run the end of the day. Then the clock
    /// on screen is told to catch up, and the daylight changes when the new time is in another part of the day.
    /// </summary>
    private void SetClock(GameTimeManager manager, TimeOfDay time)
    {
        if (time.Countdown is { } countdown)
        {
            if (manager.Timer?.TryCast<CountDownTimer>() is { } timer) SetCountdown(timer, countdown);

            return;
        }

        if (manager.Timer?.TryCast<CountUpTimer>() is not { } clock) return;

        clock.SetTime(time.Second, time.Day);
        manager.OnRequestTimeSync();
        manager.NotifyHudClockSync();

        if (_daylight == null && LightByStartHour(clock) is { Count: > 0 } table) _daylight = new Daylight(table);

        // The same event the clock sends when it runs into a new part of the day; only the lights listen to it.
        if (_daylight?.Change(time.Second) is { } light) EventDispatcherTools.NotifyGlobal<LightType>(EnumNotify_Show.LightTypeChange, (LightType)light);
    }

    /// <summary>
    /// Sets the countdown to the disaster to the host's, without running it, since running it here would start the
    /// disaster in this copy. Setting it also keeps it right when this copy follows a change of speed, because the game
    /// then shows the countdown it has here. The screen is told each time, the way the game tells it after a change of
    /// speed. Only the screen hears it, since the reminder to buy supplies before the disaster listens too, and that
    /// runs on the host.
    /// </summary>
    private void SetCountdown(CountDownTimer timer, Countdown host)
    {
        timer._TotalTime_k__BackingField = host.Total;
        timer._RemainTime_k__BackingField = host.Remain;
        timer._ConsumedTime_k__BackingField = host.Total - host.Remain;

        BusTap.FindListeners(BusKeys.CountDownTimerStart, 0, ListenerSide.Screen, _countdownListeners);

        if (_countdownListeners.Count > 0) BusTap.CallEach(_countdownListeners, new BusValue[] { new FloatValue(host.Remain), new FloatValue(host.Total) }, null);
    }

    /// <summary>
    /// Shows the host's weather on screen and in the icon by the clock, by telling the parts of the game that draw it.
    /// The event the game sends when the weather changes isn't sent here, since the wishes and the plants also listen
    /// to it and would act on it in this copy.
    /// </summary>
    private void SetWeather(BattleLogicWorld game, int weather)
    {
        if (game._WeatherManager is not { } manager || _weather.Change(weather) is not { } shown) return;

        var show = GameSingleton.Existing<BattleShowWorld>();

        manager._currentWeatherConfigId = shown;
        show?._LightManager?.OnWeatherChanged(shown);
        show?._TimedPlaybackManager?.OnWeatherChanged(shown);
        manager.OnRequestWeatherSync();
    }

    /// <summary>Makes the host's zombies here, keeps their health bars matching the host's and removes the ones the host no longer has.</summary>
    private void FollowZombies(FriendWorld world, Zombies zombies, AgentManager agents, double now)
    {
        ZombieChanges changes;

        try
        {
            changes = _zombies.Heard(zombies, host => _ids.Local(host) is { } local && agents.GetAgent(local) != null);
        }
        catch (Exception ex)
        {
            // The host sends the whole list again within a second.
            _zombieFailures.Note("read the host's list of zombies", ex);
            _report.ZombieFailed();

            return;
        }

        foreach (var gone in changes.Gone) TryZombie(gone, () => LetGo(world, agents, gone, now));
        foreach (var zombie in changes.Make) TryZombie(zombie.Agent, () => MakeZombie(agents, zombie));
        foreach (var zombie in changes.Health) TryZombie(zombie.Agent, () => ShowHealth(agents, zombie));

        TryZombie(0, () => RemoveStrays(agents));
    }

    private void TryZombie(long host, Action change)
    {
        try
        {
            change();
        }
        catch (Exception ex)
        {
            _zombieFailures.Note($"follow the host's zombie {host}", ex);
            _report.ZombieFailed();
        }
    }

    private void MakeZombie(AgentManager agents, ZombieSeen zombie)
    {
        var spot = Game.SpotOf(zombie.Pose);
        var made = agents.CreateZombie(zombie.Type, zombie.Map, spot, Game.FacingOf(zombie.Pose), spot, zombie.Hp, 1f, 1f, 1f, new SlotTypes(), "");

        if (made == null)
        {
            _log($"The game made no zombie for {zombie.Agent} from the host");
            _report.ZombieFailed();
            return;
        }

        _ids.Add(zombie.Agent, made.InstanceId);
        _missing.Remove(zombie.Agent);
        ShowHealth(made, zombie);
        _zombiesMade++;
        _report.ZombieMade();

        if (_zombiesMade == 1) _log($"Made the host's zombie {zombie.Agent} here as {made.InstanceId}");
    }

    private void ShowHealth(AgentManager agents, ZombieSeen zombie)
    {
        if (_ids.Local(zombie.Agent) is { } local && agents.GetAgent(local)?.TryCast<Zombie>() is { } here) ShowHealth(here, zombie);
    }

    private static void ShowHealth(Zombie here, ZombieSeen zombie)
    {
        here._CurrentHP_k__BackingField = zombie.Hp;
        here._MaxHP_k__BackingField = zombie.MaxHp;
        EventDispatcherTools.NotifyInstance<int, int>(here._ShowInstanceId_k__BackingField, EnumNotify_TowerDefense.ZombieHpSync, zombie.Hp, zombie.MaxHp);
    }

    /// <summary>
    /// The host's zombie died or left, so the one here goes too. Its model stays as a body for a moment, and its id
    /// stays known so a death animation that comes after this still plays on it.
    /// </summary>
    private void LetGo(FriendWorld world, AgentManager agents, long host, double now)
    {
        if (_puppets.TryGetValue(host, out var puppet) && world.Track(host)?.At(double.PositiveInfinity) is { } last) StopAtLastPose(puppet, last, host);

        _puppets.Remove(host);
        _missing.Remove(host);
        world.Forget(host);

        if (_ids.Local(host) is not { } local || agents.GetAgent(local)?.TryCast<Zombie>() is not { } here) return;

        var show = here._ShowInstanceId_k__BackingField;

        agents.RemoveZombie(local, false);
        _zombies.Bury(show, now);
        _report.ZombieGone();
    }

    /// <summary>
    /// Puts a zombie that died where the host last saw it, so its body lies where it fell. Its poses stop coming once it
    /// is gone. A failure here still lets the zombie go.
    /// </summary>
    private void StopAtLastPose(Puppet puppet, Placed last, long host)
    {
        try
        {
            Place(puppet, last);
        }
        catch (Exception ex)
        {
            _moveFailures.Note($"move character {host} to where it was last", ex);
            _report.MoveFailed();
        }
    }

    /// <summary>
    /// Zombies this copy made on its own while the save loaded have no zombie on the host, so they would stand still
    /// next to the host's. They are taken away at once.
    /// </summary>
    private void RemoveStrays(AgentManager agents)
    {
        if (agents.GetAllAgent() is not { } all) return;

        _strays.Clear();

        for (var i = 0; i < all.Count; i++)
        {
            if (all[i]?.TryCast<Zombie>() is { } zombie && _ids.Host(zombie.InstanceId) == null) _strays.Add(zombie.InstanceId);
        }

        foreach (var stray in _strays) agents.RemoveZombie(stray, true);

        if (_strays.Count > 0) _log($"Took away {_strays.Count} zombies the host doesn't have");
    }

    /// <summary>Fades out and removes the bodies of gone zombies, the way the host does.</summary>
    private void FadeBodies(double now)
    {
        _fading.Clear();
        _leaving.Clear();
        _zombies.TakeDue(now, _fading, _leaving);

        // One at a time, so one body the game fails on doesn't leave the rest lying there.
        foreach (var show in _fading)
        {
            try
            {
                EventDispatcherTools.NotifyGlobal<long, float>(EnumNotify_TowerDefense.ZombieCorpseFadeOut, show, (float)ZombieMirror.FadeSeconds);
            }
            catch (Exception ex)
            {
                _fadeFailures.Note($"fade out the body of zombie model {show}", ex);
            }
        }

        foreach (var show in _leaving)
        {
            try
            {
                EventDispatcherTools.NotifyGlobal<long>(EnumNotify_TowerDefense.ZombieModelDespawn, show);
            }
            catch (Exception ex)
            {
                _fadeFailures.Note($"take away the body of zombie model {show}", ex);
            }
        }
    }

    private static Dictionary<int, int> LightByStartHour(CountUpTimer clock)
    {
        var table = new Dictionary<int, int>();

        if (clock.LightTypeDict is not { } lights) return table;

        foreach (var start in lights.Keys) table[start] = (int)lights[start];

        return table;
    }

    private void PlacePuppets(FriendWorld world, AgentManager agents, double showTime, double now)
    {
        foreach (var hostId in world.Agents)
        {
            if (world.Track(hostId)?.At(showTime) is not { } placed) continue;
            if (PuppetFor(agents, hostId, now) is not { } puppet) continue;

            try
            {
                Place(puppet, placed);
            }
            catch (Exception ex)
            {
                _moveFailures.Note($"move character {hostId}", ex);
                _report.MoveFailed();
            }
        }
    }

    private Puppet? PuppetFor(AgentManager agents, long hostId, double now)
    {
        if (_puppets.TryGetValue(hostId, out var puppet)) return puppet;
        if (_missing.TryGetValue(hostId, out var retryAt) && now < retryAt) return null;

        if (_ids.Local(hostId) is not { } local || agents.GetAgent(local) is not { _transformComponent: { } move } agent)
        {
            // Anything the host made after the save was sent isn't here. Zombies come in a list of their own.
            _missing[hostId] = now + RetryEvery;
            return null;
        }

        move.StopMove();

        puppet = new Puppet(local, move, agent.GetAgentComponent<UserComponent>(), agent._ShowInstanceId_k__BackingField, Game.MapOf(agent));
        _puppets[hostId] = puppet;
        _missing.Remove(hostId);

        return puppet;
    }

    private void Place(Puppet puppet, Placed placed)
    {
        if (puppet.Applied != placed.Pose)
        {
            puppet.Move.TeleportTo(Game.SpotOf(placed.Pose), Game.FacingOf(placed.Pose));
            puppet.Applied = placed.Pose;
        }

        if (placed.Map > 0 && placed.Map != puppet.Map && puppet.User != null) ChangeMap(puppet, placed.Map);
    }

    /// <summary>
    /// Moves a character to the floor the host has it on. A failed move is tried again on the next frame, up to
    /// <see cref="MostMapTries"/> times, then the floor is taken as changed so a move the game always refuses stops
    /// being tried every frame.
    /// </summary>
    private void ChangeMap(Puppet puppet, int map)
    {
        try
        {
            MoveToFloor(puppet, map);
            puppet.MapFailures.Worked();
        }
        catch
        {
            if (puppet.MapFailures.Failed()) puppet.Map = map;

            throw;
        }
    }

    /// <summary>
    /// The friend's character changing map changes the friend's view, the way the game does for the player. Anyone
    /// else's only moves their model to that floor. The floor counts as changed once the game took it, even if what
    /// shows it fails after.
    /// </summary>
    private void MoveToFloor(Puppet puppet, int map)
    {
        var old = puppet.Map;

        if (puppet.Local == _mine)
        {
            puppet.User!.SetMapConfigId(map, true);
            puppet.Map = map;

            if (FloorRouteHelper.GetRoute(old, map) is { Count: > 0 }) EventDispatcherTools.NotifyGlobal<int, int>(EnumNotify_MapJump.FloorChanged, map, old);
            else Game.ShowPlace(map, old);

            return;
        }

        puppet.User!.SetMapConfigId(map, false);
        puppet.Map = map;
        EventDispatcherTools.NotifyGlobal<long, int>(EnumNotify_Show.UpdateAgentFloorShow, puppet.ShowId, map);
    }

    private void PlayShows(FriendWorld world, double showTime)
    {
        _due.Clear();
        world.Shows.TakeDue(showTime, _due);

        foreach (var shown in _due)
        {
            try
            {
                if (ShowRelay.Play(shown, _localId)) _report.Played();
                else _report.Skipped();
            }
            catch (Exception ex)
            {
                _showFailures.Note($"show {shown}", ex);
                _report.ShowFailed();
            }
        }

        _due.Clear();
    }

    private bool IsMine(long agent) => _mine != 0 && agent == _mine;

    /// <summary>The name the host knows this player by while they play their own character in the host's world, or null.</summary>
    public static string? PlayingAs =>
        _joined is { _isMirroring: false, _session: { State: FriendState.Playing } session } ? DailyUses.OwnName(session.Body, session.Roster) : null;

    /// <summary>Whether <paramref name="agent"/> is this player's own character in the host's world.</summary>
    public static bool IsOwnCharacter(long agent) => _joined is { } game && game.IsMine(agent);

    // ---- Hooks ----

    private static void FillIds(MapSearcher __0)
    {
        if (_joined is not { _isLoading: true } game) return;

        try
        {
            foreach (var pair in __0) game._ids.Add(pair.Key, pair.Value);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(FillingIds, ex);
        }
    }

    /// <summary>An action the friend's click added for their character goes to the host instead of the queue here.</summary>
    private static bool SendAction(ActionCacheComponent __instance, int __0, long __1, Vector3 __2, Quaternion __3, int __4, int __6, Vector3 __7, int __8)
    {
        if (_joined == null) return true;

        try
        {
            var game = _joined;

            if (!game.IsMine(__instance._ownerInstanceId_k__BackingField)) return true;

            if (__0 == QueueAction.MapJump)
            {
                var user = game._myUser;
                var map = __4 > 0 ? __4 : user?._NextJumpMapId_k__BackingField ?? 0;

                game._outbox.GoToMap(map, user?._MapConfigId_k__BackingField ?? 0);

                return false;
            }

            game.Queue(__0, __1, Game.PoseOf(__2, __3), __instance._PendingClickedFuncId_k__BackingField, __4, new StairPick(__6, __7.x, __7.y, __7.z, __8));

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SendingInput, ex);
            _joined?.TellClickLost();

            return false;
        }
    }

    /// <summary>Sends an action to the host. When it can't go, the click does nothing, so the log says why.</summary>
    private void Queue(int actionId, long target, Pose spot, int func = 0, int jumpMap = 0, StairPick stairs = default)
    {
        var sent = _outbox.QueueAction(actionId, target, spot, _ids, func, jumpMap, stairs, hasHostItems: _bus != null, bagItem: _bus == null ? BagItemOf(target) : 0);

        if (sent == ActionSent.Sent || _unsentLogged >= MostUnsentLogged) return;

        _unsentLogged++;
        _log($"Action {actionId} on {target} didn't go to the host: {WhyUnsent(sent)}");
    }

    /// <summary>
    /// The kind of an item in the friend's own bag on this copy, or zero for anything else. With the host's screens off,
    /// items here have their own ids, so the host is told what kind to use instead.
    /// </summary>
    private int BagItemOf(long id)
    {
        if (id <= 0 || _myUser is not { } me || Game.World?._ItemManager?.GetItemData(id) is not { } item) return 0;

        return item.OwnerId == me._ownerInstanceId_k__BackingField ? item.ItemConfigId : 0;
    }

    private static string WhyUnsent(ActionSent sent) => sent switch
    {
        ActionSent.NoSuchAction => "the game has no action with that number",
        ActionSent.MapJump => "a map change goes to the host as a separate order",
        ActionSent.TargetNotOnHost => "nothing on the host's copy is matched to it",
        _ => sent.ToString(),
    };

    /// <summary>
    /// Sends the spot the friend picked for a piece they move and whether they turned it, so the host's move goes there.
    /// False when no friend is playing on this copy.
    /// </summary>
    internal static bool SendMovePlan(long furniture, string node, bool isTurned)
    {
        if (_joined is not { _session: { State: FriendState.Playing } } game) return false;

        if (!game._outbox.PlanMove(furniture, node, isTurned, game._ids)) game._log($"Moving {furniture} didn't go to the host: nothing on the host's copy is matched to it");

        return true;
    }

    /// <summary>Sends the slot the friend picked for a package they put in and whether they turned it. False when no friend is playing on this copy.</summary>
    internal static bool SendInstallPlan(long package, string node, bool isTurned)
    {
        if (_joined is not { _session: { State: FriendState.Playing } } game) return false;

        if (!game._outbox.PlanInstall(package, node, isTurned, game._ids, hasHostItems: game._bus != null)) game._log($"The spot for package {package} didn't go to the host: nothing on the host's copy is matched to it");

        return true;
    }

    /// <summary>Sends a buy of the defense squares the friend picked. False when no friend is playing on this copy.</summary>
    internal static bool SendSlotBuy(IReadOnlyList<string> nodes)
    {
        if (_joined is not { _session: { State: FriendState.Playing } } game) return false;

        game._outbox.BuySlots(nodes);

        return true;
    }

    /// <summary>
    /// Starting the friend's queue goes to the host. The hook sits on the overload with the deferred flag: the one-argument
    /// overload only calls it, and using an item from its details calls it directly.
    /// </summary>
    private static bool SendStart(ActionCacheComponent __instance, ref bool __1, ref long __result)
    {
        if (_joined is not { } game || !game.IsMine(__instance._ownerInstanceId_k__BackingField)) return true;

        game._outbox.StartQueued();
        __1 = false;
        __result = 0;

        return false;
    }

    private static bool SendClear(ActionCacheComponent __instance)
    {
        if (_joined is not { } game || !game.IsMine(__instance._ownerInstanceId_k__BackingField)) return true;

        game._outbox.ClearQueued();

        return false;
    }

    /// <summary>The game tells the screens who the player is again after a map loads; on a friend's copy that is the friend.</summary>
    private static void KeepScreensOnMine(ref long __0)
    {
        if (_joined is { _mine: not 0 } game) __0 = game._mine;
    }

    private static bool SendMapJump(int __0)
    {
        if (_joined is not { _mine: not 0 } game) return true;

        game._outbox.GoToMap(__0, game._myUser?._MapConfigId_k__BackingField ?? 0);

        return false;
    }

    /// <summary>
    /// A click while already walking would just move the walk's end here. Saying no makes the game add a walking action
    /// instead, which goes to the host.
    /// </summary>
    private static bool NeverMoveHere(BaseAgent __0, ref bool __result)
    {
        if (_joined is not { } game || __0 == null || !game.IsMine(__0.InstanceId)) return true;

        __result = false;

        return false;
    }

    /// <summary>
    /// The friend pressed a speed button or the pause key. The host's game sets the speed, so the press goes to the
    /// host, and this copy changes speed when the host's does.
    /// </summary>
    private static bool AskHostForSpeed(int __0)
    {
        if (_joined is not { _isMirroring: false } game || game._session is not { State: FriendState.Playing } session) return true;

        try
        {
            if (session.World.LastSpeed is { FriendsMayChange: false })
            {
                game._log($"Didn't ask the host for speed {__0}: the host doesn't let friends change the speed");
                game.TellSometimes(Text.Say(Texts.Friend.HostOnlySpeed),
                    Text.Say(Texts.Friend.HostOnlySpeedWhy));
            }
            else
            {
                session.SendSpeedRequest(__0);
                game._log($"Asked the host for speed {__0}");
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail(AskingForSpeed, ex);
        }

        return false;
    }

    /// <summary>
    /// Screens on a friend's copy, like the Daily Log, pause and unpause it the way they do for the host. The
    /// host's pause is the one that counts, so here the pause only changes to match the host's.
    /// </summary>
    private static bool KeepHostsPause() => _joined is not { _isMirroring: false, _session: { State: FriendState.Playing } };

    /// <summary>True while joined, except while this copy matches its ground to the host's.</summary>
    private static bool IsGroundTheHosts => _joined is { _isCopyingGround: false, _session: { State: FriendState.Playing } };

    /// <summary>
    /// The friend picking up an item next to their character. The host's character walks there and picks it up, the
    /// same as for an item out of reach, so the item reaches the friend's bag on the host and comes back from there.
    /// </summary>
    private static bool AskHostToPickUp(long __0, long __1, ref int __2, ref bool __result)
    {
        if (_joined is not { _isCopyingGround: false, _session: { State: FriendState.Playing } } game) return true;

        __2 = 0;
        __result = false;

        try
        {
            if (!game.IsMine(__1) || Game.World?._DropItemManager?.FindDropItem(__0) is not { } drop) return false;

            game.Queue(QueueAction.PickUp, __0, Game.PoseOf(drop.Position, Quaternion.identity));
            game._outbox.StartQueued();
        }
        catch (Exception ex)
        {
            _hooks?.Fail(PickingUp, ex);
            game.TellClickLost();
        }

        return false;
    }

    private static bool KeepHostsGround() => !IsGroundTheHosts;

    private static bool KeepHostsGroundBool(ref bool __result)
    {
        if (!IsGroundTheHosts) return true;

        __result = false;

        return false;
    }

    private static bool KeepHostsGroundInt(ref int __result)
    {
        if (!IsGroundTheHosts) return true;

        __result = 0;

        return false;
    }

    private static bool KeepHostsGroundLong(ref long __result)
    {
        if (!IsGroundTheHosts) return true;

        __result = 0;

        return false;
    }

    private static bool KeepHostsGroundList(ref RewardSaves __result)
    {
        if (!IsGroundTheHosts) return true;

        __result = new RewardSaves();

        return false;
    }

    /// <summary>
    /// The host's day change reaches this copy's screens and would open the log a second time. The host's log already
    /// has everything in it, including who helped, so here the day change only moves the day on screen.
    /// The game has a switch that skips the log; it is on for this call only.
    /// </summary>
    private static void SkipLogFromDayChange(out bool? __state)
    {
        __state = null;

        if (_joined is not { _session: { State: FriendState.Playing } }) return;

        try
        {
            __state = WebGm._SkipDailySettlement_k__BackingField;
            WebGm._SkipDailySettlement_k__BackingField = true;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(OpeningLogOnce, ex);
        }
    }

    private static void PutBackLogSkip(bool? __state)
    {
        if (__state is not { } wasSkipping) return;

        try
        {
            WebGm._SkipDailySettlement_k__BackingField = wasSkipping;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(OpeningLogOnce, ex);
        }
    }

    /// <summary>The Daily Log stays open on a friend's copy until the host closes it, since the host's game runs what comes after it.</summary>
    private static bool KeepHostsLog(DailyLogState __1, ref DailyLogState __result)
    {
        if (_joined is not { _session: { State: FriendState.Playing } } game) return true;

        try
        {
            __result = __1;
            game.TellSometimes(Text.Say(Texts.Friend.HostOnlyDailyLog), Text.Say(Texts.Friend.HostOnlyDailyLogWhy));

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(KeepingLog, ex);

            return true;
        }
    }

    private sealed class Puppet
    {
        public Puppet(long local, TransformComponent move, UserComponent? user, long showId, int map)
        {
            Local = local;
            Move = move;
            User = user;
            ShowId = showId;
            Map = map;
        }

        public long Local { get; }

        public TransformComponent Move { get; }

        public UserComponent? User { get; }

        public long ShowId { get; }

        public int Map { get; set; }

        /// <summary>The moves to a new floor that failed in a row.</summary>
        public FailStreak MapFailures { get; } = new(MostMapTries);

        public Pose? Applied { get; set; }
    }
}

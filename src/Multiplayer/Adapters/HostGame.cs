using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using BattleMain = GameCore.HotUpdate.Battle.BattleMain;
using BuffState = GameCore.HotUpdate.ReduxUI.State_Data_Buff;
using DailyLogClose = GameCore.HotUpdate.ReduxUI.Ac_DailySettlement_WebClose;
using DailyLogOpen = GameCore.HotUpdate.ReduxUI.Ac_DailySettlement_WebOpen;
using DailyLogScreen = GameCore.HotUpdate.ReduxUI.Reducer_Web_DailySettlement;
using DailyLogState = GameCore.HotUpdate.ReduxUI.State_Web_DailySettlement;
using Events = Il2CppSystem.Collections.Generic.Dictionary<int, Il2CppSystem.Collections.Generic.List<long>>;
using ActionSources = Il2CppSystem.Collections.Generic.Dictionary<long, GameCore.HotUpdate.Battle.Logic.AgentActionSource>;
using GameInts = Il2CppSystem.Collections.Generic.List<int>;
using Listeners = Il2CppSystem.Collections.Generic.List<long>;
using PlayerData = GameCore.HotUpdate.ReduxUI.State_Data_Player;

namespace Multiplayer.Adapters;

/// <summary>
/// The host's game, as the host's side of the connection sees it: friends' characters made next to the host's, the
/// save and those characters as bytes, friends' orders given to their characters, and what everyone does sent out.
/// </summary>
internal sealed class HostGame : IHostGame
{
    private const float FriendStartMeters = 1.5f;
    /// <summary>
    /// How often every zombie's place and health go to friends. Zombies move and get hurt all the time, and the game
    /// has no one event for that, so this is a network send on a clock, like the poses.
    /// </summary>
    private const double ZombiesEvery = 1;

    /// <summary>
    /// How often friends' action queues are checked for something they asked for. A queue changes whenever an action
    /// is added, starts, ends or is cancelled, from many places in the game, and the check is a few reads per friend.
    /// </summary>
    private const double BusyEvery = 0.5;

    /// <summary>The kind of action, in the game's action table, that only walks somewhere.</summary>
    private const int WalkActionType = 7;

    /// <summary>
    /// The check the game runs on a character's next action right before starting it. It is private in the game, so
    /// it is named here.
    /// </summary>
    private const string StartCheck = "TryRecalibrateCrossFloorOnDequeue";

    private const string WaitingForFurniture = "making a player wait for furniture another player is using";
    private const string CancelingWait = "noting that a player canceled a wait for furniture";
    private const string SkippingFriendScreens = "keeping screens a friend opens off the host's screen";
    private const string SharingDailyLog = "sharing the Daily Log with friends";
    private const string QuietingMapChange = "keeping a friend's map change from moving the host's view";
    private const string HidingFloorEvents = "keeping a friend's floor change from moving the host's camera";
    private const string KeepingWorldGoing = "keeping the world running for friends while a screen is open";
    private const string ForgettingLooks = "forgetting the looks kept for a thing taken away";
    private const string SharingGold = "sharing a player's gold";
    private const string GivingTalent = "giving a talent to the friend who picked it";
    private const string SharingPlan = "giving a survival plan to every player";
    private const string SharingWaveMorale = "giving every player the morale for a wave's kills";
    private const string SharingInsomnia = "giving every player the insomnia from a bad night";
    private const string SkippingResend = "skipping the queue resend while a player waits for furniture";
    private const string BringingFriends = "taking friends along when the host travels";
    private const string RemovingDead = "taking a dead friend's character out of the world";

    private static HostGame? _hosting;
    private static PatchKit? _hooks;
    private static bool _isWatchingSteps;

    // True while the Daily Log opens, the one screen besides the end of the run that stops the world for everyone.
    private static bool _isDayEnding;
    private static readonly LastMarked Marked = new();
    private static readonly SharedWallet Wallet = new();
    private static readonly EveryoneElse Plans = new();
    private static readonly EveryoneElse WaveMorale = new();
    private static readonly EveryoneElse Insomnia = new();

    /// <summary>Which hooked steps only work for the host, by the hooked method, worked out on first use.</summary>
    private static readonly Dictionary<MethodBase, HostOnlyStep> StepsByMethod = new();

    private readonly Action<string> _log;
    private readonly Action<string, string> _tell;
    private readonly PlayerLink _players;
    private readonly IntPtr _world;
    private readonly HashSet<long> _inUse = new();
    private readonly Dictionary<long, Mover> _movers = new();
    private readonly HashSet<long> _seen = new();
    private readonly List<long> _gone = new();
    private readonly List<AgentPose> _poses = new();
    private readonly List<AgentPose> _picked = new();
    private readonly List<ShowEvent> _shows = new();
    private readonly List<ZombieSeen> _zombies = new();
    private readonly Action<ShowEvent> _addShow;
    private readonly PoseFilter _filter = new();
    private readonly List<Held> _held = new();
    private readonly List<(long Body, NoticeKind Kind)> _notices = new();
    private readonly List<Message> _logChanges = new();
    private readonly FurnitureTurns _turns = new();
    private readonly WaitingSync _waitingSync = new();
    private readonly StillAgents _still = new();
    private readonly List<long> _justDied = new();
    private readonly DeadBodies _dead = new();
    private readonly TravelTogether _travel = new(IsSamePlace);
    private readonly List<PlayerDoing> _othersDoing = new();
    private double _nextPoses;
    private double _nextZombies;
    private readonly ListStamp _agentsSearched = new();
    private bool _isAgentMissed;
    private double _nextBusy;
    private bool _isAnyBusy;
    private bool _isRunOverTold;
    private HostBus? _bus;
    private bool _isBusBroken;
    private readonly Failures _statusFailures;
    private readonly Failures _screenFailures;
    private readonly Failures _moverFailures;
    private readonly Failures _zombieFailures;
    private readonly Failures _poseFailures;
    private readonly Failures _travelFailures;

    private HostGame(Action<string> log, Action<string, string> tell, PlayerLink players, IntPtr world)
    {
        _log = log;
        _tell = tell;
        _players = players;
        _world = world;
        _addShow = _shows.Add;
        _statusFailures = new Failures(log);
        _screenFailures = new Failures(log);
        _moverFailures = new Failures(log);
        _zombieFailures = new Failures(log);
        _poseFailures = new Failures(log);
        _travelFailures = new Failures(log);
    }

    /// <summary>True when the host's screens are shared, so friends use screens and furniture the way the host does.</summary>
    public bool SharesScreens { get; set; } = true;

    /// <summary>True when the hooks that keep friends' characters harmless are in, so hosting can start.</summary>
    public static bool CanHost => Bodies.IsReady;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        Bodies.FriendDied += TellDied;
        WorldWatch.Apply(hooks);
        GroundWatch.Apply(hooks);
        SlotWatch.Apply(hooks);

        // Everyone spends from one pot of gold, but the game keeps gold on each character, so when one character's gold
        // changes the others get the same total. This goes in with hosting, not with shared screens, so turning
        // ShareScreens off doesn't split the pot.
        foreach (var gold in new[] { nameof(LeadingRole.AddGold), nameof(LeadingRole.SyncGold), nameof(LeadingRole.GmSetGold) })
        {
            hooks.Patch(typeof(HostGame), typeof(LeadingRole), gold, new[] { typeof(int) },
                postfix: nameof(ShareGold), done: $"hooked LeadingRole.{gold}", consequence: "players may not share one pot of gold");
        }

        // Only the host's character hears a talent pick, even when a friend picked it on their screen.
        hooks.Patch(typeof(HostGame), typeof(LeadingRole), nameof(LeadingRole.OnTalentUpgradeConfirmed), new[] { typeof(int), typeof(int) },
            prefix: nameof(BuyTalentForSeat), done: "hooked LeadingRole.OnTalentUpgradeConfirmed",
            consequence: "a talent a friend picks goes to the host's character");
        hooks.Patch(typeof(HostGame), typeof(LeadingRole), nameof(LeadingRole.OnTalentLevelReverted), new[] { typeof(int), typeof(int) },
            prefix: nameof(RevertTalentForSeat), done: "hooked LeadingRole.OnTalentLevelReverted",
            consequence: "a talent a friend takes back comes off the host's character");

        // The game gives these to the character in the player's seat only, so the other players get the same.
        hooks.Patch(typeof(HostGame), typeof(SurvivalResultsManager), nameof(SurvivalResultsManager.OnBuySurvivalPlan), new[] { typeof(int) },
            prefix: nameof(NotePlanPoints), postfix: nameof(SharePlan), done: "hooked SurvivalResultsManager.OnBuySurvivalPlan",
            consequence: "a survival plan works only for the player who bought it");
        hooks.Patch(typeof(HostGame), typeof(TowerWaveManager), nameof(TowerWaveManager.GrantWaveKillMorale), Type.EmptyTypes,
            postfix: nameof(ShareWaveMorale), done: "hooked TowerWaveManager.GrantWaveKillMorale",
            consequence: "only the host gets morale for a wave's kills");
        hooks.Patch(typeof(HostGame), typeof(GroupAngerManager), nameof(GroupAngerManager.PlayInsomniaBuff), new[] { typeof(int) },
            postfix: nameof(ShareGroupInsomnia), done: "hooked GroupAngerManager.PlayInsomniaBuff",
            consequence: "only the host gets insomnia from an angry group");
        hooks.Patch(typeof(HostGame), typeof(LoanSharkManager), nameof(LoanSharkManager.PlayInsomniaBuff), new[] { typeof(int) },
            postfix: nameof(ShareLoanInsomnia), done: "hooked LoanSharkManager.PlayInsomniaBuff",
            consequence: "only the host gets insomnia from the loan shark");

        // After the game takes the thing away, so a look it sets on the way out is dropped with the rest.
        foreach (var remove in new[] { nameof(AgentManager.RemoveFurniture), nameof(AgentManager.RemoveBagFurniture), nameof(AgentManager.RemoveDynamicNpc) })
        {
            hooks.Patch(typeof(HostGame), typeof(AgentManager), remove, new[] { typeof(long) },
                postfix: nameof(ForgetLooks), done: $"hooked AgentManager.{remove} for looks",
                consequence: "the looks kept for things taken away stay in memory until hosting stops");
        }

        hooks.Patch(typeof(HostGame), typeof(UserComponent), nameof(UserComponent.SetMapConfigId), new[] { typeof(int), typeof(bool) },
            prefix: nameof(QuietFriendMapChange), done: "hooked UserComponent.SetMapConfigId", consequence: "a friend changing map may move the host's view");

        hooks.Patch(typeof(HostGame), typeof(LeadingRole), nameof(LeadingRole.JumpMap), new[] { typeof(int), typeof(int) },
            postfix: nameof(BringFriendsAlong), done: "hooked LeadingRole.JumpMap", consequence: "friends stay behind when the host goes to a store or home");

        foreach (var floorStep in new[] { typeof(AE_FloorMove), typeof(AE_FloorTeleport) })
        {
            hooks.Patch(typeof(HostGame), floorStep, nameof(AE_FloorMove.Run), new[] { typeof(EffectBtArgs) },
                prefix: nameof(HideFloorEvents), finalizer: nameof(PutBackFloorEvents), done: $"hooked {floorStep.Name}.Run",
                consequence: "a friend taking the stairs may move the host's camera");
        }

        hooks.Patch(typeof(HostGame), typeof(DailyLogScreen), nameof(DailyLogScreen.RA_Open), new[] { typeof(DailyLogOpen), typeof(DailyLogState), typeof(BuffState), typeof(PlayerData) },
            postfix: nameof(ShareDailyLog), done: "hooked Reducer_Web_DailySettlement.RA_Open", consequence: "friends won't see the Daily Log");
        hooks.Patch(typeof(HostGame), typeof(DailyLogScreen), nameof(DailyLogScreen.RA_Close), new[] { typeof(DailyLogClose), typeof(DailyLogState) },
            prefix: nameof(ShareDailyLogClosed), done: "hooked Reducer_Web_DailySettlement.RA_Close", consequence: "the Daily Log may stay open on friends' screens");

        hooks.Patch(typeof(HostGame), typeof(DailyLogScreen), nameof(DailyLogScreen.RA_Open), new[] { typeof(DailyLogOpen), typeof(DailyLogState), typeof(BuffState), typeof(PlayerData) },
            prefix: nameof(StartDayEnd), finalizer: nameof(EndDayEnd), done: "marked the Daily Log as a pause for everyone",
            consequence: "with friends playing, the Daily Log won't stop the world");
        hooks.Patch(typeof(HostGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnPause), new[] { typeof(string) },
            prefix: nameof(KeepWorldGoing), done: "hooked BattleLogicWorld.OnPause",
            consequence: "a screen the host or a friend opens freezes every player until it closes");
        hooks.Patch(typeof(HostGame), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnPauseByEvent), Type.EmptyTypes,
            prefix: nameof(KeepWorldGoing), done: "hooked BattleLogicWorld.OnPauseByEvent",
            consequence: "a screen the host or a friend opens freezes every player until it closes");

        hooks.Patch(typeof(HostGame), typeof(ActionManager), StartCheck, new[] { typeof(AgentActionSource), typeof(AgentAction) },
            postfix: nameof(WaitForBusyFurniture), done: $"hooked ActionManager.{StartCheck}",
            consequence: "two players can use the same furniture at once, and one of their queues may stop");
        hooks.Patch(typeof(HostGame), typeof(ActionManager), nameof(ActionManager.RemoveParentList), new[] { typeof(long), typeof(long), typeof(bool) },
            prefix: nameof(StopWaitingOnCancel), done: "hooked ActionManager.RemoveParentList",
            consequence: "a player who cancels a wait for furniture won't hear about the next wait for it");
        hooks.Patch(typeof(HostGame), typeof(ActionManager), nameof(ActionManager.PushItemActionMarks), new[] { typeof(AgentActionSource), typeof(bool) },
            prefix: nameof(SendMarksForEachPlayer), done: "hooked ActionManager.PushItemActionMarks",
            consequence: "the marks on items a player queued may stay after the action is done, or not show");
        hooks.Patch(typeof(HostGame), typeof(ActionManager), nameof(ActionManager.SyncActionList), new[] { typeof(AgentActionSource) },
            prefix: nameof(SkipResendWhileWaiting), done: "hooked ActionManager.SyncActionList",
            consequence: "a player waiting for furniture gets the same queue sent again and again until the wait ends");
    }

    /// <summary>
    /// Hooks every step that opens a screen or a story popup. These run for every character, so they only go in once
    /// someone hosts, and then stay in.
    /// </summary>
    private static void WatchSteps(Action<string> log)
    {
        if (_isWatchingSteps || _hooks == null) return;

        _isWatchingSteps = true;

        var hooked = 0;

        foreach (var step in FriendScreens.Hooks)
        {
            var name = $"{step.Class}.{step.Method}";

            if (_hooks.Patch(StepMethod(step), name, typeof(HostGame), prefix: nameof(KeepFriendScreensOff),
                    consequence: "a friend using it opens its screen on the host's game and gets stuck there")) hooked++;
        }

        log($"hooked {hooked} of {FriendScreens.Hooks.Count} steps that open a screen or a story popup");
    }

    /// <summary>The game method for a step: the one with that name whose first parameter is the step's arguments.</summary>
    private static MethodBase? StepMethod(StepHook step)
    {
        if (typeof(AE_OpenBag).Assembly.GetType($"{typeof(AE_OpenBag).Namespace}.{step.Class}") is not { } type) return null;

        return AccessTools.FirstMethod(type, method => method.Name == step.Method && method.GetParameters() is [{ } first, ..] && first.ParameterType == typeof(EffectBtArgs));
    }

    /// <summary>
    /// Starts hosting in the loaded run, or returns null when no run is loaded. <paramref name="tell"/> shows the host a
    /// title and a line, and <paramref name="players"/> tells other mods who joined and passes on their messages.
    /// </summary>
    public static HostGame? Start(Action<string> log, Action<string, string> tell, PlayerLink players)
    {
        if (Game.World?._AgentManager is not { } agents || agents.GetLeadingRole() == null) return null;

        Bodies.Use(agents);
        WatchSteps(log);
        WorldWatch.Start(log);
        GroundWatch.Start(log);
        SlotWatch.Start();
        _hosting = new HostGame(log, tell, players, Game.WorldPointer);

        return _hosting;
    }

    /// <summary>False once the run hosting started in is gone: loaded over, quit, or left on a trip.</summary>
    public bool IsCurrent => Game.WorldPointer == _world;

    public void Stop()
    {
        StopSharingScreens();
        ShowRelay.Sink = null;
        OtherPlayers.Clear();

        if (_hosting != this) return;

        WorldWatch.Stop();
        GroundWatch.Stop();
        SlotWatch.Stop();
        _hosting = null;
    }

    /// <summary>Sends what changed since last frame to every friend who has the save. Call it once a frame.</summary>
    public void Frame(HostSession session, double now)
    {
        var isSending = session.AnyoneHasSave;

        ShowRelay.Sink = isSending ? _addShow : null;
        ShareScreensWhileSending(isSending);
        LetGoOfFriends();
        GoWhereAsked();
        BringFriends();
        ReportOthers(session, now);
        WorldWatch.Frame(session);
        GroundWatch.Frame(session);
        SlotWatch.Frame(session);
        TakeAwayDead(now);

        if (!isSending)
        {
            _shows.Clear();
            _notices.Clear();
            _logChanges.Clear();
            return;
        }

        session.SharesScreens = _bus != null;
        SendScreens(session);
        SendNotices(session);
        SendDailyLog(session);

        if (_shows.Count > 0)
        {
            // Cleared even when the send throws, or the same shows would go out again with the next frame's.
            try
            {
                session.ToEveryone(new Shows(session.HostMs(now), _shows), isReliable: true);
            }
            finally
            {
                _shows.Clear();
            }
        }

        if (now < _nextPoses) return;

        _nextPoses = Math.Max(_nextPoses + PoseFilter.SendEverySeconds, now);

        if (now >= _nextZombies)
        {
            _nextZombies = now + ZombiesEvery;
            FindMovers();
            SendZombies(session);
        }

        ReadPoses();
        _picked.Clear();
        _filter.Pick(_poses, now, _picked);

        if (_picked.Count > 0) session.ToEveryone(new Poses(session.HostMs(now), _picked), isReliable: false);
    }

    public IEnumerable<string> KnownNames()
    {
        try
        {
            if (Game.World?._AgentManager is { } agents) Bodies.Use(agents);

            return Bodies.Names.Keys.Concat(KeptCharacters.KeptNames).ToList();
        }
        catch (Exception ex)
        {
            _log($"Couldn't read the names of friends who played before: {ex.Message}");

            return Array.Empty<string>();
        }
    }

    public long? BodyFor(ulong player, string name)
    {
        try
        {
            return BodyFor(name);
        }
        catch (Exception ex)
        {
            _log($"Couldn't make a character for {name}: {ex}");

            return null;
        }
    }

    public byte[]? Save() => Saves.HostSave(_log);

    public IReadOnlyList<Message> NotInSave() => GroundWatch.NotInSave();

    public byte[]? BodySave(long body)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager?.GetAgent(body) is not { } agent) return null;

            var save = new AgentSave();

            agent.SaveGame(save);

            return MemoryPackToolsExpand.SerializeObject<AgentSave>(save)?.AsSpan().ToArray();
        }
        catch (Exception ex)
        {
            _log($"Couldn't save character {body}: {ex}");

            return null;
        }
    }

    public TimeOfDay? Time()
    {
        try
        {
            if (!IsCurrent || Game.World is not { } world || world._GameTimeManager?.Timer is not { } timer) return null;

            var weather = world._WeatherManager?.GetWeatherConfigId() ?? 0;

            if (timer.TryCast<CountUpTimer>() is { } clock) return new TimeOfDay(clock.GetDay(), clock.GetTime(), weather);

            // Before the disaster the game counts down to it instead.
            if (timer.TryCast<CountDownTimer>() is { } countdown)
            {
                return new TimeOfDay(0, 0, weather, new Countdown(countdown._RemainTime_k__BackingField, countdown._TotalTime_k__BackingField));
            }

            return null;
        }
        catch (Exception ex)
        {
            StatusFailed("the time of day", ex);

            return null;
        }
    }

    public IReadOnlyList<Need>? Needs(long body)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager?.GetAgent(body) is not { } agent) return null;

            return NeedBars.Read(agent);
        }
        catch (Exception ex)
        {
            StatusFailed($"character {body}'s needs", ex);

            return null;
        }
    }

    public GameSpeed? Speed()
    {
        try
        {
            if (!IsCurrent || Game.World is not { } world || world._GameTimeManager is not { } time) return null;

            return Game.SpeedOf(world, time);
        }
        catch (Exception ex)
        {
            StatusFailed("the game's speed", ex);

            return null;
        }
    }

    public void ChangeSpeed(int level)
    {
        try
        {
            if (IsCurrent && Game.World?._GameTimeManager is { } time) time.ChangeGameSpeed(level);
            else _log($"Couldn't change the speed to {level} for a friend: the world isn't loaded");
        }
        catch (Exception ex)
        {
            _log($"Couldn't change the speed to {level} for a friend: {ex}");
        }
    }

    /// <summary>Starts a trip or the way home a friend asked for. True when it did, and the world is closing.</summary>
    public bool Depart() => _bus?.Depart() == true;

    public void StartedShowingScreens(long body) => _bus?.FillScreens(body);

    public void Asked(long body, IReadOnlyList<BusCall> questions) => _bus?.Asked(body, questions);

    public void RunCalls(long body, IReadOnlyList<BusCall> calls)
    {
        if (_bus is { } bus)
        {
            bus.RunCalls(body, calls);

            return;
        }

        _log($"Screens aren't shared, so {calls.Count} calls from character {body} were skipped");
    }

    /// <summary>Shares the host's screens while someone has the save and the setting is on, and stops otherwise.</summary>
    private void ShareScreensWhileSending(bool isSending)
    {
        var shouldShare = isSending && SharesScreens && IsCurrent;

        if (!shouldShare)
        {
            StopSharingScreens();

            return;
        }

        if (_bus != null || _isBusBroken) return;

        try
        {
            _bus = HostBus.Start(_log);
        }
        catch (Exception ex)
        {
            // Trying again every frame would fail the same way.
            _log($"Starting to share the host's screens failed: {ex}");
            _bus = null;
        }

        _isBusBroken = _bus == null;

        if (_isBusBroken) _log("Screens can't be shared, so friends' screens stay off the host as before");
    }

    private void StopSharingScreens()
    {
        if (_bus is not { } bus) return;

        // Gone either way, so a stop that fails isn't tried again every frame, and the end of hosting still runs.
        _bus = null;

        try
        {
            bus.Stop();
        }
        catch (Exception ex)
        {
            _log($"Couldn't stop sharing the host's screens: {ex}");
        }
    }

    /// <summary>Sends each friend what the host's screens did. When that fails, the moves and shows after it still go.</summary>
    private void SendScreens(HostSession session)
    {
        try
        {
            _bus?.Frame(session);
        }
        catch (Exception ex)
        {
            _screenFailures.Note("send friends what the host's screens did", ex);
        }
    }

    public void RunOrder(long body, Order order)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager is not { } agents) return;

            if (agents.GetAgent(body)?.TryCast<LeadingRole>() is not { } role)
            {
                _log($"Character {body} is gone, so its order was skipped");
                return;
            }

            Bodies.Use(agents);

            // The game gives orders to "the player", so the friend's character sits in that seat while it gets one.
            HostBus.RunAsFriend(body, () => Give(role, order));
        }
        catch (Exception ex)
        {
            _log($"Couldn't give character {body} the order {order}: {ex}");
        }
    }

    public void Joined(long body) => _players.Joined(body);

    public void HeardMod(long body, ModMessage message) => _players.Heard(body, message);

    /// <summary>A friend who left stops what their character had queued, so it doesn't carry on without them.</summary>
    public void Left(long body)
    {
        _inUse.Remove(body);
        _travel.Settled(body);
        _players.Left(body);
        // Clearing the queue doesn't go through the cancel hook, so the wait for furniture has to be dropped here.
        _turns.Left(body);
        RunOrder(body, new ClearQueued());
        StopCurrentAction(body);
    }

    /// <summary>
    /// Clearing the queue leaves the action the character is doing now. Looking in a shelf or a shop has no end of its
    /// own and only stops when its window closes, so a friend who left with one open would keep it in use for good, and
    /// everyone else who clicked it would wait. This stops it the way closing the window does. An action with a set
    /// length, like a craft or a cook, ends by itself, so it is left to finish.
    /// </summary>
    private void StopCurrentAction(long body)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager?.GetAgent(body)?.TryCast<LeadingRole>() is not { } role) return;
            if (role.GetAgentComponent<ActionComponent>() is not { } action || ActionOf(action) == IntPtr.Zero) return;

            if (Game.World?._ActionManager is not { } actions || !actions.IsCurrentActionSafeToForceBreak(body)) return;

            var target = action._TargetId_k__BackingField;

            role.CloseBtBagIfIdle();
            _log($"Character {body} stopped what it was doing on {target}, since its player left");
        }
        catch (Exception ex)
        {
            _log($"Couldn't stop what character {body} was doing after its player left: {ex.Message}");
        }
    }

    /// <summary>
    /// A dead friend's character stops its queue and lets go of any furniture at once, and leaves the world a few
    /// seconds later. The game never removes a dead player character, so it would stand there for the rest of the run.
    /// The friend keeps their name, so joining again makes them a new character.
    /// </summary>
    private void TakeAwayDead(double now)
    {
        foreach (var body in _justDied)
        {
            _inUse.Remove(body);
            _travel.Settled(body);
            _turns.Left(body);
            RunOrder(body, new ClearQueued());
            _dead.Died(body, now);
        }

        _justDied.Clear();

        foreach (var body in _dead.Due(now))
        {
            try
            {
                if (!Bodies.Remove(body))
                {
                    _log($"Character {body} wasn't taken out of the world, since it is no dead friend's character now");
                    continue;
                }

                _movers.Remove(body);
                _bus?.AgentGone(body);
                WorldWatch.TookAwayCharacter(body);
            }
            catch (Exception ex)
            {
                _hooks?.Fail(RemovingDead, ex);
            }
        }
    }

    private long? BodyFor(string name)
    {
        if (!IsCurrent || Game.World is not { } world || world._AgentManager is not { } agents) return null;

        Bodies.Use(agents);
        Packages.DropGone(agents, Bodies.SavedPlayer);

        var played = Bodies.Named(name) ?? 0;
        var pick = CharacterPicks.For(hasPlayed: played != 0, isInUse: _inUse.Contains(played), isAlive: IsAlive(agents, played));

        if (pick == CharacterPick.Same)
        {
            _inUse.Add(played);
            // The host may have gone somewhere else since. The next frame brings the character there.
            _travel.HostArrived([played]);
            Packages.DropGone(agents, played);
            GiveHostGold(agents, played);
            _log($"{name} gets back character {played}");

            return played;
        }

        var you = agents.GetLeadingRole();
        var yourMove = you?._transformComponent;
        var time = world._GameTimeManager;

        if (you == null || yourMove == null || time == null) return null;

        var map = Game.MapOf(you);

        if (map <= 0)
        {
            _log("Couldn't tell which map the host is on, so no character was made");

            return null;
        }

        var spot = yourMove.Position;
        var facing = yourMove.Rotation;
        var birth = Beside(spot, facing);
        var restored = pick == CharacterPick.FromSave ? KeptCharacters.Restore(agents, name, map, birth, facing, time.WorldStateType) : null;
        var made = restored ?? Bodies.Create(agents, Characters.FriendFor(you.AgentConfigId), map, birth, facing, time.WorldStateType);

        if (made == null) return null;

        Bodies.Name(name, made.InstanceId);
        _inUse.Add(made.InstanceId);
        Packages.DropGone(agents, made.InstanceId);
        GiveHostGold(agents, made.InstanceId);

        if (restored == null) _log($"Made character {made.InstanceId} for {name} on map {map}");

        return made.InstanceId;
    }

    /// <summary>
    /// Everyone spends from the host's gold, so a friend's character starts with the host's total, whatever it had
    /// before. This is set before the character is saved and sent, so the friend's screen starts with it too.
    /// </summary>
    private static void GiveHostGold(AgentManager agents, long friend)
    {
        var hosts = agents.GetAgent(Bodies.SavedPlayer)?.GetAgentComponent<UserComponent>();
        var friends = agents.GetAgent(friend)?.GetAgentComponent<UserComponent>();

        if (hosts != null && friends != null) friends.SetMoney(hosts.Money);
    }

    /// <summary>These are read every second, so most failures are only counted.</summary>
    private void StatusFailed(string what, Exception ex) => _statusFailures.Note($"read {what} to send", ex);

    /// <summary>Tells mods like Time Control how many friends are in, and whether any of them is doing something.</summary>
    private void ReportOthers(HostSession session, double now)
    {
        if (now >= _nextBusy)
        {
            _nextBusy = now + BusyEvery;
            _isAnyBusy = IsAnyFriendBusy(session);
        }

        OtherPlayers.Report(session.Friends.Count, isGuest: false, _isAnyBusy);
    }

    private bool IsAnyFriendBusy(HostSession session)
    {
        try
        {
            if (!IsCurrent || Game.World?._ActionManager is not { } actions) return false;

            foreach (var friend in session.Friends)
            {
                if (friend.HasSave && actions.HasManualActionInQueue(friend.Body)) return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            StatusFailed("whether friends are doing something", ex);

            return false;
        }
    }

    /// <summary>
    /// A friend's character whose screen was skipped still waits for that screen to close, so it is let go a frame
    /// later, the way closing the screen lets the host's character go.
    /// </summary>
    private void LetGoOfFriends()
    {
        if (_held.Count == 0) return;

        try
        {
            if (IsCurrent && Game.World?._AgentManager is { } agents)
            {
                foreach (var held in _held) LetGo(agents, held);
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't let a friend's character go after skipping a screen: {ex}");
        }
        finally
        {
            _held.Clear();
        }
    }

    private static void LetGo(AgentManager agents, Held held)
    {
        if (agents.GetAgent(held.Body)?.TryCast<LeadingRole>() is not { } role) return;

        var action = role.GetAgentComponent<ActionComponent>();

        // Anything the friend started since then is left alone.
        if (action == null || ActionOf(action) != held.Action || action._TargetId_k__BackingField != held.Target) return;

        role.CloseBtBag();
    }

    private static IntPtr ActionOf(ActionComponent action) => action._ActionConfig_k__BackingField?.Pointer ?? IntPtr.Zero;

    /// <summary>Remembers a friend's character to let go next frame, with the action it is doing now.</summary>
    private void Hold(long body)
    {
        if (Game.World?._AgentManager?.GetAgent(body)?.TryCast<LeadingRole>()?.GetAgentComponent<ActionComponent>() is not { } action) return;

        _held.Add(new Held(body, ActionOf(action), action._TargetId_k__BackingField));
    }

    private void Skip(long body, HostOnlyStep step)
    {
        if (FriendScreens.NoticeFor(step) is { } notice) _notices.Add((body, notice));
        if (step == HostOnlyStep.Screen) Hold(body);
    }

    private void SendNotices(HostSession session)
    {
        foreach (var (body, notice) in _notices) session.ToFriend(body, new Notice(notice));

        _notices.Clear();
    }

    private void SendDailyLog(HostSession session)
    {
        foreach (var change in _logChanges) session.ToEveryone(change, isReliable: true);

        _logChanges.Clear();
    }

    private static DailyLog DailyLogFrom(DailyLogOpen open) => new(
        open.Day,
        open.HistoryMaxDay,
        open.MoraleBeforeConvert,
        open.MaxMorale,
        open.DailyPoints,
        open.DayDescriptionLog ?? "",
        IntsOf(open.Points),
        open.WishCompletedCount,
        IntsOf(open.SurvivalPlanIds),
        open.CampContributors ?? "",
        open.AllyContributors ?? "");

    private static int[] IntsOf(Il2CppStructArray<int>? values)
    {
        if (values == null) return Array.Empty<int>();

        var copy = new int[values.Length];

        for (var i = 0; i < copy.Length; i++) copy[i] = values[i];

        return copy;
    }

    private static int[] IntsOf(GameInts? values)
    {
        if (values == null) return Array.Empty<int>();

        var copy = new int[values.Count];

        for (var i = 0; i < copy.Length; i++) copy[i] = values[i];

        return copy;
    }

    private static HostOnlyStep StepOf(MethodBase hooked)
    {
        if (StepsByMethod.TryGetValue(hooked, out var step)) return step;

        step = FriendScreens.StepFor(hooked.DeclaringType?.Name);
        StepsByMethod[hooked] = step;

        return step;
    }

    private static bool IsAlive(AgentManager agents, long id) =>
        id != 0 && agents.GetAgent(id)?.TryCast<LeadingRole>() is { } role && !role.IsDead;

    private void Give(LeadingRole role, Order order)
    {
        var actions = role.GetAgentComponent<ActionCacheComponent>();

        switch (order)
        {
            case QueueAction queue when actions != null:
                Queue(role, actions, queue);
                break;

            case StartQueued when actions != null:
                actions.DoActionCache(ActionSourceType.ManualCreate);
                break;

            case ClearQueued when actions != null:
                actions.ClearActionCache();
                break;

            case GoToMap go when IsMap(go.Map):
                Go(role, go.Map);
                break;

            case GoToMap go:
                _log($"Map {go.Map} doesn't exist, so character {role.InstanceId} stayed put");
                break;

            case PlanMove move:
                MovePlans.Plan(move.Furniture, move.Node, move.IsTurned);
                break;

            case PlanInstall install:
                MovePlans.PlanInstall(install.Package, install.Node, install.IsTurned);
                break;

            case BuySlots buy:
                SlotWatch.Buy(buy.Nodes);
                break;

            default:
                _log($"Character {role.InstanceId} has no action queue, so {order} was skipped");
                break;
        }
    }

    private void Queue(LeadingRole role, ActionCacheComponent actions, QueueAction queue)
    {
        var target = queue.BagItem > 0 ? InBag(role.InstanceId, queue.BagItem) : queue.Target;

        if (target is not { } on)
        {
            _log($"Character {role.InstanceId} has no item {queue.BagItem} in their bag, so action {queue.ActionId} was skipped");
            return;
        }

        actions._PendingClickedFuncId_k__BackingField = queue.Func;
        actions.AddAction(queue.ActionId, on, Game.SpotOf(queue.Spot), Game.FacingOf(queue.Spot), queue.JumpMap, 0,
            queue.Stairs.Furniture, new Vector3(queue.Stairs.GoalX, queue.Stairs.GoalY, queue.Stairs.GoalZ), queue.Stairs.GoalFloor);
    }

    /// <summary>An item of this kind in the character's bag, one that no queued action uses yet when there is a choice.</summary>
    private static long? InBag(long body, int kind)
    {
        if (Game.World is not { _ItemManager: { } items, _ActionManager: { } queued }) return null;

        var bag = items.GetItemDataList(body);
        long? used = null;

        for (var i = 0; bag != null && i < bag.Count; i++)
        {
            if (bag[i] is not { ItemCount: > 0 } item || item.ItemConfigId != kind) continue;
            if (!queued.HasActionWithTarget(body, item.InstanceId)) return item.InstanceId;

            used ??= item.InstanceId;
        }

        return used;
    }

    /// <summary>
    /// A friend goes to a map. Everyone travels together, so when the host is somewhere else, the host's character goes
    /// first and the friends follow it (see <see cref="GoWhereAsked"/>).
    /// </summary>
    private void Go(LeadingRole role, int map)
    {
        if (Game.World?._AgentManager is { } agents && agents.GetAgent(Bodies.SavedPlayer) is { } host
            && _travel.Asked(map, Game.MapOf(host), IsAlive(agents, Bodies.SavedPlayer)))
        {
            _log($"Character {role.InstanceId} is going to map {map}, so everyone goes");

            return;
        }

        Jump(role, map);
    }

    /// <summary>
    /// Sends the host's character where a friend asked to go, the way the game does when its player picks a place. Runs
    /// between the friends' orders, with the host in the player's seat.
    /// </summary>
    private void GoWhereAsked()
    {
        if (_travel.TakeAsked() is not { } map || !IsCurrent) return;

        try
        {
            EventDispatcherTools.NotifyGlobal<int>(EnumNotify_MapJump.MapJumpRequest, map);
            Game.ShowPlaceOnHud(map);
        }
        catch (Exception ex)
        {
            _log($"Couldn't go to map {map}, where a friend asked to go: {ex}");
        }
    }

    /// <summary>
    /// Brings the friends who aren't where the host is. A friend in the middle of something with a set length, like a
    /// craft or sleep, comes when it is done, the way the host's own trip waits for it. Anything else stops.
    /// </summary>
    private void BringFriends()
    {
        if (_travel.Behind.Count == 0) return;
        if (!IsCurrent || Game.World is not { _AgentManager: { } agents, _ActionManager: { } actions } || agents.GetAgent(Bodies.SavedPlayer) is not { } host) return;

        var map = Game.MapOf(host);

        foreach (var body in _travel.Behind.ToArray())
        {
            try
            {
                if (IsAlive(agents, body) && agents.GetAgent(body)?.TryCast<LeadingRole>() is { } role && !_travel.IsWithHost(Game.MapOf(role), map))
                {
                    if (!actions.IsCurrentActionSafeToForceBreak(body)) continue;

                    _turns.Left(body);
                    RunOrder(body, new ClearQueued());
                    role.CloseBtBagIfIdle();
                    Jump(role, map);
                    _log($"Character {body} went to map {map} with the host");
                }

                _travel.Settled(body);
            }
            catch (Exception ex)
            {
                // Not tried again every frame. The next trip brings them.
                _travel.Settled(body);
                _travelFailures.Note($"bring character {body} to map {map}", ex);
            }
        }
    }

    /// <summary>
    /// Puts a friend's character on <paramref name="map"/>, where the game has a traveler walk in to. The game's
    /// jump leaves the character outside the door, and the walk in after it is only for the player in the seat. A map
    /// with no such spot puts them next to the host.
    /// </summary>
    private static void Jump(LeadingRole role, int map)
    {
        JumpQuietly(role, map);

        if (role._transformComponent is not { } move) return;

        var (spot, facing) = Entrance(map) ?? HostSpot() ?? (move.Position, move.Rotation);

        move.TeleportTo(Beside(spot, facing), facing);
    }

    /// <summary>A step to the side of <paramref name="spot"/>, so characters don't stand inside each other.</summary>
    private static Vector3 Beside(Vector3 spot, Quaternion facing) => Game.Ground(spot + facing * new Vector3(FriendStartMeters, 0, 0)) ?? spot;

    private static (Vector3 Spot, Quaternion Facing)? HostSpot() =>
        Game.World?._AgentManager?.GetAgent(Bodies.SavedPlayer)?._transformComponent is { } host ? (host.Position, host.Rotation) : null;

    private static (Vector3 Spot, Quaternion Facing)? Entrance(int map)
    {
        if (GameSingleton.Existing<ConfigManager>() is not { } configs) return null;
        if (configs.Get_Config_MapPoint(map)?._PositionName_k__BackingField is not { Length: > 0 } node) return null;

        var found = configs.GetMapPositionAndeRotation(node);

        // The game gives the middle of the world for a spot it doesn't know.
        return found.Item1 == Vector3.zero ? null : (found.Item1, found.Item2);
    }

    /// <summary>The same map, or two floors of one building.</summary>
    private static bool IsSamePlace(int map, int other) => map == other || GameSingleton.Existing<ConfigManager>()?.IsSameFloorScope(map, other) == true;

    private static bool IsMap(int map) => map > 0 && GameSingleton.Existing<ConfigManager>()?._Config_MapPoint_Dict?.ContainsKey(map) == true;

    /// <summary>
    /// Every agent that moves (characters and zombies, not furniture). The game's agent list gets a new version
    /// number on every add and remove, so it is searched again only when that number changed, or a few more times when
    /// the last search missed an agent that wasn't ready yet.
    /// </summary>
    private void FindMovers()
    {
        if (Game.World?._AgentManager?.GetAllAgent() is not { } all) return;

        var version = all._version;

        if (!_agentsSearched.IsChanged(all.Pointer, version)) return;

        _isAgentMissed = false;
        _seen.Clear();
        _still.StartSearch();

        for (var i = 0; i < all.Count; i++)
        {
            try
            {
                Find(all[i]);
            }
            catch (Exception ex)
            {
                // The others are still found, and this one is tried again in a second.
                _isAgentMissed = true;
                _moverFailures.Note("read an agent to send how it moves", ex);
            }
        }

        _still.EndSearch();

        _agentsSearched.Searched(all.Pointer, version, _isAgentMissed);

        _gone.Clear();

        foreach (var id in _movers.Keys)
        {
            if (!_seen.Contains(id)) _gone.Add(id);
        }

        foreach (var id in _gone) _movers.Remove(id);
    }

    private void Find(BaseAgent? agent)
    {
        if (agent == null) return;

        var id = agent.InstanceId;

        if (_movers.ContainsKey(id))
        {
            _seen.Add(id);
            return;
        }

        // A world holds far more furniture than movers, so each piece is looked at once instead of every second.
        if (_still.IsKnown(id)) return;

        if (agent.TryCast<Furniture>() != null)
        {
            _still.Add(id);
            return;
        }

        // An agent with no transform yet may still be loading, so it is looked at again next time.
        if (agent._transformComponent is not { } move)
        {
            _isAgentMissed = true;
            return;
        }

        _movers[id] = new Mover(move, agent.GetAgentComponent<UserComponent>(), agent.TryCast<Zombie>());
        _seen.Add(id);
    }

    /// <summary>
    /// Every zombie alive, sent even when there are none, since a friend's copy only removes a zombie when a list
    /// comes without it.
    /// </summary>
    private void SendZombies(HostSession session)
    {
        _zombies.Clear();

        foreach (var (id, mover) in _movers)
        {
            if (mover.Zombie is not { } zombie) continue;

            try
            {
                var map = mover.User?._MapConfigId_k__BackingField ?? -1;
                var pose = Game.PoseOf(mover.Move.Position, mover.Move.Rotation);

                _zombies.Add(new ZombieSeen(id, zombie._ZombieTypeId_k__BackingField, map, pose, zombie._CurrentHP_k__BackingField, zombie._MaxHP_k__BackingField));
            }
            catch (Exception ex)
            {
                // Left out of this list. The next search drops a zombie that is gone.
                _zombieFailures.Note($"read zombie {id} to send", ex);
            }
        }

        session.ToEveryone(new Zombies(_zombies.ToArray()), isReliable: true);
    }

    private void ReadPoses()
    {
        _poses.Clear();

        foreach (var (id, mover) in _movers)
        {
            try
            {
                var map = mover.User?._MapConfigId_k__BackingField ?? -1;

                _poses.Add(new AgentPose(id, map, Game.PoseOf(mover.Move.Position, mover.Move.Rotation)));
            }
            catch (Exception ex)
            {
                // Left out this time. The next search drops an agent that is gone.
                _poseFailures.Note($"read where agent {id} is to send", ex);
            }
        }
    }

    private static bool IsHostingFor(long agent) => _hosting is { IsCurrent: true } && Bodies.IsMade(agent);

    /// <summary>True when <paramref name="next"/>, a player's next action, uses furniture another player is using.</summary>
    private bool MustWait(ActionManager actions, AgentActionSource source, AgentAction next)
    {
        var agent = source._AgentId_k__BackingField;

        if (Bodies.FriendCharacters.Count == 0 || !IsPlayer(agent)) return false;

        if (DoingOf(next) is not { IsWalk: false, Target: > 0 } doing || !IsFurniture(doing.Target))
        {
            _turns.NotWaiting(agent);
            return false;
        }

        FindOthersDoing(actions, agent);

        var turn = _turns.Next(agent, doing.Target, _othersDoing);

        if (turn == Turn.StartWaiting) TellWaiting(agent);

        return turn != Turn.Go;
    }

    /// <summary>
    /// An order of a player waiting for furniture was taken off the queue, by a cancel or by a new click that replaced
    /// it. When it was the order that waits, the wait is over, so a new wait for the same furniture is told again. Each
    /// one is logged, so a test shows whether a cancel reached the host.
    /// </summary>
    private void Canceled(ActionManager actions, long agent, long order)
    {
        if (!_turns.IsWaiting(agent) || actions.GetActionSource(agent) is not { } source) return;

        var waiting = source._CurrentAction_k__BackingField == null ? source._CurrentParent_k__BackingField : null;

        if (waiting?._ListId_k__BackingField != order)
        {
            _log($"Character {agent} dropped order {order} while waiting to start order {waiting?._ListId_k__BackingField}");
            return;
        }

        _turns.NotWaiting(agent);
        _log($"Character {agent} dropped order {order}, the one waiting for furniture");
    }

    private static bool IsPlayer(long agent) => agent == Bodies.SavedPlayer || Bodies.IsMade(agent);

    private static bool IsFurniture(long id) =>
        Game.World?._AgentManager?.GetAgent(id) is { } agent && (agent.TryCast<Furniture>() != null || agent.TryCast<BagFurniture>() != null);

    /// <summary>What every player but <paramref name="agent"/> is doing now and has first in their queue.</summary>
    private void FindOthersDoing(ActionManager actions, long agent)
    {
        _othersDoing.Clear();

        if (actions._AgentActionSourceDict_k__BackingField is not { } sources) return;

        AddDoing(sources, Bodies.SavedPlayer, agent);

        foreach (var friend in Bodies.FriendCharacters) AddDoing(sources, friend, agent);
    }

    private void AddDoing(ActionSources sources, long player, long agent)
    {
        if (player == agent || !sources.ContainsKey(player) || sources[player] is not { } source) return;

        var queue = source._ActionList_k__BackingField;
        var next = queue is { Count: > 0 } ? DoingOf(queue[0]) : null;

        _othersDoing.Add(new PlayerDoing(player, DoingOf(source._CurrentAction_k__BackingField), next));
    }

    private static CharacterAction? DoingOf(AgentAction? action) =>
        action == null ? null : new CharacterAction(action._TargetId_k__BackingField, IsWalk(action._ActionId_k__BackingField));

    private static bool IsWalk(int actionId) =>
        GameSingleton.Existing<ConfigManager>()?.Get_Config_Action(actionId)?._ActionType_k__BackingField == WalkActionType;

    /// <summary>The friend's copy runs none of the world's rules, so nothing there would tell the friend.</summary>
    private static void TellDied(long agent)
    {
        if (!IsHostingFor(agent)) return;

        _hosting!._notices.Add((agent, NoticeKind.CharacterDied));
        _hosting._justDied.Add(agent);
    }

    /// <summary>Tells every friend once why the world stopped: the game ends a run by holding the world still.</summary>
    private void TellRunOver()
    {
        if (_isRunOverTold) return;

        _isRunOverTold = true;

        foreach (var body in _inUse) _notices.Add((body, NoticeKind.RunOver));
    }

    private void TellWaiting(long agent)
    {
        if (Bodies.IsMade(agent))
        {
            _notices.Add((agent, NoticeKind.WaitingForTurn));
            return;
        }

        _tell(Text.Say(Texts.Friend.WaitingForTurn),
            Text.Say(Texts.Host.FriendUsingIt));
    }

    // ---- Hooks ----

    /// <summary>
    /// A step that opens a screen or a story popup only knows one player, so it would open on the host's screen when a
    /// friend's character runs it. It is skipped as if it had worked, and the friend hears why.
    /// </summary>
    private static bool KeepFriendScreensOff(EffectBtArgs __0, MethodBase __originalMethod, ref bool __result)
    {
        if (_hosting == null || __0 == null) return true;

        try
        {
            var owner = __0._OwnerId_k__BackingField;

            // A friend whose copy shows the host's screens gets the screen there, and their character waits for it there.
            if (!IsHostingFor(owner) || HostBus.SharesWith(owner)) return true;

            var step = StepOf(__originalMethod);

            if (step == HostOnlyStep.None) return true;

            _hosting.Skip(owner, step);
            __result = true;

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SkippingFriendScreens, ex);

            return true;
        }
    }

    /// <summary>
    /// The game lets two characters use the same furniture at once, and one of their queues stops. When a player's next
    /// action uses furniture another player is using, the character waits instead: the action stays first in its queue
    /// and is checked again after the pause the game always takes between two actions.
    /// </summary>
    private static void WaitForBusyFurniture(ActionManager __instance, AgentActionSource __0, AgentAction __1, ref bool __result)
    {
        if (__result || _hosting is not { IsCurrent: true } hosting || __0 == null || __1 == null) return;

        try
        {
            if (!hosting.MustWait(__instance, __0, __1)) return;

            __0._IsWaitingInterval_k__BackingField = true;
            __0._ActionIntervalTimer_k__BackingField = 0;
            __result = true;
            hosting._waitingSync.Waited(__0._AgentId_k__BackingField);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(WaitingForFurniture, ex);
        }
    }

    private static void StopWaitingOnCancel(ActionManager __instance, long __0, long __1)
    {
        if (_hosting is not { IsCurrent: true } hosting || __instance == null) return;

        try
        {
            hosting.Canceled(__instance, __0, __1);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(CancelingWait, ex);
        }
    }

    /// <summary>Marks for a different character than last time are sent even when they match the last ones sent.</summary>
    private static void SendMarksForEachPlayer(AgentActionSource __0, ref bool __1)
    {
        if (_hosting is not { IsCurrent: true } || __0 == null) return;

        if (Marked.IsOtherThan(__0._AgentId_k__BackingField)) __1 = true;
    }

    /// <summary>Gives every other player the gold this character has now.</summary>
    private static void ShareGold(LeadingRole __instance)
    {
        if (_hosting is not { IsCurrent: true }) return;

        try
        {
            if (__instance.GetAgentComponent<UserComponent>() is not { } user) return;

            var total = user.Money;

            Wallet.Spread(__instance.InstanceId, [Bodies.SavedPlayer, .. Bodies.FriendCharacters], player => SetGold(player, total));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingGold, ex);
        }
    }

    /// <summary>
    /// GmSetGold tells a screen only when the total changed, and with screens shared its hook sends that to this player's
    /// screen alone. It leaves the run's gold record alone, since the change being shared was already counted there.
    /// </summary>
    private static void SetGold(long player, int total) => Game.World?._AgentManager?.GetAgent(player)?.TryCast<LeadingRole>()?.GmSetGold(total);

    private static bool BuyTalentForSeat(LeadingRole __instance, int __0, int __1) =>
        !SendTalentToSeat(__instance, seat => seat.OnTalentUpgradeConfirmed(__0, __1));

    private static bool RevertTalentForSeat(LeadingRole __instance, int __0, int __1) =>
        !SendTalentToSeat(__instance, seat => seat.OnTalentLevelReverted(__0, __1));

    /// <summary>
    /// The talent screen tells only the host's character, so a friend's pick would change the host's talents. When a
    /// friend's character sits in the player's seat, the same call goes to that character instead. True when it did,
    /// so the host's character skips it.
    /// </summary>
    private static bool SendTalentToSeat(LeadingRole heard, Action<LeadingRole> change)
    {
        if (_hosting is not { IsCurrent: true } || heard == null) return false;

        LeadingRole? seat;

        try
        {
            var seated = Bodies.Seat;

            if (TalentTargets.For(heard.InstanceId, seated, Bodies.IsMade(seated)) is not { } target) return false;

            seat = Game.World?._AgentManager?.GetAgent(target)?.TryCast<LeadingRole>();
        }
        catch (Exception ex)
        {
            _hooks?.Fail(GivingTalent, ex);

            return false;
        }

        if (seat == null) return false;

        try
        {
            change(seat);
        }
        catch (Exception ex)
        {
            // The friend picked it, so the host's character still skips it.
            _hooks?.Fail(GivingTalent, ex);
        }

        return true;
    }

    /// <summary>The seat and the points before a plan buy, so the postfix can tell whether it went through.</summary>
    private static void NotePlanPoints(SurvivalResultsManager __instance, int __0, out PlanBuy? __state)
    {
        __state = null;

        if (_hosting is not { IsCurrent: true } || Bodies.FriendCharacters.Count == 0 || __instance == null) return;

        try
        {
            var seat = Bodies.Seat;

            __state = new PlanBuy(seat, __instance._SurvivalPoint_k__BackingField, PlanningOf(seat)?.HasActivated(__0) == true);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingPlan, ex);
        }
    }

    /// <summary>
    /// The game puts a bought plan's buff on the character in the player's seat only. Every other living player gets
    /// the same buff. A buy shows as points spent, or the plan turning on for a free one.
    /// </summary>
    private static void SharePlan(SurvivalResultsManager __instance, int __0, PlanBuy? __state)
    {
        if (__state == null || __instance == null) return;

        try
        {
            var isBought = __instance._SurvivalPoint_k__BackingField < __state.Points
                || (!__state.WasActive && PlanningOf(__state.Seat)?.HasActivated(__0) == true);

            if (!isBought) return;

            Plans.Repeat(__state.Seat, Players(), player => AsLivingPlayer(player, role => GivePlan(role, __0)));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingPlan, ex);
        }
    }

    private static void GivePlan(LeadingRole role, int plan)
    {
        if (role.GetAgentComponent<SurvivalPlanningComponent>() is not { } planning || role.GetAgentComponent<BuffComponent>() is not { } buffs) return;

        planning.AddBuff(buffs, plan);
    }

    private static SurvivalPlanningComponent? PlanningOf(long character) =>
        Game.World?._AgentManager?.GetAgent(character)?.GetAgentComponent<SurvivalPlanningComponent>();

    /// <summary>
    /// The game gives wave morale to the character in the player's seat, and only when that character has the talent
    /// for it. Running it again with each other player in the seat checks each one's own talent.
    /// </summary>
    private static void ShareWaveMorale(TowerWaveManager __instance)
    {
        if (_hosting is not { IsCurrent: true } || Bodies.FriendCharacters.Count == 0 || __instance == null) return;

        try
        {
            WaveMorale.Repeat(Bodies.Seat, Players(), player => AsLivingPlayer(player, _ => __instance.GrantWaveKillMorale()));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingWaveMorale, ex);
        }
    }

    private static void ShareGroupInsomnia(GroupAngerManager __instance, int __0)
    {
        if (_hosting is not { IsCurrent: true } || Bodies.FriendCharacters.Count == 0 || __instance == null) return;

        try
        {
            Insomnia.Repeat(Bodies.Seat, Players(), player => AsLivingPlayer(player, _ => __instance.PlayInsomniaBuff(__0)));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingInsomnia, ex);
        }
    }

    private static void ShareLoanInsomnia(LoanSharkManager __instance, int __0)
    {
        if (_hosting is not { IsCurrent: true } || Bodies.FriendCharacters.Count == 0 || __instance == null) return;

        try
        {
            Insomnia.Repeat(Bodies.Seat, Players(), player => AsLivingPlayer(player, _ => __instance.PlayInsomniaBuff(__0)));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingInsomnia, ex);
        }
    }

    private static long[] Players() => [Bodies.SavedPlayer, .. Bodies.FriendCharacters];

    /// <summary>Runs <paramref name="run"/> with <paramref name="player"/> in the player's seat, unless that character is dead or gone.</summary>
    private static void AsLivingPlayer(long player, Action<LeadingRole> run)
    {
        if (Game.World?._AgentManager is not { } agents || !IsAlive(agents, player)) return;
        if (agents.GetAgent(player)?.TryCast<LeadingRole>() is not { } role) return;

        HostBus.RunAs(player, () => run(role));
    }

    /// <summary>
    /// The game resends a character's queue after each look at its next action. Right after a wait for furniture the
    /// queue is the same as last time, so that resend is skipped. A real change to the queue resends it by itself.
    /// </summary>
    private static bool SkipResendWhileWaiting(AgentActionSource __0)
    {
        if (_hosting is not { IsCurrent: true } hosting || __0 == null) return true;

        try
        {
            return !hosting._waitingSync.IsSkipped(__0._AgentId_k__BackingField);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SkippingResend, ex);

            return true;
        }
    }

    private static void ForgetLooks(long __0)
    {
        if (_hosting is not { IsCurrent: true } hosting) return;

        try
        {
            hosting._bus?.AgentGone(__0);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(ForgettingLooks, ex);
        }
    }

    private static void ShareDailyLog(DailyLogOpen __0)
    {
        if (_hosting is not { IsCurrent: true } hosting || __0 == null) return;

        try
        {
            hosting._logChanges.Add(DailyLogFrom(__0));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SharingDailyLog, ex);
        }
    }

    private static void ShareDailyLogClosed()
    {
        if (_hosting is { IsCurrent: true } hosting) hosting._logChanges.Add(new DailyLogClosed());
    }

    private static void StartDayEnd() => _isDayEnding = true;

    private static void EndDayEnd() => _isDayEnding = false;

    /// <summary>
    /// Skips the world's pause while friends play, unless every player sees what paused it (see <see cref="WorldPause"/>).
    /// The screen's close still tries to start the world again, which does nothing when it never stopped.
    /// </summary>
    private static bool KeepWorldGoing()
    {
        try
        {
            if (_hosting is not { IsCurrent: true } hosting) return true;

            var isRunOver = GameSingleton.Existing<BattleMain>()?.IsGameOver == true;

            if (isRunOver) hosting.TellRunOver();

            return WorldPause.Allows(hasFriends: hosting._inUse.Count > 0, isDayEnding: _isDayEnding, isRunOver: isRunOver);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(KeepingWorldGoing, ex);

            return true;
        }
    }

    /// <summary>
    /// A friend's character changing map tells the game "the player changed map", which moves the host's view. The map
    /// is set without telling anyone.
    /// </summary>
    private static bool QuietFriendMapChange(UserComponent __instance, int __0, bool __1)
    {
        if (!__1 || _hosting == null) return true;

        try
        {
            if (!IsHostingFor(__instance._ownerInstanceId_k__BackingField)) return true;

            if (__0 > 0) __instance._MapConfigId_k__BackingField = __0;

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(QuietingMapChange, ex);

            return true;
        }
    }

    /// <summary>
    /// The game moved a character to another map. When it was the host's, friends come along from the next frame on,
    /// once the game is done with the jump.
    /// </summary>
    private static void BringFriendsAlong(LeadingRole __instance)
    {
        if (_hosting is not { IsCurrent: true } hosting) return;

        try
        {
            if (__instance.InstanceId == Bodies.SavedPlayer) hosting._travel.HostArrived(hosting._inUse);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(BringingFriends, ex);
        }
    }

    /// <summary>
    /// A friend's character taking the stairs runs the same steps as the host's: they move the camera and tell the game
    /// the player's floor changed. Nobody hears those two events while the friend's step runs.
    /// </summary>
    private static void HideFloorEvents(EffectBtArgs __0, out HiddenEvents? __state)
    {
        __state = null;

        if (_hosting == null) return;

        try
        {
            if (__0 == null || !IsHostingFor(__0._OwnerId_k__BackingField)) return;
            if (GameSingleton.Existing<EventDispatcher>() is not { source_0: { } events } dispatcher) return;

            __state = new HiddenEvents(dispatcher, events, Take(events, (int)EnumNotify_Camera.SetCameraMode), Take(events, (int)EnumNotify_MapJump.FloorChanged));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(HidingFloorEvents, ex);
        }
    }

    private static void PutBackFloorEvents(HiddenEvents? __state)
    {
        if (__state == null) return;

        try
        {
            PutBack(__state, (int)EnumNotify_Camera.SetCameraMode, __state.Camera);
            PutBack(__state, (int)EnumNotify_MapJump.FloorChanged, __state.Floor);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(HidingFloorEvents, ex);
        }
    }

    /// <summary>
    /// Since 1.2 the game sets the map inside JumpMap and then tells everyone the player changed map, which moves the
    /// host's view. Nobody hears that while a friend's character changes map. The hook on SetMapConfigId still covers
    /// the other ways a character changes map.
    /// </summary>
    private static void JumpQuietly(LeadingRole role, int map)
    {
        if (GameSingleton.Existing<EventDispatcher>() is not { source_0: { } events } dispatcher)
        {
            role.JumpMap(map, Game.MapOf(role));

            return;
        }

        var key = (int)EnumNotify_MapJump.UpdateMapConfigId;
        var hidden = Take(events, key);

        try
        {
            role.JumpMap(map, Game.MapOf(role));
        }
        finally
        {
            PutBack(new HiddenEvents(dispatcher, events, null, null), key, hidden);
        }
    }

    private static Listeners? Take(Events events, int key)
    {
        if (!events.ContainsKey(key)) return null;

        var listeners = events[key];

        events.Remove(key);

        return listeners;
    }

    private static void PutBack(HiddenEvents hidden, int key, Listeners? listeners)
    {
        if (listeners == null) return;

        var events = hidden.Events;

        // Anything that started listening while the step ran is kept too.
        if (events.ContainsKey(key))
        {
            var added = events[key];

            for (var i = 0; i < added.Count; i++) listeners.Add(added[i]);
        }

        events[key] = listeners;

        // The game keeps a copy of each key's listeners. One made while the step ran has only the new listeners in it,
        // and the rest would stop hearing the key until something else made the game copy it again.
        hidden.Dispatcher.InvalidateSnapshot(key);
    }

    private sealed record Mover(TransformComponent Move, UserComponent? User, Zombie? Zombie);

    /// <summary>A friend's character waiting on a skipped screen, with the action and target it had then.</summary>
    private readonly record struct Held(long Body, IntPtr Action, long Target);

    private sealed record HiddenEvents(EventDispatcher Dispatcher, Events Events, Listeners? Camera, Listeners? Floor);

    /// <summary>Who sat in the player's seat when a plan was bought, the points then, and whether that plan was already on.</summary>
    private sealed record PlanBuy(long Seat, int Points, bool WasActive);
}

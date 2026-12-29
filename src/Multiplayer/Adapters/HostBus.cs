using System;
using System.Collections.Generic;
using BepInEx.Unity.IL2CPP.Hook;
using ExiledToolkit;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime;
using Multiplayer.Core;
using UnityEngine;
using static Multiplayer.Adapters.Il2CppApi;
using TimedPlaybackManager = GameCore.HotUpdate.Battle.Show.TimedPlaybackManager;
using BattleMain = GameCore.HotUpdate.Battle.BattleMain;

namespace Multiplayer.Adapters;

/// <summary>
/// The host's side of shared screens. The host's game runs everything for real, so each event it raises for a screen,
/// the camera or a sound goes to the player it is for: the host's listeners hear it only when it is for the host,
/// and a friend's copy gets it over the connection. Which player that is comes from the window the game is inside
/// when it raises the event: a player's character acting, a call a friend's screen made, or the world's update.
/// </summary>
internal sealed unsafe class HostBus : IBusListener
{
    /// <summary>The most whole-number arguments read to find which player an event names.</summary>
    private const int MostNumbers = 16;

    private const int MostQueueListsMovedLogged = 10;

    private const string RunNodeInfo = "NativeMethodInfoPtr_RunBtNode_Public_Virtual_Void_BtNode_EffectBtArgs_0";
    private const string NoWindow = "screens can't be shared";
    private const string GoldOnOneScreen = "a change to one player's gold can show on every player's screen";
    private const string ActionSoundsForOne = "each player hears only their own character's actions, like chopping wood";
    private const string SceneLocksFriends = "a cutscene can lock friends out of their game until they join again";
    private const string EventsComeBack = "an event one player answered can come back while another has an event open";
    private const string UnlockForOne = "an unlock can show twice on a friend's screen and not at all on the host's";

    // Private in the game, so they are hooked by name.
    private const string BringBackEvents = "RequeueDisplacedChoices";
    private const string QueueStep = "TryRecalibrateCrossFloorOnDequeue";
    private const string QueueList = "SyncActionList";

    private static readonly Windows Inside = new();

    /// <summary>The actions starting or ending right now, innermost last, while the game's rules play or stop their sounds.</summary>
    private static readonly Stack<ActionComponent> Sounding = new();

    // The game calls these, so they are kept here where nothing collects them.
    private static readonly RunNode RunNodeHook = OnRunNode;

    private static PatchKit? _hooks;
    private static bool? _isHooked;
    private static HostBus? _sharing;

    // The character whose queued action the world's update is starting, open from the start until its list is synced.
    private static Opened _queueStep;
    private static int _ownerOffset;
    private static INativeDetour? _runNodeDetour;
    private static RunNode? _runNode;

    private readonly Action<string> _log;
    private readonly Dictionary<long, BusOutbox> _outboxes = new();
    private readonly HashSet<long> _friends = new();
    private readonly Dictionary<long, int> _sentSides = new();
    private readonly List<long> _gone = new();
    private readonly List<nint> _found = new();
    private readonly List<BusEvent> _items = new();
    private readonly List<nint> _held = new();
    private readonly List<Callable> _matched = new();
    private readonly HashSet<(nint Method, nint Target)> _ran = new();
    private readonly HashSet<string> _missed = new();
    private readonly Dictionary<long, FriendQuestions> _questions = new();
    private readonly EventDialogs _events = new();
    private readonly WorldLooks _looks;
    private readonly Answering _answering = new();
    private readonly Failures _questionFailures;
    private readonly Failures _callFailures;
    private int _queueListsMoved;

    // A trip or the way home a friend asked for. Either one closes the world, so it waits for the host's next frame.
    private Departure? _departure;

    private HostBus(Action<string> log)
    {
        _log = log;
        _looks = new WorldLooks(shown => Send(Route.ToEveryone, shown), log);
        _questionFailures = new Failures(log);
        _callFailures = new Failures(log);
    }

    private delegate void RunNode(nint manager, nint node, nint args, nint method);

    /// <summary>Keeps the hook kit for <see cref="Start"/>. The hooks go in on the first share, and then stay in.</summary>
    public static void Apply(PatchKit hooks) => _hooks = hooks;

    /// <summary>Starts sharing the host's screen events, or returns null when the hooks it needs aren't in.</summary>
    public static HostBus? Start(Action<string> log)
    {
        if (_sharing is { } running) return running;
        if (!HookWindows(log)) return null;

        var bus = new HostBus(log);

        if (!BusTap.Start(bus, Wants, log)) return null;

        _sharing = bus;
        log("Sharing the host's screens with friends");

        return bus;
    }

    public void Stop()
    {
        if (_sharing == this) _sharing = null;

        BusTap.Stop();
        _outboxes.Clear();
        _questions.Clear();
        _sentSides.Clear();
        _events.Clear();
        _looks.Clear();
    }

    /// <summary>True when the friend who plays <paramref name="body"/> gets the host's screens on their copy.</summary>
    public static bool SharesWith(long body) => _sharing is { } bus && bus._friends.Contains(body);

    /// <summary>Sends each friend what their screens got since the last frame, and keeps up with whose copies show them.</summary>
    public void Frame(HostSession session)
    {
        session.FriendsShowingScreens(_friends);

        foreach (var body in _friends)
        {
            if (!_outboxes.ContainsKey(body)) NewOutbox(body);
        }

        _looks.Frame();

        _gone.Clear();

        foreach (var (body, outbox) in _outboxes)
        {
            if (!_friends.Contains(body))
            {
                _gone.Add(body);

                continue;
            }

            AnswerQuestions(body, outbox);

            if (!outbox.IsEmpty) outbox.Send(message => session.ToFriend(body, message));
        }

        foreach (var body in _gone)
        {
            _outboxes.Remove(body);
            _questions.Remove(body);
            _events.Left(body);
        }

        _sentSides.Clear();
    }

    /// <summary>
    /// Starts sending to a friend whose copy just started showing the host's screens. They missed the looks sent so far,
    /// and the game may never set some of them again, like a plant's growth, so the last of each goes to them first.
    /// </summary>
    private BusOutbox NewOutbox(long body)
    {
        var outbox = new BusOutbox();

        _outboxes[body] = outbox;
        _looks.SendLastTo(shown => outbox.Add(shown));

        return outbox;
    }

    /// <summary>Forgets an agent the host's game took away, so the looks kept for it go too.</summary>
    public void AgentGone(long agent) => _looks.Drop(agent);

    /// <summary>Keeps questions a friend's screens asked, for the host's game to answer on the next frame.</summary>
    public void Asked(long body, IReadOnlyList<BusCall> questions)
    {
        if (!_questions.TryGetValue(body, out var asked)) _questions[body] = asked = new FriendQuestions();

        asked.Ask(questions);
    }

    /// <summary>
    /// Answers a friend's questions for their character, so their screens show what the host's world holds. New ones
    /// are answered at once, the rest again when their screens get something to redraw on, since that can change them.
    /// </summary>
    private void AnswerQuestions(long body, BusOutbox outbox)
    {
        if (!_questions.TryGetValue(body, out var questions)) return;

        var due = questions.Due(isSending: outbox.HasScreenEvents);

        if (due.Count == 0) return;

        var opened = OpenWindow(Window.Friend(body), body);

        _answering.Start();

        try
        {
            foreach (var asked in due) Answer(body, asked, outbox);
        }
        finally
        {
            _answering.End();
            Leave(opened);
        }
    }

    /// <summary>
    /// Runs one question. The game answers it through the callback, which is made for this question alone, so an answer
    /// the game sends later still goes with the question that asked for it.
    /// </summary>
    private void Answer(long body, AskedQuestion asked, BusOutbox outbox)
    {
        try
        {
            RunCall(body, asked.Question, (delegateClass, _) => BusTap.MakeQuestionCallback(delegateClass, answer => Answered(asked, outbox, answer)));
        }
        catch (Exception ex)
        {
            // The rest of the questions are still answered.
            _questionFailures.Note($"answer a friend's screen question to {asked.Question.Listener}", ex);
        }
    }

    private static void Answered(AskedQuestion asked, BusOutbox outbox, BusValue[] answer)
    {
        if (asked.Remember(answer)) outbox.Add(new BusAnswer(asked.Question, answer));
    }

    /// <summary>
    /// Sends every bag size and item the host's screens know to a friend whose copy just started showing the host's
    /// screens: their screens emptied their list of items, and changes from here on come one at a time. The sizes go
    /// first. A bag that grew here, like a character's after an end of day reward that adds bag space, may have its new
    /// size only on the host.
    /// </summary>
    public void FillScreens(long body)
    {
        if (!_outboxes.TryGetValue(body, out var outbox)) outbox = NewOutbox(body);

        // Their screens start over with no window open.
        _events.Left(body);

        // Their copy forgot the answers it had too, and asks again.
        if (_questions.TryGetValue(body, out var questions)) questions.Clear();

        if (ScreenItems.ReadBagSizes(_items))
        {
            foreach (var size in _items) outbox.Add(size);

            _log($"Sent {_items.Count} bag sizes to a friend's screens");
        }
        else
        {
            _log("Can't read the host's bag sizes, so a friend's bags have the sizes their copy gave them");
        }

        if (!ScreenItems.Read(_items))
        {
            _log("Can't read the host's items, so a friend's bags look empty until something in them changes");

            return;
        }

        foreach (var added in _items) outbox.Add(added);

        _log($"Sent {_items.Count} items to a friend's screens");
        _items.Clear();
    }

    public bool Heard(TappedListener listener, BusArgs args)
    {
        // The host's mouse pointing at a thing. It runs as usual, and what it shows stays on the host's screen.
        if (listener.Side == ListenerSide.Logic) return true;

        // A listener that answers through a callback runs here, since the code that raised the event waits for the answer.
        if (listener.Method.HasCallback) return true;

        if (listener.Side == ListenerSide.Show && BusKeys.IsLookOnAll(listener.Key))
        {
            // Every model hears one of these, so it goes once.
            if (BusTap.LogicRunning == 0 && IsFirstHearing(BusTap.RaiseOf(listener), BusSide.Show))
            {
                Send(Route.ToEveryone, new BusEvent(BusSide.Show, listener.Key, 0, args.ReadAll(null)));
            }

            return true;
        }

        if (listener.Side == ListenerSide.Show && BusKeys.LookOf(listener.Key) != null)
        {
            _looks.Heard(listener, args);
            return true;
        }

        if (BusRules.IsTripStartedByFriend(listener.Key, Inside.Current, args.BoolAt(0)) && args.IntAt(1) is { } chapter && args.IntAt(2) is { } map)
        {
            // No screen runs this answer: the friend's copy would go on the trip by itself and leave the host's world,
            // and the host's game would close the world in the middle of the friend's call, with the friend in the seat.
            _departure = new Trip(Inside.Current.Body, chapter, map);
            return false;
        }

        var side = SideOf(listener.Side);
        Span<long> numbers = stackalloc long[MostNumbers];
        numbers[0] = listener.Entity;
        var count = 1 + args.WholeNumbers(numbers[1..]);
        var isActionSound = side == BusSide.Show && IsActionSound(listener.Key, args);
        var route = BusRules.RouteOf(side, listener.Key, Inside.Current, numbers[..count], Bodies.SavedPlayer, _friends, isActionSound);

        if (listener.Key == BusKeys.UpdateActionList) route = QueueListRoute(route);

        if (listener.Key == BusKeys.OpenBag) _log($"Bags {string.Join(", ", numbers[1..count].ToArray())} opened in {Inside.Current}, going {route}");

        if (_answering.Sends(route.Kind) && IsFirstHearing(BusTap.RaiseOf(listener), side))
        {
            Send(route, new BusEvent(side, listener.Key, listener.Entity, args.ReadAll(null)));
        }

        return route.IsForHost(isHostIdle: route.Kind == RouteKind.Idle && IsIdle(Bodies.SavedPlayer));
    }

    /// <summary>
    /// The seat says whose queue list this is. When the window said otherwise, the list would have shown on the wrong
    /// player's screen, so the first few times are logged to find where the game raised it.
    /// </summary>
    private Route QueueListRoute(Route byWindow)
    {
        var seat = Bodies.Seat;
        var route = BusRules.RouteOfQueueList(seat, Bodies.SavedPlayer, byWindow);

        if (route != byWindow && _queueListsMoved++ < MostQueueListsMovedLogged)
        {
            _log($"The queue list of character {seat} was raised in {Inside.Current}, so it goes {route} instead of {byWindow}");
        }

        return route;
    }

    /// <summary>
    /// True for the sound an action plays as it starts or stops as it ends. The action keeps the sound's path while it
    /// plays, so a sound with another path, like a model's footsteps raised while the action starts, isn't it.
    /// </summary>
    private static bool IsActionSound(int key, BusArgs args)
    {
        if (!BusKeys.IsActionSound(key) || !Sounding.TryPeek(out var action)) return false;

        var playing = action.PlayingFmodPath;

        return !string.IsNullOrEmpty(playing) && playing == args.FirstText();
    }

    /// <summary>True when <paramref name="body"/> is doing nothing and has nothing queued, so an emptied queue list is right for it.</summary>
    private static bool IsIdle(long body) =>
        Game.World?._ActionManager?.GetActionSource(body) is not { } source
        || (source._CurrentAction_k__BackingField == null && source._ActionList_k__BackingField is not { Count: > 0 });

    /// <summary>
    /// Runs what a friend's screens told the game, for the friend's character: inside the friend's window, with the
    /// friend in the player's seat, so whatever the game shows for it goes back to that friend.
    /// </summary>
    public void RunCalls(long body, IReadOnlyList<BusCall> calls)
    {
        var opened = OpenWindow(Window.Friend(body), body);

        try
        {
            var callbacks = CallbacksFor(body);

            foreach (var call in calls)
            {
                if (BusKeys.IsRunFromHostSeat(call.Key))
                {
                    _departure = new WayHome(body, call);
                    continue;
                }

                if (_events.Heard(body, call.Key)) continue;

                TryRunCall(body, call, callbacks);
            }
        }
        finally
        {
            Leave(opened);
        }
    }

    /// <summary>Runs one call. One the game fails on is logged, and the friend's calls after it still run.</summary>
    private void TryRunCall(long body, BusCall call, GameValues.CallbackMaker callbacks)
    {
        try
        {
            RunCall(body, call, callbacks);
        }
        catch (Exception ex)
        {
            _callFailures.Note($"run a friend's screen call to {call.Listener}", ex);
        }
    }

    /// <summary>
    /// Starts the trip or the way home a friend asked for, with the host in the player's seat, as if the host had
    /// clicked it. Call it first in the host's frame, since it closes the world. Returns true when it started one.
    /// </summary>
    public bool Depart()
    {
        if (_departure is not { } departure) return false;

        _departure = null;

        try
        {
            switch (departure)
            {
                case Trip trip:
                    StartTrip(trip);
                    break;

                case WayHome wayHome:
                    _log($"Character {wayHome.Body} left the trip, so everyone goes home");
                    RunCall(Bodies.SavedPlayer, wayHome.Call, CallbacksFor(Bodies.SavedPlayer));
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(departure), departure, "a kind of trip this mod doesn't know");
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't go where a friend asked: {ex.Message}");
        }

        return true;
    }

    private void StartTrip(Trip trip)
    {
        if (GameSingleton.Existing<BattleMain>() is not { } main)
        {
            _log("A friend started a trip, but the game isn't ready to go");
            return;
        }

        _log($"Character {trip.Body} started a trip to map {trip.Map}, so everyone goes");

        // What the game does when its player clicks Go: close the map of places, in case the host has it open, then leave.
        GameCore.HotUpdate.ReduxUI.Ac_ExploreMap_Close.SendAction();
        main.TriggerSubGames(trip.Chapter, trip.Map);
    }

    private void RunCall(long body, BusCall call, GameValues.CallbackMaker callbacks)
    {
        BusTap.FindListeners(call.Key, call.Entity, ListenerSide.Logic, _found);

        // Held so a listener that takes another off can't let the game free it before its turn.
        BusTap.Hold(_found, _held);

        try
        {
            RunMatching(body, call, callbacks);
        }
        finally
        {
            BusTap.Release(_held);
        }
    }

    /// <summary>Runs the listeners found for <paramref name="call"/> whose method is the one the friend's copy named.</summary>
    private void RunMatching(long body, BusCall call, GameValues.CallbackMaker callbacks)
    {
        _matched.Clear();

        var isFriendsOwn = false;

        foreach (var evt in _found)
        {
            if (BusTap.CallableOf(evt) is not { } callable || callable.Method.FullName != call.Listener) continue;

            _matched.Add(callable);
            isFriendsOwn |= OwnerOf(callable.Target) == body;
        }

        if (_matched.Count == 0)
        {
            if (_missed.Add(call.Listener)) _log($"The host has no {call.Listener} listening to event {call.Key}, so a friend's screen call did nothing");

            return;
        }

        _ran.Clear();

        foreach (var callable in _matched)
        {
            if (TargetFor(callable.Target, body, isFriendsOwn) is not { } target || !_ran.Add((callable.Method.Method, target))) continue;

            BusTap.Call(callable with { Target = target }, call.Args, callbacks);
        }
    }

    /// <summary>
    /// The object a listener runs on for the friend. A listener on another player's character runs on the friend's
    /// instead, unless the friend's character has its own; one on another player's part (its bag, its actions) can't be
    /// moved, so it doesn't run.
    /// </summary>
    private static nint? TargetFor(nint target, long body, bool isFriendsOwn)
    {
        var owner = OwnerOf(target);

        if (owner == 0 || owner == body || !IsPlayer(owner)) return target;
        if (isFriendsOwn || target != Bodies.CharacterPointer(owner)) return null;

        nint friends = Bodies.CharacterPointer(body);

        return friends == 0 ? null : friends;
    }

    private static bool IsPlayer(long id) => id == Bodies.SavedPlayer || Bodies.IsMade(id);

    /// <summary>The character an object belongs to, or zero when it belongs to none.</summary>
    private static long OwnerOf(nint target)
    {
        if (target == 0) return 0;

        var klass = il2cpp_object_get_class(target);

        if (il2cpp_class_is_subclass_of(klass, Il2CppClassPointerStore<LeadingRole>.NativeClassPtr, false)) return new LeadingRole(target).InstanceId;
        if (il2cpp_class_is_subclass_of(klass, Il2CppClassPointerStore<BaseComponent>.NativeClassPtr, false)) return new BaseComponent(target).ownerInstanceId;

        return 0;
    }

    /// <summary>Makes the game's callbacks for a friend's call, each one answering the friend's callback over the connection.</summary>
    private GameValues.CallbackMaker CallbacksFor(long body) => (delegateClass, callback) =>
        BusTap.MakeCallback(delegateClass, values => Reply(body, callback.Token, values));

    private void Reply(long body, int token, BusValue[] values)
    {
        if (_outboxes.TryGetValue(body, out var outbox)) outbox.Add(new BusReply(token, values));
    }

    private void Send(Route route, BusEvent shown)
    {
        switch (route.Kind)
        {
            case RouteKind.Everyone:
                foreach (var outbox in _outboxes.Values) outbox.Add(shown);

                return;

            case RouteKind.Friend:
                if (_outboxes.TryGetValue(route.Body, out var friends)) friends.Add(shown);

                return;

            case RouteKind.Idle:
                foreach (var (body, outbox) in _outboxes)
                {
                    if (IsIdle(body)) outbox.Add(shown);
                }

                return;

            case RouteKind.Host:
                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(route), route, "a route with nowhere to go");
        }
    }

    /// <summary>True the first time an event is heard on a side. Every listener of one global event hears the same one.</summary>
    private bool IsFirstHearing(long raise, BusSide side)
    {
        var sides = _sentSides.GetValueOrDefault(raise);

        if ((sides & (int)side) != 0) return false;

        _sentSides[raise] = sides | (int)side;

        return true;
    }

    private static BusSide SideOf(ListenerSide side) => side switch
    {
        ListenerSide.Screen => BusSide.Screen,
        ListenerSide.Show => BusSide.Show,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "the host doesn't share this side"),
    };

    /// <summary>
    /// Which listeners the host taps: every screen listener, the camera and sound ones that belong to one player, and
    /// what the game's rules show on models, since those rules run only here. The mouse pointing at a thing is tapped
    /// so the host can tell what it shows for the host's mouse, which stays on the host's screen.
    /// </summary>
    private static bool Wants(int key, ListenerSide side) => side switch
    {
        ListenerSide.Screen => true,
        ListenerSide.Show => BusKeys.IsShownForOnePlayer(key) || BusKeys.LookOf(key) != null || BusKeys.IsLookOnAll(key),
        ListenerSide.Logic => BusKeys.IsPointedAt(key),
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "a listener on no side"),
    };

    /// <summary>
    /// Runs <paramref name="run"/> in a friend's window with their character in the player's seat, so the queue list
    /// and messages it raises go to that friend.
    /// </summary>
    public static void RunAsFriend(long body, Action run)
    {
        var opened = OpenWindow(Window.Friend(body), body);

        try
        {
            run();
        }
        finally
        {
            Leave(opened);
        }
    }

    /// <summary>The friend's character the host's game is acting for right now, or null for the host and the world.</summary>
    public static long? ActingFor => Inside.Current is { Kind: WindowKind.Friend } window ? window.Body : null;

    /// <summary>
    /// Runs <paramref name="run"/> for another mod as the player whose character <paramref name="body"/> is, in their
    /// window and seat. False when it is no player's character, and then nothing ran.
    /// </summary>
    public static bool RunAs(long body, Action run)
    {
        if (body == 0 || !IsPlayer(body)) return false;

        var opened = OpenFor(body, swapsSeat: true);

        try
        {
            run();
        }
        finally
        {
            Leave(opened);
        }

        return true;
    }

    private abstract record Departure(long Body);

    private sealed record Trip(long Body, int Chapter, int Map) : Departure(Body);

    private sealed record WayHome(long Body, BusCall Call) : Departure(Body);

    /// <summary>A window a hook opened: how many were open before it, and the seat to give back (zero when it kept the seat).</summary>
    private readonly record struct Opened(bool IsOpen, int Depth, long Seat);

    /// <summary>
    /// Opens the window of the player whose character <paramref name="owner"/> is. Anything else, a zombie or a
    /// trap, stays in the window it is in, so the world's update decides who sees it.
    /// </summary>
    private static Opened OpenFor(long owner, bool swapsSeat)
    {
        if (owner == 0) return default;
        if (owner == Bodies.SavedPlayer) return OpenWindow(Window.Host, swapsSeat ? owner : 0);
        if (!Bodies.IsMade(owner)) return default;

        return OpenWindow(Window.Friend(owner), swapsSeat ? owner : 0);
    }

    private static Opened OpenWindow(Window window, long seat)
    {
        var opened = new Opened(true, Inside.Depth, seat != 0 ? Bodies.Seat : 0);
        Inside.Open(window);
        Bodies.Seat = seat;

        return opened;
    }

    /// <summary>Closes what a hook opened, and the seat goes back even when sharing stopped in between.</summary>
    private static void Leave(Opened opened)
    {
        if (!opened.IsOpen) return;

        Inside.CloseTo(opened.Depth);
        Bodies.Seat = opened.Seat;
    }

    /// <summary>Puts in the hooks that tell which player the game is acting for, once. Sharing needs every one of them.</summary>
    private static bool HookWindows(Action<string> log)
    {
        if (_isHooked is { } isHooked) return isHooked;
        if (_hooks is not { } hooks) return false;

        var isWorldHooked = hooks.Patch(typeof(HostBus), typeof(BattleLogicWorld), nameof(BattleLogicWorld.OnUpdateAction), new[] { typeof(float), typeof(float) },
            prefix: nameof(EnterWorld), finalizer: nameof(LeaveWorld), done: "hooked BattleLogicWorld.OnUpdateAction", consequence: NoWindow);
        var isStepHooked = hooks.Patch(typeof(HostBus), typeof(ActionManager), QueueStep, new[] { typeof(AgentActionSource), typeof(AgentAction) },
            prefix: nameof(EnterQueueStep), done: $"hooked ActionManager.{QueueStep} for screens", consequence: NoWindow);
        var isQueueHooked = hooks.Patch(typeof(HostBus), typeof(ActionManager), QueueList, new[] { typeof(AgentActionSource) },
            prefix: nameof(EnterQueueList), finalizer: nameof(LeaveQueueList), done: $"hooked ActionManager.{QueueList}", consequence: NoWindow);
        var isCharacterHooked = hooks.Patch(typeof(HostBus), typeof(LeadingRole), nameof(LeadingRole.Update), new[] { typeof(float), typeof(float) },
            prefix: nameof(EnterCharacter), finalizer: nameof(LeaveHook), done: "hooked LeadingRole.Update for screens", consequence: NoWindow);
        var isActionHooked = hooks.Patch(typeof(HostBus), typeof(ActionComponent), nameof(ActionComponent.PlayAction),
            new[] { typeof(long), typeof(Vector3), typeof(Quaternion), typeof(Config_Action) },
            prefix: nameof(EnterAction), finalizer: nameof(LeaveHook), done: "hooked ActionComponent.PlayAction", consequence: NoWindow);
        var areEffectsHooked = HookEffects(hooks, log);

        // A day's reward or a bill changes a character's gold outside that character's turn, and the game sends only the
        // new total, not whose gold it is, so each change runs in that character's window. HostGame copies the total to
        // the other players, whether or not screens are shared.
        foreach (var gold in new[] { nameof(LeadingRole.AddGold), nameof(LeadingRole.SyncGold), nameof(LeadingRole.GmSetGold) })
        {
            hooks.Patch(typeof(HostBus), typeof(LeadingRole), gold, new[] { typeof(int) },
                prefix: nameof(EnterCharacter), finalizer: nameof(LeaveHook), done: $"hooked LeadingRole.{gold} for screens", consequence: GoldOnOneScreen);
        }

        // An action starts its sound as it starts and stops it as it ends.
        hooks.Patch(typeof(HostBus), typeof(ActionComponent), nameof(ActionComponent.PlayAction),
            new[] { typeof(long), typeof(Vector3), typeof(Quaternion), typeof(Config_Action) },
            prefix: nameof(EnterActionSound), finalizer: nameof(LeaveActionSound), done: "hooked ActionComponent.PlayAction for sounds", consequence: ActionSoundsForOne);
        hooks.Patch(typeof(HostBus), typeof(ActionComponent), nameof(ActionComponent.RemoveActionCall), new[] { typeof(long), typeof(bool) },
            prefix: nameof(EnterActionSound), finalizer: nameof(LeaveActionSound), done: "hooked ActionComponent.RemoveActionCall for sounds", consequence: ActionSoundsForOne);

        // Each friend's copy unlocks the same part of the game and shows it there, so what the host's world shows for
        // an unlock goes only to the host's screen, whoever's turn it came in.
        hooks.Patch(typeof(HostBus), typeof(PermissionsManager), nameof(PermissionsManager.SetFuncSwitch), new[] { typeof(FuncSwitch), typeof(bool) },
            prefix: nameof(EnterHostScreen), finalizer: nameof(LeaveHook), done: "hooked PermissionsManager.SetFuncSwitch for screens", consequence: UnlockForOne);

        // A cutscene plays on the host's game alone, whoever set it off, so the lock and the unlock both stay here.
        hooks.Patch(typeof(HostBus), typeof(TimedPlaybackManager), "LockCinematicInput", Type.EmptyTypes,
            prefix: nameof(EnterHostScreen), finalizer: nameof(LeaveHook), done: "hooked TimedPlaybackManager.LockCinematicInput", consequence: SceneLocksFriends);
        hooks.Patch(typeof(HostBus), typeof(TimedPlaybackManager), "HideCinematicUi", new[] { typeof(bool) },
            prefix: nameof(EnterHostScreen), finalizer: nameof(LeaveHook), done: "hooked TimedPlaybackManager.HideCinematicUi", consequence: SceneLocksFriends);
        hooks.Patch(typeof(HostBus), typeof(TimedPlaybackManager), "RestoreCinematicScene", Type.EmptyTypes,
            prefix: nameof(EnterHostScreen), finalizer: nameof(LeaveHook), done: "hooked TimedPlaybackManager.RestoreCinematicScene", consequence: SceneLocksFriends);

        HookEvents(hooks);

        _isHooked = isWorldHooked && isStepHooked && isQueueHooked && isCharacterHooked && isActionHooked && areEffectsHooked;

        return _isHooked.Value;
    }

    /// <summary>The game keeps one player's event windows in mind. These keep up with everyone's (see <see cref="EventDialogs"/>).</summary>
    private static void HookEvents(PatchKit hooks)
    {
        hooks.Patch(typeof(HostBus), typeof(DynamicEventManager), "OnChoiceSelected", new[] { typeof(int), typeof(int) },
            prefix: nameof(EventAnswered), done: "hooked DynamicEventManager.OnChoiceSelected", consequence: EventsComeBack);
        hooks.Patch(typeof(HostBus), typeof(DynamicEventManager), "OnEndResult", new[] { typeof(int) },
            prefix: nameof(EventAnswered), done: "hooked DynamicEventManager.OnEndResult", consequence: EventsComeBack);
        hooks.Patch(typeof(HostBus), typeof(DynamicEventManager), "OnTaskAccepted", new[] { typeof(int) },
            prefix: nameof(EventAnswered), done: "hooked DynamicEventManager.OnTaskAccepted", consequence: EventsComeBack);
        hooks.Patch(typeof(HostBus), typeof(DynamicEventManager), nameof(DynamicEventManager.TriggerEventUI),
            new[] { typeof(int), typeof(DynamicEventType), typeof(bool), typeof(bool) },
            prefix: nameof(EventShowing), done: "hooked DynamicEventManager.TriggerEventUI", consequence: EventsComeBack);
        hooks.Patch(typeof(HostBus), typeof(DynamicEventManager), BringBackEvents, Type.EmptyTypes,
            prefix: nameof(HoldBackEvents), done: $"hooked DynamicEventManager.{BringBackEvents}", consequence: EventsComeBack);
    }

    // These run before the game acts on the answer, since that can show the event's next part right away.
    private static void EventAnswered(int __0)
    {
        try
        {
            _sharing?._events.Answered(__0);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("noting an event someone answered", ex);
        }
    }

    private static void EventShowing(int __0, bool __3)
    {
        try
        {
            _sharing?._events.Showing(__0, isTrackingOnly: __3);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("noting an event the game is showing", ex);
        }
    }

    /// <summary>Drops the events someone answered from the ones put off, and leaves the rest there while a friend has one open.</summary>
    private static bool HoldBackEvents(DynamicEventManager __instance)
    {
        if (_sharing is not { } bus) return true;

        try
        {
            if (__instance._displacedChoices is not { Count: > 0 } putOff) return true;

            foreach (var evt in bus._events.Done) putOff.Remove(evt);

            return bus._events.CanBringBack;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("holding back an event someone answered", ex);

            return true;
        }
    }

    /// <summary>
    /// The effect steps run every frame for each effect on each agent. UpdateNode gets a Harmony hook because Action
    /// Speed hooks it with Harmony too, and a native hook on a method that also has a Harmony hook crashes the game,
    /// whichever goes in first. RunBtNode gets a native hook, since a Harmony hook makes objects for its arguments on
    /// every call; no other mod hooks it.
    /// </summary>
    private static bool HookEffects(PatchKit hooks, Action<string> log)
    {
        if (!FindEffectOwner(log)) return false;

        var isUpdateHooked = hooks.Patch(typeof(HostBus), typeof(BTEffectManager), nameof(BTEffectManager.UpdateNode),
            new[] { typeof(BtConfig), typeof(EffectBtArgs), typeof(float), typeof(float) },
            prefix: nameof(EnterEffect), finalizer: nameof(LeaveHook), done: "hooked BTEffectManager.UpdateNode", consequence: NoWindow);
        var isRunHooked = HookRunNode(log);

        return isUpdateHooked && isRunHooked;
    }

    /// <summary>Finds where an effect keeps the id of the character it is on, which both effect hooks read.</summary>
    private static bool FindEffectOwner(Action<string> log)
    {
        var field = il2cpp_class_get_field_from_name(Il2CppClassPointerStore<NodeArgs>.NativeClassPtr, "<OwnerId>k__BackingField");

        if (field == 0)
        {
            log($"{HookFailure.Prefix} the game's effects, {NoWindow}: NodeArgs has no OwnerId");

            return false;
        }

        _ownerOffset = (int)il2cpp_field_get_offset(field);

        return true;
    }

    private static bool HookRunNode(Action<string> log)
    {
        try
        {
            var runNode = CodeOf(typeof(BTEffectManager), RunNodeInfo);

            if (runNode == 0)
            {
                log($"{HookFailure.Prefix} BTEffectManager.RunBtNode, {NoWindow}: it isn't in the game");

                return false;
            }

            if (CodeStart.WhyCantHook(new ReadOnlySpan<byte>((void*)runNode, CodeStart.Length)) is { } why)
            {
                log($"{HookFailure.Prefix} BTEffectManager.RunBtNode, {NoWindow}: {why}");

                return false;
            }

            _runNodeDetour = INativeDetour.CreateAndApply(runNode, RunNodeHook, out _runNode);
            Claims.Hooked(Plugin.Guid, typeof(BTEffectManager), nameof(BTEffectManager.RunBtNode));
            log("hooked BTEffectManager.RunBtNode");

            return true;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("hooking BTEffectManager.RunBtNode", ex);

            return false;
        }
    }

    private static void EnterWorld(out Opened __state)
    {
        __state = default;

        if (_sharing == null) return;

        __state = OpenWindow(Window.World, 0);
    }

    private static void EnterHostScreen(out Opened __state)
    {
        __state = default;

        if (_sharing == null) return;

        __state = OpenWindow(Window.Host, 0);
    }

    private static void EnterCharacter(LeadingRole __instance, out Opened __state)
    {
        __state = default;

        if (_sharing == null) return;

        try
        {
            // The seat is already swapped by Bodies for a friend's update.
            __state = OpenFor(__instance.InstanceId, swapsSeat: false);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("opening a character's window", ex);
        }
    }

    private static void EnterAction(ActionComponent __instance, out Opened __state)
    {
        __state = default;

        if (_sharing == null) return;

        try
        {
            __state = OpenFor(__instance.ownerInstanceId, swapsSeat: true);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("opening an action's window", ex);
        }
    }

    private static void EnterActionSound(ActionComponent __instance)
    {
        if (_sharing != null) Sounding.Push(__instance);
    }

    private static void LeaveActionSound(ActionComponent __instance)
    {
        if (Sounding.TryPeek(out var top) && top.Pointer == __instance.Pointer) Sounding.Pop();
    }

    private static void LeaveHook(Opened __state)
    {
        try
        {
            Leave(__state);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("closing a window", ex);
        }
    }

    private static void LeaveWorld(Opened __state)
    {
        try
        {
            // The world opens no seat of its own, so a queue step still open here would leave a friend in the seat.
            LeaveQueueStep();
            Leave(__state);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("closing the world's window", ex);
        }
    }

    /// <summary>
    /// The world's update starts a character's next queued action here. What it shows until the queue list is synced
    /// (why the action can't start, the wish it counts for) belongs to that character's player, and the game only
    /// counts wishes for the character in the player's seat.
    /// </summary>
    private static void EnterQueueStep(AgentActionSource __0)
    {
        if (_sharing == null || __0 == null) return;

        try
        {
            LeaveQueueStep();
            _queueStep = OpenFor(__0._AgentId_k__BackingField, swapsSeat: true);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("opening a queue step's window", ex);
        }
    }

    /// <summary>The game sends a queue list only for the character in the player's seat, so each character takes the seat for theirs.</summary>
    private static void EnterQueueList(AgentActionSource __0, out Opened __state)
    {
        __state = default;

        if (_sharing == null || __0 == null) return;

        try
        {
            __state = OpenFor(__0._AgentId_k__BackingField, swapsSeat: true);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("opening a queue list's window", ex);
        }
    }

    private static void LeaveQueueList(Opened __state)
    {
        try
        {
            Leave(__state);

            // The world's update syncs the list last for each character, so the step ends here. A list synced deeper,
            // inside the action it started, leaves the step open.
            if (_queueStep.IsOpen && Inside.Depth == _queueStep.Depth + 1) LeaveQueueStep();
        }
        catch (Exception ex)
        {
            _hooks?.Fail("closing a queue list's window", ex);
        }
    }

    private static void LeaveQueueStep()
    {
        var step = _queueStep;
        _queueStep = default;

        Leave(step);
    }

    private static void OnRunNode(nint manager, nint node, nint args, nint method)
    {
        var opened = OpenForEffect(args);

        try
        {
            _runNode?.Invoke(manager, node, args, method);
        }
        finally
        {
            LeaveHook(opened);
        }
    }

    private static void EnterEffect(EffectBtArgs args, out Opened __state)
    {
        __state = default;

        if (_sharing == null || args == null) return;

        __state = OpenForEffect(args.Pointer);
    }

    /// <summary>Opens the window of the player whose effect this is. Called from the game's code, so no error may get out of it.</summary>
    private static Opened OpenForEffect(nint args)
    {
        if (_sharing == null || args == 0) return default;

        try
        {
            return OpenFor(*(long*)(args + _ownerOffset), swapsSeat: true);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("opening an effect's window", ex);

            return default;
        }
    }
}

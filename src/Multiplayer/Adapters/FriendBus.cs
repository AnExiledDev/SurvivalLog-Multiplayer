using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Show;
using Multiplayer.Core;
using static Multiplayer.Adapters.Il2CppApi;

namespace Multiplayer.Adapters;

/// <summary>
/// A friend's side of shared screens. The screens work here as usual, but what they tell the game's rules goes to the
/// host's game, which runs it for the friend's character. What the host's game then raises for this friend's screens,
/// camera and sounds comes back and goes to the listeners here.
/// </summary>
internal sealed class FriendBus : IBusListener
{
    /// <summary>How many screen callbacks can wait for the host's answer at once. The host answers each within moments.</summary>
    private const int MostWaiting = 64;

    private readonly Action<string> _log;
    private readonly Func<bool> _isMine;
    private readonly Func<long, long?> _toHost;
    private readonly Func<long, long?> _toLocal;
    private readonly Action<IReadOnlyList<BusCall>> _send;
    private readonly Action<IReadOnlyList<BusCall>> _ask;
    private readonly FriendWorld _world;
    private readonly Func<int> _sharingStarts;
    private readonly GameValues.CallbackReader _keepCallback;
    private readonly GameValues.CallbackReader _noteQuestion;
    private readonly BusBatches<BusCall> _calls = new(BusBatches<BusCall>.SizeOfCall);
    private readonly BusBatches<BusCall> _questions = new(BusBatches<BusCall>.SizeOfCall);
    private readonly HostAnswers _answers = new();
    private readonly HashSet<(long Raise, string Listener)> _sent = new();
    private readonly Waiting[] _waiting = new Waiting[MostWaiting];
    private readonly List<nint> _found = new();
    private readonly List<long> _entities = new();
    private readonly Failures _deliverFailures;
    private readonly Failures _eventFailures;
    private readonly Failures _questionFailures;
    private readonly Failures _callbackFailures;
    private int _lastToken;
    private bool _isAskedUpFront;
    private nint _questionCallback;

    private FriendBus(FriendSession session, IdTable ids, Func<bool> isMine, Action<string> log)
    {
        _log = log;
        _deliverFailures = new Failures(log);
        _eventFailures = new Failures(log);
        _questionFailures = new Failures(log);
        _callbackFailures = new Failures(log);
        _isMine = isMine;
        _toHost = ids.Host;
        _toLocal = ids.Local;
        _send = session.SendCalls;
        _ask = session.SendQuestions;
        _world = session.World;
        _sharingStarts = () => session.SharingStarts;
        _answers.FollowSharing(session.SharingStarts);
        _keepCallback = KeepCallback;
        _noteQuestion = NoteQuestion;
    }

    /// <summary>A screen callback kept alive until the host answers it.</summary>
    private readonly record struct Waiting(int Token, nint Handle);

    /// <summary>
    /// Starts showing the host's screens here, or returns null when it can't. <paramref name="isMine"/> is true while
    /// the mod itself works on the game, whose calls stay here.
    /// </summary>
    public static FriendBus? Start(FriendSession session, IdTable ids, Func<bool> isMine, Action<string> log)
    {
        var bus = new FriendBus(session, ids, isMine, log);

        if (!BusTap.Start(bus, Wants, log)) return null;

        // Each listener of one event would send its own call, and the host would run it once for each.
        if (!BusTap.CountsRaises)
        {
            BusTap.Stop();
            log("Can't tell the game's events apart here, so this copy doesn't show the host's screens");

            return null;
        }

        log("Showing the host's screens here");

        return bus;
    }

    public void Stop()
    {
        BusTap.Stop();
        _calls.Clear();
        _questions.Clear();
        _answers.Clear();
        _sent.Clear();

        for (var i = 0; i < _waiting.Length; i++) Forget(i);
    }

    /// <summary>
    /// Sends the host what the screens told the game and asked it since the last frame, then hands the listeners here
    /// what the host sent. The first frame runs after the host was told this copy shows its screens, so the questions
    /// asked up front are kept there.
    /// </summary>
    public void Frame()
    {
        if (_answers.FollowSharing(_sharingStarts())) _isAskedUpFront = false;
        if (!_isAskedUpFront) AskUpFront();
        if (!_calls.IsEmpty) _calls.Send(_send);
        if (!_questions.IsEmpty) _questions.Send(_ask);

        _sent.Clear();

        while (_world.TakeBus() is { } message)
        {
            try
            {
                Deliver(message);
            }
            catch (Exception ex)
            {
                // The messages after it are still handed on.
                _deliverFailures.Note("hand a message from the host to the screens here", ex);
            }
        }
    }

    /// <summary>
    /// Asks the host every question that takes nothing but the callback, so its answers are here before a screen first
    /// asks. That covers the questions to one piece of furniture, like a work table's, for the furniture already built.
    /// A question with more in it, like which robot, goes the first time a screen asks it.
    /// </summary>
    private void AskUpFront()
    {
        _isAskedUpFront = true;

        foreach (var key in BusKeys.ScreenKeys)
        {
            if (BusKeys.IsKeptHere(key) || BusKeys.IsAnsweredByHost(key)) continue;

            AskUpFront(key, 0);
            BusTap.FindEntitiesListening(key, _entities);

            foreach (var entity in _entities) AskUpFront(key, entity);
        }
    }

    private void AskUpFront(int key, long entity)
    {
        if (BusIds.Entity(entity, _toHost) is not { } hostEntity) return;

        BusTap.FindListeners(key, entity, ListenerSide.Logic, _found);

        foreach (var evt in _found)
        {
            if (BusTap.CallableOf(evt) is not { } callable || callable.Method.Count != 1 || !callable.Method.HasCallback) continue;

            var question = new BusCall(key, hostEntity, callable.Method.FullName, new BusValue[] { new CallbackValue(0) });

            if (_answers.Ask(question).IsNew) _questions.Add(question);
        }
    }

    /// <summary>
    /// What happens to an event this copy raised. The screens here list the host's items, so an item changing on this
    /// copy, under the id it has here, never reaches them: the host's game sends the same change.
    /// </summary>
    public bool Heard(TappedListener listener, BusArgs args) =>
        listener.Side != ListenerSide.Screen && PlanFor(listener, args);

    private bool PlanFor(TappedListener listener, BusArgs args) =>
        BusRules.PlanOf(listener.Key, BusTap.LogicRunning > 0, _isMine(), listener.Method.HasCallback) switch
        {
            CallPlan.RunHere => true,
            CallPlan.SendToHost => SendToHost(listener, args),
            CallPlan.AskHost => AskHost(listener, args),
            var plan => throw new ArgumentOutOfRangeException(nameof(plan), plan, "a call plan with nothing to do"),
        };

    /// <summary>
    /// Answers a screen's question with the host's answer, so the screen shows what the host's world holds, and returns
    /// false so the listener here doesn't answer too. Until the host answered, the listener here answers from this copy,
    /// and the question goes to the host for next time.
    /// </summary>
    private bool AskHost(TappedListener listener, BusArgs args)
    {
        if (BusIds.Entity(listener.Entity, _toHost) is not { } entity) return true;

        _questionCallback = 0;

        var values = BusIds.Swap(args.ReadAll(_noteQuestion), _toHost);
        var callback = _questionCallback;
        var question = new BusCall(listener.Key, entity, listener.Method.FullName, values);
        var asked = _answers.Ask(question);

        if (asked.IsNew) _questions.Add(question);
        if (asked.Answer is not { } answer || callback == 0) return true;

        return !AnswerWith(callback, answer);
    }

    /// <summary>Notes the question's callback, and names it the same way for every ask, so equal questions match.</summary>
    private BusValue NoteQuestion(nint callback)
    {
        _questionCallback = callback;

        return new CallbackValue(0);
    }

    /// <summary>True when the screen's callback took the host's answer. When it didn't, the listener here answers instead.</summary>
    private bool AnswerWith(nint callback, IReadOnlyList<BusValue> answer)
    {
        try
        {
            if (BusTap.Call(callback, BusIds.Swap(answer, _toLocal), null)) return true;

            _questionFailures.Note("give a screen question the host's answer", "the screen couldn't take it");
        }
        catch (Exception ex)
        {
            _questionFailures.Note("give a screen question the host's answer", ex);
        }

        return false;
    }

    /// <summary>
    /// Queues the call for the host, and returns false so the listener here doesn't run: the host's game runs it and
    /// sends back what changed. A call for an agent the host doesn't have runs here, as it did before screens were shared.
    /// </summary>
    private bool SendToHost(TappedListener listener, BusArgs args)
    {
        var name = listener.Method.FullName;

        if (BusIds.Entity(listener.Entity, _toHost) is not { } entity) return true;

        // The host runs every listener with this name, so each name goes once for each event.
        if (!_sent.Add((BusTap.RaiseOf(listener), name))) return false;

        var values = BusIds.Swap(args.ReadAll(_keepCallback), _toHost);

        _calls.Add(new BusCall(listener.Key, entity, name, values));

        return false;
    }

    private void Deliver(Message message)
    {
        switch (message)
        {
            case BusEvents events:
                foreach (var shown in events.Events) Show(shown);

                return;

            case BusReply reply:
                Answer(reply);

                return;

            case BusAnswer answer:
                _answers.Heard(answer);

                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(message), message, "a bus message with nowhere to go");
        }
    }

    /// <summary>Hands one event to the listeners here. One that fails doesn't keep the rest of its batch from going.</summary>
    private void Show(BusEvent shown)
    {
        try
        {
            // An event for an agent this copy can't match would reach another one that has the same number here.
            if (ShownOn(shown) is not { } entity || BusIds.IsBagSizeForUnknownAgent(shown, _toLocal)) return;

            BusTap.FindListeners(shown.Key, entity, SideOf(shown.Side), _found);

            var args = BusIds.Swap(shown.Args, _toLocal);

            if (shown.Key == BusKeys.OpenBag) _log($"The host opened bags {BusWire.Text(args)} for this player, {_found.Count} listening here");
            if (_found.Count > 0) BusTap.CallEach(_found, args, null);
        }
        catch (Exception ex)
        {
            _eventFailures.Note($"hand event {shown.Key} from the host to the listeners here", ex);
        }
    }

    /// <summary>
    /// Where an event from the host lands here. A look on a model comes with the host's id for the model's agent, since
    /// the ids of models differ between copies.
    /// </summary>
    private long? ShownOn(BusEvent shown)
    {
        if (BusIds.Entity(shown.Entity, _toLocal) is not { } entity) return null;
        if (entity == 0 || BusKeys.LookOf(shown.Key) == null) return entity;

        var model = GameSingleton.Existing<BattleShowWorld>()?._AgentModelManager?.GetAgentModelByLogicInstanceId(entity);

        return model == null || model.InstanceId == 0 ? null : model.InstanceId;
    }

    /// <summary>Keeps a screen's callback here for the host's answer, and gives the host its token.</summary>
    private BusValue KeepCallback(nint callback)
    {
        if (callback == 0) return BusValue.Nothing;

        var token = NextToken();
        var slot = SlotOf(token);

        Forget(slot);
        _waiting[slot] = new Waiting(token, il2cpp_gchandle_new(callback, false));

        return new CallbackValue(token);
    }

    /// <summary>
    /// Calls the screen's callback with the host's answer. It stays kept after, since the game may call a callback more
    /// than once, until newer ones take its place.
    /// </summary>
    private void Answer(BusReply reply)
    {
        // Tokens given out here start at 1. Anything less would land outside the list of callbacks.
        if (reply.Token <= 0)
        {
            _callbackFailures.Note("give a screen callback the host's answer", $"the host sent token {reply.Token}, which this copy never gave out");

            return;
        }

        var waiting = _waiting[SlotOf(reply.Token)];

        if (waiting.Token != reply.Token || waiting.Handle == 0)
        {
            _callbackFailures.Note("give a screen callback the host's answer", "it stopped waiting");

            return;
        }

        try
        {
            if (!BusTap.Call(il2cpp_gchandle_get_target(waiting.Handle), BusIds.Swap(reply.Args, _toLocal), null))
            {
                _callbackFailures.Note("give a screen callback the host's answer", "the screen couldn't take it");
            }
        }
        catch (Exception ex)
        {
            _callbackFailures.Note("give a screen callback the host's answer", ex);
        }
    }

    private int NextToken()
    {
        _lastToken = _lastToken == int.MaxValue ? 1 : _lastToken + 1;

        return _lastToken;
    }

    private static int SlotOf(int token) => token % MostWaiting;

    private void Forget(int slot)
    {
        if (_waiting[slot].Handle != 0) il2cpp_gchandle_free(_waiting[slot].Handle);

        _waiting[slot] = default;
    }

    private static ListenerSide SideOf(BusSide side) => side switch
    {
        BusSide.Screen => ListenerSide.Screen,
        BusSide.Show => ListenerSide.Show,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "a bus side with no listeners"),
    };

    /// <summary>
    /// The game's rules listening to what a screen tells them, and the screens listening to items changing on this copy.
    /// Calls that stay on this copy aren't tapped at all.
    /// </summary>
    private static bool Wants(int key, ListenerSide side) => side switch
    {
        ListenerSide.Logic => BusKeys.IsSentByScreens(key) && !BusKeys.IsKeptHere(key),
        ListenerSide.Screen => BusKeys.IsOnlyFromHost(key),
        _ => false,
    };
}

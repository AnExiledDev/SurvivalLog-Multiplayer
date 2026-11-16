using System;
using System.Collections.Generic;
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

    private const int MostLoggedFailures = 5;

    private readonly Action<string> _log;
    private readonly Func<bool> _isMine;
    private readonly Func<long, long?> _toHost;
    private readonly Func<long, long?> _toLocal;
    private readonly Action<IReadOnlyList<BusCall>> _send;
    private readonly FriendWorld _world;
    private readonly GameValues.CallbackReader _keepCallback;
    private readonly BusBatches<BusCall> _calls = new(BusBatches<BusCall>.SizeOfCall);
    private readonly HashSet<(long Raise, string Listener)> _sent = new();
    private readonly Waiting[] _waiting = new Waiting[MostWaiting];
    private readonly List<nint> _found = new();
    private int _lastToken;
    private int _failures;

    private FriendBus(FriendSession session, IdTable ids, Func<bool> isMine, Action<string> log)
    {
        _log = log;
        _isMine = isMine;
        _toHost = ids.Host;
        _toLocal = ids.Local;
        _send = session.SendCalls;
        _world = session.World;
        _keepCallback = KeepCallback;
    }

    /// <summary>A screen callback kept alive until the host answers it.</summary>
    private readonly record struct Waiting(int Token, uint Handle);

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
        _sent.Clear();

        for (var i = 0; i < _waiting.Length; i++) Forget(i);
    }

    /// <summary>Sends the host what the screens told the game since the last frame, then hands the listeners here what the host sent.</summary>
    public void Frame()
    {
        if (!_calls.IsEmpty) _calls.Send(_send);

        _sent.Clear();

        while (_world.TakeBus() is { } message) Deliver(message);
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
            var plan => throw new ArgumentOutOfRangeException(nameof(plan), plan, "a call plan with nothing to do"),
        };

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

            default:
                throw new ArgumentOutOfRangeException(nameof(message), message, "a bus message with nowhere to go");
        }
    }

    private void Show(BusEvent shown)
    {
        // An event for an agent this copy can't match would reach another one that has the same number here.
        if (BusIds.Entity(shown.Entity, _toLocal) is not { } entity) return;

        try
        {
            BusTap.FindListeners(shown.Key, entity, SideOf(shown.Side), _found);

            if (_found.Count > 0) BusTap.CallEach(_found, BusIds.Swap(shown.Args, _toLocal), null);
        }
        catch (Exception ex)
        {
            Failed($"Couldn't hand event {shown.Key} from the host to the listeners here: {ex}");
        }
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
        var waiting = _waiting[SlotOf(reply.Token)];

        if (waiting.Token != reply.Token || waiting.Handle == 0)
        {
            Failed("The host answered a screen callback that stopped waiting");

            return;
        }

        try
        {
            if (!BusTap.Call(il2cpp_gchandle_get_target(waiting.Handle), BusIds.Swap(reply.Args, _toLocal), null))
            {
                Failed("A screen callback couldn't take the host's answer");
            }
        }
        catch (Exception ex)
        {
            Failed($"A screen callback failed on the host's answer: {ex}");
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

    private void Failed(string line)
    {
        _failures++;

        if (_failures <= MostLoggedFailures) _log(line);
        if (_failures == MostLoggedFailures) _log("More failures like these aren't logged");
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
        ListenerSide.Screen => BusKeys.IsItemList(key),
        _ => false,
    };
}

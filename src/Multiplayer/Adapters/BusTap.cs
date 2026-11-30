using System;
using System.Collections.Generic;
using BepInEx.Unity.IL2CPP.Hook;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using Il2CppInterop.Runtime;
using Multiplayer.Core;
using static Multiplayer.Adapters.Il2CppApi;
using GameDelegate = Il2CppSystem.Delegate;

namespace Multiplayer.Adapters;

/// <summary>Which part of the game a listener belongs to, by the namespace of its class.</summary>
internal enum ListenerSide
{
    /// <summary>The menus and panels.</summary>
    Screen,

    /// <summary>Models, the camera and sounds.</summary>
    Show,

    /// <summary>The game's rules, which only the host's copy runs for real.</summary>
    Logic,
}

/// <summary>
/// A listener's method: its argument types, and how the game hands each one over. <c>PrintKinds</c> is <c>Kinds</c>
/// with an enum as the number type under it, so an event with an enum argument can still be told apart from a repeat.
/// </summary>
internal sealed record ListenerMethod(
    nint Method, string FullName, ListenerSide? Side, bool IsStatic, int[] Kinds, int[] PrintKinds, nint[] Types, bool[] IsByPointer, int[] Storage,
    int Floats, bool HasCallback)
{
    public int Count => Types.Length;
}

/// <summary>A delegate the mod can call itself: the method that runs for it and the object it runs on.</summary>
internal readonly record struct Callable(ListenerMethod Method, nint Run, nint Target);

/// <summary>A listener whose calls come to the mod first, with what it had before so it can be put back.</summary>
internal sealed record TappedListener(
    int Slot, int Key, long Entity, bool IsGlobal, ListenerSide Side, nint Delegate, Callable Callable, nint OriginalInvoke, nint OriginalCode, nint Handle)
{
    public ListenerMethod Method => Callable.Method;
}

/// <summary>What the mod does with a tapped listener's call.</summary>
internal interface IBusListener
{
    /// <summary>Returns true to let the listener run as it would have.</summary>
    bool Heard(TappedListener listener, BusArgs args);
}

/// <summary>The arguments the game passed a tapped listener, valid only during the call.</summary>
internal readonly unsafe ref struct BusArgs
{
    private const long FirstPrint = unchecked((long)14695981039346656037UL);
    private const long PrintPrime = 1099511628211L;

    /// <summary>Stands in for missing text, so it prints apart from empty text.</summary>
    private const long NoText = 0x6e6f74657874;

    private readonly long* _slots;
    private readonly ListenerMethod _method;

    public BusArgs(ListenerMethod method, long* slots)
    {
        _method = method;
        _slots = slots;
    }

    public int Count => _method.Count;

    /// <summary>Where an argument's value is: in its 8-byte slot, or where the slot points for a big struct.</summary>
    public byte* DataOf(int i) => _method.IsByPointer[i] ? (byte*)_slots[i] : (byte*)(_slots + i);

    /// <summary>The 8 bytes the game passed for the argument at <paramref name="i"/>.</summary>
    public long SlotAt(int i) => _slots[i];

    /// <summary>
    /// A number made from the argument values, the same while they stay the same, or null when one of them is
    /// something other than a number, true or false, or text. It reads the game's memory and makes nothing.
    /// </summary>
    public long? Print()
    {
        var print = FirstPrint;

        for (var i = 0; i < Count; i++)
        {
            if (_method.IsByPointer[i] || ValueOf(i) is not { } value) return null;

            print = unchecked((print ^ value) * PrintPrime);
        }

        return print;
    }

    private long? ValueOf(int i)
    {
        var data = DataOf(i);

        return _method.PrintKinds[i] switch
        {
            TypeBoolean or TypeI1 or TypeU1 => *data,
            TypeChar or TypeI2 or TypeU2 => *(short*)data,
            TypeI4 or TypeU4 or TypeR4 => *(int*)data,
            TypeI8 or TypeU8 or TypeR8 => *(long*)data,
            TypeString => _slots[i] == 0 ? NoText : string.GetHashCode(CharsOf((nint)_slots[i])),
            _ => null,
        };
    }

    /// <summary>The argument as the game's call function takes it.</summary>
    public void* ArgumentOf(int i) => GameValues.Argument(_method.Types[i], DataOf(i));

    /// <summary>Copies the arguments that are 8-byte whole numbers, the only kind an id can be, and returns how many.</summary>
    public int WholeNumbers(Span<long> numbers)
    {
        var found = 0;

        for (var i = 0; i < Count && found < numbers.Length; i++)
        {
            if (_method.Kinds[i] is TypeI8 or TypeU8) numbers[found++] = _slots[i];
        }

        return found;
    }

    /// <summary>The argument at <paramref name="i"/> when it is true or false, or null when it is anything else.</summary>
    public bool? BoolAt(int i) => i < Count && _method.Kinds[i] == TypeBoolean ? *DataOf(i) != 0 : null;

    /// <summary>The argument at <paramref name="i"/> when it is a 4-byte whole number, or null when it is anything else.</summary>
    public int? IntAt(int i) => i < Count && _method.Kinds[i] == TypeI4 ? *(int*)DataOf(i) : null;

    /// <summary>The first argument that is text, or null when there is none.</summary>
    public string? FirstText()
    {
        for (var i = 0; i < Count; i++)
        {
            if (_method.Kinds[i] != TypeString) continue;

            return _slots[i] == 0 ? null : IL2CPP.Il2CppStringToManaged((IntPtr)_slots[i]);
        }

        return null;
    }

    public BusValue[] ReadAll(GameValues.CallbackReader? callbacks)
    {
        var budget = GameValues.MostValues;
        var values = new BusValue[Count];

        for (var i = 0; i < Count; i++) values[i] = GameValues.Read(_method.Types[i], DataOf(i), ref budget, callbacks);

        return values;
    }
}

/// <summary>
/// Puts the mod in front of the game's event listeners. The game calls a listener through the function stored in
/// its delegate, passing the delegate's code field first; a tapped delegate has one of <see cref="BusStubs"/> there
/// and its slot number in the code field, so its calls arrive at <see cref="Heard"/>, which runs the listener only
/// when the mod says so.
/// </summary>
internal static unsafe class BusTap
{
    private const string TappingFailure = "listening in on the game's events";
    private const int FirstPrune = 256;
    private const int MostHeldOnStack = 64;

    /// <summary>How many callbacks of each kind answer at once. A screen calls one back soon, so this is plenty.</summary>
    private const int MostCallbacks = 256;

    /// <summary>
    /// Where the serials of question callbacks start. The host makes one for every question it runs, many a frame, so
    /// they go round their own ring and can't push out a callback the game keeps from a friend's call.
    /// </summary>
    private const long FirstQuestionSerial = 1L << 40;

    private static readonly List<TappedListener?> Slots = new();
    private static readonly Stack<int> FreeSlots = new();
    private static readonly Dictionary<nint, int> SlotOfDelegate = new();
    private static readonly Dictionary<nint, ListenerMethod?> Methods = new();
    private static readonly Dictionary<nint, ListenerSide?> SideOfClass = new();
    private static readonly RaiseNumbers Raises = new();
    private static readonly HashSet<nint> StillRegistered = new();
    private static readonly CallbackProxy?[] Callbacks = new CallbackProxy?[MostCallbacks];
    private static readonly CallbackProxy?[] QuestionCallbacks = new CallbackProxy?[MostCallbacks];

    private static PatchKit? _hooks;
    private static DelegateLayout? _layout;
    private static IBusListener? _listener;
    private static Func<int, ListenerSide, bool>? _wants;
    private static Action<string>? _log;
    private static bool? _isHooked;
    private static INativeDetour? _snapshotDetour;
    private static SnapshotOf? _snapshotOf;
    private static int _pruneAt = FirstPrune;
    private static readonly FailureKinds FailureCounts = new();
    private static long _callbacksMade;
    private static long _questionCallbacksMade;

    /// <summary>How many tapped listeners are running right now, one inside another.</summary>
    public static int Running { get; private set; }

    /// <summary>
    /// How many tapped listeners of the game's logic are running here right now. A call made inside one comes from the
    /// game's rules, not from a player's screen.
    /// </summary>
    public static int LogicRunning { get; private set; }

    public static bool IsActive => _listener != null;

    /// <summary>False when the game's delegates aren't laid out as expected or a hook is missing; nothing is tapped then.</summary>
    public static bool CanTap => _layout != null && _isHooked != false;

    /// <summary>False when raises can't be counted, so a global event may be sent once per listener instead of once.</summary>
    public static bool CountsRaises { get; private set; }

    /// <summary>Keeps the hook kit for <see cref="Start"/>. The hooks go in on the first tap, and then stay in.</summary>
    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;
        _layout = DelegateLayout.Find();
    }

    private delegate nint SnapshotOf(nint dispatcher, int key, nint method);

    /// <summary>
    /// Hooks where the game adds a listener, so new ones are tapped too, and where it copies a key's listeners to call
    /// them, which happens once for each event raised. That one runs for every event in the game, so it is a native
    /// hook: a Harmony hook there would make an object for the dispatcher on every event. The native hook is reported
    /// to Mod Manager, so its code check knows the hook is this mod's.
    /// </summary>
    private static bool HookDispatcher(Action<string> log)
    {
        if (_isHooked is { } isHooked) return isHooked;
        if (_hooks is not { } hooks) return false;

        _isHooked = hooks.Patch(typeof(BusTap), typeof(EventDispatcher), nameof(EventDispatcher.RegisterDelegate),
            new[] { typeof(long), typeof(int), typeof(GameDelegate), typeof(bool) }, postfix: nameof(TapNewListener),
            done: "hooked EventDispatcher.RegisterDelegate", consequence: "screens aren't shared");

        try
        {
            var snapshot = CodeOf(typeof(EventDispatcher), "NativeMethodInfoPtr_GetSnapshotByKey_Public_Il2CppStructArray_1_Int64_Int32_0");

            if (snapshot == 0)
            {
                log($"{HookFailure.Prefix} EventDispatcher.GetSnapshotByKey, some screen updates reach friends twice: it isn't in the game");
            }
            else if (CodeStart.WhyCantHook(new ReadOnlySpan<byte>((void*)snapshot, CodeStart.Length)) is { } why)
            {
                log($"{HookFailure.Prefix} EventDispatcher.GetSnapshotByKey, some screen updates reach friends twice: {why}");
            }
            else
            {
                _snapshotDetour = INativeDetour.CreateAndApply(snapshot, SnapshotHook, out _snapshotOf);
                Claims.Hooked(Plugin.Guid, typeof(EventDispatcher), nameof(EventDispatcher.GetSnapshotByKey));
                CountsRaises = true;
                log("hooked EventDispatcher.GetSnapshotByKey");
            }
        }
        catch (Exception ex)
        {
            hooks.Fail("hooking EventDispatcher.GetSnapshotByKey", ex);
        }

        return _isHooked.Value;
    }

    /// <summary>
    /// Taps every listener <paramref name="wants"/> picks, now and as the game adds them, and hands their calls to
    /// <paramref name="listener"/>. Returns false when tapping can't work here.
    /// </summary>
    public static bool Start(IBusListener listener, Func<int, ListenerSide, bool> wants, Action<string> log)
    {
        if (_layout == null || !HookDispatcher(log) || GameSingleton.Existing<EventDispatcher>() is not { } dispatcher) return false;

        Stop();
        _listener = listener;
        _wants = wants;
        _log = log;
        FailureCounts.Reset();

        try
        {
            TapRegistered(dispatcher);
        }
        catch (Exception ex)
        {
            // Half the listeners tapped would share half of every screen, so none are.
            Stop();
            log($"Couldn't read the game's event listeners, so screens aren't shared: {ex}");

            return false;
        }

        log($"Listening in on {SlotOfDelegate.Count} of the game's event listeners");

        return true;
    }

    /// <summary>Puts every tapped listener back the way it was.</summary>
    public static void Stop()
    {
        foreach (var listener in Slots)
        {
            if (listener != null) PutBack(listener);
        }

        Slots.Clear();
        FreeSlots.Clear();
        SlotOfDelegate.Clear();
        Raises.Clear();
        Array.Clear(Callbacks);
        Array.Clear(QuestionCallbacks);
        _listener = null;
        _wants = null;
        _pruneAt = FirstPrune;
    }

    /// <summary>
    /// A number for the event the listener is hearing now. Every listener of one global event gets the same number,
    /// so the event can be sent once; each call of an entity's listener is its own event. Call it before the listener
    /// runs, at the depth the game raised the event.
    /// </summary>
    public static long RaiseOf(TappedListener listener) => Raises.Of(listener.Key, Running, listener.IsGlobal);

    /// <summary>Where every tapped call lands, from <see cref="BusStubs"/>. Nothing may escape back into the game.</summary>
    public static void Heard(nint slot, long* args, int count)
    {
        try
        {
            if (slot < 0)
            {
                Answer(-slot - 1, args);

                return;
            }

            if (slot >= Slots.Count || Slots[(int)slot] is not { } listener)
            {
                Failed("a call for a listener that isn't tapped any more", null);

                return;
            }

            if (ShouldRun(listener, args)) RunOriginal(listener, args, count);
        }
        catch (Exception ex)
        {
            Failed(TappingFailure, ex);
        }
    }

    /// <summary>
    /// Makes a game callback of <paramref name="delegateClass"/> whose calls go to <paramref name="answer"/> with the
    /// values the game passed, or returns zero when it can't be made. Its code field holds a negative number, so
    /// <see cref="Heard"/> can tell it from a tapped listener. It answers until <see cref="Stop"/>, or until
    /// <see cref="MostCallbacks"/> newer ones were made.
    /// </summary>
    public static nint MakeCallback(nint delegateClass, Action<BusValue[]> answer) => MakeCallback(delegateClass, answer, isForQuestion: false);

    /// <summary>A callback as <see cref="MakeCallback(nint, Action{BusValue[]})"/>, for the host to run a friend's screen question.</summary>
    public static nint MakeQuestionCallback(nint delegateClass, Action<BusValue[]> answer) => MakeCallback(delegateClass, answer, isForQuestion: true);

    private static CallbackProxy?[] RingOf(long serial) => serial >= FirstQuestionSerial ? QuestionCallbacks : Callbacks;

    private static nint MakeCallback(nint delegateClass, Action<BusValue[]> answer, bool isForQuestion)
    {
        if (_layout is not { } layout || delegateClass == 0) return 0;

        var invoke = il2cpp_class_get_method_from_name(delegateClass, "Invoke", -1);

        if (invoke == 0 || MethodOf(invoke) is not { } method) return 0;

        var made = il2cpp_object_new(delegateClass);

        if (made == 0) return 0;

        var stub = BusStubs.For(method.Count, method.Floats);
        var serial = isForQuestion ? FirstQuestionSerial + _questionCallbacksMade++ : _callbacksMade++;

        RingOf(serial)[serial % MostCallbacks] = new CallbackProxy(serial, method, answer);

        // The method pointer gets the stub too, so nothing that calls it directly lands on a null pointer.
        *(nint*)(made + layout.Pointer) = stub;
        *(nint*)(made + layout.Invoke) = stub;
        *(nint*)(made + layout.Method) = invoke;
        *(nint*)(made + layout.Code) = (nint)(-serial - 1);

        return made;
    }

    /// <summary>The listener's method and object, or null when the mod can't call it itself.</summary>
    public static Callable? CallableOf(nint evt)
    {
        if (_layout is not { } layout || evt == 0 || layout.IsMulticast(evt)) return null;

        var method = *(nint*)(evt + layout.Method);
        var target = *(nint*)(evt + layout.Target);

        if (method == 0 || MethodOf(method) is not { } described) return null;

        // An open delegate takes its object as an argument and a closed static one gets one added; neither is a listener.
        if (described.IsStatic == (target != 0)) return null;

        var run = layout.IsVirtual(evt) ? il2cpp_object_get_virtual_method(target, method) : method;

        return run == 0 ? null : new Callable(described, run, target);
    }

    /// <summary>The side a listener belongs to, or null for one outside the parts the mod shares.</summary>
    public static ListenerSide? SideOf(nint evt) => CallableOf(evt) is { } callable ? callable.Method.Side : null;

    /// <summary>
    /// Fills <paramref name="found"/> with the delegates on <paramref name="side"/> listening to <paramref name="key"/>:
    /// the global ones when <paramref name="entity"/> is 0, otherwise the one on that entity.
    /// </summary>
    public static void FindListeners(int key, long entity, ListenerSide side, List<nint> found)
    {
        found.Clear();

        if (GameSingleton.Existing<EventDispatcher>() is not { } dispatcher) return;

        if (entity == 0)
        {
            if (!dispatcher.source_0.ContainsKey(key)) return;

            if (dispatcher.source_0[key] is not { } ids) return;

            for (var i = 0; i < ids.Count; i++) AddIfOnSide(dispatcher, ids[i], key, side, found);

            return;
        }

        if (!dispatcher.source_1.ContainsKey(entity)) return;

        if (dispatcher.source_1[entity] is { } keys && keys.ContainsKey(key)) AddIfOnSide(dispatcher, keys[key], key, side, found);
    }

    /// <summary>The things, like a piece of furniture, that have a listener of their own for <paramref name="key"/>.</summary>
    public static void FindEntitiesListening(int key, List<long> found)
    {
        found.Clear();

        if (GameSingleton.Existing<EventDispatcher>() is not { } dispatcher) return;

        foreach (var entity in dispatcher.source_1)
        {
            if (entity.Value is { } keys && keys.ContainsKey(key)) found.Add(entity.Key);
        }
    }

    /// <summary>
    /// Calls a listener with values from the other copy, without going through a tap. Returns false when the values
    /// don't fit its arguments or the game's code failed; the reason goes to the log.
    /// </summary>
    public static bool Call(nint evt, IReadOnlyList<BusValue> args, GameValues.CallbackMaker? callbacks) =>
        CallableOf(evt) is { } callable && Call(callable, args, callbacks);

    /// <summary>
    /// <see cref="Call(nint, IReadOnlyList{BusValue}, GameValues.CallbackMaker?)"/> for a listener's method, which may be
    /// pointed at another object of its class.
    /// </summary>
    public static bool Call(Callable callable, IReadOnlyList<BusValue> args, GameValues.CallbackMaker? callbacks)
    {
        var method = callable.Method;

        if (method.Count != args.Count)
        {
            Failed($"{method.FullName} takes {method.Count} arguments but {args.Count} came", null);

            return false;
        }

        var storage = stackalloc byte[TotalStorage(method)];
        var arguments = stackalloc void*[Math.Max(method.Count, 1)];
        var offset = 0;

        for (var i = 0; i < method.Count; i++)
        {
            var data = storage + offset;

            GameValues.Write(method.Types[i], args[i], data, 0, callbacks);
            arguments[i] = GameValues.Argument(method.Types[i], data);
            offset += method.Storage[i];
        }

        return Run(callable, arguments);
    }

    /// <summary>
    /// Calls each listener in <paramref name="found"/>, the way the game calls a key's listeners: every one found, even
    /// one an earlier listener took off. Each is held until all have run, so the game can't free one before its turn.
    /// </summary>
    public static void CallEach(List<nint> found, IReadOnlyList<BusValue> args, GameValues.CallbackMaker? callbacks)
    {
        Span<nint> held = found.Count <= MostHeldOnStack ? stackalloc nint[found.Count] : new nint[found.Count];

        for (var i = 0; i < found.Count; i++) held[i] = il2cpp_gchandle_new(found[i], false);

        // The calls go through the handles, so a listener that changes the list can't change which ones run.
        try
        {
            foreach (var handle in held) Call(il2cpp_gchandle_get_target(handle), args, callbacks);
        }
        finally
        {
            foreach (var handle in held) il2cpp_gchandle_free(handle);
        }
    }

    /// <summary>Holds each of <paramref name="found"/> until <see cref="Release"/>, so the game can't free it meanwhile.</summary>
    public static void Hold(List<nint> found, List<nint> held)
    {
        foreach (var evt in found) held.Add(il2cpp_gchandle_new(evt, false));
    }

    public static void Release(List<nint> held)
    {
        foreach (var handle in held) il2cpp_gchandle_free(handle);

        held.Clear();
    }

    private static bool ShouldRun(TappedListener listener, long* args)
    {
        if (_listener is not { } handler) return true;

        try
        {
            return handler.Heard(listener, new BusArgs(listener.Method, args));
        }
        catch (Exception ex)
        {
            // If the mod fails here, the game still has to react to the event as usual.
            Failed(TappingFailure, ex);

            return true;
        }
    }

    private static void Answer(long serial, long* args)
    {
        if (RingOf(serial)[serial % MostCallbacks] is not { } callback || callback.Serial != serial)
        {
            Failed("a callback the game kept longer than screen sharing does", null);

            return;
        }

        callback.Answer(new BusArgs(callback.Method, args).ReadAll(null));
    }

    private static void RunOriginal(TappedListener listener, long* args, int count)
    {
        var heard = new BusArgs(listener.Method, args);
        var arguments = stackalloc void*[Math.Max(count, 1)];

        var isLogic = listener.Side == ListenerSide.Logic;

        for (var i = 0; i < count; i++) arguments[i] = heard.ArgumentOf(i);

        if (isLogic) LogicRunning++;

        try
        {
            Run(listener.Callable, arguments);
        }
        finally
        {
            if (isLogic) LogicRunning--;
        }
    }

    private static bool Run(Callable callable, void** arguments)
    {
        nint exception;

        Running++;

        try
        {
            exception = Invoke(callable.Run, callable.Target, arguments);
        }
        finally
        {
            Running--;
        }

        if (exception == 0) return true;

        // The listener itself failed. The game would have stopped the event there too, so logging it is enough.
        Failed($"{callable.Method.FullName} failed", null, new Il2CppSystem.Exception(exception).ToString());

        return false;
    }

    private static void TapNewListener(long __0, int __1, GameDelegate __2, bool __3)
    {
        if (_listener == null || __2 == null) return;

        try
        {
            Tap(__2.Pointer, __1, __3 ? 0 : __0, __3);
        }
        catch (Exception ex)
        {
            Failed(TappingFailure, ex);
        }
    }

    private static readonly SnapshotOf SnapshotHook = OnSnapshot;

    /// <summary>Called from the game's code, so no error may get out of it.</summary>
    private static nint OnSnapshot(nint dispatcher, int key, nint method)
    {
        try
        {
            CountRaise(key);
        }
        catch (Exception ex)
        {
            Failed(TappingFailure, ex);
        }

        return _snapshotOf?.Invoke(dispatcher, key, method) ?? 0;
    }

    private static void CountRaise(int key)
    {
        if (_listener == null) return;

        Raises.Raised(key, Running);
    }

    private static void TapRegistered(EventDispatcher dispatcher)
    {
        foreach (var pair in dispatcher.source_0)
        {
            if (pair.Value is not { } ids) continue;

            for (var i = 0; i < ids.Count; i++) TryTap(dispatcher, ids[i], pair.Key, 0, true);
        }

        foreach (var entity in dispatcher.source_1)
        {
            if (entity.Value is not { } keys) continue;

            foreach (var pair in keys) TryTap(dispatcher, pair.Value, pair.Key, entity.Key, false);
        }
    }

    /// <summary>Taps one listener. One that can't be tapped is left as it was, and the rest are still tapped.</summary>
    private static void TryTap(EventDispatcher dispatcher, long id, int key, long entity, bool isGlobal)
    {
        try
        {
            Tap(DelegateOf(dispatcher, id), key, entity, isGlobal);
        }
        catch (Exception ex)
        {
            Failed(TappingFailure, ex);
        }
    }

    private static void Tap(nint evt, int key, long entity, bool isGlobal)
    {
        if (_layout is not { } layout || evt == 0) return;

        if (SlotOfDelegate.TryGetValue(evt, out var tapped))
        {
            // One delegate has one code field, so it can carry only one key.
            if (Slots[tapped] is { } first && new ListenerRegistration(first.Key, first.Entity, first.IsGlobal).MovedTo(new ListenerRegistration(key, entity, isGlobal)) is { } moved)
            {
                Failed("a tapped listener added again for another event", null, moved);
            }

            return;
        }

        if (CallableOf(evt) is not { } callable || callable.Method.Side is not { } side) return;
        if (_wants?.Invoke(key, side) != true) return;

        var slot = TakeSlot();
        var original = *(nint*)(evt + layout.Invoke);
        var originalCode = *(nint*)(evt + layout.Code);

        // The handle keeps the delegate, and so its slot, alive until it's put back.
        Slots[slot] = new TappedListener(slot, key, entity, isGlobal, side, evt, callable, original, originalCode, il2cpp_gchandle_new(evt, false));
        SlotOfDelegate[evt] = slot;
        *(nint*)(evt + layout.Code) = slot;
        *(nint*)(evt + layout.Invoke) = BusStubs.For(callable.Method.Count, callable.Method.Floats);
    }

    private static void PutBack(TappedListener listener)
    {
        if (_layout is not { } layout) return;

        var evt = listener.Delegate;

        *(nint*)(evt + layout.Invoke) = listener.OriginalInvoke;
        SetReference(evt, (nint*)(evt + layout.Code), listener.OriginalCode);
        il2cpp_gchandle_free(listener.Handle);
    }

    private static int TakeSlot()
    {
        if (FreeSlots.Count == 0 && Slots.Count >= _pruneAt) Prune();

        if (FreeSlots.Count > 0) return FreeSlots.Pop();

        // Slot 0 stays empty. A call that reaches the stub without going through the delegate comes with 0 where the
        // slot would be, and has to land on no listener rather than on the first one tapped.
        if (Slots.Count == 0) Slots.Add(null);

        Slots.Add(null);

        return Slots.Count - 1;
    }

    /// <summary>Puts back the listeners the game has dropped, so their slots can be used again.</summary>
    private static void Prune()
    {
        if (GameSingleton.Existing<EventDispatcher>() is not { } dispatcher) return;

        StillRegistered.Clear();

        foreach (var pair in dispatcher.events)
        {
            if (pair.Value?.evt is { } evt) StillRegistered.Add(evt.Pointer);
        }

        for (var slot = 0; slot < Slots.Count; slot++)
        {
            if (Slots[slot] is not { } listener || StillRegistered.Contains(listener.Delegate)) continue;

            PutBack(listener);
            Slots[slot] = null;
            SlotOfDelegate.Remove(listener.Delegate);
            FreeSlots.Push(slot);
        }

        _pruneAt = Math.Max(FirstPrune, SlotOfDelegate.Count * 2);
    }

    private static nint DelegateOf(EventDispatcher dispatcher, long id)
    {
        if (!dispatcher.events.ContainsKey(id)) return 0;

        var listener = dispatcher.events[id]?.evt;

        return listener == null ? 0 : listener.Pointer;
    }

    private static void AddIfOnSide(EventDispatcher dispatcher, long id, int key, ListenerSide side, List<nint> found)
    {
        if (!dispatcher.events.ContainsKey(id) || dispatcher.events[id] is not { } data) return;
        if (data.evtName != key || data.evt is not { } evt) return;

        if (SideOf(evt.Pointer) == side) found.Add(evt.Pointer);
    }

    private static ListenerMethod? MethodOf(nint method)
    {
        if (Methods.TryGetValue(method, out var known)) return known;

        var described = Describe(method);

        Methods[method] = described;

        return described;
    }

    /// <summary>Null for a method the stubs can't stand in for.</summary>
    private static ListenerMethod? Describe(nint method)
    {
        var count = (int)il2cpp_method_get_param_count(method);
        var owner = il2cpp_method_get_class(method);

        if (count > BusStubs.MostArgs)
        {
            // No listener in this game build takes more (a GameBuild test checks), so one that does came with an update.
            LogOnce("too many arguments", $"{HookFailure.Prefix} {FullName(method)}, its screen isn't shared: it takes {count} arguments and at most {BusStubs.MostArgs} can be passed on");

            return null;
        }

        if (il2cpp_class_is_valuetype(owner)) return null;
        if (il2cpp_type_get_type(il2cpp_method_get_return_type(method)) != TypeVoid) return null;

        var kinds = new int[count];
        var printKinds = new int[count];
        var types = new nint[count];
        var isByPointer = new bool[count];
        var storage = new int[count];
        var floats = 0;
        var hasCallback = false;

        for (var i = 0; i < count; i++)
        {
            var type = il2cpp_method_get_param(method, (uint)i);

            if (type == 0 || il2cpp_type_is_byref(type)) return null;

            var kind = il2cpp_type_get_type(type);

            // A method shared between generic copies doesn't say what its arguments are.
            if (kind is TypeVar or TypeMethodVar) return null;

            // A raw pointer and the like would reach the host as nothing, so the host would run the listener with the wrong value.
            if (!GameValues.CanPass(type))
            {
                Failed("a listener takes an argument that can't be passed on, so it isn't shared", null, FullName(method));

                return null;
            }

            var klass = il2cpp_class_from_type(type);

            kinds[i] = kind;
            printKinds[i] = kind == TypeValueType && il2cpp_class_is_enum(klass) ? il2cpp_type_get_type(il2cpp_class_enum_basetype(klass)) : kind;
            types[i] = type;
            isByPointer[i] = IsPassedByPointer(klass);
            storage[i] = GameValues.StorageOf(type);
            hasCallback |= il2cpp_class_is_subclass_of(klass, Il2CppClassPointerStore<GameDelegate>.NativeClassPtr, false);

            if (kinds[i] is TypeR4 or TypeR8) floats |= 1 << i;
        }

        return new ListenerMethod(method, FullName(method), SideFor(owner), IsStatic(method), kinds, printKinds, types, isByPointer, storage, floats, hasCallback);
    }

    /// <summary>The game passes a struct in a register only when it is 1, 2, 4 or 8 bytes; any other struct comes as a pointer.</summary>
    private static bool IsPassedByPointer(nint klass)
    {
        if (!il2cpp_class_is_valuetype(klass)) return false;

        uint align = 0;
        var size = il2cpp_class_value_size(klass, ref align);

        return size is not (1 or 2 or 4 or 8);
    }

    private static ListenerSide? SideFor(nint klass)
    {
        if (SideOfClass.TryGetValue(klass, out var known)) return known;

        var outermost = Outermost(klass);
        var space = Text(il2cpp_class_get_namespace(outermost));
        var name = Text(il2cpp_class_get_name(outermost));
        ListenerSide? side = IsIn(space, "GameCore.HotUpdate.ReduxUI") ? ListenerSide.Screen
            : IsIn(space, "GameCore.HotUpdate.Battle.Show") ? ListenerSide.Show
            : IsIn(space, "GameCore.HotUpdate.Battle.Logic") ? ListenerSide.Logic
            : space == "GameCore.HotUpdate" && name == "FmodManager" ? ListenerSide.Show
            : null;

        SideOfClass[klass] = side;

        return side;
    }

    private static bool IsIn(string space, string root) => space == root || space.StartsWith(root + ".", StringComparison.Ordinal);

    private static int TotalStorage(ListenerMethod method)
    {
        var total = 0;

        foreach (var bytes in method.Storage) total += bytes;

        return total;
    }

    /// <summary>Logs a problem. It runs inside calls from the game's code, so no exception may leave it, not even one from the log itself.</summary>
    private static void Failed(string what, Exception? ex) => Failed(what, ex, null);

    /// <summary>
    /// Logs <paramref name="message"/> the first time <paramref name="kind"/> happens in a session, and never again then.
    /// Like <see cref="Failed(string, Exception?)"/>, no exception may leave it.
    /// </summary>
    private static void LogOnce(string kind, string message)
    {
        try
        {
            if (FailureCounts.Note(kind) == 1) _log?.Invoke(message);
        }
        catch
        {
            // Nowhere left to report it.
        }
    }

    /// <param name="kind">What failed, counted on its own. Keep anything that changes each time in <paramref name="detail"/>.</param>
    /// <param name="detail">Made into text only when this one is logged.</param>
    private static void Failed(string kind, Exception? ex, object? detail)
    {
        try
        {
            if (FailureCounts.Note(kind) is not { } count) return;

            var what = detail == null ? kind : $"{kind}: {detail}";

            if (count > 1) what = $"{what} ({count} times so far)";

            if (ex != null && _hooks != null) _hooks.Fail(what, ex);
            else _log?.Invoke(ex == null ? $"Screen sharing: {what}" : $"Screen sharing: {what}: {ex}");
        }
        catch
        {
            // Nowhere left to report it.
        }
    }

    /// <summary>Where the game keeps a delegate's parts, read from the runtime by name so a new Unity build can't move them unseen.</summary>
    private sealed record CallbackProxy(long Serial, ListenerMethod Method, Action<BusValue[]> Answer);

    private sealed record DelegateLayout(int Pointer, int Invoke, int Target, int Method, int Code, int VirtualFlag, int Delegates)
    {
        public bool IsMulticast(nint evt) => *(nint*)(evt + Delegates) != 0;

        public bool IsVirtual(nint evt) => *(byte*)(evt + VirtualFlag) != 0;

        public static DelegateLayout? Find()
        {
            nint single = Il2CppClassPointerStore<GameDelegate>.NativeClassPtr;
            nint multicast = Il2CppClassPointerStore<Il2CppSystem.MulticastDelegate>.NativeClassPtr;

            if (single == 0 || multicast == 0) return null;

            var offsets = new[]
            {
                OffsetOf(single, "method_ptr"), OffsetOf(single, "invoke_impl"), OffsetOf(single, "m_target"), OffsetOf(single, "method"),
                OffsetOf(single, "method_code"), OffsetOf(single, "method_is_virtual"), OffsetOf(multicast, "delegates"),
            };

            if (Array.IndexOf(offsets, -1) >= 0) return null;

            return new DelegateLayout(offsets[0], offsets[1], offsets[2], offsets[3], offsets[4], offsets[5], offsets[6]);
        }

        private static int OffsetOf(nint klass, string name)
        {
            var field = il2cpp_class_get_field_from_name(klass, name);

            return field == 0 ? -1 : (int)il2cpp_field_get_offset(field);
        }
    }
}

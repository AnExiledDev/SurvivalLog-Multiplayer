using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>How a look the host's game sets on a model goes to friends.</summary>
public enum LookKind : byte
{
    /// <summary>Sets one thing on the model, like its head bar, so only the newest of the kind counts.</summary>
    State,

    /// <summary>Sets the thing its first value names, like one part of the model, so only the newest for that name counts.</summary>
    Named,

    /// <summary>Plays something, like a talk bubble, so every one goes, right away.</summary>
    Play,
}

/// <summary>
/// Decides which looks the host's game set on a model go to friends, and when. The game sets some every frame (a
/// cooking bar) or every quarter second with nothing new (a stove's bar staying hidden). So each frame's looks on a
/// model are kept together; a frame that sets exactly what friends got last time is dropped, and the rest go at most
/// once per <c>every</c> for each model, with the newest of each kind. Looks on one model go in the order the host's
/// game set them, since many of them draw the same head bar: hiding it after a cooking bar must still hide it.
/// </summary>
/// <typeparam name="T">What keeps one look's values. The pacer hands each one back for reuse once it is sent or dropped.</typeparam>
public sealed class LookPacer<T>
    where T : class
{
    private readonly long _every;
    private readonly Func<T> _make;
    private readonly Stack<T> _free = new();
    private readonly List<T> _lent = new();
    private readonly Dictionary<long, Model> _models = new();
    private readonly List<Model> _touched = new();
    private readonly List<Model> _holding = new();

    public LookPacer(long every, Func<T> make)
    {
        _every = every;
        _make = make;
    }

    /// <summary>
    /// Takes a look the host's game just set on <paramref name="model"/>, and returns where to keep its values.
    /// <paramref name="print"/> is made from its values, or null when they can't be compared.
    /// </summary>
    public T Heard(long model, int key, long? print, LookKind kind)
    {
        if (!_models.TryGetValue(model, out var looks))
        {
            looks = new Model();
            _models[model] = looks;
        }

        if (looks.Frame.Count == 0) _touched.Add(looks);

        var values = _free.Count > 0 ? _free.Pop() : _make();
        var plays = kind == LookKind.Play || (kind == LookKind.Named && print == null);

        looks.Frame.Add(new Look(key, print, plays ? LookKind.Play : kind, values));

        return values;
    }

    /// <summary>
    /// Ends a frame at <paramref name="now"/>: fills <paramref name="due"/> with the looks to send, model by model in
    /// the order they were set. Their values stay as they are until the next call.
    /// </summary>
    public void Frame(long now, List<T> due)
    {
        due.Clear();

        foreach (var lent in _lent) _free.Push(lent);

        _lent.Clear();

        foreach (var looks in _touched) Settle(looks);

        _touched.Clear();

        var kept = 0;

        for (var i = 0; i < _holding.Count; i++)
        {
            var looks = _holding[i];

            if (!looks.HasPlay && looks.HasSent && now - looks.SentAt < _every)
            {
                _holding[kept++] = looks;
                continue;
            }

            SendHeld(looks, now, due);
        }

        _holding.RemoveRange(kept, _holding.Count - kept);
    }

    /// <summary>
    /// Fills <paramref name="due"/> with the newest look of each kind friends got on every model, in the order they were
    /// sent, for a friend who just came and missed them. Plays are over, so they don't go again. The values stay as they
    /// are until the next <see cref="Frame"/>.
    /// </summary>
    public void Replay(List<T> due)
    {
        due.Clear();

        foreach (var looks in _models.Values)
        {
            foreach (var look in looks.Newest) due.Add(look.Values);
        }
    }

    /// <summary>Forgets a model that is gone, with every look kept for it.</summary>
    public void Drop(long model)
    {
        if (!_models.Remove(model, out var looks)) return;

        foreach (var look in looks.Frame) _free.Push(look.Values);
        foreach (var look in looks.Held) _free.Push(look.Values);
        foreach (var look in looks.Newest) _free.Push(look.Values);

        looks.Frame.Clear();
        looks.Held.Clear();
        _touched.Remove(looks);
        _holding.Remove(looks);
    }

    public void Clear()
    {
        foreach (var lent in _lent) _free.Push(lent);

        foreach (var looks in _models.Values)
        {
            foreach (var look in looks.Frame) _free.Push(look.Values);
            foreach (var look in looks.Held) _free.Push(look.Values);
            foreach (var look in looks.Newest) _free.Push(look.Values);
        }

        _lent.Clear();
        _models.Clear();
        _touched.Clear();
        _holding.Clear();
    }

    /// <summary>Folds a model's frame into what waits to go, unless it sets exactly what friends got last.</summary>
    private void Settle(Model looks)
    {
        var frame = looks.Frame;

        for (var i = frame.Count - 1; i >= 0; i--)
        {
            if (Later(frame, i) >= 0) Free(frame, i);
        }

        if (looks.Held.Count == 0 && IsSent(looks, frame))
        {
            for (var i = frame.Count - 1; i >= 0; i--) Free(frame, i);

            return;
        }

        if (looks.Held.Count == 0) _holding.Add(looks);

        foreach (var look in frame)
        {
            var older = Earlier(looks.Held, look);

            if (older >= 0) Free(looks.Held, older);
            if (look.Kind == LookKind.Play) looks.HasPlay = true;

            looks.Held.Add(look);
        }

        frame.Clear();
    }

    private void SendHeld(Model looks, long now, List<T> due)
    {
        looks.Sent.Clear();

        foreach (var look in looks.Held)
        {
            var isPlay = look.Kind == LookKind.Play;

            due.Add(look.Values);
            looks.Sent.Add(new Sent(look.Key, isPlay ? null : look.Print));

            // A play is over once sent. Anything else stays set on the model, so it is kept for a friend who comes later.
            if (isPlay) _lent.Add(look.Values);
            else KeepNewest(looks, look);
        }

        looks.Held.Clear();
        looks.HasPlay = false;
        looks.HasSent = true;
        looks.SentAt = now;
    }

    /// <summary>Keeps <paramref name="look"/> as the newest of its kind on the model, last in the order sent.</summary>
    private void KeepNewest(Model looks, Look look)
    {
        var older = Earlier(looks.Newest, look);

        if (older >= 0) Free(looks.Newest, older);

        looks.Newest.Add(look);
    }

    /// <summary>True when <paramref name="frame"/> sets exactly what friends got last time, each value known.</summary>
    private static bool IsSent(Model looks, List<Look> frame)
    {
        if (frame.Count != looks.Sent.Count) return false;

        for (var i = 0; i < frame.Count; i++)
        {
            var look = frame[i];
            var sent = looks.Sent[i];

            if (look.Kind == LookKind.Play || look.Print is not { } print || sent.Print != print || sent.Key != look.Key) return false;
        }

        return true;
    }

    /// <summary>The index of a later look in <paramref name="looks"/> that sets what the one at <paramref name="at"/> sets, or -1.</summary>
    private static int Later(List<Look> looks, int at)
    {
        for (var i = at + 1; i < looks.Count; i++)
        {
            if (SetsSame(looks[i], looks[at])) return i;
        }

        return -1;
    }

    private static int Earlier(List<Look> looks, Look look)
    {
        for (var i = 0; i < looks.Count; i++)
        {
            if (SetsSame(looks[i], look)) return i;
        }

        return -1;
    }

    private static bool SetsSame(Look one, Look other) =>
        one.Key == other.Key
        && one.Kind == other.Kind
        && one.Kind switch
        {
            LookKind.State => true,
            LookKind.Named => one.Print == other.Print,
            LookKind.Play => false,
            _ => throw new ArgumentOutOfRangeException(nameof(one), one.Kind, "a look of no kind"),
        };

    private void Free(List<Look> looks, int at)
    {
        _free.Push(looks[at].Values);
        looks.RemoveAt(at);
    }

    private readonly record struct Look(int Key, long? Print, LookKind Kind, T Values);

    private readonly record struct Sent(int Key, long? Print);

    private sealed class Model
    {
        public readonly List<Look> Frame = new();
        public readonly List<Look> Held = new();
        public readonly List<Sent> Sent = new();

        // The newest look of each kind friends got, which a friend who comes later still needs.
        public readonly List<Look> Newest = new();
        public bool HasPlay;
        public bool HasSent;
        public long SentAt;
    }
}

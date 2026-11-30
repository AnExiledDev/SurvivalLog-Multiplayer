using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Multiplayer.Core;

/// <summary>
/// Names a question a friend's screen asks the same way on both sides: its key, entity, listener and arguments, with
/// the host's ids and the callback as <see cref="CallbackValue"/> 0, so asking it again gives the same name.
/// </summary>
public static class QuestionIds
{
    public static string Of(BusCall question) =>
        $"{question.Key}/{question.Entity}/{question.Listener}/{BusWire.Fingerprint(question.Args)}";
}

/// <summary>What the friend's copy has from the host for a question, and whether this was the first time it was asked.</summary>
public readonly record struct HostAnswer(IReadOnlyList<BusValue>? Answer, bool IsNew);

/// <summary>
/// The host's answers to the questions a friend's screens ask, kept on the friend's copy. A screen reads its answer as
/// soon as it asks, long before anything could come back from the host, so the copy answers from what it kept.
/// </summary>
public sealed class HostAnswers
{
    /// <summary>The host keeps the same number, dropping the same ones, so neither side keeps a question the other dropped.</summary>
    public const int MostQuestions = 256;

    private readonly Newest<IReadOnlyList<BusValue>?> _answers = new(MostQuestions);
    private int? _sharingStarts;

    /// <summary>The host's answer, or null when none came yet. The first ask keeps the question for the host's answer.</summary>
    public HostAnswer Ask(BusCall question)
    {
        var id = QuestionIds.Of(question);

        if (_answers.TryGet(id, out var answer)) return new HostAnswer(answer, IsNew: false);

        _answers.Put(id, null);

        return new HostAnswer(null, IsNew: true);
    }

    /// <summary>Keeps the host's answer for the next time a screen asks. An answer to a question dropped to make room is ignored.</summary>
    public void Heard(BusAnswer answer) => _answers.Replace(QuestionIds.Of(answer.Question), answer.Answer);

    /// <summary>Forgets every question, for when the screens start or stop showing the host's.</summary>
    public void Clear() => _answers.Clear();

    /// <summary>
    /// Takes <see cref="FriendSession.SharingStarts"/> each frame. When the host started sharing again since the last
    /// call, it forgot every question this copy asked, so the answers here are forgotten too and this returns true: the
    /// questions asked up front need asking again. The first call only notes the count.
    /// </summary>
    public bool FollowSharing(int sharingStarts)
    {
        var isRestarted = _sharingStarts is { } seen && seen != sharingStarts;
        _sharingStarts = sharingStarts;

        if (isRestarted) Clear();

        return isRestarted;
    }
}

/// <summary>
/// The questions one friend's screens asked, kept on the host so its game can answer them again whenever what it sends
/// that friend could change an answer.
/// </summary>
public sealed class FriendQuestions
{
    /// <summary>
    /// How many questions the host's game runs for one friend in a frame. A friend with many boxes open can have hundreds,
    /// and running them all every frame something goes out costs the host a frame. The rest wait for the next frames.
    /// </summary>
    public const int MostRunsPerFrame = 32;

    private static readonly Comparison<AskedQuestion> LongestWaitingFirst = (a, b) =>
        a.LastRun != b.LastRun ? a.LastRun.CompareTo(b.LastRun) : a.AskedAt.CompareTo(b.AskedAt);

    private readonly Newest<AskedQuestion> _asked = new(HostAnswers.MostQuestions);
    private readonly List<AskedQuestion> _all = new();
    private readonly List<AskedQuestion> _due = new();
    private long _asks;
    private long _runs;
    private long _changedAt;

    /// <summary>
    /// Keeps the questions to answer. The friend sends one only when its copy has no answer for it, so a question
    /// already kept here is answered again even when the answer didn't change.
    /// </summary>
    public void Ask(IReadOnlyList<BusCall> questions)
    {
        foreach (var question in questions) _asked.Put(QuestionIds.Of(question), new AskedQuestion(question, ++_asks));
    }

    /// <summary>
    /// The questions to answer now, at most <see cref="MostRunsPerFrame"/>. New ones come first. When something goes to
    /// the friend, what changed on the host can change any answer, so every question runs again over the next frames,
    /// the one run longest ago first. The list is reused on the next call.
    /// </summary>
    public IReadOnlyList<AskedQuestion> Due(bool isSending)
    {
        // A question last run at or before this point may have an old answer. New ones have run 0, so they always qualify.
        if (isSending) _changedAt = _runs;

        _all.Clear();
        _due.Clear();
        _asked.AddValuesTo(_all);

        foreach (var asked in _all)
        {
            if (asked.LastRun <= _changedAt) _due.Add(asked);
        }

        _due.Sort(LongestWaitingFirst);

        if (_due.Count > MostRunsPerFrame) _due.RemoveRange(MostRunsPerFrame, _due.Count - MostRunsPerFrame);

        foreach (var asked in _due) asked.Ran(++_runs);

        return _due;
    }

    public void Clear() => _asked.Clear();
}

/// <summary>One question a friend's screens asked, with the last answer the host sent for it.</summary>
public sealed class AskedQuestion
{
    private string? _lastAnswer;

    public AskedQuestion(BusCall question, long askedAt)
    {
        Question = question;
        AskedAt = askedAt;
    }

    public BusCall Question { get; }

    /// <summary>The order the questions were asked in, so new ones run oldest first.</summary>
    public long AskedAt { get; }

    /// <summary>When the host's game last ran it, counted in runs, or zero before the first. One that gave no answer waits for the next send.</summary>
    public long LastRun { get; private set; }

    public void Ran(long run) => LastRun = run;

    /// <summary>Remembers the host's answer. False when it matches the last one sent, which the friend already has.</summary>
    public bool Remember(IReadOnlyList<BusValue> answer)
    {
        var fingerprint = BusWire.Fingerprint(answer);

        if (fingerprint == _lastAnswer) return false;

        _lastAnswer = fingerprint;

        return true;
    }
}

/// <summary>Up to a set number of values by id. Making room drops the one put longest ago; putting one again makes it the newest.</summary>
public sealed class Newest<TValue>
{
    private readonly int _most;
    private readonly Dictionary<string, LinkedListNode<KeyValuePair<string, TValue>>> _byId = new();
    private readonly LinkedList<KeyValuePair<string, TValue>> _order = new();

    public Newest(int most) => _most = most;

    public int Count => _order.Count;

    public bool TryGet(string id, [MaybeNullWhen(false)] out TValue value)
    {
        if (_byId.TryGetValue(id, out var node))
        {
            value = node.Value.Value;
            return true;
        }

        value = default;

        return false;
    }

    public void Put(string id, TValue value)
    {
        if (_byId.Remove(id, out var old)) _order.Remove(old);

        if (_order.Count >= _most) DropOldest();

        _byId[id] = _order.AddLast(new KeyValuePair<string, TValue>(id, value));
    }

    /// <summary>Changes the value of an id still kept, leaving its place as it was. Returns false for an id not kept.</summary>
    public bool Replace(string id, TValue value)
    {
        if (!_byId.TryGetValue(id, out var node)) return false;

        node.Value = new KeyValuePair<string, TValue>(id, value);

        return true;
    }

    /// <summary>Adds every value to <paramref name="into"/>, oldest first.</summary>
    public void AddValuesTo(List<TValue> into)
    {
        foreach (var pair in _order) into.Add(pair.Value);
    }

    public void Clear()
    {
        _byId.Clear();
        _order.Clear();
    }

    private void DropOldest()
    {
        var oldest = _order.First;

        if (oldest is null) return;

        _byId.Remove(oldest.Value.Key);
        _order.RemoveFirst();
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Show;
using Multiplayer.Core;
using static Multiplayer.Adapters.Il2CppApi;

namespace Multiplayer.Adapters;

/// <summary>
/// Sends friends what the host's game shows on its models, like a stove's cooking bar or a plant's growth, which the
/// game's rules set and which only run on the host. A model's id differs between copies, so each look goes with the
/// host's id for the model's agent, which friends know.
/// </summary>
internal sealed class WorldLooks
{
    /// <summary>A quarter second: a bar that fills while cooking still moves smoothly, and an idle stove sends nothing.</summary>
    private static readonly long Every = Stopwatch.Frequency / 4;

    private readonly Action<BusEvent> _send;
    private readonly Failures _failures;
    private readonly LookPacer<KeptLook> _pacer = new(Every, () => new KeptLook());
    private readonly Dictionary<long, long> _agentOfModel = new();
    private readonly List<KeptLook> _due = new();
    private readonly List<long> _goneModels = new();

    public WorldLooks(Action<BusEvent> send, Action<string> log)
    {
        _send = send;
        _failures = new Failures(log);
    }

    /// <summary>Takes a look the host's game set on a model, for <see cref="Frame"/> to send.</summary>
    public void Heard(TappedListener listener, BusArgs args)
    {
        // The game is showing the host what the host's mouse points at; each friend's copy shows them what they point at.
        if (BusTap.LogicRunning > 0) return;

        if (BusKeys.LookOf(listener.Key) is not { } kind || AgentOf(listener.Entity) is not { } agent) return;

        var print = args.Print();
        var kept = _pacer.Heard(agent, listener.Key, print, kind);

        kept.Keep(listener.Key, agent, listener.Method, args, print != null);
    }

    /// <summary>Sends the looks due this frame.</summary>
    public void Frame()
    {
        _pacer.Frame(Stopwatch.GetTimestamp(), _due);
        Send(_send);
    }

    /// <summary>
    /// Sends one friend who just came the last looks everyone else got, like a plant's growth set once while their save
    /// loaded. The game may never set those again.
    /// </summary>
    public void SendLastTo(Action<BusEvent> send)
    {
        _pacer.Replay(_due);
        Send(send);
    }

    /// <summary>Forgets an agent the host's game took away, so its looks aren't kept for the rest of the session.</summary>
    public void Drop(long agent)
    {
        _pacer.Drop(agent);
        _goneModels.Clear();

        foreach (var (model, agentOf) in _agentOfModel)
        {
            if (agentOf == agent) _goneModels.Add(model);
        }

        foreach (var model in _goneModels) _agentOfModel.Remove(model);
    }

    public void Clear()
    {
        _pacer.Clear();
        _agentOfModel.Clear();
        _due.Clear();
    }

    private void Send(Action<BusEvent> send)
    {
        // One at a time, so a look that can't be read doesn't keep the others from going.
        foreach (var kept in _due)
        {
            try
            {
                send(kept.Event());
            }
            catch (Exception ex)
            {
                _failures.Note("send friends a look from the host's models", ex);
            }
        }
    }

    /// <summary>The logic id of the agent the host's model <paramref name="model"/> draws, or null when it draws none.</summary>
    private long? AgentOf(long model)
    {
        if (_agentOfModel.TryGetValue(model, out var known)) return known;

        var agent = GameSingleton.Existing<BattleShowWorld>()?._AgentModelManager?.GetAgentModel(model)?.logicInstanceId ?? 0;

        if (agent == 0) return null;

        _agentOfModel[model] = agent;

        return agent;
    }

    /// <summary>
    /// One look's values, kept past the game's call. Plain values are copied as they are and turned into bus values only
    /// when sent, so a look that is dropped as a repeat makes nothing.
    /// </summary>
    private sealed unsafe class KeptLook
    {
        private const int MostPlain = 8;

        private readonly long[] _words = new long[MostPlain];
        private readonly string?[] _texts = new string?[MostPlain];
        private ListenerMethod? _method;
        private BusValue[]? _read;
        private int _key;
        private long _agent;

        public void Keep(int key, long agent, ListenerMethod method, BusArgs args, bool isPlain)
        {
            _key = key;
            _agent = agent;
            _method = method;
            _read = null;

            if (!isPlain || method.Count > MostPlain)
            {
                _read = args.ReadAll(null);
                return;
            }

            for (var i = 0; i < method.Count; i++)
            {
                var word = args.SlotAt(i);

                _words[i] = word;

                if (method.Kinds[i] == TypeString && !IsSameText(_texts[i], (nint)word)) _texts[i] = ReadString((nint)word);
            }
        }

        public BusEvent Event() => new(BusSide.Show, _key, _agent, _read ?? ReadKept());

        private BusValue[] ReadKept()
        {
            if (_method is not { } method) throw new InvalidOperationException("a look sent before it was kept");

            var budget = GameValues.MostValues;
            var values = new BusValue[method.Count];

            fixed (long* words = _words)
            {
                for (var i = 0; i < method.Count; i++) values[i] = ValueAt(method, i, (byte*)(words + i), ref budget);
            }

            return values;
        }

        private BusValue ValueAt(ListenerMethod method, int i, byte* word, ref int budget)
        {
            if (method.Kinds[i] != TypeString) return GameValues.Read(method.Types[i], word, ref budget, null);

            return _texts[i] is { } text ? new TextValue(text) : BusValue.Nothing;
        }

        /// <summary>True when <paramref name="kept"/> already holds the game's text, so a cooking bar's name isn't copied every frame.</summary>
        private static bool IsSameText(string? kept, nint text) =>
            kept == null ? text == 0 : text != 0 && kept.AsSpan().SequenceEqual(CharsOf(text));
    }
}

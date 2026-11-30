using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>What a connection said to one message.</summary>
public enum SendResult
{
    Sent,

    /// <summary>Too much already waits to go out. The same message can go once some of that has.</summary>
    Full,

    /// <summary>Sending again won't help, like a message that is too big.</summary>
    Failed,
}

/// <summary>
/// Keeps the reliable messages a connection refuses because it is full, and sends them later in the order they were
/// sent, with every later reliable message to that player waiting behind them. Steam refuses messages to a player once
/// about half a megabyte waits to go to them, so a save sent faster than the network takes it would lose pieces.
/// Unreliable messages are never kept, since they are sent again soon anyway.
/// </summary>
public sealed class HeldSends
{
    /// <summary>A player whose connection took nothing for this long is gone, so what waits for them is dropped.</summary>
    public const double GiveUpSeconds = 30;

    /// <summary>What may wait for one player before it is all dropped, so a player who can't keep up can't fill the memory.</summary>
    public const long MostBytes = 96L * 1024 * 1024;

    private readonly Func<ulong, byte[], bool, SendResult> _send;
    private readonly Action<string> _log;
    private readonly long _mostBytes;
    private readonly Dictionary<ulong, Line> _lines = new();
    private readonly List<ulong> _finished = new();

    /// <summary>
    /// Players whose line was dropped and who haven't been handed to <see cref="TakeDropped"/> yet. Nothing more goes to
    /// them until then: a reliable message sent after the dropped ones would arrive with a hole in front of it.
    /// </summary>
    private readonly HashSet<ulong> _dropped = new();

    public HeldSends(Func<ulong, byte[], bool, SendResult> send, Action<string> log, long mostBytes = MostBytes)
    {
        _send = send;
        _log = log;
        _mostBytes = mostBytes;
    }

    /// <summary>How many messages wait to go to <paramref name="player"/>.</summary>
    public int WaitingFor(ulong player) => _lines.TryGetValue(player, out var line) ? line.Messages.Count : 0;

    /// <summary>
    /// Adds every player whose line was dropped since the last call to <paramref name="into"/>, and lets messages go to
    /// them again. The caller cuts each one off, so the next messages start a new session instead of one with a hole.
    /// </summary>
    public void TakeDropped(List<ulong> into)
    {
        if (_dropped.Count == 0) return;

        into.AddRange(_dropped);
        _dropped.Clear();
    }

    /// <summary>Forgets what waits for <paramref name="player"/>, for a connection that was shut.</summary>
    public void Forget(ulong player)
    {
        _lines.Remove(player);
        _dropped.Remove(player);
    }

    public void Send(ulong player, byte[] bytes, bool isReliable, double now)
    {
        if (_dropped.Contains(player)) return;

        if (!isReliable)
        {
            _send(player, bytes, false);
            return;
        }

        if (_lines.TryGetValue(player, out var line))
        {
            line.Add(bytes);

            if (line.Bytes <= _mostBytes) return;

            _lines.Remove(player);
            _dropped.Add(player);
            _log($"Dropped {line.Messages.Count} messages to {player}: more than {_mostBytes / (1024 * 1024)} MB waited to go to them");

            return;
        }

        if (_send(player, bytes, true) != SendResult.Full) return;

        line = new Line(now);
        line.Add(bytes);
        _lines.Add(player, line);
    }

    /// <summary>Sends what waits, as much as each player's connection takes now. Runs once a frame.</summary>
    public void Frame(double now)
    {
        if (_lines.Count == 0) return;

        _finished.Clear();

        foreach (var (player, line) in _lines)
        {
            // Checked before sending, so a player who came back after this long doesn't get messages from back then.
            if (now - line.LastSent > GiveUpSeconds)
            {
                _log($"Dropped {line.Messages.Count} messages to {player}: their connection took nothing for {GiveUpSeconds:0} seconds");
                _finished.Add(player);
                _dropped.Add(player);
            }
            else if (SendWaiting(player, line, now))
            {
                _finished.Add(player);
            }
        }

        foreach (var player in _finished) _lines.Remove(player);
    }

    /// <summary>Sends from the front of the line until the connection is full again. True once nothing waits.</summary>
    private bool SendWaiting(ulong player, Line line, double now)
    {
        while (line.Messages.Count > 0)
        {
            var result = _send(player, line.Messages.Peek(), true);

            if (result == SendResult.Full) return false;

            line.Take();

            if (result == SendResult.Sent) line.LastSent = now;
        }

        return true;
    }

    /// <summary>The messages waiting for one player, oldest first.</summary>
    private sealed class Line
    {
        public Line(double now) => LastSent = now;

        public Queue<byte[]> Messages { get; } = new();

        public long Bytes { get; private set; }

        /// <summary>When the connection last took one of these, or when the first was refused.</summary>
        public double LastSent { get; set; }

        public void Add(byte[] bytes)
        {
            Messages.Enqueue(bytes);
            Bytes += bytes.Length;
        }

        public void Take() => Bytes -= Messages.Dequeue().Length;
    }
}

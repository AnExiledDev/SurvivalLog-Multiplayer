using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// One TCP connection that never blocks: a message goes out as soon as it is sent, and what the connection can't take
/// yet waits for the next frame. TCP keeps everything reliable and in order, so the reliable flag on a send doesn't
/// matter here.
/// </summary>
internal sealed class Connection : IDisposable
{
    /// <summary>A friend this far behind on what the host sends has stopped reading, and is cut off.</summary>
    public const int MostWaitingBytes = 96 * 1024 * 1024;

    private readonly Socket _socket;
    private readonly FrameReader _reader = new();
    private readonly Queue<byte[]> _waiting = new();
    private readonly byte[] _incoming = new byte[64 * 1024];
    private int _sentOfFirst;
    private long _waitingBytes;

    public Connection(Socket socket)
    {
        _socket = socket;
        _socket.Blocking = false;
        _socket.NoDelay = true;
    }

    /// <summary>Why the connection is over, or null while it is open.</summary>
    public string? Problem { get; private set; }

    public bool IsClosed => Problem is not null;

    public void Send(byte[] message)
    {
        if (IsClosed) return;

        var framed = Frames.Frame(message);

        _waiting.Enqueue(framed);
        _waitingBytes += framed.Length;

        if (_waitingBytes > MostWaitingBytes) Close($"more than {MostWaitingBytes / (1024 * 1024)} MB waited to be sent");
        else Flush();
    }

    /// <summary>Sends what the connection will take now, then reads what arrived and hands each whole message on.</summary>
    public void Pump(Action<byte[]> heard)
    {
        Flush();
        Read(heard);
    }

    /// <summary>Sends what is still waiting, for up to a second, then closes.</summary>
    public void Dispose()
    {
        if (!IsClosed)
        {
            try
            {
                _socket.Blocking = true;
                _socket.SendTimeout = 1000;

                while (_waiting.Count > 0) _socket.Send(_waiting.Dequeue());

                _socket.Shutdown(SocketShutdown.Both);
            }
            catch (Exception)
            {
                // Closing anyway: whoever was on the other end will notice it went quiet.
            }

            Problem = "closed";
        }

        _socket.Close();
    }

    private void Flush()
    {
        while (!IsClosed && _waiting.Count > 0)
        {
            var first = _waiting.Peek();
            var sent = _socket.Send(first, _sentOfFirst, first.Length - _sentOfFirst, SocketFlags.None, out var error);

            if (error == SocketError.WouldBlock) return;

            if (error != SocketError.Success)
            {
                Close($"sending failed: {error}");
                return;
            }

            _sentOfFirst += sent;

            if (_sentOfFirst < first.Length) return;

            _waiting.Dequeue();
            _waitingBytes -= first.Length;
            _sentOfFirst = 0;
        }
    }

    private void Read(Action<byte[]> heard)
    {
        while (!IsClosed)
        {
            var count = _socket.Receive(_incoming, 0, _incoming.Length, SocketFlags.None, out var error);

            if (error == SocketError.WouldBlock) return;

            if (error != SocketError.Success)
            {
                Close($"reading failed: {error}");
                return;
            }

            if (count == 0)
            {
                Close("the other side closed the connection");
                return;
            }

            _reader.Add(_incoming.AsSpan(0, count), heard);

            if (_reader.Problem is { } problem) Close(problem);
        }
    }

    private void Close(string problem)
    {
        Problem = problem;
        _socket.Close();
    }
}

/// <summary>
/// The host's side of playing over the local network: friends connect by IP and port, with no Steam involved. Each
/// connection is a player, numbered from 1 in the order they connected. A dropped connection reads as that player
/// saying goodbye.
/// </summary>
internal sealed class LanHost : IPlayerLink, IDisposable
{
    private readonly TcpListener _listener;
    private readonly Dictionary<ulong, Player> _players = new();
    private readonly List<ulong> _dropped = new();
    private Action<ulong, byte[]>? _heard;
    private ulong _lastPlayer;
    private bool _isClosed;

    private LanHost(TcpListener listener) => _listener = listener;

    /// <summary>The port friends connect to. Opening on port 0 picks a free one.</summary>
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Starts listening on every address of this machine, or returns null and why not, like a port already in use.</summary>
    public static LanHost? Open(int port, out string? problem)
    {
        try
        {
            var listener = TcpListener.Create(port);

            listener.Start();
            problem = null;

            return new LanHost(listener);
        }
        catch (SocketException ex)
        {
            problem = $"port {port} can't be used: {ex.SocketErrorCode}";

            return null;
        }
    }

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        if (_players.TryGetValue(player, out var found)) found.Connection.Send(bytes);
    }

    public void Receive(Action<ulong, byte[]> heard)
    {
        if (_isClosed) return;

        _heard = heard;

        while (_listener.Pending()) Accept();

        _dropped.Clear();

        foreach (var (id, player) in _players)
        {
            player.Connection.Pump(player.Heard);

            if (player.Connection.IsClosed) _dropped.Add(id);
        }

        foreach (var id in _dropped)
        {
            _players.Remove(id);
            heard(id, Protocol.Encode(new Bye()));
        }
    }

    public void Dispose()
    {
        if (_isClosed) return;

        _isClosed = true;

        foreach (var player in _players.Values) player.Connection.Dispose();

        _players.Clear();
        _listener.Stop();
    }

    private void Accept()
    {
        var id = ++_lastPlayer;

        _players[id] = new Player(new Connection(_listener.AcceptSocket()), bytes => _heard?.Invoke(id, bytes));
    }

    /// <summary>A connected player, with the callback that hands on what they send, made once so reading allocates nothing.</summary>
    private sealed class Player
    {
        public Player(Connection connection, Action<byte[]> heard)
        {
            Connection = connection;
            Heard = heard;
        }

        public Connection Connection { get; }

        public Action<byte[]> Heard { get; }
    }
}

/// <summary>
/// A friend's side of playing over the local network. The host is always player <see cref="Host"/>. Connecting takes
/// a moment, so what is sent before then waits. A connection that fails or drops reads as the host saying goodbye.
/// </summary>
internal sealed class LanFriend : IPlayerLink, IDisposable
{
    public const ulong Host = 1;

    private static readonly byte[] ByeBytes = Protocol.Encode(new Bye());

    private readonly Socket _socket;
    private readonly System.Threading.Tasks.Task _connecting;
    private readonly List<byte[]> _early = new();
    private readonly Action<byte[]> _fromHost;
    private Action<ulong, byte[]>? _heard;
    private Connection? _connection;
    private bool _isGone;

    public LanFriend(IPAddress address, int port)
        : this(new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp), socket => socket.ConnectAsync(address, port))
    {
    }

    /// <summary>Connects to a computer name or an address, looking the name up first.</summary>
    public LanFriend(string host, int port)
        : this(new Socket(SocketType.Stream, ProtocolType.Tcp), socket => socket.ConnectAsync(host, port))
    {
    }

    private LanFriend(Socket socket, Func<Socket, System.Threading.Tasks.Task> connect)
    {
        _socket = socket;
        _connecting = connect(socket);
        _fromHost = bytes =>
        {
            if (bytes.AsSpan().SequenceEqual(ByeBytes)) HeardBye = true;

            _heard?.Invoke(Host, bytes);
        };
    }

    /// <summary>Why the connection failed or ended, or null while it works.</summary>
    public string? Problem { get; private set; }

    /// <summary>The host said goodbye itself, so the connection closing after was on purpose.</summary>
    public bool HeardBye { get; private set; }

    /// <summary>The connection ended without the host saying goodbye: a crash, a lost network, or a host that never answered.</summary>
    public bool IsCutOff => Problem is not null && !HeardBye;

    /// <summary>Reads "1.2.3.4" or "localhost" into an address, or returns null when it is neither.</summary>
    public static IPAddress? Address(string text)
    {
        var trimmed = text.Trim();

        if (IPAddress.TryParse(trimmed, out var address)) return address;

        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)) return IPAddress.Loopback;

        return null;
    }

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        if (_connection is null) _early.Add(bytes);
        else _connection.Send(bytes);
    }

    public void Receive(Action<ulong, byte[]> heard)
    {
        if (_isGone) return;

        _heard = heard;

        if (_connection is null && !Connected()) return;

        if (_connection is null)
        {
            Gone(heard, Problem ?? "the connection failed");
            return;
        }

        _connection.Pump(_fromHost);

        if (_connection.IsClosed) Gone(heard, _connection.Problem ?? "the connection closed");
    }

    public void Dispose()
    {
        if (_connection is not null) _connection.Dispose();
        else _socket.Close();
    }

    /// <summary>True once connecting finished, either way. Sets up the connection when it worked.</summary>
    private bool Connected()
    {
        if (!_connecting.IsCompleted) return false;

        if (_connecting.IsFaulted || _connecting.IsCanceled)
        {
            Problem = _connecting.Exception?.GetBaseException() is SocketException ex ? $"couldn't connect: {ex.SocketErrorCode}" : "couldn't connect";
            return true;
        }

        _connection = new Connection(_socket);

        foreach (var bytes in _early) _connection.Send(bytes);

        _early.Clear();

        return true;
    }

    private void Gone(Action<ulong, byte[]> heard, string problem)
    {
        _isGone = true;
        Problem = problem;
        heard(Host, Protocol.Encode(new Bye()));
    }
}

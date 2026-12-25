using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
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

    /// <summary>How long closing waits, at most, to send what is left and for the other side to close.</summary>
    public const int ClosingMs = 1000;

    /// <summary>How many closings run on worker threads now. Quitting waits for them, since the game ends those threads.</summary>
    private static int _closingNow;

    private readonly Socket _socket;
    private readonly FrameReader _reader = new();
    private readonly Queue<byte[]> _waiting = new();
    private readonly byte[] _incoming = new byte[64 * 1024];
    private int _sentOfFirst;
    private long _waitingBytes;
    private bool _isDoneSending;

    public Connection(Socket socket)
    {
        _socket = socket;
        _socket.Blocking = false;
        _socket.NoDelay = true;
    }

    /// <summary>Why the connection is over, or null while it is open.</summary>
    public string? Problem { get; private set; }

    public bool IsClosed => Problem is not null;

    /// <summary>True when no connection is still closing, so every goodbye handed to one went out or gave up.</summary>
    public static bool IsDoneClosing => Volatile.Read(ref _closingNow) == 0;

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

    /// <summary>Closes it the polite way, off the game's thread. Nothing may touch this connection after.</summary>
    public void Dispose() => CloseLater(new[] { this });

    /// <summary>
    /// Closes the connections on a worker thread, so the game keeps drawing while a slow friend takes its time. The
    /// caller hands them over and never touches them again, so only that thread uses them from then on.
    /// </summary>
    public static void CloseLater(IReadOnlyList<Connection> connections)
    {
        if (connections.Count == 0) return;

        Interlocked.Increment(ref _closingNow);
        Task.Run(() =>
        {
            try
            {
                CloseAll(connections);
            }
            finally
            {
                Interlocked.Decrement(ref _closingNow);
            }
        });
    }

    /// <summary>Shuts the connection at once, without sending what is still waiting.</summary>
    public void Close(string problem)
    {
        Problem = problem;
        _socket.Close();
    }

    /// <summary>
    /// Closes the connections all at once. Each sends what is still waiting, says it is done sending, then waits for
    /// the other side to close first, for up to <see cref="ClosingMs"/> in all. Closing with what the other side sent
    /// still unread makes the system cut the connection hard, which throws away the last messages that were still on
    /// their way, the goodbye with them.
    /// </summary>
    private static void CloseAll(IReadOnlyList<Connection> connections)
    {
        try
        {
            WaitForTheOtherSides(connections);
        }
        finally
        {
            foreach (var connection in connections)
            {
                connection.Problem ??= "closed";
                connection._socket.Close();
            }
        }
    }

    private static void WaitForTheOtherSides(IReadOnlyList<Connection> connections)
    {
        var deadline = Environment.TickCount64 + ClosingMs;
        var closing = new List<Connection>(connections);
        var sending = new List<Socket>();
        var reading = new List<Socket>();

        while (true)
        {
            closing.RemoveAll(connection => !connection.KeepClosing());

            var left = deadline - Environment.TickCount64;

            if (closing.Count == 0 || left <= 0) return;

            sending.Clear();
            reading.Clear();

            foreach (var connection in closing) (connection._waiting.Count > 0 ? sending : reading).Add(connection._socket);

            try
            {
                Socket.Select(reading.Count > 0 ? reading : null, sending.Count > 0 ? sending : null, null, (int)(left * 1000));
            }
            catch (SocketException)
            {
                return;
            }
        }
    }

    /// <summary>One step of closing: send what fits, then say sending is done, then drop what arrives until the other side closes. False once it is over.</summary>
    private bool KeepClosing()
    {
        try
        {
            Flush();

            if (IsClosed) return false;

            if (_waiting.Count > 0) return true;

            if (!_isDoneSending)
            {
                _socket.Shutdown(SocketShutdown.Send);
                _isDoneSending = true;
            }

            return !TheOtherSideClosed();
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>Reads and drops whatever arrives, since nothing more is wanted. True once the other side has closed too.</summary>
    private bool TheOtherSideClosed()
    {
        while (true)
        {
            var count = _socket.Receive(_incoming, 0, _incoming.Length, SocketFlags.None, out var error);

            if (error == SocketError.WouldBlock) return false;

            if (error != SocketError.Success || count == 0) return true;
        }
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
}

/// <summary>
/// The host's side of playing over the local network: friends connect by IP and port, with no Steam involved. Each
/// connection is a player, numbered from 1 in the order they connected. A dropped connection reads as that player
/// saying goodbye.
/// </summary>
internal sealed class LanHost : IPlayerLink, IDisposable
{
    /// <summary>The most connections open at once. A full game is far fewer, so more is someone flooding the port.</summary>
    public const int MostConnections = 32;

    /// <summary>The most connections open at once that haven't sent a whole message yet.</summary>
    public const int MostQuiet = 8;

    /// <summary>A connection that sends no whole message this long after it opened is closed. A real friend says hello at once.</summary>
    public const int QuietMs = 10_000;

    /// <summary>How many connections are taken in one frame, so a flood of them can't hold up the game.</summary>
    public const int MostAcceptsPerFrame = 16;

    /// <summary>After the host closes a connection, that address waits this long before it may connect again.</summary>
    public const int FirstWaitMs = 2_000;

    /// <summary>The wait doubles with each close, up to this.</summary>
    public const int MostWaitMs = 60_000;

    /// <summary>An address with no close for this long starts over at the first wait.</summary>
    public const int ForgetMs = 600_000;

    /// <summary>The most addresses with a wait kept at once. Past this the one closed longest ago goes.</summary>
    public const int MostWaits = 1024;

    private readonly TcpListener _listener;
    private readonly Func<long> _now;
    private readonly Dictionary<ulong, Player> _players = new();
    private readonly Queue<Player> _closing = new();
    private readonly List<ulong> _dropped = new();
    private readonly Dictionary<IPAddress, CloseWait> _waits = new();
    private readonly List<IPAddress> _forget = new();
    private Action<ulong, byte[]>? _heard;
    private ulong _lastPlayer;
    private bool _isClosed;

    private LanHost(TcpListener listener, Func<long> now)
    {
        _listener = listener;
        _now = now;
    }

    /// <summary>The port friends connect to. Opening on port 0 picks a free one.</summary>
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>How many connections are open, for tests.</summary>
    internal int Connections => _players.Count;

    /// <summary>Takes the next waiting connection. Tests swap it to make taking one fail.</summary>
    internal Func<TcpListener, Socket> TakeConnection { get; set; } = listener => listener.AcceptSocket();

    /// <summary>
    /// Starts listening on every address of this machine, or returns null and why not, like a port already in use.
    /// <paramref name="now"/> is a clock in milliseconds, for tests; the system's is used when it is null.
    /// </summary>
    public static LanHost? Open(int port, out string? problem, Func<long>? now = null)
    {
        try
        {
            var listener = TcpListener.Create(port);

            listener.Start();
            problem = null;

            return new LanHost(listener, now ?? (() => Environment.TickCount64));
        }
        catch (SocketException ex)
        {
            problem = $"port {port} can't be used: {ex.SocketErrorCode}";

            return null;
        }
    }

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        if (_players.TryGetValue(player, out var found) && !found.IsClosing) found.Connection.Send(bytes);
    }

    /// <summary>Where the player connected from, as <see cref="Source"/> gives it, or their number once their connection is gone.</summary>
    public string AddressOf(ulong player) =>
        _players.TryGetValue(player, out var found) ? found.Address.ToString() : player.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Sends what is already waiting for <paramref name="player"/>, then shuts their connection. It is read as their
    /// goodbye on the next <see cref="Receive"/>, and their address has to wait a while before it may connect again.
    /// Safe to call from inside <see cref="Receive"/>.
    /// </summary>
    public void Close(ulong player)
    {
        if (_isClosed || !_players.TryGetValue(player, out var found) || found.IsClosing) return;

        found.IsClosing = true;
        _closing.Enqueue(found);
        AddWait(found.Address, _now());
    }

    public void Receive(Action<ulong, byte[]> heard)
    {
        if (_isClosed) return;

        _heard = heard;

        FinishClosing();
        AcceptWaiting();
        PumpPlayers();
        RemoveDropped(heard);
        FinishClosing();
    }

    public void Dispose()
    {
        if (_isClosed) return;

        _isClosed = true;

        var connections = new List<Connection>(_players.Count);

        foreach (var player in _players.Values) connections.Add(player.Connection);

        _players.Clear();
        _closing.Clear();
        _listener.Stop();
        Connection.CloseLater(connections);
    }

    private void AcceptWaiting()
    {
        for (var i = 0; i < MostAcceptsPerFrame && _listener.Pending(); i++)
        {
            Socket socket;

            try
            {
                socket = TakeConnection(_listener);
            }
            catch (SocketException)
            {
                // It was reset before it could be taken. Everyone else still gets read this frame.
                return;
            }

            if (!TryAdd(socket)) socket.Close();
        }
    }

    /// <summary>Makes the connection a player, or false when it is turned away or already broken.</summary>
    private bool TryAdd(Socket socket)
    {
        try
        {
            if (socket.RemoteEndPoint is not IPEndPoint remote) return false;

            var address = Source(remote.Address);
            var now = _now();

            if (!IsLetIn(address, now)) return false;

            var player = new Player(++_lastPlayer, address, now, new Connection(socket), this);

            _players[player.Id] = player;

            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>
    /// What a connection's waits and wrong passwords are counted by. An IPv4 address counts whole. One IPv6 connection
    /// at home has a whole /64 of addresses to pick from, so those count by the /64. Addresses that only work inside one
    /// network count whole, since every PC there shares the same /64.
    /// </summary>
    internal static IPAddress Source(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) return address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6 || address.IsIPv6LinkLocal || IPAddress.IsLoopback(address)) return address;

        var bytes = address.GetAddressBytes();

        Array.Clear(bytes, 8, 8);

        return new IPAddress(bytes);
    }

    private bool IsLetIn(IPAddress address, long now)
    {
        if (_players.Count >= MostConnections || QuietCount() >= MostQuiet) return false;

        ForgetOldWaits(now);

        return !_waits.TryGetValue(address, out var wait) || now >= wait.ClosedAt + wait.Ms;
    }

    private int QuietCount()
    {
        var count = 0;

        foreach (var player in _players.Values)
        {
            if (!player.HasSent && !player.IsClosing) count++;
        }

        return count;
    }

    private void PumpPlayers()
    {
        var now = _now();

        _dropped.Clear();

        foreach (var player in _players.Values)
        {
            if (player.IsClosing) continue;

            player.Connection.Pump(player.Heard);

            if (player.IsClosing) continue;

            if (!player.HasSent && !player.Connection.IsClosed && now - player.OpenedAt >= QuietMs)
            {
                player.Connection.Close($"sent nothing in {QuietMs / 1000} s");
                AddWait(player.Address, now);
            }

            if (player.Connection.IsClosed) _dropped.Add(player.Id);
        }
    }

    private void RemoveDropped(Action<ulong, byte[]> heard)
    {
        foreach (var id in _dropped)
        {
            _players.Remove(id);
            heard(id, Protocol.Encode(new Bye()));
        }
    }

    /// <summary>
    /// Hands the connections the session closed to the worker thread, each read as a goodbye. One at a time, since a
    /// goodbye can make the session close another.
    /// </summary>
    private void FinishClosing()
    {
        while (_closing.Count > 0)
        {
            var player = _closing.Dequeue();

            if (!_players.Remove(player.Id)) continue;

            Connection.CloseLater(new[] { player.Connection });
            _heard?.Invoke(player.Id, Protocol.Encode(new Bye()));
        }
    }

    private void Hear(Player player, byte[] bytes)
    {
        if (player.IsClosing) return;

        player.HasSent = true;
        _heard?.Invoke(player.Id, bytes);
    }

    private void AddWait(IPAddress address, long now)
    {
        ForgetOldWaits(now);

        var ms = _waits.TryGetValue(address, out var last) ? Math.Min(last.Ms * 2, MostWaitMs) : FirstWaitMs;

        if (_waits.Count >= MostWaits && !_waits.ContainsKey(address)) _waits.Remove(_waits.MinBy(wait => wait.Value.ClosedAt).Key);

        _waits[address] = new CloseWait(ms, now);
    }

    private void ForgetOldWaits(long now)
    {
        _forget.Clear();

        foreach (var (address, wait) in _waits)
        {
            if (now - wait.ClosedAt >= ForgetMs) _forget.Add(address);
        }

        foreach (var address in _forget) _waits.Remove(address);
    }

    /// <summary>How long an address waits after the host last closed one of its connections, and when that was.</summary>
    private readonly record struct CloseWait(long Ms, long ClosedAt);

    /// <summary>A connected player, with the callback that hands on what they send, made once so reading allocates nothing.</summary>
    private sealed class Player
    {
        public Player(ulong id, IPAddress address, long openedAt, Connection connection, LanHost host)
        {
            Id = id;
            Address = address;
            OpenedAt = openedAt;
            Connection = connection;
            Heard = bytes => host.Hear(this, bytes);
        }

        public ulong Id { get; }

        public IPAddress Address { get; }

        public long OpenedAt { get; }

        public Connection Connection { get; }

        public Action<byte[]> Heard { get; }

        /// <summary>A whole message has come in, so this is someone who speaks the game's language.</summary>
        public bool HasSent { get; set; }

        /// <summary>The session closed it. Nothing more is read from it or sent to it.</summary>
        public bool IsClosing { get; set; }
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
    private readonly Task _connecting;
    private readonly List<byte[]> _early = new();
    private readonly Action<byte[]> _fromHost;
    private Action<ulong, byte[]>? _heard;
    private Connection? _connection;
    private bool _isGone;
    private bool _isDisposed;
    private bool _hasHeard;

    public LanFriend(IPAddress address, int port)
        : this(new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp), socket => socket.ConnectAsync(address, port))
    {
    }

    /// <summary>
    /// Connects to a computer name or an address, looking the name up first. Numbers that aren't a whole address, like
    /// "192.168.1", fail at once: the lookup would read them as some other address and wait for it to time out.
    /// </summary>
    public LanFriend(string host, int port)
        : this(new Socket(SocketType.Stream, ProtocolType.Tcp), socket => IsShortNumbers(host) ? NoSuchHost() : socket.ConnectAsync(host, port))
    {
    }

    private LanFriend(Socket socket, Func<Socket, Task> connect)
    {
        _socket = socket;
        _connecting = connect(socket);
        _fromHost = bytes =>
        {
            _hasHeard = true;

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

    /// <summary>
    /// The host took the connection, then closed it before sending anything. A host does that to an address that comes
    /// back too soon after it closed one of its connections, or when too many are open.
    /// </summary>
    public bool WasClosedUnanswered => _connection is not null && Problem is not null && !_hasHeard;

    /// <summary>
    /// Reads "1.2.3.4", an IPv6 address or "localhost" into an address, or returns null when it is none of them. An
    /// IPv4 address needs all four numbers, so a half typed one isn't read as some other address.
    /// </summary>
    public static IPAddress? Address(string text)
    {
        var trimmed = text.Trim();

        if (trimmed.Contains(':')) return IPAddress.TryParse(trimmed, out var v6) ? v6 : null;

        if (FourNumbers(trimmed) is { } v4) return v4;

        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)) return IPAddress.Loopback;

        return null;
    }

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        if (_isDisposed) return;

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

    /// <summary>Closes off the game's thread. Sending and reading do nothing after this.</summary>
    public void Dispose()
    {
        if (_isDisposed) return;

        _isDisposed = true;
        _isGone = true;

        if (_connection is not null) _connection.Dispose();
        else _socket.Close();
    }

    /// <summary>"a.b.c.d" with each part 0 to 255 written in 1 to 3 digits, or null.</summary>
    private static IPAddress? FourNumbers(string text)
    {
        var parts = text.Split('.');

        if (parts.Length != 4) return null;

        var bytes = new byte[4];

        for (var i = 0; i < 4; i++)
        {
            if (!IsDigits(parts[i]) || parts[i].Length > 3) return null;

            var number = int.Parse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture);

            if (number > 255) return null;

            bytes[i] = (byte)number;
        }

        return new IPAddress(bytes);
    }

    /// <summary>Only digits and dots, but not a whole address. A name lookup would read it as an address anyway.</summary>
    private static bool IsShortNumbers(string host)
    {
        var trimmed = host.Trim();

        return trimmed.Length > 0 && IsDigits(trimmed.Replace(".", "")) && FourNumbers(trimmed) is null;
    }

    private static bool IsDigits(string text)
    {
        if (text.Length == 0) return false;

        foreach (var c in text)
        {
            if (c is < '0' or > '9') return false;
        }

        return true;
    }

    private static Task NoSuchHost() => Task.FromException(new SocketException((int)SocketError.HostNotFound));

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

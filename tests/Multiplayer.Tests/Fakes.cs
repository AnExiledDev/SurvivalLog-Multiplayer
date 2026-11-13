using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>One message as it was sent, read back so tests can check what went out.</summary>
public sealed record Outgoing(ulong To, Message Message, bool IsReliable, byte[] Bytes);

public sealed class FakeLink : ILink
{
    public List<Outgoing> Sent { get; } = new();

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        var message = Assert.IsType<Readable>(Protocol.Decode(bytes)).Message;

        Sent.Add(new Outgoing(player, message, isReliable, bytes));
    }

    public List<T> To<T>(ulong player) where T : Message => Sent.Where(s => s.To == player).Select(s => s.Message).OfType<T>().ToList();

    /// <summary>Takes everything sent so far, so the next check sees only what comes after.</summary>
    public List<Outgoing> Take()
    {
        var taken = Sent.ToList();

        Sent.Clear();

        return taken;
    }
}

public sealed class FakeHostGame : IHostGame
{
    private long _nextBody = 100;

    public byte[] SaveBytes { get; set; } = Enumerable.Range(0, 70_000).Select(i => (byte)(i * 7)).ToArray();

    public Dictionary<ulong, long> Bodies { get; } = new();

    public List<(long Body, Command Command)> Ran { get; } = new();

    public List<long> LeftBodies { get; } = new();

    public long BodyFor(ulong player, string name)
    {
        if (!Bodies.TryGetValue(player, out var body)) Bodies[player] = body = _nextBody++;

        return body;
    }

    public byte[] Save() => SaveBytes;

    public void Run(long body, Command command) => Ran.Add((body, command));

    public void Left(long body) => LeftBodies.Add(body);
}

public sealed class FakeFriendGame : IFriendGame
{
    public List<(byte[] Save, long Body)> Loads { get; } = new();

    /// <summary>Called during Load, the way a game that loads at once would call Loaded.</summary>
    public Action? OnLoad { get; set; }

    public void Load(byte[] save, long body)
    {
        Loads.Add((save, body));
        OnLoad?.Invoke();
    }
}

/// <summary>
/// Steam as a host sees it. Like Steam, it holds a player's messages until the host accepts them, and accepting a
/// player who hasn't sent anything yet does nothing.
/// </summary>
public sealed class FakeHostLink : IHostLink
{
    private readonly HashSet<ulong> _accepted = new();
    private readonly List<(ulong From, byte[] Bytes)> _waiting = new();

    public FakeLink Out { get; } = new();

    public uint App => 1000;

    public List<SteamFriend> SteamFriends { get; } = new();

    public int FriendReads { get; private set; }

    /// <summary>What this player shows friends in the hosting key, or empty when not hosting.</summary>
    public string Hosting { get; private set; } = "";

    public void Send(ulong player, byte[] bytes, bool isReliable) => Out.Send(player, bytes, isReliable);

    /// <summary>A message from <paramref name="player"/> reaching Steam, to be read once they are accepted.</summary>
    public void Arrive(ulong player, Message message) => _waiting.Add((player, Protocol.Encode(message)));

    public void Receive(Action<ulong, byte[]> heard)
    {
        var ready = _waiting.Where(w => _accepted.Contains(w.From)).ToList();

        _waiting.RemoveAll(w => _accepted.Contains(w.From));

        foreach (var (from, bytes) in ready) heard(from, bytes);
    }

    public List<SteamFriend> Friends()
    {
        FriendReads++;

        return SteamFriends.ToList();
    }

    public void Accept(ulong player)
    {
        if (_waiting.Any(w => w.From == player)) _accepted.Add(player);
    }

    public void StartHosting(string modVersion) => Hosting = modVersion;

    public void StopHosting() => Hosting = "";
}

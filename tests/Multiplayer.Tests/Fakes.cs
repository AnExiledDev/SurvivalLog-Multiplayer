using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>One message as it was sent, read back so tests can check what went out.</summary>
public sealed record Outgoing(ulong To, Message Message, bool IsReliable, byte[] Bytes);

public sealed class FakeLink : ILink
{
    public List<Outgoing> Sent { get; } = new();

    /// <summary>Every player whose connection was shut, in order.</summary>
    public List<ulong> Closed { get; } = new();

    public void Send(ulong player, byte[] bytes, bool isReliable)
    {
        var message = Assert.IsType<Readable>(Protocol.Decode(bytes)).Message;

        Sent.Add(new Outgoing(player, message, isReliable, bytes));
    }

    public void Close(ulong player) => Closed.Add(player);

    /// <summary>Where each player connects from. A player not in here connects from their own number, as over Steam.</summary>
    public Dictionary<ulong, string> Addresses { get; } = new();

    public string AddressOf(ulong player) => Addresses.TryGetValue(player, out var address) ? address : player.ToString();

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

    public byte[]? SaveBytes { get; set; } = Enumerable.Range(0, 70_000).Select(i => (byte)(i * 7)).ToArray();

    /// <summary>False makes the game fail to make a character, the way a world that isn't ready would.</summary>
    public bool CanMakeBodies { get; set; } = true;

    public Dictionary<ulong, long> Bodies { get; } = new();

    /// <summary>Bodies whose save fails.</summary>
    public HashSet<long> BrokenBodies { get; } = new();

    public List<(long Body, BusCall Call)> Ran { get; } = new();

    /// <summary>Each time a friend's copy started showing the host's screens, in order.</summary>
    public List<long> ScreensStarted { get; } = new();

    /// <summary>Questions friends' screens asked the host's game to answer, in order.</summary>
    public List<(long Body, BusCall Question)> Questions { get; } = new();

    public List<(long Body, Order Order)> Ordered { get; } = new();

    public List<long> LeftBodies { get; } = new();

    /// <summary>Each time the game heard a friend joined, in order.</summary>
    public List<long> JoinedBodies { get; } = new();

    /// <summary>Mod messages friends' copies sent, in order.</summary>
    public List<(long Body, ModMessage Message)> ModsHeard { get; } = new();

    /// <summary>What the game says its save leaves out, sent to each friend who joins.</summary>
    public List<Message> Unsaved { get; } = new();

    /// <summary>The time the game gives, or null for a game that can't read it.</summary>
    public TimeOfDay? TimeNow { get; set; } = new(3, 36_000, 1);

    /// <summary>Bodies whose needs can't be read.</summary>
    public HashSet<long> UnreadableNeeds { get; } = new();

    /// <summary>Bodies whose orders and needs throw, the way a bug in the game or the mod would.</summary>
    public HashSet<long> ThrowingBodies { get; } = new();

    /// <summary>Each body's needs differ, so a friend getting someone else's shows up.</summary>
    public static Need[] NeedsOf(long body) => new[] { new Need(1, (int)body * 10, 5), new Need(101, 100_000, 0) };

    public static byte[] BodyBytes(long body) => BitConverter.GetBytes(body);

    /// <summary>Names whose character throws when the game makes it, the way a bug in the game would.</summary>
    public HashSet<string> BreakingNames { get; } = new();

    /// <summary>Names of friends whose characters are in the world or kept with the save.</summary>
    public List<string> Known { get; } = new();

    /// <summary>The names characters were asked for, in order.</summary>
    public List<string> AskedFor { get; } = new();

    public IEnumerable<string> KnownNames() => Known;

    public long? BodyFor(ulong player, string name)
    {
        AskedFor.Add(name);

        if (BreakingNames.Contains(name)) throw new InvalidOperationException($"couldn't make {name}");
        if (!CanMakeBodies) return null;

        if (!Bodies.TryGetValue(player, out var body)) Bodies[player] = body = _nextBody++;

        return body;
    }

    /// <summary>How many times the host's game was saved for a friend.</summary>
    public int SaveCalls { get; private set; }

    public byte[]? Save()
    {
        SaveCalls++;

        return SaveBytes;
    }

    public byte[]? BodySave(long body) => BrokenBodies.Contains(body) ? null : BodyBytes(body);

    public IReadOnlyList<Message> NotInSave() => Unsaved;

    public void RunCalls(long body, IReadOnlyList<BusCall> calls)
    {
        foreach (var call in calls) Ran.Add((body, call));
    }

    public void StartedShowingScreens(long body) => ScreensStarted.Add(body);

    public void Asked(long body, IReadOnlyList<BusCall> questions)
    {
        foreach (var question in questions) Questions.Add((body, question));
    }

    public void RunOrder(long body, Order order)
    {
        if (ThrowingBodies.Contains(body)) throw new InvalidOperationException($"character {body} broke");

        Ordered.Add((body, order));
    }

    public void Left(long body) => LeftBodies.Add(body);

    public void Joined(long body) => JoinedBodies.Add(body);

    public void HeardMod(long body, ModMessage message) => ModsHeard.Add((body, message));

    public int TimeReads { get; private set; }

    public TimeOfDay? Time()
    {
        TimeReads++;

        return TimeNow;
    }

    public IReadOnlyList<Need>? Needs(long body)
    {
        if (ThrowingBodies.Contains(body)) throw new InvalidOperationException($"character {body} broke");

        return UnreadableNeeds.Contains(body) ? null : NeedsOf(body);
    }

    /// <summary>The game's speed, or null for a game that can't read it, which is how the older tests run.</summary>
    public GameSpeed? SpeedNow { get; set; }

    public List<int> SpeedChanges { get; } = new();

    public GameSpeed? Speed() => SpeedNow;

    public void ChangeSpeed(int level) => SpeedChanges.Add(level);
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

/// <summary>Steam as a friend sees it: every message that reaches Steam is read on the next receive.</summary>
public class FakeSteam : ISteamLink
{
    private readonly List<(ulong From, byte[] Bytes)> _waiting = new();

    public FakeLink Out { get; } = new();

    public uint App => 1000;

    public List<SteamFriend> SteamFriends { get; } = new();

    public int FriendReads { get; private set; }

    /// <summary>When set, reading the friends list throws this, the way a Steam call that breaks would.</summary>
    public Exception? FriendsFail { get; set; }

    public void Send(ulong player, byte[] bytes, bool isReliable) => Out.Send(player, bytes, isReliable);

    public void Close(ulong player) => Out.Close(player);

    public string AddressOf(ulong player) => Out.AddressOf(player);

    /// <summary>A message from <paramref name="player"/> reaching Steam, read once Steam lets it through.</summary>
    public void Arrive(ulong player, Message message) => _waiting.Add((player, Protocol.Encode(message)));

    public void Receive(Action<ulong, byte[]> heard)
    {
        var ready = _waiting.Where(w => IsLetThrough(w.From)).ToList();

        _waiting.RemoveAll(w => IsLetThrough(w.From));

        foreach (var (from, bytes) in ready) heard(from, bytes);
    }

    public List<SteamFriend> Friends()
    {
        FriendReads++;

        if (FriendsFail is { } fail) throw fail;

        return SteamFriends.ToList();
    }

    protected bool HasWaiting(ulong player) => _waiting.Any(w => w.From == player);

    protected virtual bool IsLetThrough(ulong player) => true;
}

/// <summary>
/// Steam as a host sees it. Like Steam, it holds a player's messages until the host accepts them, and accepting a
/// player who hasn't sent anything yet does nothing.
/// </summary>
public sealed class FakeHostLink : FakeSteam, IHostLink
{
    private readonly HashSet<ulong> _accepted = new();

    /// <summary>What this player shows friends in the hosting key, or empty when not hosting.</summary>
    public string Hosting { get; private set; } = "";

    public void Accept(ulong player)
    {
        if (HasWaiting(player)) _accepted.Add(player);
    }

    public void StartHosting(string modVersion) => Hosting = modVersion;

    public void StopHosting() => Hosting = "";

    protected override bool IsLetThrough(ulong player) => _accepted.Contains(player);
}

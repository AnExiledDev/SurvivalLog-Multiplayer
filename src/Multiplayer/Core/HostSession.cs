using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>What the host's side needs from the host's game.</summary>
public interface IHostGame
{
    /// <summary>The character a friend plays, as an agent id: the one they had last time, or a new one.</summary>
    long BodyFor(ulong player, string name);

    /// <summary>The host's game saved to bytes, with every friend's character in it.</summary>
    byte[] Save();

    /// <summary>Runs something a friend did on a screen, as their character.</summary>
    void Run(long body, Command command);

    /// <summary>A friend left or was dropped. The game decides what happens to their character now.</summary>
    void Left(long body);
}

/// <summary>A friend in the host's game.</summary>
public sealed class Friend
{
    internal Friend(ulong player, string name, long body, IEnumerable<SaveChunk> pieces, double now)
    {
        Player = player;
        Name = name;
        Body = body;
        Unsent = new Queue<SaveChunk>(pieces);
        LastHeard = now;
    }

    public ulong Player { get; }

    public string Name { get; }

    public long Body { get; }

    /// <summary>Every piece of the save went out, so the friend gets the host's updates from now on.</summary>
    public bool HasSave => Unsent.Count == 0;

    internal Queue<SaveChunk> Unsent { get; }

    internal double LastHeard { get; set; }
}

/// <summary>
/// The host's side of the connection: who gets in, sending them the save, running what they ask for, and noticing
/// when they are gone. Times are in seconds on this machine's clock.
/// </summary>
public sealed class HostSession
{
    /// <summary>
    /// A friend not heard from for this long is dropped. A friend's game sends a ping every second, but loading the
    /// host's save can stop it for a while, so this is generous.
    /// </summary>
    public const double SilentSeconds = 30;

    private readonly ILink _link;
    private readonly IHostGame _game;
    private readonly string _modVersion;
    private readonly string _gameBuild;
    private readonly int _mostFriends;
    private readonly double _started;
    private readonly Action<string> _log;
    private readonly Dictionary<ulong, Friend> _friends = new();

    public HostSession(ILink link, IHostGame game, string modVersion, string gameBuild, int mostFriends, double now, Action<string>? log = null)
    {
        _link = link;
        _game = game;
        _modVersion = modVersion;
        _gameBuild = gameBuild;
        _mostFriends = mostFriends;
        _started = now;
        _log = log ?? (_ => { });
    }

    public IReadOnlyCollection<Friend> Friends => _friends.Values;

    /// <summary>The time to stamp on messages: milliseconds since hosting started.</summary>
    public int HostMs(double now) => (int)Math.Round((now - _started) * 1000);

    public void Heard(ulong player, byte[] bytes, double now)
    {
        var decoded = Protocol.Decode(bytes);

        if (decoded is Unreadable unreadable)
        {
            _log($"Dropped a message from {player} that can't be read: {unreadable.Why}");
            return;
        }

        var message = ((Readable)decoded).Message;

        if (message is Hello hello)
        {
            Admit(player, hello, now);
            return;
        }

        // Anyone else not in the game was already dropped, and what they still send doesn't matter.
        if (!_friends.TryGetValue(player, out var friend)) return;

        friend.LastHeard = now;

        switch (message)
        {
            case Ping ping:
                _link.Send(player, Protocol.Encode(new Pong(ping.Stamp)), isReliable: false);
                break;
            case Command command when friend.HasSave:
                _game.Run(friend.Body, command);
                break;
            case Bye:
                Remove(friend, "left");
                break;
        }
    }

    /// <summary>
    /// Sends each joining friend the next piece of the save, and drops friends who went silent. Call it once a frame,
    /// after every message that arrived that frame went to <see cref="Heard"/>, so a long frame doesn't make
    /// everyone look silent.
    /// </summary>
    public void Tick(double now)
    {
        foreach (var friend in _friends.Values.ToList())
        {
            if (now - friend.LastHeard > SilentSeconds)
            {
                Remove(friend, "went silent");
                continue;
            }

            if (friend.Unsent.Count > 0) _link.Send(friend.Player, Protocol.Encode(friend.Unsent.Dequeue()), isReliable: true);
        }
    }

    /// <summary>Sends a message to every friend who has the whole save.</summary>
    public void ToEveryone(Message message, bool isReliable)
    {
        byte[]? bytes = null;

        foreach (var friend in _friends.Values)
        {
            if (friend.HasSave) _link.Send(friend.Player, bytes ??= Protocol.Encode(message), isReliable);
        }
    }

    /// <summary>Stops hosting: tells every friend, then forgets them. Their characters stay as they are.</summary>
    public void Stop()
    {
        var bye = Protocol.Encode(new Bye());

        foreach (var friend in _friends.Values) _link.Send(friend.Player, bye, isReliable: true);

        _friends.Clear();
    }

    private void Admit(ulong player, Hello hello, double now)
    {
        // Joining again after a crash: they start over with the character they had.
        if (_friends.TryGetValue(player, out var old)) Remove(old, "joined again");

        var refuse = Joining.Answer(hello, _modVersion, _gameBuild, isFull: _friends.Count >= _mostFriends);

        if (refuse is not null)
        {
            _log($"Turned {hello.Name} away: {refuse.Reason}");
            _link.Send(player, Protocol.Encode(refuse), isReliable: true);
            return;
        }

        var body = _game.BodyFor(player, hello.Name);
        var save = _game.Save();

        _friends[player] = new Friend(player, hello.Name, body, Joining.Split(save), now);

        _link.Send(player, Protocol.Encode(new Welcome(body, save.Length, Joining.Hash(save))), isReliable: true);
        _log($"{hello.Name} joined as character {body}; sending a save of {save.Length} bytes");
    }

    private void Remove(Friend friend, string why)
    {
        _friends.Remove(friend.Player);
        _game.Left(friend.Body);
        _log($"{friend.Name} {why}");
    }
}

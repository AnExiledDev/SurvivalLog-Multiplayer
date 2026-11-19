using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>What the host's side needs from the host's game.</summary>
public interface IHostGame
{
    /// <summary>
    /// The character a friend plays, as an agent id: the one they had last time, or a new one. Null when the game
    /// couldn't make one.
    /// </summary>
    long? BodyFor(ulong player, string name);

    /// <summary>The host's game saved to bytes, or null when saving failed. Friends' characters are left out of it.</summary>
    byte[]? Save();

    /// <summary>One friend's character saved to bytes, the way the game saves any character, or null when that failed.</summary>
    byte[]? BodySave(long body);

    /// <summary>
    /// What the host's world has that its save leaves out or saves in a way a friend's copy can't match up, like the
    /// items on the ground. A friend who just joined gets these right after the save.
    /// </summary>
    IReadOnlyList<Message> NotInSave();

    /// <summary>Runs what a friend's screens told the game, in order, for their character.</summary>
    void RunCalls(long body, IReadOnlyList<BusCall> calls);

    /// <summary>
    /// A friend's copy started showing the host's screens. Their screens start out empty, so the game sends them what
    /// every screen lists, like the items in each bag.
    /// </summary>
    void StartedShowingScreens(long body);

    /// <summary>
    /// A friend's screens asked questions the host's game should answer, like how many items quick store would put
    /// away. The game answers them now and again whenever an answer changes.
    /// </summary>
    void Asked(long body, IReadOnlyList<BusCall> questions);

    /// <summary>Gives a friend's character an order the friend gave it.</summary>
    void RunOrder(long body, Order order);

    /// <summary>
    /// A friend has the whole save and every character, so mods may send them what they keep. Comes again each time
    /// the friend joins, after a trip or a crash too.
    /// </summary>
    void Joined(long body);

    /// <summary>A friend's copy of a mod sent the host's copy a message.</summary>
    void HeardMod(long body, ModMessage message);

    /// <summary>A friend left or was dropped. The game decides what happens to their character now.</summary>
    void Left(long body);

    /// <summary>The time in the host's game, or null when it can't be read.</summary>
    TimeOfDay? Time();

    /// <summary>A friend's character's needs as the game stores them, or null when they can't be read.</summary>
    IReadOnlyList<Need>? Needs(long body);

    /// <summary>How fast the host's game runs, or null when it can't be read.</summary>
    GameSpeed? Speed();

    /// <summary>Presses one of the game's speed buttons, as a friend asked. The level is one of the game's levels.</summary>
    void ChangeSpeed(int level);
}

/// <summary>A friend in the host's game.</summary>
public sealed class Friend
{
    private readonly int _savePieces;

    internal Friend(ulong player, string name, long body, IEnumerable<SaveChunk> pieces, double now)
    {
        Player = player;
        Name = name;
        Body = body;
        Unsent = new Queue<SaveChunk>(pieces);
        _savePieces = Unsent.Count;
        LastHeard = now;
    }

    public ulong Player { get; }

    public string Name { get; }

    public long Body { get; }

    /// <summary>Every piece of the save went out, so the friend gets the host's updates from now on.</summary>
    public bool HasSave => Unsent.Count == 0;

    /// <summary>How much of the save went out to this friend, from 0 to 1.</summary>
    public float SavePart => _savePieces == 0 ? 1 : (float)(_savePieces - Unsent.Count) / _savePieces;

    /// <summary>True when the friend's copy said it shows the host's screens, so their character's screens open there.</summary>
    public bool ShowsScreens { get; internal set; }

    /// <summary>The mods the friend's copy has, or null when it didn't say.</summary>
    public IReadOnlyList<ModEntry>? Mods { get; internal set; }

    /// <summary>How long the host's last ping took to come back from this friend, or null before one did.</summary>
    public double? RoundTripSeconds { get; internal set; }

    /// <summary>The look the friend picked for their character: a row of <see cref="Skins.All"/>, or <see cref="Skins.Normal"/>.</summary>
    public int Skin { get; internal set; } = Skins.Normal;

    /// <summary>True once the game heard this friend joined.</summary>
    internal bool IsAnnounced { get; set; }

    /// <summary>What the friend was last told about the host sharing its screens.</summary>
    internal bool ToldSharing { get; set; }

    internal Queue<SaveChunk> Unsent { get; }

    /// <summary>The friends' characters this friend was sent, since they aren't in the save.</summary>
    internal HashSet<long> Shared { get; } = new();

    /// <summary>What the host's world made or took away while the save was still going out, sent right after it.</summary>
    internal List<byte[]> AfterSave { get; } = new();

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

    /// <summary>How often friends get the time and their character's needs. Both change slowly, so once a second is plenty.</summary>
    public const double StatusSeconds = 1;

    private readonly ILink _link;
    private IHostGame _game;
    private readonly string _modVersion;
    private readonly string _gameBuild;
    private readonly double _started;
    private readonly Action<string> _log;
    private readonly Dictionary<ulong, Friend> _friends = new();

    // Friends who asked to join while the host was loading a new world. They get in once it is ready.
    private readonly Dictionary<ulong, Held> _held = new();

    // What each friend sent just before their Hello: the password they typed and their mods.
    private readonly Dictionary<ulong, JoinDetails> _details = new();
    private readonly List<ulong> _silent = new();
    private readonly Failures _messageFailures;
    private readonly Failures _updateFailures;
    private double _nextStatus;
    private Speed? _lastSpeed;

    // Reused each frame, since a friend can be removed while the friends are gone through.
    private readonly List<Friend> _ticking = new();

    public HostSession(ILink link, IHostGame game, string modVersion, string gameBuild, int mostFriends, double now, Action<string>? log = null)
    {
        _link = link;
        _game = game;
        _modVersion = modVersion;
        _gameBuild = gameBuild;
        MostFriends = mostFriends;
        _started = now;
        _nextStatus = now + StatusSeconds;
        _log = log ?? (_ => { });
        _messageFailures = new Failures(_log);
        _updateFailures = new Failures(_log);
    }

    public IReadOnlyCollection<Friend> Friends => _friends.Values;

    /// <summary>True from <see cref="Move"/> until <see cref="Moved"/>, while the host loads a new world. Nobody gets in meanwhile.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>How many friends can be in at once. Changing it never drops anyone already in.</summary>
    public int MostFriends { get; set; }

    /// <summary>True when friends may press the speed buttons and the pause key. Friends hear about a change within a frame.</summary>
    public bool FriendsChangeSpeed { get; set; } = true;

    /// <summary>True while the host's game shares its screens. Friends with the whole save hear about a change within a frame.</summary>
    public bool SharesScreens { get; set; }

    /// <summary>What a friend must type to get in. Empty lets everyone in. Changing it never drops anyone already in.</summary>
    public string Password { get; set; } = "";

    /// <summary>The host's mods, sent to each friend who asks to join so both can see what differs.</summary>
    public IReadOnlyList<ModEntry> Mods { get; set; } = Array.Empty<ModEntry>();

    /// <summary>True when at least one friend has the whole save, so there is someone to send updates to.</summary>
    public bool AnyoneHasSave
    {
        get
        {
            foreach (var friend in _friends.Values)
            {
                if (friend.HasSave) return true;
            }

            return false;
        }
    }

    /// <summary>Fills <paramref name="bodies"/> with the characters of the friends whose copies show the host's screens.</summary>
    public void FriendsShowingScreens(HashSet<long> bodies)
    {
        bodies.Clear();

        foreach (var friend in _friends.Values)
        {
            if (friend.HasSave && friend.ShowsScreens) bodies.Add(friend.Body);
        }
    }

    /// <summary>The time to stamp on messages: milliseconds since hosting started.</summary>
    public int HostMs(double now) => (int)Math.Round((now - _started) * 1000);

    public void Heard(ulong player, byte[] bytes, double now)
    {
        // A message that breaks something here is dropped on its own, so the ones after it and the rest of the frame still run.
        try
        {
            Handle(player, bytes, now);
        }
        catch (Exception ex)
        {
            _messageFailures.Note($"handle a message from {player}", ex);
        }
    }

    private void Handle(ulong player, byte[] bytes, double now)
    {
        var decoded = Protocol.Decode(bytes);

        if (decoded is Unreadable unreadable)
        {
            _log($"Dropped a message from {player} that can't be read: {unreadable.Why}");
            return;
        }

        var message = ((Readable)decoded).Message;

        // Kept for the Hello that comes next, even while the host loads a new world.
        if (message is JoinDetails details)
        {
            _details[player] = details;
            return;
        }

        if (IsMoving)
        {
            Hold(player, message, now);
            return;
        }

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
            case Pong pong:
                friend.RoundTripSeconds = Pings.Since(pong.Stamp, now);
                break;
            case BusCalls calls when friend.HasSave && friend.ShowsScreens:
                _game.RunCalls(friend.Body, calls.Calls);
                break;
            case BusCalls calls when friend.HasSave:
                _log($"Skipped screen calls from {friend.Name} ({calls.Calls.Count}), whose copy doesn't show the host's screens");
                break;
            case BusQuestions questions when friend.HasSave && friend.ShowsScreens:
                _game.Asked(friend.Body, questions.Questions);
                break;
            case ScreenSharing sharing when friend.HasSave && sharing.IsOn != friend.ShowsScreens:
                friend.ShowsScreens = sharing.IsOn;
                _log(sharing.IsOn ? $"{friend.Name}'s copy shows the host's screens" : $"{friend.Name}'s copy stopped showing the host's screens");

                if (sharing.IsOn) _game.StartedShowingScreens(friend.Body);

                break;
            case ModMessage mod when friend.HasSave:
                _game.HeardMod(friend.Body, mod);
                break;
            case SpeedRequest request when friend.HasSave:
                ChangeSpeed(friend, request.Level);
                break;
            case SkinPick pick:
                PickSkin(friend, pick.Skin);
                break;
            case Orders orders when friend.HasSave:
                foreach (var step in orders.Steps)
                {
                    // A map jump always moves the host's character, so it is never run for a friend.
                    if (step is QueueAction { ActionId: QueueAction.MapJump })
                    {
                        _log($"Skipped a map jump action from {friend.Name}; map changes come as a separate order");
                        continue;
                    }

                    _game.RunOrder(friend.Body, step);
                }

                break;
            case Bye:
                Remove(friend, "left");
                break;
        }
    }

    /// <summary>
    /// Sends each joining friend the next piece of the save, then every friend's character, then the game's speed when
    /// it changes, then the time, the speed, their character's needs and a ping every <see cref="StatusSeconds"/>, and
    /// drops friends who went silent. Call it once a frame, after every message that arrived that frame went to
    /// <see cref="Heard"/>, so a long frame doesn't make everyone look silent.
    /// </summary>
    public void Tick(double now)
    {
        // Nobody is in while a new world loads, and the old one is gone, so there is nothing to read or send.
        if (IsMoving)
        {
            LetGoOfSilentHeld(now);
            return;
        }

        var isStatusDue = now >= _nextStatus;
        byte[]? time = null;
        byte[]? ping = null;

        if (isStatusDue)
        {
            _nextStatus = now + StatusSeconds;
            ping = Protocol.Encode(new Ping(Pings.Stamp(now)));

            if (_game.Time() is { } read) time = Protocol.Encode(read);
        }

        var speed = SpeedDue(isStatusDue);

        _ticking.Clear();
        _ticking.AddRange(_friends.Values);

        foreach (var friend in _ticking)
        {
            // One friend whose update breaks can't stop the friends after them getting theirs.
            try
            {
                TickFriend(friend, now, speed, time, ping);
            }
            catch (Exception ex)
            {
                _updateFailures.Note($"send {friend.Name} their updates", ex);
            }
        }
    }

    /// <summary>One friend's part of <see cref="Tick"/>. <paramref name="ping"/> is null when the status isn't due yet.</summary>
    private void TickFriend(Friend friend, double now, (byte[]? Bytes, bool IsReliable) speed, byte[]? time, byte[]? ping)
    {
        if (now - friend.LastHeard > SilentSeconds)
        {
            Remove(friend, "went silent");
            return;
        }

        if (friend.Unsent.Count > 0)
        {
            _link.Send(friend.Player, Protocol.Encode(friend.Unsent.Dequeue()), isReliable: true);
            return;
        }

        SendAfterSave(friend);
        ShareBodies(friend);
        TellSharing(friend);
        Announce(friend);

        if (speed.Bytes is not null) _link.Send(friend.Player, speed.Bytes, speed.IsReliable);

        if (ping is not null) SendStatus(friend, time, ping);
    }

    /// <summary>
    /// Sends a change to the host's world to every friend, and keeps it for each friend whose save is still going out:
    /// that save was made before the change.
    /// </summary>
    public void WorldChanged(Message change)
    {
        var bytes = Protocol.Encode(change);

        foreach (var friend in _friends.Values)
        {
            if (!friend.HasSave)
            {
                friend.AfterSave.Add(bytes);
                continue;
            }

            // The last piece of the save may have gone out since the last tick, so what was held goes first.
            SendAfterSave(friend);
            _link.Send(friend.Player, bytes, isReliable: true);
        }
    }

    private void SendAfterSave(Friend friend)
    {
        foreach (var bytes in friend.AfterSave) _link.Send(friend.Player, bytes, isReliable: true);

        friend.AfterSave.Clear();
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

    /// <summary>Sends a message to the friend who plays <paramref name="body"/>, if they have the whole save.</summary>
    public void ToFriend(long body, Message message)
    {
        foreach (var friend in _friends.Values)
        {
            if (friend.Body != body || !friend.HasSave) continue;

            _link.Send(friend.Player, Protocol.Encode(message), isReliable: true);
            return;
        }
    }

    /// <summary>
    /// Sends a mod's message to the friend who plays <paramref name="body"/>. False when no friend plays it, when the
    /// save is still going out to them, and for a body bigger than <see cref="ModMessage.MostBodyBytes"/>.
    /// </summary>
    public bool SendMod(long body, ModMessage message)
    {
        if (message.Body.Length > ModMessage.MostBodyBytes) return false;

        foreach (var friend in _friends.Values)
        {
            if (friend.Body != body || !friend.HasSave) continue;

            // What the world did while the save went out goes first, so the friend's mods hear about a world that has it.
            SendAfterSave(friend);
            _link.Send(friend.Player, Protocol.Encode(message), isReliable: true);

            return true;
        }

        return false;
    }

    /// <summary>Sends a mod's message to every friend who has the whole save. False when nobody got it.</summary>
    public bool SendModToEveryone(ModMessage message)
    {
        if (message.Body.Length > ModMessage.MostBodyBytes) return false;

        byte[]? bytes = null;

        foreach (var friend in _friends.Values)
        {
            if (!friend.HasSave) continue;

            SendAfterSave(friend);
            _link.Send(friend.Player, bytes ??= Protocol.Encode(message), isReliable: true);
        }

        return bytes is not null;
    }

    /// <summary>
    /// Sends a friend away. Their character stays, as when they leave, and they can join again as long as they know the
    /// password. False when nobody with that number is in.
    /// </summary>
    public bool Kick(ulong player)
    {
        if (!_friends.TryGetValue(player, out var friend)) return false;

        _link.Send(player, Protocol.Encode(new Kick()), isReliable: true);
        Remove(friend, "was kicked");

        return true;
    }

    /// <summary>Stops hosting: tells every friend, then forgets them. Their characters stay as they are.</summary>
    public void Stop()
    {
        var bye = Protocol.Encode(new Bye());

        foreach (var friend in _friends.Values) _link.Send(friend.Player, bye, isReliable: true);
        foreach (var player in _held.Keys) _link.Send(player, bye, isReliable: true);

        _friends.Clear();
        _held.Clear();
        _details.Clear();
    }

    /// <summary>
    /// The host is about to load a new world: a trip, the way home, or another save. Tells every friend to join
    /// again, and lets nobody in until <see cref="Moved"/>. The game saved their characters first, so they get them back.
    /// </summary>
    public void Move()
    {
        if (IsMoving) return;

        var moving = Protocol.Encode(new Moving());

        foreach (var friend in _friends.Values) _link.Send(friend.Player, moving, isReliable: true);

        _log($"The host is loading a new world; {_friends.Count} friends join again once it is ready");
        _friends.Clear();
        IsMoving = true;
    }

    /// <summary>The host's new world is ready, and <paramref name="game"/> plays it. Lets in every friend who asked meanwhile.</summary>
    public void Moved(IHostGame game, double now)
    {
        if (!IsMoving) return;

        _game = game;
        IsMoving = false;

        foreach (var (player, held) in _held) Admit(player, held.Hello, now);

        _held.Clear();
    }

    /// <summary>While the host loads a new world, a friend who asks to join waits, and their pings are answered so they don't give up.</summary>
    private void Hold(ulong player, Message message, double now)
    {
        switch (message)
        {
            case Hello hello:
                _held[player] = new Held(hello, now);
                _log($"{hello.Name} waits to join until the host's world is ready");
                break;
            case Ping ping when _held.TryGetValue(player, out var held):
                held.LastHeard = now;
                _link.Send(player, Protocol.Encode(new Pong(ping.Stamp)), isReliable: false);
                break;
            case Bye:
                _held.Remove(player);
                break;
        }
    }

    private void LetGoOfSilentHeld(double now)
    {
        _silent.Clear();

        foreach (var (player, held) in _held)
        {
            if (now - held.LastHeard > SilentSeconds) _silent.Add(player);
        }

        foreach (var player in _silent)
        {
            _log($"{_held[player].Hello.Name} stopped waiting to join");
            _held.Remove(player);
        }
    }

    private void Admit(ulong player, Hello hello, double now)
    {
        // Joining again after a crash: they start over with the character they had.
        if (_friends.TryGetValue(player, out var old)) Remove(old, "joined again");

        var details = _details.Remove(player, out var given) ? given : null;

        // A copy that sent no details is too old to read the host's mods, and would only log them as unreadable.
        if (details is not null) _link.Send(player, Protocol.Encode(new HostMods(Mods)), isReliable: true);

        var isPasswordWrong = !Joining.IsPasswordRight(Password, details?.Password ?? "");
        var refuse = Joining.Answer(hello, _modVersion, _gameBuild, isPasswordWrong, isNameTaken: IsNameTaken(hello.Name), isFull: _friends.Count >= MostFriends);

        if (refuse is not null)
        {
            _log($"Turned {hello.Name} away: {refuse.Reason}");
            _link.Send(player, Protocol.Encode(refuse), isReliable: true);
            return;
        }

        var body = _game.BodyFor(player, hello.Name);
        var save = body is null ? null : _game.Save();

        if (body is null || save is null)
        {
            var reason = body is null ? RefuseReason.NoCharacter : RefuseReason.NoSave;

            _log($"Turned {hello.Name} away: {reason}");
            _link.Send(player, Protocol.Encode(new Refuse(reason, "")), isReliable: true);
            return;
        }

        var friend = new Friend(player, hello.Name, body.Value, Joining.Split(save), now) { Mods = details?.Mods };

        foreach (var missing in _game.NotInSave()) friend.AfterSave.Add(Protocol.Encode(missing));

        _friends[player] = friend;

        _link.Send(player, Protocol.Encode(new Welcome(body.Value, save.Length, Joining.Hash(save))), isReliable: true);
        _log($"{hello.Name} joined as character {body.Value}; sending a save of {save.Length} bytes");
    }

    /// <summary>Two friends with one name would both be given the character kept under it.</summary>
    private bool IsNameTaken(string name)
    {
        foreach (var friend in _friends.Values)
        {
            if (string.Equals(friend.Name, name, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>Sends <paramref name="friend"/> each friend's character it doesn't have yet, including the friend's.</summary>
    private void ShareBodies(Friend friend)
    {
        foreach (var other in _friends.Values)
        {
            if (!friend.Shared.Add(other.Body)) continue;

            var bytes = _game.BodySave(other.Body);

            if (bytes is null)
            {
                _log($"Couldn't save {other.Name}'s character to send to {friend.Name}");
                continue;
            }

            _link.Send(friend.Player, Protocol.Encode(new AgentBytes(other.Body, bytes)), isReliable: true);
        }
    }

    private void Announce(Friend friend)
    {
        if (friend.IsAnnounced) return;

        friend.IsAnnounced = true;
        _game.Joined(friend.Body);
    }

    private void TellSharing(Friend friend)
    {
        if (friend.ToldSharing == SharesScreens) return;

        friend.ToldSharing = SharesScreens;
        _link.Send(friend.Player, Protocol.Encode(new ScreenSharing(SharesScreens)), isReliable: true);
    }

    /// <summary>
    /// The game's speed when it changed since the last frame, on the reliable channel so a pause is never missed, or
    /// once a second on the other channel for friends who joined since.
    /// </summary>
    private (byte[]? Bytes, bool IsReliable) SpeedDue(bool isStatusDue)
    {
        if (_friends.Count == 0 || _game.Speed() is not { } now) return (null, false);

        var speed = new Speed(now, FriendsChangeSpeed);
        var hasChanged = speed != _lastSpeed;

        if (!hasChanged && !isStatusDue) return (null, false);

        _lastSpeed = speed;

        return (Protocol.Encode(speed), hasChanged);
    }

    /// <summary>Keeps the look a friend picked. One this copy doesn't have leaves their character looking as it does.</summary>
    private void PickSkin(Friend friend, int skin)
    {
        friend.Skin = Skins.Checked(skin);

        if (friend.Skin != skin) _log($"{friend.Name} picked skin {skin}, which isn't one of the skins here, so their character keeps its look");
    }

    private void ChangeSpeed(Friend friend, int level)
    {
        if (!FriendsChangeSpeed)
        {
            _log($"Ignored a speed change from {friend.Name}: friends can't change the speed");
            return;
        }

        if (!GameSpeed.IsLevel(level))
        {
            _log($"Ignored a speed change from {friend.Name}: {level} isn't a speed the game has");
            return;
        }

        _log($"{friend.Name} changed the speed to {level}");
        _game.ChangeSpeed(level);
    }

    /// <summary>The time, the friend's needs and a ping. Each goes out again a second later, so none needs the reliable channel.</summary>
    private void SendStatus(Friend friend, byte[]? time, byte[] ping)
    {
        if (time is not null) _link.Send(friend.Player, time, isReliable: false);

        if (_game.Needs(friend.Body) is { } needs) _link.Send(friend.Player, Protocol.Encode(new Needs(friend.Body, needs)), isReliable: false);

        _link.Send(friend.Player, ping, isReliable: false);
    }

    private void Remove(Friend friend, string why)
    {
        _friends.Remove(friend.Player);
        _game.Left(friend.Body);
        _log($"{friend.Name} {why}");
    }

    private sealed class Held
    {
        public Held(Hello hello, double now)
        {
            Hello = hello;
            LastHeard = now;
        }

        public Hello Hello { get; }

        public double LastHeard { get; set; }
    }
}

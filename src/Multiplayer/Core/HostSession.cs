using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>What the host's side needs from the host's game.</summary>
public interface IHostGame
{
    /// <summary>
    /// The character a friend plays, as an agent id: the one they had last time, or a new one. Null when the game
    /// couldn't make one.
    /// </summary>
    long? BodyFor(ulong player, string name);

    /// <summary>The names the host has characters for: the ones in the world, then the ones kept with the save.</summary>
    IEnumerable<string> KnownNames();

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

    /// <summary>
    /// How often friends get the time and their character's needs. The clock and the needs change a little all the time,
    /// with no event for each change, so this is a network send on a clock. Both change slowly, so once a second is plenty.
    /// </summary>
    public const double StatusSeconds = 1;

    /// <summary>
    /// A message bigger than this from someone who isn't in is dropped without reading it. The biggest one a copy sends
    /// before it is in is its list of mods, and that is far smaller.
    /// </summary>
    public const int MostStrangerBytes = 64 * 1024;

    /// <summary>A message bigger than this from a friend is dropped without reading it. Screen calls and mod messages stay well under it.</summary>
    public const int MostFriendBytes = 256 * 1024;

    /// <summary>After this many messages that can't be read, the host shuts that player's connection.</summary>
    public const int MostUnreadable = 5;

    /// <summary>
    /// How long a player told to go still has their connection, so the message saying why gets there first. What they
    /// send meanwhile is ignored.
    /// </summary>
    public const double CloseAfterSeconds = 2;

    /// <summary>A player who isn't in this long after their first message has their connection shut. Joining takes a frame.</summary>
    public const double JoinWithinSeconds = 10;

    /// <summary>How many players' join details, and how many friends waiting for a move, the host keeps at most.</summary>
    public const int MostWaiting = 16;

    /// <summary>The host logs at most one line this often about each player's unreadable messages and refusals.</summary>
    public const double LogGapSeconds = 5;

    /// <summary>
    /// Friends who join this soon after the first one share its save. Saving stalls the host's game, and after a move
    /// everyone joins at once.
    /// </summary>
    public const double ShareSaveSeconds = 5;

    /// <summary>Wrong passwords a player may give before they have to wait between tries.</summary>
    public const int FreePasswordTries = 3;

    /// <summary>The most addresses with wrong passwords kept at once. Past this the one that tried longest ago goes.</summary>
    public const int MostTries = 1024;

    /// <summary>The first wait after too many wrong passwords. Each wrong one after that doubles it.</summary>
    public const double FirstLockSeconds = 30;

    public const double LongestLockSeconds = 10 * 60;

    /// <summary>Wrong passwords are forgotten once a player has been quiet this long after their last try or wait.</summary>
    public const double ForgetTriesSeconds = 30 * 60;

    private readonly ILink _link;
    private IHostGame _game;
    private readonly string _modVersion;
    private readonly string _gameBuild;
    private readonly double _started;
    private readonly Action<string> _log;
    private readonly Dictionary<ulong, Friend> _friends = new();

    // Friends who asked to join while the host was loading a new world. They get in once it is ready.
    private readonly Waiting<Held> _held = new(MostWaiting);

    // What each friend sent just before their Hello: the password they typed and their mods.
    private readonly Waiting<JoinDetails> _details = new(MostWaiting);

    // Players told to go, and when their connection gets shut. No time yet means the next tick sets it.
    private readonly Dictionary<ulong, double?> _closing = new();

    // When each player who isn't in sent their first message, for the JoinWithinSeconds rule.
    private readonly Dictionary<ulong, double> _firstHeard = new();
    private readonly Dictionary<ulong, int> _unreadable = new();
    private readonly Dictionary<ulong, Quiet> _quiet = new();

    // Wrong passwords by where they came from, so a new connection for each guess still counts.
    private readonly Dictionary<string, Tries> _tries = new();
    private readonly List<string> _forgotten = new();

    // The save the last friend got, while the next ones may share it, and the changes to the world made since.
    private byte[]? _sharedSave;
    private double _sharedSaveAt;
    private readonly List<byte[]> _sinceSharedSave = new();

    private readonly List<ulong> _silent = new();
    private readonly List<ulong> _due = new();
    private readonly Failures _messageFailures;
    private readonly Failures _joinFailures;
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
        _joinFailures = new Failures(_log);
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

    /// <summary>
    /// Called with a friend's name and the notes of <see cref="ItemsTaken"/> they say they have, so the host can forget
    /// them. Until a friend says so, the host keeps a note and sends it again the next time they join.
    /// </summary>
    public Action<string, IReadOnlyList<long>>? TakesSeen { get; set; }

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
        if (_closing.ContainsKey(player)) return;

        var isFriend = _friends.ContainsKey(player);
        var mostBytes = isFriend ? MostFriendBytes : MostStrangerBytes;

        // Nobody can join while a new world loads, so the wait to join starts once it is ready.
        if (!isFriend && !IsMoving) _firstHeard.TryAdd(player, now);

        // Checked before reading, so a huge message costs nothing to turn down.
        if (bytes.Length > mostBytes)
        {
            DropUnreadable(player, $"{bytes.Length} bytes is more than the {mostBytes} allowed", now);
            return;
        }

        var decoded = Protocol.Decode(bytes);

        if (decoded is Unreadable unreadable)
        {
            DropUnreadable(player, unreadable.Why, now);
            return;
        }

        var message = ((Readable)decoded).Message;

        // Details are kept only for the Hello that comes next, and after a Bye none is coming.
        if (message is Bye) _details.Take(player);

        // Kept for the Hello that comes next, even while the host loads a new world.
        if (message is JoinDetails details)
        {
            _details.Set(player, details);
            return;
        }

        if (IsMoving)
        {
            Hold(player, message, now);
            return;
        }

        if (message is Hello hello)
        {
            AdmitOrTurnAway(player, hello, now);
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
            case TakenSeen seen when friend.HasSave:
                TakesSeen?.Invoke(friend.Name, seen.Notes);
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
        CloseDue(now);

        // Nobody is in while a new world loads, and the old one is gone, so there is nothing to read or send.
        if (IsMoving)
        {
            LetGoOfSilentHeld(now);
            return;
        }

        CloseLateStrangers(now);
        LetGoOfOldSave(now);

        var isStatusDue = now >= _nextStatus;
        byte[]? time = null;
        byte[]? ping = null;

        if (isStatusDue)
        {
            _nextStatus = now + StatusSeconds;
            ping = Protocol.Encode(new Ping(Pings.Stamp(now)));
            ForgetOldTries(now);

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
            // Not a Bye: a friend hearing Bye thinks the host left and stays out. This one should come back.
            SendAway(friend, new Dropped(), "went silent");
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

        // A friend who joins on the shared save gets these too, since that save was made before them.
        if (_sharedSave is not null) _sinceSharedSave.Add(bytes);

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
    /// save is still going out to them, and for a message too big to read (see <see cref="ModLimits"/>).
    /// </summary>
    public bool SendMod(long body, ModMessage message)
    {
        if (!ModLimits.Fits(message.Channel, message.Body.Length)) return false;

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

    /// <summary>Sends a mod's message to every friend who has the whole save. False when nobody got it, or it is too big to read.</summary>
    public bool SendModToEveryone(ModMessage message)
    {
        if (!ModLimits.Fits(message.Channel, message.Body.Length)) return false;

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

        SendAway(friend, new Kick(), "was kicked");

        return true;
    }

    /// <summary>Stops hosting: tells every friend, then forgets them. Their characters stay as they are.</summary>
    public void Stop()
    {
        var bye = Protocol.Encode(new Bye());

        foreach (var friend in _friends.Values) _link.Send(friend.Player, bye, isReliable: true);
        foreach (var player in _held.Players) _link.Send(player, bye, isReliable: true);

        _friends.Clear();
        _held.Clear();
        _details.Clear();
        _closing.Clear();
        _firstHeard.Clear();
        _unreadable.Clear();
        _quiet.Clear();
        _tries.Clear();
        ForgetSharedSave();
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
        _firstHeard.Clear();
        ForgetSharedSave();
        IsMoving = true;
    }

    /// <summary>The host's new world is ready, and <paramref name="game"/> plays it. Lets in every friend who asked meanwhile.</summary>
    public void Moved(IHostGame game, double now)
    {
        if (!IsMoving) return;

        _game = game;
        IsMoving = false;

        // Taken first, so a friend whose join breaks can't stop the others getting in, or stay waiting for the next move.
        foreach (var (player, held) in _held.TakeAll()) AdmitOrTurnAway(player, held.Hello, now);
    }

    private void AdmitOrTurnAway(ulong player, Hello hello, double now)
    {
        try
        {
            Admit(player, hello, now);
            return;
        }
        catch (Exception ex)
        {
            _joinFailures.Note($"let {Joining.ForLog(hello.Name)} in", ex);
        }

        // Told no, so their copy stops waiting instead of hanging on until it gives up.
        try
        {
            _link.Send(player, Protocol.Encode(new Refuse(RefuseReason.NoCharacter, "")), isReliable: true);
        }
        catch (Exception ex)
        {
            _messageFailures.Note($"turn away {player}", ex);
        }
    }

    /// <summary>While the host loads a new world, a friend who asks to join waits, and their pings are answered so they don't give up.</summary>
    private void Hold(ulong player, Message message, double now)
    {
        switch (message)
        {
            case Hello hello:
                _held.Set(player, new Held(hello, now));
                LogFor(player, $"{Joining.ForLog(hello.Name)} waits to join until the host's world is ready", now);
                break;
            case Ping ping when _held.Get(player) is { } held:
                held.LastHeard = now;
                _link.Send(player, Protocol.Encode(new Pong(ping.Stamp)), isReliable: false);
                break;
            case Bye:
                _held.Take(player);
                break;
        }
    }

    private void LetGoOfSilentHeld(double now)
    {
        _silent.Clear();

        foreach (var player in _held.Players)
        {
            if (_held.Get(player) is { } held && now - held.LastHeard > SilentSeconds) _silent.Add(player);
        }

        foreach (var player in _silent)
        {
            if (_held.Take(player) is { } held) _log($"{Joining.ForLog(held.Hello.Name)} stopped waiting to join");
        }
    }

    private void Admit(ulong player, Hello hello, double now)
    {
        // Joining again after a crash: they start over with the character they had.
        if (_friends.TryGetValue(player, out var old)) Remove(old, "joined again");

        // "ann" gets the character Ann left, and can't join next to her.
        hello = hello with { Name = FriendNames.Match(hello.Name, _game.KnownNames()) };

        var details = _details.Take(player);
        var refuse = Answer(player, hello, details, now);

        if (refuse is not null)
        {
            TurnAway(player, hello, refuse, now);
            return;
        }

        var body = _game.BodyFor(player, hello.Name);

        if (body is null)
        {
            TurnAway(player, hello, new Refuse(RefuseReason.NoCharacter, ""), now);
            return;
        }

        var save = SaveFor(now);

        if (save is null)
        {
            // The game set up a character for them, and it hears they left so it can put it away again.
            _game.Left(body.Value);
            TurnAway(player, hello, new Refuse(RefuseReason.NoSave, ""), now);
            return;
        }

        var friend = new Friend(player, hello.Name, body.Value, Joining.Split(save), now) { Mods = details?.Mods };

        friend.AfterSave.AddRange(_sinceSharedSave);

        foreach (var missing in _game.NotInSave()) friend.AfterSave.Add(Protocol.Encode(missing));

        _link.Send(player, Protocol.Encode(new Welcome(body.Value, save.Length, Joining.Hash(save))), isReliable: true);
        _friends[player] = friend;
        _firstHeard.Remove(player);
        _log($"{hello.Name} joined as character {body.Value}; sending a save of {save.Length} bytes");
    }

    /// <summary>
    /// Checks the password, then answers the Hello. A wrong password counts toward a wait for the address it came from,
    /// and the connection is shut soon after, so each guess takes a new connection and still counts.
    /// </summary>
    private Refuse? Answer(ulong player, Hello hello, JoinDetails? details, double now)
    {
        var address = _link.AddressOf(player);
        var secondsLockedOut = SecondsLockedOut(address, now);
        var isLockedOut = secondsLockedOut > 0;

        // A player who has to wait isn't checked at all, so a right guess during the wait tells them nothing.
        var isPasswordWrong = !isLockedOut && !Joining.IsPasswordRight(Password, details?.Password ?? "");

        if (isPasswordWrong) NoteWrongPassword(address, now);
        else if (!isLockedOut) _tries.Remove(address);

        if (isLockedOut || isPasswordWrong) CloseSoon(player);

        // Only a friend who knows the password hears the host's mods, so a stranger can't read them by asking. A copy
        // that sent no details is too old to read them, and would only log them as unreadable.
        if (details is not null && !isLockedOut && !isPasswordWrong) _link.Send(player, Protocol.Encode(new HostMods(Mods)), isReliable: true);

        return Joining.Answer(hello, _modVersion, _gameBuild, isPasswordWrong, isNameTaken: IsNameTaken(hello.Name), isFull: _friends.Count >= MostFriends, secondsLockedOut: secondsLockedOut);
    }

    private void TurnAway(ulong player, Hello hello, Refuse refuse, double now)
    {
        LogFor(player, $"Turned {Joining.ForLog(hello.Name)} away: {refuse.Reason}", now);
        _link.Send(player, Protocol.Encode(refuse), isReliable: true);
    }

    /// <summary>
    /// The save for a friend joining now, or null when saving failed. Friends who join within
    /// <see cref="ShareSaveSeconds"/> of the first share its save, and get the world's changes since it after it.
    /// </summary>
    private byte[]? SaveFor(double now)
    {
        if (_sharedSave is not null && now - _sharedSaveAt <= ShareSaveSeconds) return _sharedSave;

        ForgetSharedSave();
        _sharedSave = _game.Save();
        _sharedSaveAt = now;

        return _sharedSave;
    }

    private void LetGoOfOldSave(double now)
    {
        if (_sharedSave is not null && now - _sharedSaveAt > ShareSaveSeconds) ForgetSharedSave();
    }

    private void ForgetSharedSave()
    {
        _sharedSave = null;
        _sinceSharedSave.Clear();
    }

    /// <summary>How many seconds <paramref name="player"/> still has to wait before a password is checked again, or 0.</summary>
    private int SecondsLockedOut(string address, double now) =>
        _tries.TryGetValue(address, out var tries) && now < tries.LockedUntil ? (int)Math.Ceiling(tries.LockedUntil - now) : 0;

    private void NoteWrongPassword(string address, double now)
    {
        if (!_tries.TryGetValue(address, out var tries))
        {
            if (_tries.Count >= MostTries) _tries.Remove(_tries.MinBy(old => old.Value.Last).Key);

            _tries[address] = tries = new Tries();
        }

        tries.Wrong++;
        tries.Last = now;

        if (tries.Wrong < FreePasswordTries) return;

        tries.LockedUntil = now + Math.Min(FirstLockSeconds * Math.Pow(2, tries.Wrong - FreePasswordTries), LongestLockSeconds);
    }

    private void ForgetOldTries(double now)
    {
        _forgotten.Clear();

        foreach (var (address, tries) in _tries)
        {
            if (now - Math.Max(tries.Last, tries.LockedUntil) > ForgetTriesSeconds) _forgotten.Add(address);
        }

        foreach (var address in _forgotten) _tries.Remove(address);
    }

    /// <summary>
    /// Counts a message that was dropped unread. Past <see cref="MostUnreadable"/>, the player's copy is broken or
    /// isn't this mod, and their connection is shut.
    /// </summary>
    private void DropUnreadable(ulong player, string why, double now)
    {
        LogFor(player, $"Dropped a message from {player} that can't be read: {why}", now);

        var count = _unreadable.TryGetValue(player, out var before) ? before + 1 : 1;

        _unreadable[player] = count;

        if (count < MostUnreadable) return;

        if (_friends.TryGetValue(player, out var friend))
        {
            SendAway(friend, new Bye(), $"was sent away after {count} messages that can't be read");
            return;
        }

        _held.Take(player);
        _log($"Shutting the connection of {player} after {count} messages that can't be read");
        CloseSoon(player);
    }

    /// <summary>Tells a friend they are out, drops them, and shuts their connection once that message had time to get there.</summary>
    private void SendAway(Friend friend, Message goodbye, string why)
    {
        _link.Send(friend.Player, Protocol.Encode(goodbye), isReliable: true);
        Remove(friend, why);
        CloseSoon(friend.Player);
    }

    private void CloseSoon(ulong player) => _closing.TryAdd(player, null);

    /// <summary>Shuts the connections whose time came, and gives a time to the ones told to go since the last tick.</summary>
    private void CloseDue(double now)
    {
        _due.Clear();

        foreach (var (player, at) in _closing)
        {
            if (at is null || now >= at) _due.Add(player);
        }

        foreach (var player in _due)
        {
            if (_closing[player] is null)
            {
                _closing[player] = now + CloseAfterSeconds;
                continue;
            }

            _closing.Remove(player);
            Close(player);
        }
    }

    /// <summary>
    /// Shuts the connection of anyone who isn't in <see cref="JoinWithinSeconds"/> after their first message, so a
    /// connection that never joins can't stay open. Friends waiting for a move are left alone.
    /// </summary>
    private void CloseLateStrangers(double now)
    {
        _due.Clear();

        foreach (var (player, first) in _firstHeard)
        {
            if (now - first <= JoinWithinSeconds || _friends.ContainsKey(player) || _held.Contains(player) || _closing.ContainsKey(player)) continue;

            _due.Add(player);
        }

        foreach (var player in _due)
        {
            _log($"Shutting the connection of {player}, who didn't join within {JoinWithinSeconds} seconds");
            Close(player);
        }
    }

    /// <summary>Forgets what the host kept about a player, then shuts their connection. They can connect again later.</summary>
    private void Close(ulong player)
    {
        _details.Take(player);
        _held.Take(player);
        _firstHeard.Remove(player);
        _unreadable.Remove(player);
        _quiet.Remove(player);

        try
        {
            _link.Close(player);
        }
        catch (Exception ex)
        {
            _updateFailures.Note($"shut the connection of {player}", ex);
        }
    }

    /// <summary>
    /// Logs a line about a player at most once every <see cref="LogGapSeconds"/>, so a player sending junk can't fill
    /// the log. The next line says how many were left out.
    /// </summary>
    private void LogFor(ulong player, string line, double now)
    {
        if (_quiet.TryGetValue(player, out var quiet) && now < quiet.Until)
        {
            quiet.Skipped++;
            return;
        }

        _quiet[player] = new Quiet(now + LogGapSeconds);
        _log(quiet is null || quiet.Skipped == 0 ? line : $"{line} ({quiet.Skipped} earlier lines about this player not logged)");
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

        // The host's screens started again. A friend who heard off and on in one frame never says it shows screens again,
        // so its screens would keep what they had before. Fill them now, the same as when a friend starts showing them.
        if (SharesScreens && friend.HasSave && friend.ShowsScreens) _game.StartedShowingScreens(friend.Body);
    }

    /// <summary>
    /// The game's speed when it changed since the last frame, on the reliable channel so a pause is never missed, or
    /// once a second on the other channel for friends who joined since.
    /// The speed is read every frame because no one hook sees every change. It is the time scale, the speed level and
    /// the world's pause, and 15 methods on the game's clock write them: holding the speed key, the slowdown when idle,
    /// short speed ups, night freeze and others. The time scale's setter shares its code with dozens of other setters,
    /// so it can't be hooked alone. A missed change would leave a friend's world running while the host's is paused.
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
        _unreadable.Remove(friend.Player);
        _quiet.Remove(friend.Player);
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

    /// <summary>Wrong passwords one player gave, and until when they have to wait.</summary>
    private sealed class Tries
    {
        public int Wrong { get; set; }

        public double Last { get; set; }

        public double LockedUntil { get; set; }
    }

    /// <summary>Until when lines about one player are left out of the log, and how many were.</summary>
    private sealed class Quiet
    {
        public Quiet(double until) => Until = until;

        public double Until { get; }

        public int Skipped { get; set; }
    }

    /// <summary>
    /// What players sent while they wait for something, kept for at most a set number of them. One more drops the one
    /// that came first, so a flood of strangers can't grow it without end.
    /// </summary>
    private sealed class Waiting<T> where T : class
    {
        private readonly int _most;
        private readonly Dictionary<ulong, T> _items = new();
        private readonly List<ulong> _order = new();

        public Waiting(int most) => _most = most;

        public IReadOnlyList<ulong> Players => _order;

        public bool Contains(ulong player) => _items.ContainsKey(player);

        public T? Get(ulong player) => _items.TryGetValue(player, out var item) ? item : null;

        public void Set(ulong player, T item)
        {
            if (!_items.ContainsKey(player))
            {
                if (_order.Count >= _most) Take(_order[0]);

                _order.Add(player);
            }

            _items[player] = item;
        }

        public T? Take(ulong player)
        {
            if (!_items.Remove(player, out var item)) return null;

            _order.Remove(player);

            return item;
        }

        /// <summary>Everything kept, in the order it came, leaving nothing behind.</summary>
        public List<(ulong Player, T Item)> TakeAll()
        {
            var all = new List<(ulong Player, T Item)>(_order.Count);

            foreach (var player in _order) all.Add((player, _items[player]));

            Clear();

            return all;
        }

        public void Clear()
        {
            _items.Clear();
            _order.Clear();
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// Everything players send each other. The host runs the real game and decides everything; a friend's copy shows what
/// the host sends and sends back what the friend asks for. Characters are named by their agent id in the host's world,
/// which a friend's copy shares because it loaded the host's save.
/// </summary>
public abstract record Message;

/// <summary>A friend asking to join. Its layout never changes, so a host on any version can read it and say why it refuses.</summary>
public sealed record Hello(string ModVersion, string GameBuild, string Name) : Message
{
    /// <summary>The longest name a host reads. A longer one makes the Hello unreadable.</summary>
    public const int MostNameChars = 256;
}

/// <summary>The host letting a friend in. The save follows in <see cref="SaveChunk"/>s; <paramref name="YourBody"/> is the friend's character in it.</summary>
public sealed record Welcome(long YourBody, int SaveLength, ulong SaveHash) : Message;

/// <summary>
/// The host turning a friend away. <paramref name="HostHas"/> is the host's mod version or game build when those differ,
/// so the friend can be told what to change. Its layout never changes, like <see cref="Hello"/>.
/// </summary>
public sealed record Refuse(RefuseReason Reason, string HostHas) : Message;

public enum RefuseReason : byte
{
    DifferentModVersion = 1,
    DifferentGameBuild = 2,
    Full = 3,

    /// <summary>The host's game couldn't make a character for the friend.</summary>
    NoCharacter = 4,

    /// <summary>The host's game couldn't save, so there was nothing to send.</summary>
    NoSave = 5,

    /// <summary>A friend with the same name is already in. The name is how each friend gets their character back.</summary>
    NameTaken = 6,

    /// <summary>The host has a password, and the friend gave another one or none.</summary>
    WrongPassword = 7,

    /// <summary>The friend's name is empty, too long, or has characters that can't be shown.</summary>
    NameNotAllowed = 8,

    /// <summary>The friend gave a wrong password too many times. <see cref="Refuse.HostHas"/> is the seconds left to wait.</summary>
    TooManyTries = 9,
}

/// <summary>
/// What a friend sends just before <see cref="Hello"/>: the password they typed for the host, and the mods they run. A
/// host on an older version can't read it and drops it, then answers the Hello as it always did.
/// </summary>
public sealed record JoinDetails(string Password, IReadOnlyList<ModEntry> Mods) : Message
{
    /// <summary>The longest password a host reads. A longer one makes the message unreadable.</summary>
    public const int MostPasswordChars = 256;

    /// <summary>The most mods a list may name, here and in <see cref="HostMods"/>. More makes the message unreadable.</summary>
    public const int MostMods = 512;
}

/// <summary>A BepInEx mod a player runs: its id, its name and its version.</summary>
public readonly record struct ModEntry(string Id, string Name, string Version)
{
    /// <summary>The longest id or version a mod list may hold. A longer one makes the message unreadable.</summary>
    public const int MostIdChars = 128;
}

/// <summary>The mods the host runs, sent right after <see cref="Welcome"/>, so a friend can see where theirs differ.</summary>
public sealed record HostMods(IReadOnlyList<ModEntry> Mods) : Message;

/// <summary>The host sent this friend out of the game. They can join again.</summary>
public sealed record Kick : Message;

/// <summary>
/// Items the host took out of this friend's bag, told to the friend while they play or the next time they join. Each
/// take is its own note, so the friend can say which ones it has and never shows one twice.
/// </summary>
public sealed record ItemsTaken(IReadOnlyList<TakenNote> Notes) : Message
{
    /// <summary>Everything in the notes, one line per item, for the friend's toast.</summary>
    public IReadOnlyList<TakenItem> Items => Notes
        .SelectMany(note => note.Items)
        .GroupBy(item => item.Config)
        .OrderBy(group => group.Key)
        .Select(group => new TakenItem(group.Key, group.Sum(item => item.Count)))
        .ToList();
}

/// <summary>One take from a friend's bag. The id is how the friend says it has it, and how the host forgets it then.</summary>
public readonly record struct TakenNote(long Id, IReadOnlyList<TakenItem> Items);

/// <summary>Some of one item: its id in the game's item table and how many.</summary>
public readonly record struct TakenItem(int Config, int Count);

/// <summary>The friend has these notes of <see cref="ItemsTaken"/>, so the host can forget them.</summary>
public sealed record TakenSeen(IReadOnlyList<long> Notes) : Message;

/// <summary>Who is in the host's game, host first, sent to every friend once a second.</summary>
public sealed record Roster(IReadOnlyList<RosterEntry> Players) : Message;

/// <summary>
/// One player in the game: their Steam id (0 when they aren't on Steam), their name, the host's round trip to them in
/// milliseconds (-1 when not known yet, and for the host), the map their character is on (0 while they still join),
/// their character's agent id on the host (0 when there is none yet), how that character is doing (null when the
/// host couldn't read it), and the look they picked (a row of <see cref="Skins.All"/>, or <see cref="Skins.Normal"/>).
/// </summary>
public readonly record struct RosterEntry(ulong Player, string Name, bool IsHost, int PingMs, int Map, long Body = 0, PlayerStats? Stats = null, int Skin = Skins.Normal);

/// <summary>A character's four HUD bars and how many stacks of items are in their bag, as the plate over them shows.</summary>
public sealed record PlayerStats(StatBar Satiety, StatBar Morale, StatBar Stamina, StatBar Vitality, int BagItems);

/// <summary>One HUD bar: what it is now and the most it can be, rounded the way the HUD rounds them.</summary>
public readonly record struct StatBar(int Now, int Max);

/// <summary>One piece of the host's save, starting <paramref name="Offset"/> bytes in. Pieces come in order.</summary>
public sealed record SaveChunk(int Offset, byte[] Bytes) : Message;

/// <summary>Where characters are at <paramref name="HostMs"/>, the host's clock in milliseconds since it started hosting.</summary>
public sealed record Poses(int HostMs, IReadOnlyList<AgentPose> Agents) : Message;

public readonly record struct AgentPose(long Agent, int Map, Pose Pose);

/// <summary>What the host's models were told to show (walking, animations, actions) at <paramref name="HostMs"/>.</summary>
public sealed record Shows(int HostMs, IReadOnlyList<ShowEvent> Events) : Message;

/// <summary>One character as the game saves it, for a friend's copy to load over its own.</summary>
public sealed record AgentBytes(long Agent, byte[] Save) : Message;

/// <summary>The kinds of things the host's world makes while friends play, each made a different way.</summary>
public enum MadeKind
{
    Furniture = 1,

    /// <summary>A package in the yard, waiting to be put in.</summary>
    Package = 2,

    Robot = 3,
}

/// <summary>
/// Something the host's world made after a friend's save went out, like a piece of furniture just put in, as the game
/// saves it. A friend's copy makes the same thing, or loads this over the one it has.
/// </summary>
public sealed record AgentMade(long Agent, MadeKind Kind, byte[] Save) : Message;

/// <summary>Something the host's world took away, like furniture packed up or a robot called back to its dock.</summary>
public sealed record AgentGone(long Agent) : Message;

/// <summary>
/// A part of the game the host's world unlocked or locked, like the map or power, given by its FuncSwitch number.
/// A friend's copy does the same, which also shows the unlock on the friend's screen.
/// </summary>
public sealed record SystemSwitched(int System, bool IsOpen) : Message;

/// <summary>
/// A piece of furniture the host's world moved to another slot, as the game's move gives it: the slot's name and where
/// the piece now stands and faces. A friend's copy moves the same piece the same way. The game moves furniture in place,
/// so it is never made or taken away for a move.
/// </summary>
public sealed record FurnitureMoved(long Agent, string Node, Pose Place) : Message
{
    /// <summary>The longest slot name a friend reads. The game's are short; this only stops a broken message early.</summary>
    public const int MostNodeChars = 256;
}

/// <summary>
/// Items on the ground in the host's world that were dropped, picked up, split or rotted into something else since the
/// last time. The game saves ground items without their ids and leaves out the loot it put down since the run was
/// loaded, so a friend's copy keeps its ground in step from these. When <paramref name="IsAll"/> is true,
/// <paramref name="Lying"/> is every item on the host's ground and the friend's copy takes away any of its own that
/// aren't on the list.
/// </summary>
public sealed record GroundItems(bool IsAll, IReadOnlyList<GroundItem> Lying, IReadOnlyList<long> Gone) : Message;

/// <summary>
/// One item on the host's ground: its id, the map it is on, where it lies and which way it turns, whether it is loot an
/// attack wave left, whether it is loot put down since the run was loaded, and the item as the game saves it.
/// <paramref name="Config"/> and <paramref name="Count"/> are also in <paramref name="Item"/>; they are here so a change
/// to them shows without reading the saved bytes.
/// </summary>
public readonly record struct GroundItem(
    long Drop,
    int Map,
    float X,
    float Y,
    float Z,
    float Turn,
    bool IsWaveLoot,
    bool IsNewLoot,
    int Config,
    int Count,
    byte[] Item)
{
    /// <summary>
    /// True when <paramref name="other"/> looks the same on the ground. How long until the item rots is left out: it
    /// changes all the time, and a friend's copy only needs it when the item is picked up, which the host does.
    /// </summary>
    public bool LooksLike(GroundItem other) =>
        Drop == other.Drop && Map == other.Map && X == other.X && Y == other.Y && Z == other.Z && Turn == other.Turn &&
        IsWaveLoot == other.IsWaveLoot && IsNewLoot == other.IsNewLoot && Config == other.Config && Count == other.Count;
}

/// <summary>
/// A character's needs on the host: food, mood, stamina, health and vitality, and the most each can be. The host's
/// game runs them, so a friend's bars show these.
/// </summary>
public sealed record Needs(long Agent, IReadOnlyList<Need> Values) : Message;

/// <summary>
/// One of a character's numbers as the game stores it. <paramref name="Attr"/> is the game's number for it,
/// <paramref name="Base"/> its value and <paramref name="Bonus"/> what gear and effects add on top.
/// </summary>
public readonly record struct Need(int Attr, int Base, int Bonus);

/// <summary>
/// The time in the host's game: <paramref name="Second"/> seconds into day <paramref name="Day"/>. The host's weather
/// comes with it, as its id in the game's weather table, or 0 when the host's game has none. Before the disaster the
/// host's game counts down instead, so <paramref name="Countdown"/> is set and the day and second are 0.
/// </summary>
public sealed record TimeOfDay(int Day, int Second, int Weather, Countdown? Countdown = null) : Message;

/// <summary>How much of the host's countdown to the disaster is left, and how long it was in all, as the game keeps them.</summary>
public readonly record struct Countdown(float Remain, float Total);

/// <summary>
/// Every zombie alive on the host, sent once a second. Zombies aren't in the save, so a friend's copy makes the ones
/// it lacks from this list and removes the ones that are no longer on it.
/// </summary>
public sealed record Zombies(IReadOnlyList<ZombieSeen> Alive) : Message;

/// <summary>
/// One zombie on the host: its agent id, its type in the game's zombie table, the map it is on, where it stands, and
/// its health and the most it can have.
/// </summary>
public readonly record struct ZombieSeen(long Agent, int Type, int Map, Pose Pose, int Hp, int MaxHp);

/// <summary>What a friend told their character to do, in order, for the host to tell the same character.</summary>
public sealed record Orders(IReadOnlyList<Order> Steps) : Message;

public sealed record Ping(uint Stamp) : Message;

public sealed record Pong(uint Stamp) : Message;

/// <summary>Leaving: the friend quit, or the host stopped hosting.</summary>
public sealed record Bye : Message;

/// <summary>
/// The host stopped hearing this friend and let them go. The host is still there, so the friend treats it the way it
/// treats a host that went quiet, and joins again when it may.
/// </summary>
public sealed record Dropped : Message;

/// <summary>
/// The host is loading a new world: a trip, the way home, or another save. The friend goes back to the title and
/// joins again, and gets in once the host's new world is ready.
/// </summary>
public sealed record Moving : Message;

/// <summary>
/// How fast the host's game runs, sent when it changes and once a second. <paramref name="FriendsMayChange"/> says
/// whether the host lets friends change it.
/// </summary>
public sealed record Speed(GameSpeed Now, bool FriendsMayChange) : Message;

/// <summary>
/// The game's speed: <paramref name="Level"/> is the speed button picked, <paramref name="Scale"/> how fast time
/// really runs (a mod can hold a speed between the buttons), and <paramref name="IsWorldPaused"/> is true while a
/// screen holds the world still.
/// </summary>
public readonly record struct GameSpeed(int Level, float Scale, bool IsWorldPaused)
{
    public const int Paused = 0;
    public const int Normal = 1;

    /// <summary>The game has five speed buttons: 0 is paused, 1 normal, 2 and 3 faster, and 4 slow.</summary>
    public static bool IsLevel(int level) => level is >= Paused and <= 4;
}

/// <summary>A friend pressing a speed button or the pause key, for the host to do the same.</summary>
public sealed record SpeedRequest(int Level) : Message;

/// <summary>The look a friend picked for their character, sent when they start playing and each time they change it.</summary>
public sealed record SkinPick(int Skin) : Message;

/// <summary>
/// The Daily Log the host's game opened, with what the game showed in it, so a friend's copy can show the same
/// screen. Only the host can close it.
/// </summary>
public sealed record DailyLog(
    int Day,
    int HistoryMaxDay,
    int MoraleBeforeConvert,
    int MaxMorale,
    int DailyPoints,
    string Description,
    IReadOnlyList<int> Points,
    int WishesDone,
    IReadOnlyList<int> SurvivalPlans,
    string CampContributors,
    string AllyContributors) : Message;

/// <summary>The host closed the Daily Log.</summary>
public sealed record DailyLogClosed : Message;

/// <summary>Something the host's game did for a friend that the friend should hear about.</summary>
public sealed record Notice(NoticeKind Kind) : Message;

/// <summary>
/// A message between two copies of another mod, on a channel that mod picked, sent through Exiled's Toolkit. The
/// host knows which friend sent one from the connection it came on, and a friend only ever hears from the host, so the
/// sender is not on the wire.
/// </summary>
public sealed record ModMessage(string Channel, byte[] Body) : Message
{
    /// <summary>The biggest body one mod message may carry. The Toolkit tells mods the same limit.</summary>
    public const int MostBodyBytes = 64 * 1024;

    /// <summary>The longest channel name a player reads. A longer one, or a bigger body, makes the message unreadable.</summary>
    public const int MostChannelChars = 256;
}

/// <summary>Game events the host's game raised for one friend's screens, in the order it raised them.</summary>
public sealed record BusEvents(IReadOnlyList<BusEvent> Events) : Message;

/// <summary>What a friend's screens told the game, in order, for the host's game to run for the friend's character.</summary>
public sealed record BusCalls(IReadOnlyList<BusCall> Calls) : Message;

/// <summary>The host's game answering a callback a friend's screen passed in a <see cref="BusCall"/>.</summary>
public sealed record BusReply(int Token, IReadOnlyList<BusValue> Args) : Message;

/// <summary>
/// Questions a friend's screens asked the game for the first time, like how many items quick store would put away, for
/// the host's game to answer from now on. Each one is a <see cref="BusCall"/> whose callback the host answers.
/// </summary>
public sealed record BusQuestions(IReadOnlyList<BusCall> Questions) : Message;

/// <summary>
/// The host's game answering one of a friend's <see cref="BusQuestions"/>. It goes ahead of the events sent with it, so
/// the screens have the new answer when those events make them ask again.
/// </summary>
public sealed record BusAnswer(BusCall Question, IReadOnlyList<BusValue> Answer) : Message;

/// <summary>
/// From the host: whether it shares its screens. From a friend: whether its copy shows the host's screens. Each side
/// takes the other's as off until it hears otherwise, so this goes only when it changes.
/// </summary>
public sealed record ScreenSharing(bool IsOn) : Message;

public enum NoticeKind : byte
{
    /// <summary>The friend used something that opens a screen, like the oven. Screens don't work for friends yet.</summary>
    ScreenNotShared = 1,

    /// <summary>The friend used something that shows a story popup, which only opens on the host's screen.</summary>
    PopupNotShared = 2,

    /// <summary>The friend's character is waiting for furniture another player is using.</summary>
    WaitingForTurn = 3,

    /// <summary>The friend's character died. The game goes on, and the friend starts with a new character next time they join.</summary>
    CharacterDied = 4,

    /// <summary>The host's game ended the run, like when the host's character died, so the world stays still from now on.</summary>
    RunOver = 5,
}

/// <summary>
/// One thing the host's logic told a character's model to show. A friend's copy makes the same calls on its own models.
/// </summary>
public abstract record ShowEvent;

public sealed record MoveGear(long Agent, int Gear) : ShowEvent;

public sealed record TriggerState(long Agent, int State) : ShowEvent;

public sealed record SetState(long Agent, int State, bool IsOn) : ShowEvent;

public sealed record PlayState(long Agent, string Name) : ShowEvent;

public sealed record RestoreIdle(long Agent) : ShowEvent;

/// <summary>An action's animation starting. <paramref name="Target"/> is the agent it is done to, or null when it has none.</summary>
public sealed record StartAction(long Agent, long? Target, int ConfigId, long ActionId, Pose Spot) : ShowEvent;

public sealed record EndAction(long ActionId) : ShowEvent;

public sealed record BreakAction(long Agent, string ConfigName) : ShowEvent;

/// <summary>
/// One order the game gives the player's character: the calls a click, a furniture menu or a map change end in. A
/// friend's copy sends them to the host instead of running them, and the host gives them to that friend's character.
/// </summary>
public abstract record Order;

/// <summary>
/// Adds an action to the character's queue: <paramref name="ActionId"/> is the game's action config (1 is walking),
/// <paramref name="Target"/> the agent it is done to in the host's world, or zero or less for no agent.
/// <paramref name="Func"/> is the furniture menu entry that was clicked, and <paramref name="JumpMap"/> the map the
/// action leads to, both zero when there is none. <paramref name="Stairs"/> is the staircase the player picked, so
/// in a home with two between the same floors the host walks the character up the same one.
/// <paramref name="BagItem"/> is the kind of item the action uses from the friend's own bag, or zero. It is sent when the
/// friend's copy doesn't know the host's id for the item. Then <paramref name="Target"/> is zero and the host picks one of
/// that kind from the friend's bag.
/// </summary>
public sealed record QueueAction(int ActionId, long Target, Pose Spot, int Func = 0, int JumpMap = 0, StairPick Stairs = default, int BagItem = 0) : Order
{
    /// <summary>
    /// The action that takes a character to another map. It always moves the host's character, whoever it was
    /// queued for, so a friend's map change goes as <see cref="GoToMap"/> instead and this one never does.
    /// </summary>
    public const int MapJump = 46;

    /// <summary>The action that walks a character to something on the ground and picks it up.</summary>
    public const int PickUp = 53;
}

/// <summary>
/// The stairs an action takes, as the game gives them with the action: <paramref name="Furniture"/> is the config
/// id of the staircase (the same on every copy), then where the character heads after it and that floor. All zero
/// when the action takes no stairs, or the game picks them itself.
/// </summary>
public readonly record struct StairPick(int Furniture, float GoalX, float GoalY, float GoalZ, int GoalFloor);

/// <summary>Starts the actions added since the last start.</summary>
public sealed record StartQueued : Order;

/// <summary>Drops the actions added but not started.</summary>
public sealed record ClearQueued : Order;

/// <summary>
/// Moves the character to <paramref name="Map"/>, like taking the stairs. The host reads the map the character is on
/// from its own world and never uses <paramref name="FromMap"/>, so a friend can't move a character from a map it
/// isn't on. Don't start trusting it.
/// </summary>
public sealed record GoToMap(int Map, int FromMap) : Order;

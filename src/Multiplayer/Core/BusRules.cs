using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

public enum WindowKind : byte
{
    /// <summary>The host's own character, the host's clicks, or anything else that runs outside the world's update.</summary>
    Host,

    /// <summary>Something running for one friend's character.</summary>
    Friend,

    /// <summary>The world's own update, running for nobody in particular.</summary>
    World,
}

/// <summary>Who the host's game is running for right now, so what it shows on a screen goes to that player.</summary>
public readonly record struct Window(WindowKind Kind, long Body)
{
    public static readonly Window Host = new(WindowKind.Host, 0);
    public static readonly Window World = new(WindowKind.World, 0);

    public static Window Friend(long body) => new(WindowKind.Friend, body);
}

/// <summary>
/// The windows the host's game is inside, innermost last. A friend's character acting inside the world's update opens
/// its own window there, and closes it when done.
/// </summary>
public sealed class Windows
{
    private readonly Stack<Window> _open = new();

    /// <summary>The innermost window, or the host's when none is open.</summary>
    public Window Current => _open.Count > 0 ? _open.Peek() : Window.Host;

    public int Depth => _open.Count;

    public void Open(Window window) => _open.Push(window);

    /// <summary>Closes the innermost window. Does nothing when none is open, so a hook that failed to open one can't break the rest.</summary>
    public void Close()
    {
        if (_open.Count > 0) _open.Pop();
    }

    /// <summary>Closes every window down to <paramref name="depth"/>, for a hook that ends with an error before its own close ran.</summary>
    public void CloseTo(int depth)
    {
        while (_open.Count > depth) _open.Pop();
    }
}

public enum RouteKind : byte
{
    Host,
    Friend,
    Everyone,

    /// <summary>Every player whose character has nothing queued, checked when it is sent.</summary>
    Idle,
}

/// <summary>Which player's screen an event the host's game raised goes to.</summary>
public readonly record struct Route(RouteKind Kind, long Body)
{
    public static readonly Route ToHost = new(RouteKind.Host, 0);
    public static readonly Route ToEveryone = new(RouteKind.Everyone, 0);
    public static readonly Route ToIdle = new(RouteKind.Idle, 0);

    public static Route ToFriend(long body) => new(RouteKind.Friend, body);

    /// <summary>True when the host's screen gets it. For <see cref="RouteKind.Idle"/>, only while the host has nothing queued.</summary>
    public bool IsForHost(bool isHostIdle) => Kind switch
    {
        RouteKind.Host or RouteKind.Everyone => true,
        RouteKind.Friend => false,
        RouteKind.Idle => isHostIdle,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "a route with nowhere to go"),
    };
}

public enum KeyRule : byte
{
    /// <summary>Goes to whoever the game was running for when it raised the event.</summary>
    ByWindow,

    /// <summary>Goes to every player, whoever caused it: shared things like what the boxes and the cart hold.</summary>
    Everyone,

    /// <summary>
    /// Goes to whoever the game was running for, and to the host's screen alone when that was nobody in particular.
    /// </summary>
    NeverEveryone,
}

public enum CallPlan : byte
{
    /// <summary>Runs on the friend's copy, like the host's game would.</summary>
    RunHere,

    /// <summary>Goes to the host's game instead, which runs it for the friend's character.</summary>
    SendToHost,

    /// <summary>
    /// A question the screen waits on, like how many items quick store would put away. The host's world is the one the
    /// answer is about, so the host's game answers it, and answers it again whenever the answer changes.
    /// </summary>
    AskHost,
}

/// <summary>The rules for which player sees an event, and which of a friend's calls go to the host.</summary>
public static class BusRules
{
    /// <summary>
    /// Where an event the host's game raised for a screen goes. <paramref name="bodies"/> are the event's top-level
    /// whole-number arguments: an event raised by the world's own update that names a player's character goes to that
    /// player, and any other goes to everyone.
    /// </summary>
    public static Route RouteOf(int key, Window window, ReadOnlySpan<long> bodies, long hostBody, IReadOnlySet<long> friendBodies)
    {
        switch (BusKeys.RuleOf(key))
        {
            case KeyRule.Everyone:
                return Route.ToEveryone;

            case KeyRule.NeverEveryone when window.Kind == WindowKind.World:
                return Route.ToHost;
        }

        return window.Kind switch
        {
            WindowKind.Host => Route.ToHost,
            WindowKind.Friend => Route.ToFriend(window.Body),
            WindowKind.World => BusKeys.IsQueueEmptied(key) ? Route.ToIdle : RouteByBody(bodies, hostBody, friendBodies),
            _ => throw new ArgumentOutOfRangeException(nameof(window), window, "a window with no route"),
        };
    }

    /// <summary>
    /// What a friend's copy does with a call its screens made to the game. <paramref name="isNested"/> is true inside a
    /// call that already ran here, whose own calls run here too; <paramref name="isMine"/> is true for calls the mod made.
    /// </summary>
    public static CallPlan PlanOf(int key, bool isNested, bool isMine, bool hasCallback)
    {
        if (isNested || isMine || !BusKeys.IsSentByScreens(key) || BusKeys.IsKeptHere(key)) return CallPlan.RunHere;
        if (hasCallback && !BusKeys.IsAnsweredByHost(key)) return CallPlan.AskHost;

        return CallPlan.SendToHost;
    }

    /// <summary>
    /// <see cref="RouteOf"/> for a listener on <paramref name="side"/>. A camera or floor event that would go to everyone
    /// stays on the host: each player's camera follows their own character, and the world's update moves only the host's.
    /// <paramref name="isActionSound"/> is true for the sound the game's rules start or stop for a character's action,
    /// like chopping wood. It plays at the character, so every player hears it, louder the closer they are.
    /// </summary>
    public static Route RouteOf(BusSide side, int key, Window window, ReadOnlySpan<long> bodies, long hostBody, IReadOnlySet<long> friendBodies,
        bool isActionSound)
    {
        if (side == BusSide.Show && isActionSound && BusKeys.IsActionSound(key)) return Route.ToEveryone;

        var route = RouteOf(key, window, bodies, hostBody, friendBodies);

        return side == BusSide.Show && route.Kind == RouteKind.Everyone && BusKeys.IsCamera(key) ? Route.ToHost : route;
    }

    /// <summary>
    /// Where a character's queue list goes. The game sends one only for the character in the player's seat, so the seat
    /// says whose list it is, whatever window it was raised in. With no seat known, it goes <paramref name="byWindow"/>.
    /// </summary>
    public static Route RouteOfQueueList(long seat, long hostBody, Route byWindow) =>
        seat == 0 ? byWindow
        : seat == hostBody ? Route.ToHost
        : Route.ToFriend(seat);

    /// <summary>
    /// True when the game's answer to a friend's Go on the map of places says the trip starts. Starting it closes the
    /// whole world, so the host's game starts it after the friend's calls, and everyone follows. A no goes to the
    /// friend as usual, so they see why.
    /// </summary>
    public static bool IsTripStartedByFriend(int key, Window window, bool? isGoing) =>
        key == BusKeys.ExploreGoResult && window.Kind == WindowKind.Friend && isGoing == true;

    private static Route RouteByBody(ReadOnlySpan<long> bodies, long hostBody, IReadOnlySet<long> friendBodies)
    {
        foreach (var body in bodies)
        {
            if (body == hostBody) return Route.ToHost;
            if (friendBodies.Contains(body)) return Route.ToFriend(body);
        }

        return Route.ToEveryone;
    }
}

/// <summary>Game event keys the rules treat differently, by number. Names are the game's, from EnumNotify_*.</summary>
public static class BusKeys
{
    public const int AddLeadingRoleAction = 6000;
    public const int ClearActionList = 6005;
    public const int ClearLeadingRoleAction = 6006;
    public const int DoLeadingRoleActionCache = 6007;
    public const int EnterPlanMode = 6008;
    public const int ExitPlanMode = 6009;
    public const int UpdateActionList = 6022;
    public const int UpdateItemActionMarks = 6024;

    /// <summary>
    /// Using an item from its details. It adds the use to the action queue and starts it, the way AddLeadingRoleAction and
    /// DoLeadingRoleActionCache do.
    /// </summary>
    public const int EnqueueItemUse = 6029;

    public const int FloorMoveRequest = 13004;
    public const int MapJumpRequest = 13008;
    public const int SwitchFloor = 13011;
    public const int ChangeGameSpeed = 10001;

    /// <summary>Moving furniture in bulk from the build tips: start, cancel, check, confirm, undo and the plan's summary.</summary>
    public const int BatchLayoutBegin = 1214;
    public const int BatchLayoutCancel = 1215;
    public const int BatchLayoutQuery = 1216;
    public const int BatchLayoutConfirm = 1217;
    public const int BatchLayoutUndo = 1221;
    public const int BatchLayoutPlanSummary = 1225;

    /// <summary>Moving an egg to a pen on the animal pen screen.</summary>
    public const int HusbandryMoveEggToPen = 1173;

    /// <summary>The countdown to the disaster, sent with what is left of it and how long it was in all.</summary>
    public const int CountDownTimerStart = 11003;

    /// <summary>Leave at a trip's exit, and the game's answer to Go on the map of places.</summary>
    public const int ExploreExitConfirmed = 30001;
    public const int ExploreGoResult = 30002;

    /// <summary>
    /// The day tips after the Daily Log send this when they close. On a friend's copy it only finishes the day on
    /// that friend's screen; the host's game finishes the day when the host closes theirs.
    /// </summary>
    public const int DaySettlementCommitted = 10016;
    public const int PauseBattleLogic = 19003;
    public const int RequestInitialState = 19004;
    public const int ResumeBattleLogic = 19005;
    public const int UserUIPauseHoldBegin = 19011;
    public const int UserUIPauseHoldEnd = 19012;

    /// <summary>
    /// A cutscene turning the player's input off and on, and hiding their screens and showing them again. The scene
    /// plays only on the host's game, and turns things back on from outside the world's update. A friend who got just
    /// the first half would be locked out until they joined again.
    /// </summary>
    public const int BlockInput = 19000;
    public const int HideScreens = 9004;
    public const int ShowScreens = 9011;

    /// <summary>
    /// An event window opening and closing. The game keeps one flag for this, and it has to mean the host's own window,
    /// so what a friend's window does is kept in <see cref="EventDialogs"/>.
    /// </summary>
    public const int EventWindowOpened = 26010;
    public const int EventWindowClosed = 26017;

    /// <summary>
    /// Holding Tab. The game lists the items lying near the player's character in the pick up window, so the host makes
    /// the list around the friend's character, with the ids the host's pick up knows.
    /// </summary>
    public const int CtrlPickup = 23003;

    public const int HandMadeBatchCollect = 24013;
    public const int HandMadeBatchDropRemaining = 24014;
    public const int HandMadeUnpackPackages = 24015;
    public const int DyeTargetSelected = 43019;

    /// <summary>The Plan type tab, and using a paint or dye item, which opens the plan view with that item picked.</summary>
    public const int SwitchPlanType = 6020;
    public const int EnterFromItem = 43002;
    public const int EnterFromDyeItem = 43025;

    /// <summary>
    /// Picking a package to put in, picking a placed piece to move, and asking which piece a spot would replace. The pick
    /// stays on the friend's copy, where the spot click that follows it runs.
    /// </summary>
    public const int SetPendingInstallBag = 1039;
    public const int SetPendingMoveFurniture = 1040;
    public const int InstallHoverReplaceQuery = 1251;

    /// <summary>
    /// Turning the Wire Mesh or Fuel Trench in hand, with R or the button in the build tips. Which way it is turned goes
    /// to the host with the work that places or moves it.
    /// </summary>
    public const int TowerTurnToggle = 1341;

    /// <summary>
    /// The defense squares picked to buy: buying them, dropping the picks, and asking what they cost. A friend's buy
    /// goes to the host as an order with the picks, since the host has none of them.
    /// </summary>
    public const int TowerSlotPickBuy = 35021;
    public const int TowerSlotPickClear = 35024;
    public const int QueryTowerSlotPick = 35060;

    /// <summary>Repair all on the defense screen. It adds one repair per device to the action queue and answers how many.</summary>
    public const int RequestRepairAll = 35062;

    /// <summary>
    /// Aiming a throw, a robot or a gun. The game's rules start and end the aim, which turns the player's camera to it.
    /// The camera then raises the spot the player clicked, and the world view raises a right click or Escape as a cancel.
    /// </summary>
    public const int AimStateChanged = 35013;
    public const int AimPointSelected = 35014;
    public const int AimCancel = 35015;

    /// <summary>Adding several fuel items to a generator or a heater at once.</summary>
    public const int FuelGeneratorFuelAddBatch = 5047;
    public const int HeaterFuelAddBatch = 5048;

    public const int AddOrNotifyItem = 3002;
    public const int DelItem = 3005;
    public const int OpenBag = 3025;
    public const int RefreshAllBagViews = 3027;
    public const int SetItemBag = 3030;
    public const int SyncBagItems = 3031;
    public const int ItemPickupCountChanged = 3046;

    public const int CloseName = 2012;
    public const int ShowName = 2013;

    public const int FloorChanged = 13003;
    public const int SetCameraMode = 20006;

    /// <summary>The sounds, EnumNotify_Fmod.</summary>
    public const int FirstSound = 14000;
    public const int LastSound = 14099;
    public const int PlaySoundAt = 14004;
    public const int PlayBattleAction = 14002;
    public const int StopBattleAction = 14009;

    /// <summary>
    /// Looks that set one thing on a model. Hiding the head bar, showing it, the cooking bar and a plant's growth all
    /// draw the same head bar, so they keep their order.
    /// </summary>
    private static readonly HashSet<int> LookStates = new()
    {
        1013, 1015, 1018, 1019, 1022, 1023, 1024, 1025, 1036, 1058, 1067, 1075, 1085, 1103, 1114, 1193,
        2027, 2039, 2049, 2058, 2064, 2065, 2066, 2090, 5005, 5008, 7005, 7007, 7008, 7010, 7011, 17004,
    };

    /// <summary>Looks that set one part of a model named in their values, like a model state or a cue.</summary>
    private static readonly HashSet<int> NamedLooks = new() { 1074, 1101, 2028, 2062, 2068 };

    /// <summary>Looks that play something each time: talk bubbles, effects, a model's animations.</summary>
    private static readonly HashSet<int> LookPlays = new()
    {
        1009, 1017, 1020, 1077, 1190, 2015, 2017, 2033, 2040, 2041, 2042, 2043, 2044, 2059, 2067, 2069, 2095,
        7006, 8015, 18003, 19009, 35003, 35011,
    };

    /// <summary>A thing tracked by an event, power coming on or off, and a tower device blocking the way.</summary>
    private static readonly HashSet<int> LooksOnAll = new() { 1053, 5006, 35044 };

    /// <summary>
    /// What a box, the cart or a bag holds. Every player's screens keep the same list of items, the host's, so these go
    /// to everyone and each screen picks the bags it shows.
    /// </summary>
    private static readonly HashSet<int> ItemList = new()
    {
        AddOrNotifyItem, DelItem, RefreshAllBagViews, SetItemBag, SyncBagItems, ItemPickupCountChanged,
    };

    /// <summary>
    /// Calls that stay on the friend's copy. The action queue, item uses, map changes and the speed already reach the host as
    /// orders; pausing only pauses this copy's screens; plan mode and the floor view are this player's own view. Moving
    /// furniture in bulk is planned on this copy too, and confirming the plan adds the moves to the action queue.
    /// Repair all adds its repairs to the queue the same way. The defense squares a player picked are on their own copy,
    /// and buying them sends the picks to the host as an order. The package or piece a player picked to put in or move is
    /// on their own copy too, and the spot they click for it adds the work to the queue.
    /// </summary>
    private static readonly HashSet<int> KeptHere = new()
    {
        AddLeadingRoleAction, ClearLeadingRoleAction, DoLeadingRoleActionCache, EnqueueItemUse, EnterPlanMode, ExitPlanMode,
        FloorMoveRequest, MapJumpRequest, SwitchFloor, ChangeGameSpeed, DaySettlementCommitted,
        PauseBattleLogic, RequestInitialState, ResumeBattleLogic, UserUIPauseHoldBegin, UserUIPauseHoldEnd,
        BatchLayoutBegin, BatchLayoutCancel, BatchLayoutQuery, BatchLayoutConfirm, BatchLayoutUndo, BatchLayoutPlanSummary,
        SwitchPlanType, EnterFromItem, EnterFromDyeItem, TowerSlotPickBuy, TowerSlotPickClear, QueryTowerSlotPick, RequestRepairAll,
        SetPendingInstallBag, SetPendingMoveFurniture, InstallHoverReplaceQuery, TowerTurnToggle,
    };

    /// <summary>Calls that pass a callback the host's game can answer over the connection, since nothing waits on the answer.</summary>
    private static readonly HashSet<int> AnsweredByHost = new()
    {
        HandMadeBatchCollect, HandMadeBatchDropRemaining, HandMadeUnpackPackages, DyeTargetSelected,
    };

    /// <summary>
    /// Every key a screen raises that the game's logic listens to, from the game's code (build 1.3.26018), plus the
    /// ones raised outside the screens: the dye target and the aim's click and cancel from the world view, and the Tab
    /// pick up list from the hotkey manager.
    /// </summary>
    private static readonly HashSet<int> SentByScreens = new()
    {
        1002, 1030, 1038, SetPendingInstallBag, SetPendingMoveFurniture, 1047, 1048, 1050, 1051, 1057, 1063, 1066,
        1070, 1071, 1072, 1073, 1082, 1083, 1090, 1091, 1092, 1094, 1096, 1097,
        1098, 1099, 1104, 1105, 1113, 1116, 1117, 1152, 1153, 1154, 1155, 1156,
        1157, 1159, 1163, 1164, 1166, 1167, 1168, 1169, 1170, 1171, 1172, HusbandryMoveEggToPen, 1174, 1175,
        1176, 1191, 1195, 1198, 1201, 1205, 1206, 1207, 1210, 1211, 1213, 1214,
        1215, 1216, 1217, 1221, 1225, 1228, 1229, 1231, InstallHoverReplaceQuery, 1254, 1255, 1270, 1272, 1321, 1322, 1323,
        TowerTurnToggle, 2024, 2052, 2083,
        2093, 2126, 2135, 2145, 3002, 3007, 3012, 3013, 3015, 3016, 3017, 3025, 3026, 3028, 3029,
        3032, 3035, 3036, 3038, 3039, 3041, 3043, 3045, 3047, 3049, 3051, 3052,
        3054, 3056, 3057, 3058, 3059, 3060, 3062, 3063, 3070, 3071, 3073, 3080,
        3081, 3082, 3090, 3100, 4002, 4009, 4011, 4014, 4015, 4016, 4019, 4020, 4031,
        4034, 4036, 4037, 4039, 4040, 4041, 4042, 4043, 5001, 5002, 5004, 5017,
        5018, 5026, 5027, 5028, 5031, 5032, 5035, 5036, 5037, 5041, 5043, 5047, 5048, 5051, 6000,
        6002, 6006, 6007, 6008, 6009, 6010, 6011, 6019, SwitchPlanType, 6023, 6025, 6026, 6027, 6029,
        7000, 7004, 7013, 7015, 7016, 7017, 7020, 7025, 7026, 7028, 8000, 8011, 8012, 8017, 8020, 8023, 8024,
        8029, 8032, 8034, 8036, 9014, 10001, 10008, 10016, 10018, 11013, 11014, 11015, 11020, 11022, 12000, 12002,
        12003, 12005, 12006, 12007, 12009, 12010, 12011, 12015, 12016, 12017, 12018, 12020,
        12021, 12027, 12028, 12029, 12030, 12031, 12032, 12035, 12037, 12039, 12041, 12042,
        12043, 12045, 12048, 12049, 12051, 12055, 12056, 12057, 12060, 13000, 13001, 13002,
        13004, 13007, 13008, 13010, 13011, 13013, 13014, 13024, 13028, 15001, 15002, 15003, 15005,
        15012, 15013, 15014, 15017, 15019, 15020, 15022, 16004, 16008, 16009, 16010, 16012,
        17001, 17002, 17006, 17008, 17013, 18004, 18005, 18006, 18007, 18012, 18015, 18016,
        18017, 18018, 18020, 18021, 19003, 19004, 19005, 19007, 19011, 19012, 21000, 21005,
        21011, 21012, 21013, 21014, 21016, 21017, 22002, 22004, 22005, 22007, 22008, 22010, CtrlPickup,
        24003, 24004, 24005, 24008, 24012, 24013, 24014, 24015, 24016, 25003, 25005, 26001, 26002,
        26006, 26009, EventWindowOpened, 26011, 26013, 26016, EventWindowClosed, 27000, 27001, 27002, 27003, 27004,
        27007, 27008, 28004, 28009, 29003, 29004, 29007, 29008, 30000, 30001, 30007, 30009,
        30013, 31004, 32001, 32003, 32004, 32010, 32012, 32015, 32016, 33000, 35006, 35007,
        35012, AimPointSelected, AimCancel, TowerSlotPickBuy, TowerSlotPickClear, 35025, 35029, 35030, 35037, 35038, 35045, QueryTowerSlotPick, 35061, RequestRepairAll, 35100, 37000, 37002, 37005, 38000,
        38001, 38002, 38003, 38006, 39002, 39003, 39004, 39005, 40000, 40004, 40005, 40006,
        40007, 40008, 40009, 40011, 40012, 40013, 41005, 41006, 41008, 41010, 41011, 42004, 42005, 42006, 42007,
        42008, 42009, 42010, 43000, EnterFromItem, 43012, 43013, 43019, 43023, 43024, EnterFromDyeItem, 43029, 44001, 45101,
        45103, 45107, 45300, 45400, 46002, 46004, 46006, 46007, 46008, 47003, 47006, 47007,
        47008, 47012, 48004, 48009, 51005, 52001, 52004, 52005, 53006, 53011, 53012, 55000, 55001, 55002, 58001, 58003,
        58004, 58006, 60000, 60003, 60004,
    };

    /// <summary>The item list goes to everyone, and so does a sound at a place in the world, heard by everyone near it.</summary>
    public static KeyRule RuleOf(int key) =>
        ItemList.Contains(key) || key == PlaySoundAt ? KeyRule.Everyone
        : key is BlockInput or HideScreens or ShowScreens ? KeyRule.NeverEveryone
        : KeyRule.ByWindow;

    /// <summary>
    /// What a friend's screens take from the host alone. Items have other ids on each copy, so the screens list only the
    /// host's. A bag's size is keyed by the agent it belongs to, which the friend's copy matches to the host's, so the
    /// sizes this copy gives the bags it makes reach its screens too. Without them a box built after the friend joined
    /// has no size there, and the game can't open it.
    /// </summary>
    public static bool IsOnlyFromHost(int key) => ItemList.Contains(key) && key != SetItemBag;

    public static bool IsSentByScreens(int key) => SentByScreens.Contains(key);

    /// <summary>Every key a screen raises for the game's rules, to find the questions a friend's copy asks the host up front.</summary>
    public static IReadOnlyCollection<int> ScreenKeys => SentByScreens;

    public static bool IsKeptHere(int key) => KeptHere.Contains(key);

    public static bool IsAnsweredByHost(int key) => AnsweredByHost.Contains(key);

    /// <summary>
    /// Calls that take everyone home from a trip. The game gives the trip's results to the player's character and then
    /// closes the world, so the host's game runs them with the host in the player's seat, after the friend's calls.
    /// </summary>
    public static bool IsRunFromHostSeat(int key) => key == ExploreExitConfirmed;

    /// <summary>The floor shown, the camera's mode, and aiming, which turns the camera to the aim.</summary>
    public static bool IsCamera(int key) => key is FloorChanged or SetCameraMode or AimStateChanged;

    /// <summary>
    /// The two keys an action's sound uses. The models in the world use them too, for footsteps and the like, and each
    /// copy already plays those for the models it shows, so only the ones the game's rules raise for an action go to everyone.
    /// </summary>
    public static bool IsActionSound(int key) => key is PlayBattleAction or StopBattleAction;

    /// <summary>
    /// What the world's update raises when a character's queue runs out: the queue list empties and the marks on queued
    /// items go. It names no character, and an empty list is right for every player with nothing queued.
    /// </summary>
    public static bool IsQueueEmptied(int key) => key is ClearActionList or UpdateItemActionMarks;

    /// <summary>
    /// Keys where what the game shows belongs to one player: the sounds and the camera. A friend's character on the
    /// stairs must move that friend's camera, not the host's, and its footsteps play where the friend hears them.
    /// </summary>
    public static bool IsShownForOnePlayer(int key) => IsCamera(key) || key is >= FirstSound and <= LastSound;

    /// <summary>
    /// What a model shows: its head bar, icons, name and parts, set by the game's rules, which run only on the host. So
    /// the host sends these to everyone, or a friend would never see a stove cooking or a plant growing.
    /// </summary>
    public static LookKind? LookOf(int key) =>
        LookStates.Contains(key) ? LookKind.State
        : NamedLooks.Contains(key) ? LookKind.Named
        : LookPlays.Contains(key) ? LookKind.Play
        : null;

    /// <summary>A look the game tells every model at once, with the agent it is about in its values.</summary>
    public static bool IsLookOnAll(int key) => LooksOnAll.Contains(key);

    /// <summary>
    /// The mouse coming onto or leaving a thing. Each copy tells the game running there, which then shows that player
    /// the thing's name and bars, so what the host's game shows for the host's mouse stays on the host's screen.
    /// </summary>
    public static bool IsPointedAt(int key) => key is ShowName or CloseName;
}

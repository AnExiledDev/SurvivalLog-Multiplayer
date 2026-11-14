using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using UnityEngine;
using Events = Il2CppSystem.Collections.Generic.Dictionary<int, Il2CppSystem.Collections.Generic.List<long>>;
using Listeners = Il2CppSystem.Collections.Generic.List<long>;

namespace Multiplayer.Adapters;

/// <summary>
/// The host's game, as the host's side of the connection sees it: friends' characters made next to the host's, the
/// save and those characters as bytes, friends' orders given to their characters, and what everyone does sent out.
/// </summary>
internal sealed class HostGame : IHostGame
{
    private const float FriendStartMeters = 1.5f;
    private const double PosesEvery = 0.1;
    private const double MoversEvery = 1;
    private const string QuietingMapChange = "keeping a friend's map change from moving the host's view";
    private const string HidingFloorEvents = "keeping a friend's floor change from moving the host's camera";

    private static HostGame? _hosting;
    private static PatchKit? _hooks;

    private readonly Action<string> _log;
    private readonly IntPtr _world;
    private readonly HashSet<long> _inUse = new();
    private readonly Dictionary<long, Mover> _movers = new();
    private readonly HashSet<long> _seen = new();
    private readonly List<long> _gone = new();
    private readonly List<AgentPose> _poses = new();
    private readonly List<AgentPose> _picked = new();
    private readonly List<ShowEvent> _shows = new();
    private readonly List<ZombieSeen> _zombies = new();
    private readonly Action<ShowEvent> _addShow;
    private readonly PoseFilter _filter = new();
    private double _nextPoses;
    private double _nextMovers;
    private int _statusFailures;

    private HostGame(Action<string> log, IntPtr world)
    {
        _log = log;
        _world = world;
        _addShow = _shows.Add;
    }

    /// <summary>True when the hooks that keep friends' characters harmless are in, so hosting can start.</summary>
    public static bool CanHost => Bodies.IsReady;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(HostGame), typeof(UserComponent), nameof(UserComponent.SetMapConfigId), new[] { typeof(int), typeof(bool) },
            prefix: nameof(QuietFriendMapChange), done: "hooked UserComponent.SetMapConfigId", consequence: "a friend changing map may move the host's view");

        foreach (var floorStep in new[] { typeof(AE_FloorMove), typeof(AE_FloorTeleport) })
        {
            hooks.Patch(typeof(HostGame), floorStep, nameof(AE_FloorMove.Run), new[] { typeof(EffectBtArgs) },
                prefix: nameof(HideFloorEvents), finalizer: nameof(PutBackFloorEvents), done: $"hooked {floorStep.Name}.Run",
                consequence: "a friend taking the stairs may move the host's camera");
        }
    }

    /// <summary>Starts hosting in the loaded run, or returns null when no run is loaded.</summary>
    public static HostGame? Start(Action<string> log)
    {
        if (Game.World?._AgentManager is not { } agents || agents.GetLeadingRole() == null) return null;

        Bodies.Use(agents);
        _hosting = new HostGame(log, Game.WorldPointer);

        return _hosting;
    }

    /// <summary>False once the run hosting started in is gone: loaded over, quit, or left on a trip.</summary>
    public bool IsCurrent => Game.WorldPointer == _world;

    public void Stop()
    {
        ShowRelay.Sink = null;

        if (_hosting == this) _hosting = null;
    }

    /// <summary>Sends what changed since last frame to every friend who has the save. Call it once a frame.</summary>
    public void Frame(HostSession session, double now)
    {
        var isSending = session.AnyoneHasSave;

        ShowRelay.Sink = isSending ? _addShow : null;

        if (!isSending)
        {
            _shows.Clear();
            return;
        }

        if (_shows.Count > 0)
        {
            session.ToEveryone(new Shows(session.HostMs(now), _shows), isReliable: true);
            _shows.Clear();
        }

        if (now < _nextPoses) return;

        _nextPoses = now + PosesEvery;

        if (now >= _nextMovers)
        {
            FindMovers(now);
            SendZombies(session);
        }

        ReadPoses();
        _picked.Clear();
        _filter.Pick(_poses, now, _picked);

        if (_picked.Count > 0) session.ToEveryone(new Poses(session.HostMs(now), _picked), isReliable: false);
    }

    public long? BodyFor(ulong player, string name)
    {
        try
        {
            return BodyFor(name);
        }
        catch (Exception ex)
        {
            _log($"Couldn't make a character for {name}: {ex}");

            return null;
        }
    }

    public byte[]? Save() => Saves.HostSave(_log);

    public byte[]? BodySave(long body)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager?.GetAgent(body) is not { } agent) return null;

            var save = new AgentSave();

            agent.SaveGame(save);

            return MemoryPackToolsExpand.SerializeObject<AgentSave>(save)?.AsSpan().ToArray();
        }
        catch (Exception ex)
        {
            _log($"Couldn't save character {body}: {ex}");

            return null;
        }
    }

    public TimeOfDay? Time()
    {
        try
        {
            if (!IsCurrent || Game.World is not { } world || world._GameTimeManager?.Timer?.TryCast<CountUpTimer>() is not { } clock) return null;

            return new TimeOfDay(clock.GetDay(), clock.GetTime(), world._WeatherManager?.GetWeatherConfigId() ?? 0);
        }
        catch (Exception ex)
        {
            StatusFailed("the time of day", ex);

            return null;
        }
    }

    public IReadOnlyList<Need>? Needs(long body)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager?.GetAgent(body) is not { } agent) return null;

            return NeedBars.Read(agent);
        }
        catch (Exception ex)
        {
            StatusFailed($"character {body}'s needs", ex);

            return null;
        }
    }

    public void Run(long body, Command command) => _log($"Screens aren't shared yet, so {command.Action} from character {body} was skipped");

    public void RunOrder(long body, Order order)
    {
        try
        {
            if (!IsCurrent || Game.World?._AgentManager is not { } agents) return;

            if (agents.GetAgent(body)?.TryCast<LeadingRole>() is not { } role)
            {
                _log($"Character {body} is gone, so its order was skipped");
                return;
            }

            var player = agents._LeadingRoleId_k__BackingField;

            // The game gives orders to "the player", so the friend's character sits in that seat while it gets one.
            agents._LeadingRoleId_k__BackingField = body;

            try
            {
                Give(role, order);
            }
            finally
            {
                agents._LeadingRoleId_k__BackingField = player;
            }
        }
        catch (Exception ex)
        {
            _log($"Couldn't give character {body} the order {order}: {ex}");
        }
    }

    public void Left(long body) => _inUse.Remove(body);

    private long? BodyFor(string name)
    {
        if (!IsCurrent || Game.World is not { } world || world._AgentManager is not { } agents) return null;

        Bodies.Use(agents);

        if (Bodies.Named(name) is { } kept && IsFree(agents, kept))
        {
            _inUse.Add(kept);
            _log($"{name} gets back character {kept}");

            return kept;
        }

        var you = agents.GetLeadingRole();
        var yourMove = you?._transformComponent;
        var time = world._GameTimeManager;

        if (you == null || yourMove == null || time == null) return null;

        var map = Game.MapOf(you);

        if (map <= 0)
        {
            _log("Couldn't tell which map the host is on, so no character was made");

            return null;
        }

        var spot = yourMove.Position;
        var facing = yourMove.Rotation;
        var birth = Game.Ground(spot + facing * new Vector3(FriendStartMeters, 0, 0)) ?? spot;
        var made = Bodies.Create(agents, Characters.FriendFor(you.AgentConfigId), map, birth, facing, time.WorldStateType);

        if (made == null) return null;

        Bodies.Name(name, made.InstanceId);
        _inUse.Add(made.InstanceId);
        _log($"Made character {made.InstanceId} for {name} on map {map}");

        return made.InstanceId;
    }

    /// <summary>These are read every second, so only the first failure is logged.</summary>
    private void StatusFailed(string what, Exception ex)
    {
        _statusFailures++;

        if (_statusFailures == 1) _log($"Couldn't read {what} to send: {ex}");
    }

    private bool IsFree(AgentManager agents, long id) =>
        !_inUse.Contains(id) && agents.GetAgent(id)?.TryCast<LeadingRole>() is { } role && !role.IsDead;

    private void Give(LeadingRole role, Order order)
    {
        var actions = role.GetAgentComponent<ActionCacheComponent>();

        switch (order)
        {
            case QueueAction queue when actions != null:
                actions._PendingClickedFuncId_k__BackingField = queue.Func;
                actions.AddAction(queue.ActionId, queue.Target, Game.SpotOf(queue.Spot), Game.FacingOf(queue.Spot), queue.JumpMap, 0);
                break;

            case StartQueued when actions != null:
                actions.DoActionCache(ActionSourceType.ManualCreate);
                break;

            case ClearQueued when actions != null:
                actions.ClearActionCache();
                break;

            case GoToMap go when IsMap(go.Map):
                role.JumpMap(go.Map, Game.MapOf(role));
                break;

            case GoToMap go:
                _log($"Map {go.Map} doesn't exist, so character {role.InstanceId} stayed put");
                break;

            default:
                _log($"Character {role.InstanceId} has no action queue, so {order} was skipped");
                break;
        }
    }

    private static bool IsMap(int map) => map > 0 && GameSingleton.Existing<ConfigManager>()?._Config_MapPoint_Dict?.ContainsKey(map) == true;

    /// <summary>Every agent that moves (characters and zombies, not furniture), found again each second since agents come and go.</summary>
    private void FindMovers(double now)
    {
        _nextMovers = now + MoversEvery;

        if (Game.World?._AgentManager?.GetAllAgent() is not { } all) return;

        _seen.Clear();

        for (var i = 0; i < all.Count; i++)
        {
            var agent = all[i];

            if (agent == null) continue;

            var id = agent.InstanceId;

            if (_movers.ContainsKey(id))
            {
                _seen.Add(id);
                continue;
            }

            if (agent._transformComponent is not { } move || agent.TryCast<Furniture>() != null) continue;

            _movers[id] = new Mover(move, agent.GetAgentComponent<UserComponent>(), agent.TryCast<Zombie>());
            _seen.Add(id);
        }

        _gone.Clear();

        foreach (var id in _movers.Keys)
        {
            if (!_seen.Contains(id)) _gone.Add(id);
        }

        foreach (var id in _gone) _movers.Remove(id);
    }

    /// <summary>
    /// Every zombie alive, sent even when there are none, since a friend's copy only removes a zombie when a list
    /// comes without it.
    /// </summary>
    private void SendZombies(HostSession session)
    {
        _zombies.Clear();

        foreach (var (id, mover) in _movers)
        {
            if (mover.Zombie is not { } zombie) continue;

            try
            {
                var map = mover.User?._MapConfigId_k__BackingField ?? -1;
                var pose = Game.PoseOf(mover.Move.Position, mover.Move.Rotation);

                _zombies.Add(new ZombieSeen(id, zombie._ZombieTypeId_k__BackingField, map, pose, zombie._CurrentHP_k__BackingField, zombie._MaxHP_k__BackingField));
            }
            catch (Exception)
            {
                // A zombie removed since the last search; the next search drops it.
            }
        }

        session.ToEveryone(new Zombies(_zombies.ToArray()), isReliable: true);
    }

    private void ReadPoses()
    {
        _poses.Clear();

        foreach (var (id, mover) in _movers)
        {
            try
            {
                var map = mover.User?._MapConfigId_k__BackingField ?? -1;

                _poses.Add(new AgentPose(id, map, Game.PoseOf(mover.Move.Position, mover.Move.Rotation)));
            }
            catch (Exception)
            {
                // An agent removed since the last search; the next search drops it.
            }
        }
    }

    private static bool IsHostingFor(long agent) => _hosting is { IsCurrent: true } && Bodies.IsMade(agent);

    // ---- Hooks ----

    /// <summary>
    /// A friend's character changing map tells the game "the player changed map", which moves the host's view. The map
    /// is set without telling anyone.
    /// </summary>
    private static bool QuietFriendMapChange(UserComponent __instance, int __0, bool __1)
    {
        if (!__1 || _hosting == null) return true;

        try
        {
            if (!IsHostingFor(__instance._ownerInstanceId_k__BackingField)) return true;

            if (__0 > 0) __instance._MapConfigId_k__BackingField = __0;

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(QuietingMapChange, ex);

            return true;
        }
    }

    /// <summary>
    /// A friend's character taking the stairs runs the same steps as the host's: they move the camera and tell the game
    /// the player's floor changed. Nobody hears those two events while the friend's step runs.
    /// </summary>
    private static void HideFloorEvents(EffectBtArgs __0, out HiddenEvents? __state)
    {
        __state = null;

        if (_hosting == null) return;

        try
        {
            if (__0 == null || !IsHostingFor(__0._OwnerId_k__BackingField)) return;
            if (GameSingleton.Existing<EventDispatcher>()?.source_0 is not { } events) return;

            __state = new HiddenEvents(events, Take(events, (int)EnumNotify_Camera.SetCameraMode), Take(events, (int)EnumNotify_MapJump.FloorChanged));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(HidingFloorEvents, ex);
        }
    }

    private static void PutBackFloorEvents(HiddenEvents? __state)
    {
        if (__state == null) return;

        try
        {
            PutBack(__state.Events, (int)EnumNotify_Camera.SetCameraMode, __state.Camera);
            PutBack(__state.Events, (int)EnumNotify_MapJump.FloorChanged, __state.Floor);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(HidingFloorEvents, ex);
        }
    }

    private static Listeners? Take(Events events, int key)
    {
        if (!events.ContainsKey(key)) return null;

        var listeners = events[key];

        events.Remove(key);

        return listeners;
    }

    private static void PutBack(Events events, int key, Listeners? listeners)
    {
        if (listeners == null) return;

        // Anything that started listening while the step ran is kept too.
        if (events.ContainsKey(key))
        {
            var added = events[key];

            for (var i = 0; i < added.Count; i++) listeners.Add(added[i]);
        }

        events[key] = listeners;
    }

    private sealed record Mover(TransformComponent Move, UserComponent? User, Zombie? Zombie);

    private sealed record HiddenEvents(Events Events, Listeners? Camera, Listeners? Floor);
}

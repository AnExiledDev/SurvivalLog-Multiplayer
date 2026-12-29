using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime;
using UnityEngine;
using BattleMain = GameCore.HotUpdate.Battle.BattleMain;
using BattleShowWorld = GameCore.HotUpdate.Battle.Show.BattleShowWorld;
using GameSpeed = Multiplayer.Core.GameSpeed;
using Pose = Multiplayer.Core.Pose;

namespace Multiplayer.Adapters;

/// <summary>Seconds since the mod loaded. Reading Unity's clock through the interop allocates; this doesn't.</summary>
internal static class Clock
{
    private static readonly Stopwatch Watch = Stopwatch.StartNew();

    public static double Now => Watch.Elapsed.TotalSeconds;
}

/// <summary>Small reads and calls on the game's world that both the host's side and a friend's side use.</summary>
internal static class Game
{
    private const float GroundSearchMeters = 2f;
    private const int AllAreas = -1;
    private const double CameraFixSeconds = 3;
    private const double CameraFixEvery = 0.5;

    private static readonly FieldInfo? BaseRegister = typeof(BaseAgent).GetField(
        "NativeMethodInfoPtr_OnEventRegister_Public_Virtual_New_Void_EventDispatcher_0", BindingFlags.NonPublic | BindingFlags.Static);

    private static double _cameraFixUntil;
    private static double _nextCameraFix;

    public static BattleLogicWorld? World => GameSingleton.Existing<BattleLogicWorld>();

    /// <summary>The world's address, which changes when a save loads, a trip starts or ends, or the game goes back to the title.</summary>
    public static IntPtr WorldPointer => GameSingleton.Pointer<BattleLogicWorld>();

    /// <summary>How fast the world runs now. The game's speed level never reads as paused, so the pause is read on its own.</summary>
    public static GameSpeed SpeedOf(BattleLogicWorld world, GameTimeManager time) =>
        new(time.IsPausedScale() ? GameSpeed.Paused : time.GetSpeedLevel(), time.BattleTimeScale, world._IsPause_k__BackingField);

    public static bool IsInRun => GameSingleton.Existing<GameSaveManager>()?.IsInBattle == true;

    /// <summary>
    /// True once a run has finished loading. Every load (a save, a trip, the way home) sets it false first and true at
    /// the very end, but it can still be true from the last run for a moment after a new one starts.
    /// </summary>
    public static bool IsLoadingFinished => GameSingleton.Existing<BattleMain>()?.IsLoadingFinished == true;

    public static int MapOf(BaseAgent agent) => agent.GetAgentComponent<UserComponent>()?._MapConfigId_k__BackingField ?? -1;

    public static Vector3? Ground(Vector3 near) =>
        TransformComponent.SamplePositionSameFloor(near, GroundSearchMeters, AllAreas, out var ground) ? ground : null;

    public static Pose PoseOf(Vector3 spot, Quaternion facing) => new(spot.x, spot.y, spot.z, facing.x, facing.y, facing.z, facing.w);

    public static Vector3 SpotOf(Pose pose) => new(pose.X, pose.Y, pose.Z);

    public static Quaternion FacingOf(Pose pose) => new(pose.Qx, pose.Qy, pose.Qz, pose.Qw);

    /// <summary>
    /// The camera follows the newest LeadingRole once its model loads, so for a few seconds after a character is made
    /// it is pointed back at the player's character every half second.
    /// </summary>
    public static void StartCameraFix()
    {
        _cameraFixUntil = Clock.Now + CameraFixSeconds;
        _nextCameraFix = 0;
    }

    public static void Tick(double now)
    {
        if (now >= _cameraFixUntil || now < _nextCameraFix) return;

        _nextCameraFix = now + CameraFixEvery;
        PointCameraAtPlayer();
    }

    public static void PointCameraAtPlayer()
    {
        var player = World?._AgentManager?.GetLeadingRole()?._transformComponent?.transform;
        var camera = GameSingleton.Existing<BattleShowWorld>()?._CameraManager;

        // SetFollowCamera itself can't be hooked (a jump in its first 14 bytes), so it is called again instead.
        if (player != null && camera != null) camera.SetFollowCamera(player);
    }

    /// <summary>
    /// Moves the view from one place to another, like home to a store: the camera, the building that loads first, and
    /// the go home button. The game does this from the jump's event, which also starts the walk in and stories that run
    /// on the host.
    /// </summary>
    public static void ShowPlace(int map, int old)
    {
        var show = GameSingleton.Existing<BattleShowWorld>();

        show?._MapNodeSearch?.PrioritizeBuilding(map);
        show?._CameraManager?.JumpMap(map, old);
        ShowPlaceOnHud(map);
    }

    /// <summary>Shows or hides the go home button for <paramref name="map"/>, like the game does when its player picks a place.</summary>
    public static void ShowPlaceOnHud(int map)
    {
        if (GameSingleton.Existing<ReduxUISystem>()?.IsUIActive(Il2CppType.Of<WebUI_CoreUI0>()) == true) Ac_CoreUI0_MapJump.SendAction(map);
    }

    /// <summary>BaseAgent.OnEventRegister called without the virtual lookup, the way LeadingRole's override calls its base.</summary>
    public static unsafe void RegisterBaseEvents(LeadingRole role, EventDispatcher dispatcher)
    {
        RuntimeHelpers.RunClassConstructor(typeof(BaseAgent).TypeHandle);

        var method = BaseRegister?.GetValue(null) is IntPtr found ? found : IntPtr.Zero;

        if (method == IntPtr.Zero) throw new MissingFieldException(nameof(BaseAgent), "OnEventRegister method pointer");

        var args = stackalloc IntPtr[1];
        var exception = IntPtr.Zero;

        args[0] = IL2CPP.Il2CppObjectBaseToPtr(dispatcher);
        IL2CPP.il2cpp_runtime_invoke(method, IL2CPP.Il2CppObjectBaseToPtrNotNull(role), (void**)args, ref exception);
        Il2CppException.RaiseExceptionIfNecessary(exception);
    }

    /// <summary>
    /// Makes <paramref name="to"/> the character the player controls: the player's clicks, map changes and HUD go to
    /// it, and <paramref name="from"/> keeps only the events every agent has.
    /// </summary>
    public static void HandPlayerEvents(AgentManager agents, LeadingRole from, LeadingRole to)
    {
        var dispatcher = GameSingleton.Existing<EventDispatcher>() ?? throw new InvalidOperationException("the game has no event dispatcher");

        dispatcher.RemoveByBaseEntityId(from.InstanceId);
        RegisterBaseEvents(from, dispatcher);
        dispatcher.RemoveByBaseEntityId(to.InstanceId);
        to.OnEventRegister(dispatcher);
        agents._LeadingRoleId_k__BackingField = to.InstanceId;

        from.GetAgentComponent<AttributeComponent>()?.SetIsNeedSyncAttr(false);
        to.SyncAttr2UI();
        StartCameraFix();
    }

    /// <summary>
    /// Points the screens at <paramref name="agent"/>, so the bag button, shops and furniture menus act for that
    /// character. False when the screens aren't loaded.
    /// </summary>
    public static bool ShowScreensFor(long agent)
    {
        if (GameSingleton.Existing<ReduxUISystem>()?.GetData<State_Data_Player>(Il2CppType.Of<State_Data_Player>()) is not { } player) return false;

        player._PlayerId_k__BackingField = agent;

        return true;
    }

    /// <summary>Loads a character saved on the host over <paramref name="body"/>, keeping the id it has here.</summary>
    public static void LoadOnto(BaseAgent body, AgentSave save)
    {
        var ids = new Il2CppSystem.Collections.Generic.Dictionary<long, long>();

        save._NewInstanceId_k__BackingField = body.InstanceId;
        ids.Add(save._SaveInstanceId_k__BackingField, body.InstanceId);
        body.LoadGame(save, ids);
    }

    /// <summary>
    /// Loads something saved on the host over <paramref name="agent"/>, keeping the id it has here. <paramref name="known"/>
    /// pairs host ids with ids here, as the game's load does, so what the save points at, like a robot's dock, is found.
    /// </summary>
    public static void LoadOnto(BaseAgent agent, AgentSave save, IReadOnlyDictionary<long, long> known)
    {
        var ids = new Il2CppSystem.Collections.Generic.Dictionary<long, long>();
        var saved = save._SaveInstanceId_k__BackingField;

        foreach (var pair in known) ids.Add(pair.Key, pair.Value);

        if (!ids.ContainsKey(saved)) ids.Add(saved, agent.InstanceId);

        save._NewInstanceId_k__BackingField = agent.InstanceId;
        agent.LoadGame(save, ids);
    }
}

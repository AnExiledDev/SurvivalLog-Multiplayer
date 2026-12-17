using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using UnityEngine;
using DynamicNpc = GameCore.HotUpdate.Battle.Logic.DynamicNpc;

namespace Multiplayer.Adapters;

/// <summary>
/// Notices furniture, packages in the yard and robots the host's world makes, moves or takes away while friends play, and the
/// parts of the game it unlocks, and sends them, since a friend's copy only has what was in the save it got.
/// </summary>
internal static class WorldWatch
{
    private const string Watching = "noticing furniture, packages and robots made, moved or taken away, and parts of the game unlocked";

    private static readonly WorldChanges Changes = new();
    private static readonly Failures SaveFailures = new(line => _log?.Invoke(line));
    private static PatchKit? _hooks;
    private static Action<string>? _log;
    private static IntPtr _world;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(WorldWatch), typeof(AgentManager), nameof(AgentManager.CreateFurniture),
            new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion) },
            postfix: nameof(MadeFurniture), done: "hooked AgentManager.CreateFurniture",
            consequence: "furniture put in while friends play won't show on their copies");
        hooks.Patch(typeof(WorldWatch), typeof(AgentManager), nameof(AgentManager.CreateBagFurniture),
            new[] { typeof(int), typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion), typeof(bool), typeof(int) },
            postfix: nameof(MadePackage), done: "hooked AgentManager.CreateBagFurniture",
            consequence: "packages put down while friends play won't show on their copies");
        hooks.Patch(typeof(WorldWatch), typeof(AgentManager), nameof(AgentManager.CreateDynamicNpc),
            new[] { typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion), typeof(WorldStateType) },
            postfix: nameof(MadeRobot), done: "hooked AgentManager.CreateDynamicNpc",
            consequence: "robots sent out while friends play won't show on their copies");

        foreach (var remove in new[] { nameof(AgentManager.RemoveFurniture), nameof(AgentManager.RemoveBagFurniture), nameof(AgentManager.RemoveDynamicNpc) })
        {
            hooks.Patch(typeof(WorldWatch), typeof(AgentManager), remove, new[] { typeof(long) },
                prefix: nameof(TookAway), done: $"hooked AgentManager.{remove}",
                consequence: "things taken away while friends play stay on their copies");
        }

        hooks.Patch(typeof(WorldWatch), typeof(PermissionsManager), nameof(PermissionsManager.SetFuncSwitch), new[] { typeof(FuncSwitch), typeof(bool) },
            prefix: nameof(BeforeSwitch), postfix: nameof(AfterSwitch), done: "hooked PermissionsManager.SetFuncSwitch",
            consequence: "a part of the game unlocked while friends play stays locked on their copies");

        hooks.Patch(typeof(WorldWatch), typeof(InstallPlanManager), nameof(InstallPlanManager.RelocateFurniture),
            new[] { typeof(Furniture), typeof(string), typeof(Vector3), typeof(Quaternion), typeof(bool) },
            postfix: nameof(Moved), done: "hooked InstallPlanManager.RelocateFurniture",
            consequence: "furniture moved while friends play stays at its old spot on their copies");
    }

    /// <summary>Starts noticing changes in the run loaded now.</summary>
    public static void Start(Action<string> log)
    {
        _log = log;
        _world = Game.WorldPointer;
        SaveFailures.Reset();
        Changes.Clear();
    }

    public static void Stop()
    {
        _world = IntPtr.Zero;
        _log = null;
        Changes.Clear();
    }

    /// <summary>
    /// Sends what changed since the last frame. By now whatever made a thing has filled it in, so the save is whole.
    /// Friends still getting the save get it once theirs is in.
    /// </summary>
    public static void Frame(HostSession session)
    {
        if (Changes.IsEmpty) return;

        if (session.Friends.Count == 0 || Game.World?._AgentManager is not { } agents)
        {
            Changes.Clear();
            return;
        }

        try
        {
            foreach (var change in Changes.ToSend(id => Save(agents, id))) session.WorldChanged(change);
        }
        finally
        {
            // Cleared even when one fails, or the same one would fail again every frame.
            Changes.Clear();
        }
    }

    private static byte[]? Save(AgentManager agents, long id)
    {
        try
        {
            if (agents.GetAgent(id) is not { } agent) return null;

            var save = new AgentSave();

            agent.SaveGame(save);

            return MemoryPackToolsExpand.SerializeObject<AgentSave>(save)?.AsSpan().ToArray();
        }
        catch (Exception ex)
        {
            SaveFailures.Note($"save {id} to send to friends", ex);

            return null;
        }
    }

    private static bool IsWatching => _world != IntPtr.Zero && Game.WorldPointer == _world;

    private static void MadeFurniture(Furniture __result) => Made(__result, MadeKind.Furniture);

    private static void MadePackage(BagFurniture __result) => Made(__result, MadeKind.Package);

    private static void MadeRobot(DynamicNpc __result) => Made(__result, MadeKind.Robot);

    private static void Made(BaseAgent? agent, MadeKind kind)
    {
        if (agent == null || !IsWatching) return;

        try
        {
            Changes.Make(agent.InstanceId, kind);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Watching, ex);
        }
    }

    private static void TookAway(long __0)
    {
        if (IsWatching) Changes.TakeAway(__0);
    }

    /// <summary>
    /// A dead friend's character the host took out of its world. The game has no remove call for one, so no hook sees
    /// it, and friends would keep the body on their screens.
    /// </summary>
    public static void TookAwayCharacter(long id)
    {
        if (IsWatching) Changes.TakeAway(id);
    }

    /// <summary>
    /// The game's move puts a piece in its new slot here, and a swap or the pieces sitting on it each come through too.
    /// Only the host watches, so a friend's copy moving the same piece never sends it back.
    /// </summary>
    private static void Moved(Furniture __0, string __1, Vector3 __2, Quaternion __3)
    {
        if (__0 == null || !IsWatching) return;

        try
        {
            Changes.Move(__0.InstanceId, __1, Game.PoseOf(__2, __3));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Watching, ex);
        }
    }

    private static void BeforeSwitch(PermissionsManager __instance, FuncSwitch __0, out bool? __state)
    {
        __state = null;

        if (!IsWatching) return;

        try
        {
            __state = IsOpen(__instance, __0);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Watching, ex);
        }
    }

    /// <summary>The game skips a switch that is locked or already set, so only a real change goes out.</summary>
    private static void AfterSwitch(PermissionsManager __instance, FuncSwitch __0, bool? __state)
    {
        if (__state is not { } before) return;

        try
        {
            Changes.Switch((int)__0, before, IsOpen(__instance, __0));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Watching, ex);
        }
    }

    /// <summary>Whether a part of the game is unlocked, or null when the game doesn't know it.</summary>
    private static bool? IsOpen(PermissionsManager permissions, FuncSwitch system)
    {
        var map = permissions.FuncMap;

        return map != null && map.ContainsKey(system) ? map[system] : null;
    }
}

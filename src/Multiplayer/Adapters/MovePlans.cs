using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using UnityEngine;
using GamePicks = Il2CppSystem.Collections.Generic.Dictionary<long, string>;
using LogicAdapter = GameCore.HotUpdate.ReduxUI.LogicAdapter;

namespace Multiplayer.Adapters;

/// <summary>
/// Placing and moving furniture in co-op. A friend picks the piece, its spot and which way it is turned on their own copy,
/// but the work runs on the host, which reads the spot and the turn from its own lists. So they go to the host first,
/// ahead of the work itself.
/// </summary>
internal static class MovePlans
{
    private const string Sending = "sending the spot a friend picked for a moved piece to the host";
    private const string SendingInstall = "sending the spot a friend picked for a package to the host";
    private const string KeepingSpots = "keeping the spots other players picked for furniture";

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(MovePlans), typeof(LogicAdapter), nameof(LogicAdapter.OnStartMove), new[] { typeof(long), typeof(string), typeof(int), typeof(int) },
            prefix: nameof(SendSpot), done: "hooked LogicAdapter.OnStartMove", consequence: "furniture a friend moves may go to the wrong spot or stay put");
        hooks.Patch(typeof(MovePlans), typeof(LogicAdapter), nameof(LogicAdapter.OnStartInstall), new[] { typeof(long), typeof(string), typeof(int) },
            prefix: nameof(SendInstall), done: "hooked LogicAdapter.OnStartInstall", consequence: "furniture a friend puts in may not appear, or stand unturned");

        const string lost = "furniture a player is on the way to place may be dropped when another player places something";

        hooks.Patch(typeof(MovePlans), typeof(InstallPlanManager), "SweepStaleInstallTargets", Type.EmptyTypes,
            prefix: nameof(NoteInstalls), postfix: nameof(KeepInstalls), done: "hooked InstallPlanManager.SweepStaleInstallTargets", consequence: lost);
        hooks.Patch(typeof(MovePlans), typeof(InstallPlanManager), "SweepStaleMoveTargets", Type.EmptyTypes,
            prefix: nameof(NoteMoves), postfix: nameof(KeepMoves), done: "hooked InstallPlanManager.SweepStaleMoveTargets", consequence: lost);
    }

    /// <summary>The friend's copy goes on to add the move as usual; the spot only rides ahead of it.</summary>
    private static void SendSpot(long __0, string __1)
    {
        try
        {
            if (__1 != null) FriendGame.SendMovePlan(__0, __1, IsTurned(__0));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Sending, ex);
        }
    }

    private static void SendInstall(long __0, string __1)
    {
        try
        {
            if (__1 != null) FriendGame.SendInstallPlan(__0, __1, IsTurned(__0));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SendingInstall, ex);
        }
    }

    /// <summary>Whether the player turned a piece that waits to be placed or moved. The game notes it before it starts either.</summary>
    private static bool IsTurned(long id) => Game.World?._InstallPlanManager?.GetInstallTurned(id) == true;

    /// <summary>Plans a friend's move on the host, so the move that follows reads this spot and turn.</summary>
    public static void Plan(long furniture, string node, bool isTurned)
    {
        if (Game.World is not { _InstallPlanManager.PendingMoveTargets: { } targets, _AgentManager: { } agents }) throw new InvalidOperationException("the world isn't loaded");

        if (agents.GetAgent(furniture) == null) return;

        targets[furniture] = node;
        Turn(furniture, isTurned);
    }

    /// <summary>Notes on the host the slot a friend picked for a package and its turn, so the work that follows reads them.</summary>
    public static void PlanInstall(long package, string node, bool isTurned)
    {
        if (Game.World?._InstallPlanManager is not { } plans) throw new InvalidOperationException("the world isn't loaded");

        plans.OnCommitInstallTarget(package, node);
        Turn(package, isTurned);
    }

    // The game forgets the picked spots of work that isn't in the player's queue any more. It only looks at the queue of
    // the player it runs for, so it would drop the spots every other player picked and is still walking to.
    private static void NoteInstalls(InstallPlanManager __instance, out Dictionary<long, string>? __state) => __state = Note(__instance.PendingInstallTargets);

    private static void NoteMoves(InstallPlanManager __instance, out Dictionary<long, string>? __state) => __state = Note(__instance.PendingMoveTargets);

    private static void KeepInstalls(InstallPlanManager __instance, Dictionary<long, string>? __state) => Keep(__instance.PendingInstallTargets, __state);

    private static void KeepMoves(InstallPlanManager __instance, Dictionary<long, string>? __state) => Keep(__instance.PendingMoveTargets, __state);

    private static Dictionary<long, string>? Note(GamePicks? picks)
    {
        try
        {
            if (picks is not { Count: > 0 } || Bodies.FriendCharacters.Count == 0) return null;

            var noted = new Dictionary<long, string>();

            foreach (var pick in picks) noted[pick.Key] = pick.Value;

            return noted;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(KeepingSpots, ex);

            return null;
        }
    }

    private static void Keep(GamePicks? picks, Dictionary<long, string>? noted)
    {
        if (picks == null || noted == null) return;

        try
        {
            if (Game.World?._ActionManager is not { } actions) return;

            foreach (var (id, node) in PickedSpots.ToPutBack(noted, picks.ContainsKey, id => IsQueued(actions, id))) picks[id] = node;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(KeepingSpots, ex);
        }
    }

    private static bool IsQueued(ActionManager actions, long target)
    {
        if (actions.HasActionWithTarget(Bodies.SavedPlayer, target)) return true;

        foreach (var friend in Bodies.FriendCharacters)
        {
            if (actions.HasActionWithTarget(friend, target)) return true;
        }

        return false;
    }

    /// <summary>Notes on the host which way a friend turned a piece, or that it isn't turned, so the work that follows reads it.</summary>
    public static void Turn(long id, bool isTurned)
    {
        if (Game.World?._InstallPlanManager is not { } plans) throw new InvalidOperationException("the world isn't loaded");

        plans.SetPendingTurned(id, isTurned);
    }

    /// <summary>
    /// Sets whether a piece the host moved is turned, on a friend's copy. The game works it out from where the piece
    /// stands, as it does when it loads a save.
    /// </summary>
    public static void ReadTurn(Furniture furniture, string node, Vector3 spot, Quaternion facing)
    {
        if (GameSingleton.Existing<ConfigManager>() is not { } config || furniture.GetAgentComponent<SlotComponent>() is not { } slot) return;

        slot.SetTurned(config.IsTowerSavedTurned(node, furniture.AgentConfigId, new[] { spot.x, spot.y, spot.z }, new[] { facing.x, facing.y, facing.z, facing.w }));
    }
}

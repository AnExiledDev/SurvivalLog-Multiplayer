using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;
using LogicAdapter = GameCore.HotUpdate.ReduxUI.LogicAdapter;

namespace Multiplayer.Adapters;

/// <summary>
/// Placing and moving furniture in co-op. A friend picks the piece, its spot and which way it is turned on their own copy,
/// but the work runs on the host, which reads the spot and the turn from its own lists. So they go to the host first,
/// ahead of the work itself. The game sends the spot of a package on its own, so only its turn goes from here.
/// </summary>
internal static class MovePlans
{
    private const string Sending = "sending the spot a friend picked for a moved piece to the host";
    private const string SendingTurn = "sending the way a friend turned a package to the host";

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(MovePlans), typeof(LogicAdapter), nameof(LogicAdapter.OnStartMove), new[] { typeof(long), typeof(string), typeof(int), typeof(int) },
            prefix: nameof(SendSpot), done: "hooked LogicAdapter.OnStartMove", consequence: "furniture a friend moves may go to the wrong spot or stay put");
        hooks.Patch(typeof(MovePlans), typeof(LogicAdapter), nameof(LogicAdapter.OnStartInstall), new[] { typeof(long), typeof(string), typeof(int) },
            prefix: nameof(SendTurn), done: "hooked LogicAdapter.OnStartInstall", consequence: "Wire Mesh and Fuel Trenches a friend turns are placed unturned");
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

    private static void SendTurn(long __0)
    {
        try
        {
            FriendGame.SendTurn(__0, IsTurned(__0));
        }
        catch (Exception ex)
        {
            _hooks?.Fail(SendingTurn, ex);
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

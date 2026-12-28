using System;
using ExiledToolkit.Game;
using LogicAdapter = GameCore.HotUpdate.ReduxUI.LogicAdapter;

namespace Multiplayer.Adapters;

/// <summary>
/// Moving placed furniture in co-op. A friend picks the piece and its new spot on their own copy, but the move runs on
/// the host, which reads the spot from its own list of planned moves. So the spot goes to the host first, ahead of the
/// move itself.
/// </summary>
internal static class MovePlans
{
    private const string Sending = "sending the spot a friend picked for a moved piece to the host";

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(MovePlans), typeof(LogicAdapter), nameof(LogicAdapter.OnStartMove), new[] { typeof(long), typeof(string), typeof(int), typeof(int) },
            prefix: nameof(SendSpot), done: "hooked LogicAdapter.OnStartMove", consequence: "furniture a friend moves may go to the wrong spot or stay put");
    }

    /// <summary>The friend's copy goes on to add the move as usual; the spot only rides ahead of it.</summary>
    private static void SendSpot(long __0, string __1)
    {
        try
        {
            if (__1 != null) FriendGame.SendMovePlan(__0, __1);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Sending, ex);
        }
    }

    /// <summary>Plans a friend's move on the host, so the move that follows reads this spot.</summary>
    public static void Plan(long furniture, string node)
    {
        if (Game.World is not { _InstallPlanManager.PendingMoveTargets: { } targets, _AgentManager: { } agents }) throw new InvalidOperationException("the world isn't loaded");

        if (agents.GetAgent(furniture) != null) targets[furniture] = node;
    }
}

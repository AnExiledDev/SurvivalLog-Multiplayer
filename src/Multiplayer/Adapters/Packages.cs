using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;

namespace Multiplayer.Adapters;

/// <summary>
/// Keeps each player's list of furniture boxes right on the host. The game notes a bought box with the player who
/// bought it, and takes it off the list of the player who opens or returns it. When that is someone else, the buyer's
/// list would hold the box forever: the shop counts it, and its spot on the floor stays taken.
/// </summary>
internal static class Packages
{
    private const string Forgetting = "taking a box off every player's list";

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(Packages), typeof(AgentManager), nameof(AgentManager.RemoveBagFurniture), new[] { typeof(long) },
            postfix: nameof(ForgetBox), done: "hooked AgentManager.RemoveBagFurniture for package lists",
            consequence: "a box another player opened may still count for the player who bought it");
    }

    /// <summary>Takes boxes that are gone off a character's list, for a character that wasn't here when they went.</summary>
    public static void DropGone(AgentManager agents, long body)
    {
        try
        {
            if (ListOf(agents, body) is not { } list) return;

            var gone = new HashSet<long>();

            if (list._PurchaseSourceMap_k__BackingField is { } bought)
            {
                foreach (var box in bought) if (agents.GetAgent(box.Key) == null) gone.Add(box.Key);
            }

            if (list._PackagePointMap_k__BackingField is { } spots)
            {
                foreach (var box in spots) if (agents.GetAgent(box.Key) == null) gone.Add(box.Key);
            }

            foreach (var box in gone) Drop(list, box);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Forgetting, ex);
        }
    }

    private static void ForgetBox(AgentManager __instance, long __0)
    {
        try
        {
            if (Bodies.FriendCharacters.Count == 0) return;

            Drop(ListOf(__instance, Bodies.SavedPlayer), __0);

            foreach (var friend in Bodies.FriendCharacters) Drop(ListOf(__instance, friend), __0);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Forgetting, ex);
        }
    }

    private static BuildComponent? ListOf(AgentManager agents, long body) => agents.GetAgent(body)?.GetAgentComponent<BuildComponent>();

    private static void Drop(BuildComponent? list, long box)
    {
        if (list == null) return;

        list.RemovePurchased(box);
        list._PackagePointMap_k__BackingField?.Remove(box);
    }
}

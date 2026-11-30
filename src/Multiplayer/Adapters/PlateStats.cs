using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>Reads what the plate over a player's character shows: the four HUD bars and the bag, on the host.</summary>
internal static class PlateStats
{
    /// <summary>The character's bars and bag, or null when the character or its numbers aren't there.</summary>
    public static PlayerStats? Read(long body)
    {
        if (body == 0 || Game.World is not { } world || world._AgentManager?.GetAgent(body) is not { } agent) return null;

        if (agent.GetAgentComponent<AttributeComponent>() is not { AttrDict: { } attrs } component) return null;

        StatBar? Bar(AttrName need, AttrName max) =>
            attrs.ContainsKey(need) && attrs.ContainsKey(max)
                ? Plates.BarOf(component.GetTotalValue_Float(need), component.GetTotalValue_Int(max))
                : null;

        return Plates.StatsOf(
            Bar(AttrName.Satiety, AttrName.MaxSatiety),
            Bar(AttrName.Morale, AttrName.MaxMorale),
            Bar(AttrName.Stamina, AttrName.MaxStamina),
            Bar(AttrName.Vitality, AttrName.MaxVitality),
            BagItems(world, body));
    }

    /// <summary>How many stacks are in the bag, counted the way the Bags window counts them.</summary>
    private static int BagItems(BattleLogicWorld world, long body)
    {
        var list = world._ItemManager?.GetItemDataList(body);
        var count = 0;

        for (var i = 0; list != null && i < list.Count; i++)
        {
            if (list[i] is { ItemCount: > 0 }) count++;
        }

        return count;
    }
}

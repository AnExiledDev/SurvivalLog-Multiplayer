using System;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using UnityEngine;
using DynamicNpc = GameCore.HotUpdate.Battle.Logic.DynamicNpc;

namespace Multiplayer.Adapters;

/// <summary>
/// Makes and takes away furniture, packages and robots in a friend's copy the way the game does when it loads a save:
/// made where they were first put, then the save loaded over them.
/// </summary>
internal static class AgentCopies
{
    /// <summary>Makes a new <paramref name="kind"/> from <paramref name="save"/>, or null when the game made none.</summary>
    public static BaseAgent? Make(AgentManager agents, MadeKind kind, AgentSave save)
    {
        var config = save._AgentConfigId_k__BackingField;
        var map = save._MapConfigId_k__BackingField;
        var chapter = save._ChapterId_k__BackingField;
        var place = PlaceOf(save);
        var turn = TurnOf(save);

        return kind switch
        {
            MadeKind.Furniture => agents.CreateFurniture(config, save._ShopConfigId_k__BackingField, save._BuildShopConfigId_k__BackingField, map, chapter, place, turn),
            MadeKind.Package => MakePackage(agents, save, map, chapter, place, turn),
            MadeKind.Robot => Game.World?._GameTimeManager is { } time ? agents.CreateDynamicNpc(config, map, place, turn, time.WorldStateType) : null,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "a kind of thing this version can't make"),
        };
    }

    /// <summary>Takes <paramref name="agent"/> away. False when it is none of the things the host sends.</summary>
    public static bool Remove(AgentManager agents, BaseAgent agent)
    {
        var id = agent.InstanceId;

        if (agent.TryCast<Furniture>() != null) agents.RemoveFurniture(id);
        else if (agent.TryCast<BagFurniture>() != null) agents.RemoveBagFurniture(id);
        else if (agent.TryCast<DynamicNpc>() != null) agents.RemoveDynamicNpc(id);
        else if (agent.TryCast<LeadingRole>() is { } role) return Bodies.RemoveCopy(agents, role);
        else return false;

        return true;
    }

    private static BagFurniture? MakePackage(AgentManager agents, AgentSave save, int map, int chapter, Vector3 place, Quaternion turn)
    {
        var inside = save._BagFurnitureConfigId_k__BackingField;
        var config = inside != 0 ? inside : save._AgentConfigId_k__BackingField;
        var package = agents.CreateBagFurniture(config, map, chapter, place, turn, save._IsDoorBox_k__BackingField, save._DoorBoxIndex_k__BackingField);

        // Making a package doesn't take its dye, so the game's load sets it straight after, and so does this.
        if (package != null) package._DyeSlot_k__BackingField = save._BagFurnitureDyeSlot_k__BackingField;

        return package;
    }

    /// <summary>Where it was first put, as the game's load uses, or where it is when that wasn't saved.</summary>
    private static Vector3 PlaceOf(AgentSave save)
    {
        var at = save._BirthPos_k__BackingField is { Length: >= 3 } birth ? birth : save._Position_k__BackingField;

        return at is { Length: >= 3 } ? new Vector3(at[0], at[1], at[2]) : Vector3.zero;
    }

    private static Quaternion TurnOf(AgentSave save) =>
        save._Rotation_k__BackingField is { Length: >= 4 } turn ? new Quaternion(turn[0], turn[1], turn[2], turn[3]) : Quaternion.identity;
}

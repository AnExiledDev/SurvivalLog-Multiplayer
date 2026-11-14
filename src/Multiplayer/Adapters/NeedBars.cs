using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// A character's needs (food, mood, stamina, health, vitality) and their maximums, read on the host and written onto
/// the friend's copy of that character, so the friend's bars show what the host has. The values go straight into the
/// fields, because the game's setters refuse some of these and log an error instead.
/// </summary>
internal static class NeedBars
{
    /// <summary>A maximum's name is its need's name plus this.</summary>
    private const int MaxOffset = 100;

    private static readonly AttrName[] Bars = { AttrName.Satiety, AttrName.Morale, AttrName.Stamina, AttrName.Health, AttrName.Vitality };

    private static readonly AttrName[] Shared =
    {
        AttrName.Satiety, AttrName.Morale, AttrName.Stamina, AttrName.Health, AttrName.Vitality,
        AttrName.MaxSatiety, AttrName.MaxMorale, AttrName.MaxStamina, AttrName.MaxHealth, AttrName.MaxVitality,
    };

    /// <summary>The character's needs and maximums, or null when it has none.</summary>
    public static List<Need>? Read(BaseAgent agent)
    {
        if (agent.GetAgentComponent<AttributeComponent>()?.AttrDict is not { } attrs) return null;

        var needs = new List<Need>(Shared.Length);

        foreach (var name in Shared)
        {
            if (!attrs.ContainsKey(name)) continue;

            var attr = attrs[name];

            needs.Add(new Need((int)name, attr._BaseValue_k__BackingField, attr._StrengtheningValue_k__BackingField));
        }

        return needs;
    }

    /// <summary>Writes the host's values onto the character here, then redraws each bar whose value or maximum changed.</summary>
    public static void Write(BaseAgent agent, IReadOnlyList<Need> needs)
    {
        if (agent.GetAgentComponent<AttributeComponent>() is not { AttrDict: { } attrs } component) return;

        var changedBars = 0;

        foreach (var need in needs)
        {
            var name = (AttrName)need.Attr;

            if (!IsShared(name) || !attrs.ContainsKey(name)) continue;

            var attr = attrs[name];

            if (attr._BaseValue_k__BackingField == need.Base && attr._StrengtheningValue_k__BackingField == need.Bonus) continue;

            attr._BaseValue_k__BackingField = need.Base;
            attr._StrengtheningValue_k__BackingField = need.Bonus;
            changedBars |= 1 << (need.Attr % MaxOffset);
        }

        // Redrawing by a maximum's name would also check the game's achievements for it, so bars redraw by the need's name.
        foreach (var bar in Bars)
        {
            if ((changedBars & (1 << (int)bar)) != 0) component.SyncAttr2UI(bar);
        }
    }

    private static bool IsShared(AttrName name) => Array.IndexOf(Shared, name) >= 0;
}

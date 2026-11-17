using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>Names the player reads, from the game's config tables. Main thread only.</summary>
internal static class ShownNames
{
    /// <summary>The name of the place a map belongs to, or "" when the game has none for it.</summary>
    public static string Place(int map)
    {
        if (map <= 0 || GameSingleton.Existing<ConfigManager>() is not { } config) return "";
        if (config._Config_MapPoint_Dict is not { } table || !table.TryGetValue(map, out var place) || place == null) return "";

        return GameNames.Translate(config, place.Name) ?? GameNames.NonEmpty(place.Name_Local) ?? "";
    }

    /// <summary>Taken items as one line, like "Rope x2, Canned food".</summary>
    public static string Items(IEnumerable<TakenItem> items)
    {
        var config = GameSingleton.Existing<ConfigManager>();

        return string.Join(", ", items.Select(item => Item(config, item)));
    }

    private static string Item(ConfigManager? config, TakenItem item)
    {
        var row = config?._Config_Item_Dict is { } table && table.TryGetValue(item.Config, out var found) ? found : null;
        var name = config == null ? null : GameNames.ItemName(config, row);
        var shown = name ?? $"#{item.Config}";

        return item.Count > 1 ? $"{shown} x{item.Count}" : shown;
    }
}

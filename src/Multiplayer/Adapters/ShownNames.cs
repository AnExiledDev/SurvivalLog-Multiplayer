using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>Names the player reads, from the game's config tables. Main thread only.</summary>
internal static class ShownNames
{
    private static (int Version, IReadOnlyDictionary<int, string> Names)? _skinNames;

    /// <summary>The name of the place a map belongs to, or "" when the game has none for it.</summary>
    public static string Place(int map)
    {
        if (map <= 0 || GameSingleton.Existing<ConfigManager>() is not { } config) return "";
        if (config._Config_MapPoint_Dict is not { } table || !table.TryGetValue(map, out var place) || place == null) return "";

        return GameNames.Translate(config, place.Name) ?? GameNames.NonEmpty(place.Name_Local) ?? "";
    }

    /// <summary>
    /// A look's name in the game's language. With a translation pack it comes from the pack's player table, since
    /// Texts has only English and Chinese. The names are read once per language.
    /// </summary>
    public static string SkinName(Skin skin)
    {
        var names = SkinNames();

        return names.TryGetValue(skin.Row, out var name) ? name : skin.Name.Pick(GameLanguage.IsChinese());
    }

    /// <summary>Taken items as one line, like "Rope x2, Canned food".</summary>
    public static string Items(IEnumerable<TakenItem> items)
    {
        var config = GameSingleton.Existing<ConfigManager>();

        return Text.List(items.Select(item => Item(config, item)));
    }

    private static IReadOnlyDictionary<int, string> SkinNames()
    {
        var code = GameLanguage.Code();

        if (_skinNames is { } kept && kept.Version == Translation.Version) return kept.Names;

        var config = GameSingleton.Existing<ConfigManager>();
        var isChinese = GameLanguage.IsChinese();
        var isPack = code != "en" && code != "zh";
        var names = new Dictionary<int, string>();

        foreach (var skin in Skins.All) names[skin.Row] = Translation.Find(skin.Name.En) ?? (isPack && config != null ? PackName(config, skin) : null) ?? skin.Name.Pick(isChinese);

        // Before the game has its tables there are no pack names yet, so they are read again next time.
        if (config != null || !isPack) _skinNames = (Translation.Version, names);

        return names;
    }

    private static string? PackName(ConfigManager config, Skin skin)
    {
        var key = "Player_Name_" + skin.Row.ToString(CultureInfo.InvariantCulture);

        return Skins.PackName(GameNames.Translate(config, key), GameNames.Translate(config, key, LanguageType.English), skin.Name.En);
    }

    private static string Item(ConfigManager? config, TakenItem item)
    {
        var row = config?._Config_Item_Dict is { } table && table.TryGetValue(item.Config, out var found) ? found : null;
        var name = config == null ? null : GameNames.ItemName(config, row);
        var shown = name ?? $"#{item.Config}";

        return item.Count > 1 ? Text.Say(Texts.Bags.ItemCount, shown, item.Count) : shown;
    }
}

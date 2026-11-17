using System.Collections.Generic;
using System.Linq;
using BepInEx.Unity.IL2CPP;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>The mods this copy of the game loaded, so two players can see how theirs differ.</summary>
internal static class ModList
{
    private static IReadOnlyList<ModEntry>? _mods;

    /// <summary>Read once, the first time it's asked for, after every mod has loaded.</summary>
    public static IReadOnlyList<ModEntry> Loaded => _mods ??= IL2CPPChainloader.Instance.Plugins.Values
        .Select(plugin => new ModEntry(plugin.Metadata.GUID, plugin.Metadata.Name, plugin.Metadata.Version.ToString()))
        .OrderBy(mod => mod.Name, System.StringComparer.OrdinalIgnoreCase)
        .ToList();
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>A mod both copies have, on different versions.</summary>
public sealed record VersionGap(ModEntry Mine, ModEntry Theirs);

/// <summary>
/// How two players' mods differ, matched by id. Only a different Multiplayer version stops a join; the rest is for
/// the players to see, since many mods only change one player's screen.
/// </summary>
public sealed record ModDiff(IReadOnlyList<ModEntry> OnlyMine, IReadOnlyList<ModEntry> OnlyTheirs, IReadOnlyList<VersionGap> Different)
{
    public bool IsSame => OnlyMine.Count == 0 && OnlyTheirs.Count == 0 && Different.Count == 0;

    public static ModDiff Compare(IEnumerable<ModEntry> mine, IEnumerable<ModEntry> theirs)
    {
        var mineById = ById(mine);
        var theirsById = ById(theirs);

        var onlyMine = mineById.Values.Where(mod => !theirsById.ContainsKey(mod.Id));
        var onlyTheirs = theirsById.Values.Where(mod => !mineById.ContainsKey(mod.Id));
        var different = mineById.Values
            .Where(mod => theirsById.TryGetValue(mod.Id, out var other) && other.Version != mod.Version)
            .Select(mod => new VersionGap(mod, theirsById[mod.Id]));

        return new ModDiff(ByName(onlyMine), ByName(onlyTheirs), different.OrderBy(gap => gap.Mine.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>The first entry for each id, so a list with a repeat still compares.</summary>
    private static Dictionary<string, ModEntry> ById(IEnumerable<ModEntry> mods)
    {
        var byId = new Dictionary<string, ModEntry>(StringComparer.Ordinal);

        foreach (var mod in mods) byId.TryAdd(mod.Id, mod);

        return byId;
    }

    private static List<ModEntry> ByName(IEnumerable<ModEntry> mods) => mods.OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase).ToList();
}

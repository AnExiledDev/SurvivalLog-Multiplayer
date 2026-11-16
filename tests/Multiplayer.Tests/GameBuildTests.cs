using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Checks the steps that open screens against the game build the mod is built against. It reads the game's
/// HotUpdate.dll from game-ref (copied by tools/refresh-game-ref.sh), so a game update that adds or renames one of
/// these steps fails here as soon as game-ref is refreshed, instead of in a player's game.
/// </summary>
[Trait("Category", "GameBuild")]
public class GameBuildTests
{
    private const string StepNamespace = "GameCore.HotUpdate.Battle.Logic";
    private const string OpenPrefix = "AE_Open";

    /// <summary>A step the mod doesn't know about opens its screen on the host's game when a friend uses it.</summary>
    [Fact]
    public void Every_AE_Open_step_in_the_game_is_on_one_of_the_mods_lists()
    {
        var unknown = GameSteps().Keys.Where(step => step.StartsWith(OpenPrefix, StringComparison.Ordinal) && !FriendScreens.IsKnown(step)).Order().ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void Every_hooked_step_is_in_the_game_with_the_method_the_mod_hooks()
    {
        var steps = GameSteps();
        var missing = FriendScreens.Hooks.Where(hook => !steps.TryGetValue(hook.Class, out var methods) || !methods.Contains(hook.Method)).ToList();

        Assert.Empty(missing);
    }

    /// <summary>Every class in the steps' namespace in the game's HotUpdate.dll, with the names of its methods.</summary>
    private static Dictionary<string, HashSet<string>> GameSteps()
    {
        using var file = File.OpenRead(HotUpdateDll());
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var steps = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);

            if (reader.GetString(type.Namespace) != StepNamespace) continue;

            steps[reader.GetString(type.Name)] = type.GetMethods().Select(method => reader.GetString(reader.GetMethodDefinition(method).Name)).ToHashSet(StringComparer.Ordinal);
        }

        return steps;
    }

    private static string HotUpdateDll()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "game-ref", "BepInEx", "interop", "HotUpdate.dll");

            if (File.Exists(file)) return file;
        }

        throw new FileNotFoundException("no game-ref/BepInEx/interop/HotUpdate.dll above the tests; run tools/refresh-game-ref.sh");
    }
}

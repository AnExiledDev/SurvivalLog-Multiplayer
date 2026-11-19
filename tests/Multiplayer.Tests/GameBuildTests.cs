using System.Collections.Immutable;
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

    /// <summary>The first parameter of the method the mod hooks in each step (StepMethod in HostGame finds it by this).</summary>
    private const string StepArgs = "GameCore.HotUpdate.Battle.Logic.EffectBtArgs";

    /// <summary>A step the mod doesn't know about opens its screen on the host's game when a friend uses it.</summary>
    [Fact]
    public void Every_AE_Open_step_in_the_game_is_on_one_of_the_mods_lists()
    {
        var unknown = GameSteps().Keys.Where(step => step.StartsWith(OpenPrefix, StringComparison.Ordinal) && !FriendScreens.IsKnown(step)).Order().ToList();

        Assert.Empty(unknown);
    }

    /// <summary>A step whose method is gone, or now takes something else first, isn't hooked, and logs why.</summary>
    [Fact]
    public void Every_hooked_step_is_in_the_game_with_the_method_the_mod_hooks()
    {
        var steps = GameSteps();
        var missing = FriendScreens.Hooks.Where(hook => !steps.TryGetValue(hook.Class, out var methods) || !methods.Contains((hook.Method, StepArgs))).ToList();

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every class in the steps' namespace in the game's HotUpdate.dll, with each of its methods as its name and the
    /// type of its first parameter (null when it has none).
    /// </summary>
    private static Dictionary<string, HashSet<(string Name, string? First)>> GameSteps()
    {
        using var file = File.OpenRead(HotUpdateDll());
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var steps = new Dictionary<string, HashSet<(string, string?)>>(StringComparer.Ordinal);

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);

            if (reader.GetString(type.Namespace) != StepNamespace) continue;

            steps[reader.GetString(type.Name)] = type.GetMethods().Select(method => Method(reader, method)).ToHashSet();
        }

        return steps;
    }

    private static (string Name, string? First) Method(MetadataReader reader, MethodDefinitionHandle handle)
    {
        var method = reader.GetMethodDefinition(handle);
        var parameters = method.DecodeSignature(new TypeNames(), null).ParameterTypes;

        return (reader.GetString(method.Name), parameters.IsEmpty ? null : parameters[0]);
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

    /// <summary>Reads each type in a signature as its full name.</summary>
    private sealed class TypeNames : ISignatureTypeProvider<string, object?>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[,]";
        public string GetFunctionPointerType(MethodSignature<string> signature) => "method*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => $"{genericType}<{string.Join(",", typeArguments)}>";
        public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";
        public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeDefinition(handle);

            return $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}";
        }

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeReference(handle);

            return $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}";
        }

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => "?";
    }
}

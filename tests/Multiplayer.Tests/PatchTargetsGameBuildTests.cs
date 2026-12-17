using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Checks every Harmony hook the mod names by its parameter types against the game build in game-ref. When the game adds a
/// parameter to a method, the hook finds nothing and the player's log shows "could not hook". This test catches it as
/// soon as tools/refresh-game-ref.sh copies a new build.
/// </summary>
[Trait("Category", "GameBuild")]
public class PatchTargetsGameBuildTests
{
    /// <summary>Hooks written as typeof(class), nameof(class.Method) or "Method", then Type.EmptyTypes or new[] { typeof(...), ... }.</summary>
    private static readonly Regex PatchCall = new(
        @"\.Patch\(\s*typeof\(\w+\),\s*typeof\(([\w.]+)\),\s*(?:nameof\(([\w.]+)\)|""(\w+)""),\s*(Type\.EmptyTypes|new\[\]\s*\{([^}]*)\})",
        RegexOptions.Compiled);

    private static readonly Regex TypeOf = new(@"typeof\(([^)]+)\)(\.MakeByRefType\(\))?", RegexOptions.Compiled);
    private static readonly Regex Alias = new(@"^using (\w+) = ([\w.]+(?:<[^>]*>)?);", RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Dictionary<string, string> Keywords = new()
    {
        ["int"] = "Int32",
        ["long"] = "Int64",
        ["bool"] = "Boolean",
        ["float"] = "Single",
        ["double"] = "Double",
        ["string"] = "String",
        ["byte"] = "Byte",
        ["short"] = "Int16",
        ["uint"] = "UInt32",
        ["ulong"] = "UInt64",
    };

    /// <summary>The fewest hooks the source has in this form, so a regex that stops matching can't pass with nothing checked.</summary>
    private const int FewestHooks = 60;

    [Fact]
    public void Every_hooked_method_is_in_the_game_with_the_parameters_the_mod_names()
    {
        var methods = GameMethods();
        var hooks = HooksInTheMod().ToList();
        var missing = hooks
            .Where(hook => !methods.TryGetValue((hook.Class, hook.Method), out var overloads) || !overloads.Any(parameters => parameters.SequenceEqual(hook.Parameters)))
            .Select(hook => $"{hook.File}: {hook.Class}.{hook.Method}({string.Join(", ", hook.Parameters)})")
            .ToList();

        Assert.True(hooks.Count >= FewestHooks, $"only {hooks.Count} hooks found in the source");
        Assert.True(missing.Count == 0, "not in the game with these parameters:\n" + string.Join("\n", missing));
    }

    private static IEnumerable<(string File, string Class, string Method, string[] Parameters)> HooksInTheMod()
    {
        foreach (var path in Directory.GetFiles(ScreenKeysGameBuildTests.Above("src", "Multiplayer", "Adapters"), "*.cs"))
        {
            var source = File.ReadAllText(path);
            var aliases = Alias.Matches(source).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

            foreach (Match call in PatchCall.Matches(source))
            {
                var method = call.Groups[2].Success ? call.Groups[2].Value.Split('.')[^1] : call.Groups[3].Value;
                var parameters = call.Groups[5].Success
                    ? TypeOf.Matches(call.Groups[5].Value).Select(type => NameOf(type.Groups[1].Value, aliases) + (type.Groups[2].Success ? "&" : "")).ToArray()
                    : Array.Empty<string>();

                yield return (Path.GetFileName(path), NameOf(call.Groups[1].Value, aliases), method, parameters);
            }
        }
    }

    /// <summary>The bare type name the metadata uses: no namespace and no type arguments, and keywords by their System names.</summary>
    private static string NameOf(string type, Dictionary<string, string> aliases)
    {
        if (aliases.TryGetValue(type, out var full)) type = full;
        if (Keywords.TryGetValue(type, out var system)) return system;

        return type.Split('<')[0].Split('.')[^1];
    }

    /// <summary>Every method in HotUpdate.dll and Assembly-CSharp.dll by class and name, with each overload's parameter types.</summary>
    private static Dictionary<(string Class, string Method), List<string[]>> GameMethods()
    {
        var methods = new Dictionary<(string, string), List<string[]>>();

        foreach (var dll in new[] { "HotUpdate.dll", "Assembly-CSharp.dll" })
        {
            using var interop = new PEReader(File.OpenRead(ScreenKeysGameBuildTests.Above("game-ref", "BepInEx", "interop", dll)));
            var reader = interop.GetMetadataReader();

            foreach (var typeHandle in reader.TypeDefinitions)
            {
                var type = reader.GetTypeDefinition(typeHandle);
                var className = reader.GetString(type.Name);

                foreach (var methodHandle in type.GetMethods())
                {
                    var method = reader.GetMethodDefinition(methodHandle);
                    var key = (className, reader.GetString(method.Name));

                    if (!methods.TryGetValue(key, out var overloads)) methods[key] = overloads = new List<string[]>();

                    overloads.Add(method.DecodeSignature(new TypeNames(), null).ParameterTypes.ToArray());
                }
            }
        }

        return methods;
    }

    /// <summary>Reads each parameter as the bare name <see cref="NameOf"/> gives, with &amp; for ref and out.</summary>
    private sealed class TypeNames : ISignatureTypeProvider<string, object?>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Bare(reader.GetString(reader.GetTypeDefinition(handle).Name));

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => Bare(reader.GetString(reader.GetTypeReference(handle).Name));

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType;

        public string GetByReferenceType(string elementType) => elementType + "&";

        public string GetSZArrayType(string elementType) => elementType + "[]";

        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[]";

        public string GetPointerType(string elementType) => elementType + "*";

        public string GetPinnedType(string elementType) => elementType;

        public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";

        public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";

        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";

        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;

        private static string Bare(string name) => name.Split('`')[0];
    }
}

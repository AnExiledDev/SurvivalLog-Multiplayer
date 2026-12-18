using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// The mod adds items with ItemManager.AddItem. A Nullable parameter of that method that a call leaves out is passed
/// as null, and the interop wrapper throws on null before the game runs, so the add fails every time. This reads the
/// game's HotUpdate.dll from game-ref, so a game update that adds such a parameter fails here.
/// </summary>
[Trait("Category", "GameBuild")]
public class AddItemCallGameBuildTests
{
    [Fact]
    public void Every_AddItem_call_names_every_Nullable_parameter_of_the_game_method()
    {
        var nullables = NullableParameters("GameCore.HotUpdate.Battle.Logic", "ItemManager", "AddItem");
        var calls = Calls(".AddItem(");

        Assert.NotEmpty(calls);
        var missing = calls.SelectMany(call => nullables.Where(name => !Regex.IsMatch(call.Text, $@"\b{name}\s*:")).Select(name => $"{call.File}: {name}")).ToList();

        Assert.Empty(missing);
    }

    /// <summary>The Nullable parameters of the overload with the most parameters, which is the one the calls bind to.</summary>
    private static List<string> NullableParameters(string ns, string typeName, string methodName)
    {
        using var file = File.OpenRead(GameRef("BepInEx", "interop", "HotUpdate.dll"));
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();

        var type = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
            .Single(t => reader.GetString(t.Namespace) == ns && reader.GetString(t.Name) == typeName);
        var method = type.GetMethods().Select(reader.GetMethodDefinition)
            .Where(m => reader.GetString(m.Name) == methodName)
            .MaxBy(m => m.GetParameters().Count);
        var types = method.DecodeSignature(new TypeNames(), null).ParameterTypes;
        var names = method.GetParameters().Select(reader.GetParameter).Where(p => p.SequenceNumber > 0)
            .ToDictionary(p => p.SequenceNumber - 1, p => reader.GetString(p.Name));

        return Enumerable.Range(0, types.Length).Where(i => types[i].StartsWith("Il2CppSystem.Nullable", StringComparison.Ordinal)).Select(i => names[i]).ToList();
    }

    /// <summary>Each call in the mod's source that starts with the given text, up to its closing parenthesis.</summary>
    private static List<(string File, string Text)> Calls(string start)
    {
        var calls = new List<(string, string)>();

        foreach (var path in Directory.EnumerateFiles(Source(), "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;

            var text = File.ReadAllText(path);

            for (var at = text.IndexOf(start, StringComparison.Ordinal); at >= 0; at = text.IndexOf(start, at + 1, StringComparison.Ordinal))
            {
                var depth = 0;
                var end = at + start.Length - 1;

                for (; end < text.Length; end++)
                {
                    if (text[end] == '(') depth++;
                    else if (text[end] == ')' && --depth == 0) break;
                }

                calls.Add((Path.GetFileName(path), text[at..end]));
            }
        }

        return calls;
    }

    private static string Source()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var src = Path.Combine(dir.FullName, "src", "Multiplayer");

            if (Directory.Exists(src)) return src;
        }

        throw new DirectoryNotFoundException("no src/Multiplayer above the tests");
    }

    private static string GameRef(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine([dir.FullName, "game-ref", .. parts]);

            if (File.Exists(file)) return file;
        }

        throw new FileNotFoundException("no game-ref above the tests; run tools/refresh-game-ref.sh");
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

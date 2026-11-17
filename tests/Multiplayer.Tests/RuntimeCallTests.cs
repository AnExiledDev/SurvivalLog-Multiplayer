using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using Multiplayer.Adapters;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Checks the game runtime calls the mod declares itself (Adapters/Il2CppApi.cs) against Il2CppInterop's declarations
/// of the same calls, from the BepInEx copied into game-ref. A value declared narrower than the runtime's loses its top
/// half. On 1.1.21271 a GC handle is a 64-bit pointer, and declaring it as uint crashed the host and the friend at the
/// same moment, as soon as a handle sat above 4 GB.
/// </summary>
[Trait("Category", "GameBuild")]
public class RuntimeCallTests
{
    /// <summary>
    /// Calls where Il2CppInterop is the narrow one. The runtime's il2cpp_field_get_offset returns a size_t, which
    /// Il2CppInterop declares as uint and the mod as nint.
    /// </summary>
    private static readonly HashSet<string> WiderThanInterop = new(StringComparer.Ordinal) { "il2cpp_field_get_offset" };

    [Fact]
    public void Every_runtime_call_the_mod_declares_passes_values_as_wide_as_Il2CppInterop_does()
    {
        var interop = InteropCalls();
        var wrong = new List<string>();

        foreach (var method in DeclaredCalls())
        {
            if (WiderThanInterop.Contains(method.Name)) continue;

            var ours = Widths(method);

            if (!interop.TryGetValue(method.Name, out var theirs))
            {
                wrong.Add($"{method.Name}: Il2CppInterop doesn't declare it, so there is nothing to check it against");
            }
            else if (!theirs.Any(sig => sig.SequenceEqual(ours)))
            {
                wrong.Add($"{method.Name}: the mod has ({string.Join(", ", ours)}), Il2CppInterop has ({string.Join(", ", theirs[0])})");
            }
        }

        Assert.Empty(wrong);
    }

    /// <summary>Makes sure the check above has something to check. It would also pass if it found none of the mod's calls.</summary>
    [Fact]
    public void The_check_finds_the_GC_handle_calls()
    {
        var names = DeclaredCalls().Select(method => method.Name).ToHashSet();

        Assert.Contains("il2cpp_gchandle_new", names);
        Assert.Contains("il2cpp_gchandle_free", names);
        Assert.Contains("il2cpp_gchandle_get_target", names);
    }

    /// <summary>
    /// il2cpp_class_array_element_size wants an item's class, and says 8 for any array class. Multiplayer 0.10.2 and
    /// earlier gave it the array class, so a friend's int[] {2, 3} reached the host as {2, 0}, float arrays were read
    /// and written 8 bytes apart, and dictionaries were read from the wrong entries. The call that takes the array class
    /// is il2cpp_array_element_size, which gives the size of each slot in the array.
    /// </summary>
    [Fact]
    public void Arrays_are_stepped_through_with_the_call_that_takes_the_array_class()
    {
        var names = DeclaredCalls().Select(method => method.Name).ToHashSet();

        Assert.Contains("il2cpp_array_element_size", names);
        Assert.DoesNotContain("il2cpp_class_array_element_size", names);
    }

    private static IEnumerable<MethodInfo> DeclaredCalls() =>
        typeof(Il2CppApi).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(method => method.GetCustomAttribute<DllImportAttribute>() != null);

    /// <summary>The width of the return value, then of each argument.</summary>
    private static List<string> Widths(MethodInfo method) =>
        new[] { Width(method.ReturnType) }.Concat(method.GetParameters().Select(parameter => Width(parameter.ParameterType))).ToList();

    private static string Width(Type type)
    {
        if (type == typeof(void)) return "void";
        if (type == typeof(bool)) return "bool";
        if (type.IsPointer || type.IsByRef || !type.IsValueType || type == typeof(nint) || type == typeof(nuint)) return "8";

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Byte or TypeCode.SByte => "1",
            TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Char => "2",
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Single => "4",
            TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Double => "8",
            _ => type.Name,
        };
    }

    /// <summary>Il2CppInterop's runtime calls by name, each with the widths of every declaration of that name.</summary>
    private static Dictionary<string, List<ImmutableArray<string>>> InteropCalls()
    {
        using var file = File.OpenRead(InteropDll());
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var calls = new Dictionary<string, List<ImmutableArray<string>>>(StringComparer.Ordinal);

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);

            if (reader.GetString(type.Name) != "IL2CPP" || reader.GetString(type.Namespace) != "Il2CppInterop.Runtime") continue;

            foreach (var methodHandle in type.GetMethods())
            {
                var method = reader.GetMethodDefinition(methodHandle);

                if ((method.Attributes & MethodAttributes.PinvokeImpl) == 0) continue;

                var sig = method.DecodeSignature(new WidthOf(), null);
                var name = reader.GetString(method.Name);

                if (!calls.TryGetValue(name, out var list)) calls[name] = list = new();

                list.Add(sig.ParameterTypes.Insert(0, sig.ReturnType));
            }
        }

        return calls;
    }

    private static string InteropDll()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "game-ref", "BepInEx", "core", "Il2CppInterop.Runtime.dll");

            if (File.Exists(file)) return file;
        }

        throw new FileNotFoundException("no game-ref/BepInEx/core/Il2CppInterop.Runtime.dll above the tests; run tools/refresh-game-ref.sh");
    }

    /// <summary>Reads a signature in Il2CppInterop as the same widths <see cref="Width"/> gives the mod's.</summary>
    private sealed class WidthOf : ISignatureTypeProvider<string, object?>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
        {
            PrimitiveTypeCode.Void => "void",
            PrimitiveTypeCode.Boolean => "bool",
            PrimitiveTypeCode.Byte or PrimitiveTypeCode.SByte => "1",
            PrimitiveTypeCode.Int16 or PrimitiveTypeCode.UInt16 or PrimitiveTypeCode.Char => "2",
            PrimitiveTypeCode.Int32 or PrimitiveTypeCode.UInt32 or PrimitiveTypeCode.Single => "4",
            _ => "8",
        };

        public string GetPointerType(string elementType) => "8";
        public string GetByReferenceType(string elementType) => "8";
        public string GetSZArrayType(string elementType) => "8";
        public string GetArrayType(string elementType, ArrayShape shape) => "8";
        public string GetFunctionPointerType(MethodSignature<string> signature) => "8";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType;
        public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";
        public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) =>
            rawTypeKind == 0x11 ? reader.GetString(reader.GetTypeDefinition(handle).Name) : "8";

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) =>
            rawTypeKind == 0x11 ? reader.GetString(reader.GetTypeReference(handle).Name) : "8";

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => "8";
    }
}

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Checks the two game methods Multiplayer hooks natively against the game build in game-ref. A renamed method makes the
/// mod log a failed hook in every game, and a method whose start changed can crash the game once hooked. Both show up
/// here as soon as tools/refresh-game-ref.sh copies a new build, instead of in a player's game.
/// </summary>
[Trait("Category", "GameBuild")]
public class HookTargetsGameBuildTests
{
    /// <summary>Dobby copies this many bytes from a method's start, so none of them may be a jump or call counted from where it sits.</summary>
    private const int DobbyBytes = 14;

    /// <summary>Each native hook: the mod file that names it, the game class with its namespace, and the method.</summary>
    public static readonly TheoryData<string, string, string> Hooks = new()
    {
        { "BusTap.cs", "GameCore.HotUpdate.EventDispatcher", "GetSnapshotByKey" },
        { "HostBus.cs", "GameCore.HotUpdate.Battle.Logic.BTEffectManager", "RunBtNode" },
    };

    /// <summary>
    /// The instructions these methods start with in this build, as bytes with ?? for numbers that change between builds.
    /// None is a jump or a call. The cmp reads memory counted from where it sits, which Dobby moves fine.
    /// </summary>
    private static readonly (string Name, string Bytes)[] KnownInstructions =
    {
        ("mov [rsp+n], rbx", "48 89 5c 24 ??"),
        ("push rdi", "57"),
        ("sub rsp, n", "48 83 ec ??"),
        ("cmp byte [rip+n], n", "80 3d ?? ?? ?? ?? ??"),
    };

    [Theory]
    [MemberData(nameof(Hooks))]
    public void The_mod_finds_the_method_by_its_name_and_the_game_has_one_method_with_it(string modFile, string fullClass, string method)
    {
        var source = File.ReadAllText(ScreenKeysGameBuildTests.Above("src", "Multiplayer", "Adapters", modFile));
        var gameClass = fullClass[(fullClass.LastIndexOf('.') + 1)..];

        Assert.Contains($"CodeOf(typeof({gameClass}), nameof({gameClass}.{method}))", source);
        Assert.Equal(1, MethodsNamed(fullClass, method));
    }

    /// <summary>Making a friend's character calls this method on its base class, found the same way.</summary>
    [Fact]
    public void The_game_has_one_base_method_that_registers_a_characters_events() =>
        Assert.Equal(1, MethodsNamed("GameCore.HotUpdate.Battle.Logic.BaseAgent", "OnEventRegister"));

    [Theory]
    [MemberData(nameof(Hooks))]
    public void The_methods_first_14_bytes_have_no_jump_or_call(string modFile, string fullClass, string method)
    {
        var start = CodeStartOf(fullClass, FieldOf(fullClass, method));

        Assert.Null(CodeStart.WhyCantHook(start));
        Assert.Null(WhyNotDobbySafe(start));
    }

    /// <summary>
    /// The game adds every listener through RegisterNotify_Global or RegisterNotify_Instance, one type argument for each
    /// argument the listener takes. A listener with more than BusStubs.MostArgs isn't shared, so none may take more.
    /// </summary>
    [Fact]
    public void No_listener_the_game_can_add_takes_more_arguments_than_screen_sharing_passes_on()
    {
        var mostArgs = int.Parse(Regex.Match(File.ReadAllText(ScreenKeysGameBuildTests.Above("src", "Multiplayer", "Adapters", "BusStubs.cs")), @"MostArgs = (\d+)").Groups[1].Value);

        using var interop = new PEReader(File.OpenRead(InteropDll()));
        var reader = interop.GetMetadataReader();
        var dispatcher = reader.GetTypeDefinition(TypeNamed(reader, "GameCore.HotUpdate.EventDispatcher"));
        var registers = dispatcher.GetMethods()
            .Select(reader.GetMethodDefinition)
            .Where(definition => reader.GetString(definition.Name) is "RegisterNotify_Global" or "RegisterNotify_Instance")
            .ToList();

        Assert.NotEmpty(registers);
        Assert.All(registers, register => Assert.InRange(register.GetGenericParameters().Count, 0, mostArgs));
    }

    /// <summary>Null when no jump or call starts in the first <see cref="DobbyBytes"/> bytes, or what stopped the check.</summary>
    private static string? WhyNotDobbySafe(byte[] code)
    {
        var at = 0;

        while (at < DobbyBytes)
        {
            var known = KnownInstructions.FirstOrDefault(instruction => Matches(code, at, instruction.Bytes));

            if (known.Name == null) return $"byte {at} starts {code[at]:x2}, which is a jump or call or an instruction this test doesn't know: read it in the asm, and add it here if it is safe";

            at += known.Bytes.Split(' ').Length;
        }

        return null;
    }

    private static bool Matches(byte[] code, int at, string pattern)
    {
        var parts = pattern.Split(' ');

        if (at + parts.Length > code.Length) return false;

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i] != "??" && Convert.ToByte(parts[i], 16) != code[at + i]) return false;
        }

        return true;
    }

    private static int MethodsNamed(string fullClass, string method)
    {
        using var interop = new PEReader(File.OpenRead(InteropDll()));
        var reader = interop.GetMetadataReader();

        return reader.GetTypeDefinition(TypeNamed(reader, fullClass)).GetMethods()
            .Count(handle => reader.GetString(reader.GetMethodDefinition(handle).Name) == method);
    }

    /// <summary>The one interop field that holds <paramref name="method"/>. The rest of its name can change with the game, so only the start is matched.</summary>
    private static string FieldOf(string fullClass, string method)
    {
        using var interop = new PEReader(File.OpenRead(InteropDll()));
        var reader = interop.GetMetadataReader();

        return Assert.Single(reader.GetTypeDefinition(TypeNamed(reader, fullClass)).GetFields()
            .Select(handle => reader.GetString(reader.GetFieldDefinition(handle).Name)),
            name => name.StartsWith($"NativeMethodInfoPtr_{method}_", StringComparison.Ordinal));
    }

    /// <summary>
    /// The first bytes of the game's code for the interop method that reads <paramref name="field"/>. The interop
    /// generator's MethodAddressToToken.db maps each interop method's token to where its code sits in GameAssembly.dll.
    /// </summary>
    private static byte[] CodeStartOf(string fullClass, string field)
    {
        var (token, assembly) = InteropMethodReading(fullClass, field);
        var rva = AddressOf(token, assembly);

        using var gameAssembly = new PEReader(File.OpenRead(ScreenKeysGameBuildTests.Above("game-ref", "GameAssembly.dll")));
        var section = gameAssembly.PEHeaders.SectionHeaders.Single(header => rva >= header.VirtualAddress && rva < header.VirtualAddress + header.VirtualSize);
        var code = new byte[32];

        using var file = File.OpenRead(ScreenKeysGameBuildTests.Above("game-ref", "GameAssembly.dll"));
        file.Position = rva - section.VirtualAddress + section.PointerToRawData;
        file.ReadExactly(code);

        return code;
    }

    /// <summary>The token of the interop method whose body loads <paramref name="field"/> (ldsfld), and its assembly's name.</summary>
    private static (int Token, string Assembly) InteropMethodReading(string fullClass, string field)
    {
        using var interop = new PEReader(File.OpenRead(InteropDll()));
        var reader = interop.GetMetadataReader();
        var type = reader.GetTypeDefinition(TypeNamed(reader, fullClass));
        var fieldHandle = type.GetFields().Single(handle => reader.GetString(reader.GetFieldDefinition(handle).Name) == field);

        // The interop generator writes its own fields as member references, so the IL can name the field either way.
        var tokens = reader.MemberReferences
            .Where(handle => reader.GetString(reader.GetMemberReference(handle).Name) == field)
            .Select(handle => MetadataTokens.GetToken((EntityHandle)handle))
            .Append(MetadataTokens.GetToken((EntityHandle)fieldHandle));
        var loads = tokens.Select(token => new byte[] { 0x7E }.Concat(BitConverter.GetBytes(token)).ToArray()).ToList();

        var method = Assert.Single(type.GetMethods(), handle =>
        {
            var definition = reader.GetMethodDefinition(handle);

            if (definition.RelativeVirtualAddress == 0) return false;

            var il = interop.GetMethodBody(definition.RelativeVirtualAddress).GetILBytes()!;

            return loads.Any(load => Contains(il, load));
        });

        return (MetadataTokens.GetToken(method), reader.GetString(reader.GetAssemblyDefinition().Name));
    }

    private static bool Contains(byte[] bytes, byte[] part) => bytes.AsSpan().IndexOf(part) >= 0;

    /// <summary>
    /// Reads MethodAddressToToken.db: five ints (magic, version, assembly count, method count, data offset), the assembly
    /// names, then at the data offset every method's address as a long, then each one's token and assembly index as ints.
    /// </summary>
    private static int AddressOf(int token, string assembly)
    {
        using var reader = new BinaryReader(File.OpenRead(ScreenKeysGameBuildTests.Above("game-ref", "BepInEx", "interop", "MethodAddressToToken.db")));
        var magic = reader.ReadInt32();
        var version = reader.ReadInt32();
        var assemblies = reader.ReadInt32();
        var methods = reader.ReadInt32();
        var dataOffset = reader.ReadInt32();

        Assert.Equal(0x4D544D55, magic);
        Assert.Equal(1, version);

        var names = Enumerable.Range(0, assemblies).Select(_ => reader.ReadString()).ToList();
        var index = names.FindIndex(name => name.StartsWith(assembly + ",", StringComparison.Ordinal));

        Assert.True(index >= 0, $"{assembly} isn't in MethodAddressToToken.db");

        reader.BaseStream.Position = dataOffset;
        var addresses = Enumerable.Range(0, methods).Select(_ => reader.ReadInt64()).ToArray();

        for (var i = 0; i < methods; i++)
        {
            var (methodToken, assemblyIndex) = (reader.ReadInt32(), reader.ReadInt32());

            if (methodToken == token && assemblyIndex == index) return checked((int)addresses[i]);
        }

        throw new Xunit.Sdk.XunitException($"token {token:x8} of {assembly} isn't in MethodAddressToToken.db");
    }

    private static TypeDefinitionHandle TypeNamed(MetadataReader reader, string fullName) =>
        Assert.Single(reader.TypeDefinitions, handle =>
        {
            var type = reader.GetTypeDefinition(handle);

            return $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}" == fullName;
        });

    private static string InteropDll() => ScreenKeysGameBuildTests.Above("game-ref", "BepInEx", "interop", "HotUpdate.dll");
}

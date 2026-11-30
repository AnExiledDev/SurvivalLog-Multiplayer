using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Multiplayer.Adapters;

/// <summary>
/// The parts of the game runtime's C interface the screen sharing reads types and values with. Declared here rather
/// than taken from Il2CppInterop so the argument types are exactly the C ones.
/// </summary>
internal static unsafe class Il2CppApi
{
    private const string Dll = "GameAssembly";

    public const int TypeVoid = 0x01;
    public const int TypeBoolean = 0x02;
    public const int TypeChar = 0x03;
    public const int TypeI1 = 0x04;
    public const int TypeU1 = 0x05;
    public const int TypeI2 = 0x06;
    public const int TypeU2 = 0x07;
    public const int TypeI4 = 0x08;
    public const int TypeU4 = 0x09;
    public const int TypeI8 = 0x0a;
    public const int TypeU8 = 0x0b;
    public const int TypeR4 = 0x0c;
    public const int TypeR8 = 0x0d;
    public const int TypeString = 0x0e;
    public const int TypePointer = 0x0f;
    public const int TypeValueType = 0x11;
    public const int TypeClass = 0x12;
    public const int TypeVar = 0x13;
    public const int TypeMultiArray = 0x14;
    public const int TypeGenericInst = 0x15;
    public const int TypeI = 0x18;
    public const int TypeU = 0x19;
    public const int TypeFunctionPointer = 0x1b;
    public const int TypeObject = 0x1c;
    public const int TypeArray = 0x1d;
    public const int TypeMethodVar = 0x1e;

    public const int FieldStatic = 0x10;
    public const int FieldLiteral = 0x40;
    public const int MethodStatic = 0x10;
    public const int MethodVirtual = 0x40;
    public const int ClassInterface = 0x20;
    public const int ClassAbstract = 0x80;

    /// <summary>Where a game method's code starts, from the method info field Il2CppInterop made for it, or zero when it isn't there.</summary>
    public static nint CodeOf(Type type, string methodInfoField) =>
        type.GetField(methodInfoField, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is IntPtr info && info != IntPtr.Zero
            ? *(nint*)info
            : 0;

    /// <summary>Every game object starts with its class and a lock word.</summary>
    public const int ObjectHeader = 16;

    /// <summary>An array's items start after the header, its bounds and its length.</summary>
    public const int ArrayData = 32;

    [DllImport(Dll)] public static extern nint il2cpp_class_get_fields(nint klass, ref nint iter);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_parent(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_declaring_type(nint klass);
    [DllImport(Dll)] public static extern byte* il2cpp_class_get_name(nint klass);
    [DllImport(Dll)] public static extern byte* il2cpp_class_get_namespace(nint klass);
    [DllImport(Dll)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool il2cpp_class_is_valuetype(nint klass);
    [DllImport(Dll)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool il2cpp_class_is_enum(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_class_enum_basetype(nint klass);
    [DllImport(Dll)] public static extern int il2cpp_class_value_size(nint klass, ref uint align);
    [DllImport(Dll)] public static extern nint il2cpp_class_from_type(nint type);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_type(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_element_class(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_method_from_name(nint klass, [MarshalAs(UnmanagedType.LPStr)] string name, int argsCount);
    [DllImport(Dll)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool il2cpp_class_is_subclass_of(nint klass, nint parent, [MarshalAs(UnmanagedType.U1)] bool checkInterfaces);
    [DllImport(Dll)] public static extern int il2cpp_class_get_flags(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_class_get_field_from_name(nint klass, [MarshalAs(UnmanagedType.LPStr)] string name);

    [DllImport(Dll)] public static extern int il2cpp_type_get_type(nint type);
    [DllImport(Dll)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool il2cpp_type_is_byref(nint type);

    [DllImport(Dll)] public static extern byte* il2cpp_field_get_name(nint field);
    [DllImport(Dll)] public static extern int il2cpp_field_get_flags(nint field);
    [DllImport(Dll)] public static extern nint il2cpp_field_get_offset(nint field);
    [DllImport(Dll)] public static extern nint il2cpp_field_get_type(nint field);

    [DllImport(Dll)] public static extern uint il2cpp_method_get_param_count(nint method);
    [DllImport(Dll)] public static extern nint il2cpp_method_get_param(nint method, uint index);
    [DllImport(Dll)] public static extern uint il2cpp_method_get_flags(nint method, ref uint implFlags);
    [DllImport(Dll)] public static extern nint il2cpp_method_get_class(nint method);
    [DllImport(Dll)] public static extern byte* il2cpp_method_get_name(nint method);
    [DllImport(Dll)] public static extern nint il2cpp_method_get_return_type(nint method);

    // A GC handle is a 64-bit pointer here. Stored as a uint, it lost its top half and crashed both games.
    [DllImport(Dll)] public static extern nint il2cpp_gchandle_new(nint obj, [MarshalAs(UnmanagedType.U1)] bool pinned);
    [DllImport(Dll)] public static extern void il2cpp_gchandle_free(nint handle);
    [DllImport(Dll)] public static extern nint il2cpp_gchandle_get_target(nint handle);

    [DllImport(Dll)] public static extern nint il2cpp_object_new(nint klass);
    [DllImport(Dll)] public static extern nint il2cpp_object_get_class(nint obj);
    [DllImport(Dll)] public static extern nint il2cpp_object_get_virtual_method(nint obj, nint method);
    [DllImport(Dll)] public static extern nint il2cpp_array_new(nint elementClass, nuint length);
    [DllImport(Dll)] public static extern uint il2cpp_array_length(nint array);

    // Bytes between two items of an array of this array class. il2cpp_class_array_element_size has a similar name but
    // wants the item's class: given an array class it says 8 for every array, which read an int[] {2, 3} as {2, 0}.
    [DllImport(Dll)] public static extern int il2cpp_array_element_size(nint arrayClass);
    [DllImport(Dll)] public static extern nint il2cpp_string_new_utf16(char* text, int length);
    [DllImport(Dll)] public static extern void il2cpp_gc_wbarrier_set_field(nint obj, nint* targetAddress, nint value);
    [DllImport(Dll)] public static extern nint il2cpp_runtime_invoke(nint method, nint obj, void** args, nint* exception);

    /// <summary>A name the runtime keeps for the life of the game, as text.</summary>
    public static string Text(byte* name) => name == null ? "" : Marshal.PtrToStringUTF8((nint)name) ?? "";

    /// <summary>Stores a reference into a game object's field so the game's garbage collector sees it.</summary>
    public static void SetReference(nint owner, nint* field, nint value) => il2cpp_gc_wbarrier_set_field(owner, field, value);

    /// <summary>The class at the top of the nesting: a nested class has no namespace of its own.</summary>
    public static nint Outermost(nint klass)
    {
        var current = klass;

        for (var outer = il2cpp_class_get_declaring_type(current); outer != 0; outer = il2cpp_class_get_declaring_type(current)) current = outer;

        return current;
    }

    public static bool IsStatic(nint method)
    {
        uint implFlags = 0;

        return (il2cpp_method_get_flags(method, ref implFlags) & MethodStatic) != 0;
    }

    public static bool IsVirtual(nint method)
    {
        uint implFlags = 0;

        return (il2cpp_method_get_flags(method, ref implFlags) & MethodVirtual) != 0;
    }

    /// <summary>The method's class and name, which a friend's copy and the host's agree on.</summary>
    public static string FullName(nint method)
    {
        var klass = il2cpp_method_get_class(method);

        return $"{ClassName(klass)}::{Text(il2cpp_method_get_name(method))}";
    }

    /// <summary>A class's name with the classes it sits inside and its namespace, like Outer/Inner.</summary>
    public static string ClassName(nint klass)
    {
        var name = Text(il2cpp_class_get_name(klass));

        for (var outer = il2cpp_class_get_declaring_type(klass); outer != 0; outer = il2cpp_class_get_declaring_type(outer))
        {
            name = $"{Text(il2cpp_class_get_name(outer))}/{name}";
            klass = outer;
        }

        var space = Text(il2cpp_class_get_namespace(klass));

        return space.Length == 0 ? name : $"{space}.{name}";
    }

    /// <summary>Calls a game method. A failure in the game's code comes back as the exception object, not a crash.</summary>
    public static nint Invoke(nint method, nint target, void** args)
    {
        nint exception = 0;
        il2cpp_runtime_invoke(method, target, args, &exception);

        return exception;
    }

    public static nint NewString(string text)
    {
        fixed (char* chars = text) return il2cpp_string_new_utf16(chars, text.Length);
    }

    public static string? ReadString(nint text) => text == 0 ? null : new string(CharsOf(text));

    /// <summary>The letters of the game's text at <paramref name="text"/>, read where they are, valid while the text lives.</summary>
    public static ReadOnlySpan<char> CharsOf(nint text) =>
        text == 0 ? ReadOnlySpan<char>.Empty : new ReadOnlySpan<char>((char*)(text + ObjectHeader + 4), *(int*)(text + ObjectHeader));
}

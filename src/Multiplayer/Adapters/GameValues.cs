using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Multiplayer.Core;
using static Multiplayer.Adapters.Il2CppApi;

namespace Multiplayer.Adapters;

/// <summary>
/// Turns the arguments of a game event into bus values and back. Panel data, lists and dictionaries are copied field by
/// field: both copies run the same game build, so a class's fields line up. Unity objects and system classes other than
/// text, arrays, lists and dictionaries arrive as null, since a screen can't use another copy's.
/// </summary>
internal static unsafe class GameValues
{
    /// <summary>Most values one event may carry, so a field that points at a big part of the game can't flood the connection.</summary>
    public const int MostValues = 4096;

    /// <summary>Most items read from or made for one list, array or dictionary.</summary>
    public const int MostItems = 4096;

    /// <summary>Turns a callback the game passed into a value that can cross the connection.</summary>
    public delegate BusValue CallbackReader(nint callback);

    /// <summary>Makes a game callback of <paramref name="delegateClass"/> that answers the other copy's <paramref name="callback"/>.</summary>
    public delegate nint CallbackMaker(nint delegateClass, CallbackValue callback);

    private enum Shape : byte
    {
        Text,
        Array,
        List,
        Dictionary,
        Callback,
        Boxed,
        Data,
        Skipped,
    }

    private readonly record struct Slot(nint Type, int Offset);

    private readonly record struct ListLayout(int Items, int Size);

    private readonly record struct EntryLayout(nint KeyType, int Key, nint ValueType, int Value, int Size);

    private ref struct Reading
    {
        public int Budget;
        public CallbackReader? Callbacks;
    }

    private static readonly Dictionary<nint, Shape> Shapes = new();
    private static readonly Dictionary<nint, Slot[]> Fields = new();
    private static readonly Dictionary<nint, ListLayout> Lists = new();
    private static readonly Dictionary<nint, EntryLayout> Entries = new();
    private static readonly Dictionary<nint, nint> AddMethods = new();

    /// <summary>
    /// Reads the value of <paramref name="type"/> stored at <paramref name="data"/>: the object pointer for a class, the
    /// bytes themselves for a number or a struct. <paramref name="budget"/> is how many more values this event may carry.
    /// </summary>
    public static BusValue Read(nint type, byte* data, ref int budget, CallbackReader? callbacks)
    {
        var reading = new Reading { Budget = budget, Callbacks = callbacks };
        var value = ReadValue(type, data, 0, ref reading);

        budget = reading.Budget;

        return value;
    }

    /// <summary>Bytes an argument of <paramref name="type"/> takes when passed to a game method, rounded up to 8.</summary>
    public static int StorageOf(nint type)
    {
        var size = IsValueType(type) ? ValueSize(il2cpp_class_from_type(type)) : sizeof(nint);

        return (size + 7) & ~7;
    }

    /// <summary>What a game method call takes for an argument stored at <paramref name="data"/>: the object itself, or a pointer to the value.</summary>
    public static void* Argument(nint type, byte* data) => IsValueType(type) ? data : (void*)*(nint*)data;

    /// <summary>
    /// Writes <paramref name="value"/> as a <paramref name="type"/> at <paramref name="data"/>, making any objects it
    /// needs. <paramref name="owner"/> is the game object the storage sits in, or zero for storage on the stack.
    /// </summary>
    public static void Write(nint type, BusValue value, byte* data, nint owner, CallbackMaker? callbacks)
    {
        switch (il2cpp_type_get_type(type))
        {
            case TypeBoolean or TypeI1 or TypeU1:
                *data = (byte)WholeNumber(value);
                break;

            case TypeI2 or TypeU2 or TypeChar:
                *(short*)data = (short)WholeNumber(value);
                break;

            case TypeI4 or TypeU4:
                *(int*)data = (int)WholeNumber(value);
                break;

            case TypeI8 or TypeU8 or TypeI or TypeU:
                *(long*)data = WholeNumber(value);
                break;

            case TypeR4:
                *(float*)data = Fraction(value);
                break;

            case TypeR8:
                *(double*)data = Fraction(value);
                break;

            case TypeValueType or TypeGenericInst when IsValueType(type):
                WriteStruct(il2cpp_class_from_type(type), value, data, owner, callbacks);
                break;

            case TypeString or TypeClass or TypeObject or TypeArray or TypeGenericInst:
                Store(owner, data, MakeObject(il2cpp_class_from_type(type), value, callbacks));
                break;
        }
    }

    private static BusValue ReadValue(nint type, byte* data, int depth, ref Reading reading)
    {
        if (reading.Budget-- <= 0) return BusValue.Nothing;

        switch (il2cpp_type_get_type(type))
        {
            case TypeBoolean:
                return new IntValue(*data != 0 ? 1 : 0);

            case TypeI1:
                return new IntValue(*(sbyte*)data);

            case TypeU1:
                return new IntValue(*data);

            case TypeI2:
                return new IntValue(*(short*)data);

            case TypeU2 or TypeChar:
                return new IntValue(*(ushort*)data);

            case TypeI4:
                return new IntValue(*(int*)data);

            case TypeU4:
                return new IntValue(*(uint*)data);

            case TypeI8 or TypeU8 or TypeI or TypeU:
                return new IntValue(*(long*)data);

            case TypeR4:
                return new FloatValue(*(float*)data);

            case TypeR8:
                return new FloatValue((float)*(double*)data);

            case TypeValueType or TypeGenericInst when IsValueType(type):
                return ReadStruct(il2cpp_class_from_type(type), data, depth, ref reading);

            case TypeString or TypeClass or TypeObject or TypeArray or TypeGenericInst:
                return ReadObject(*(nint*)data, depth, ref reading);

            default:
                return BusValue.Nothing;
        }
    }

    private static BusValue ReadStruct(nint klass, byte* data, int depth, ref Reading reading)
    {
        if (il2cpp_class_is_enum(klass)) return ReadValue(il2cpp_class_enum_basetype(klass), data, depth, ref reading);
        if (depth >= BusWire.MostDepth) return BusValue.Nothing;

        var slots = SlotsOf(klass);
        var fields = new BusValue[slots.Length];

        for (var i = 0; i < slots.Length; i++) fields[i] = ReadValue(slots[i].Type, data + slots[i].Offset - ObjectHeader, depth + 1, ref reading);

        return new FieldsValue(fields);
    }

    private static BusValue ReadObject(nint obj, int depth, ref Reading reading)
    {
        if (obj == 0) return BusValue.Nothing;

        var klass = il2cpp_object_get_class(obj);
        var shape = ShapeOf(klass);

        if (shape is not (Shape.Text or Shape.Boxed or Shape.Callback) && depth >= BusWire.MostDepth) return BusValue.Nothing;

        return shape switch
        {
            Shape.Text => new TextValue(ReadString(obj) ?? ""),
            Shape.Boxed => ReadValue(il2cpp_class_get_type(klass), (byte*)(obj + ObjectHeader), depth, ref reading),
            Shape.Callback => reading.Callbacks?.Invoke(obj) ?? BusValue.Nothing,
            Shape.Array => ReadItems(obj, (int)Math.Min(il2cpp_array_length(obj), MostItems), depth, ref reading),
            Shape.List => ReadList(obj, klass, depth, ref reading),
            Shape.Dictionary => ReadDictionary(obj, klass, depth, ref reading),
            Shape.Data => ReadData(obj, klass, depth, ref reading),
            Shape.Skipped => BusValue.Nothing,
            _ => throw new ArgumentOutOfRangeException(nameof(obj), shape, "an object shape with no reader"),
        };
    }

    private static BusValue ReadItems(nint array, int count, int depth, ref Reading reading)
    {
        var arrayClass = il2cpp_object_get_class(array);
        var elementType = il2cpp_class_get_type(il2cpp_class_get_element_class(arrayClass));
        var size = il2cpp_array_element_size(arrayClass);
        var start = (byte*)(array + ArrayData);
        var items = new BusValue[count];

        for (var i = 0; i < count; i++) items[i] = ReadValue(elementType, start + i * size, depth + 1, ref reading);

        return new ItemsValue(items);
    }

    private static BusValue ReadList(nint list, nint klass, int depth, ref Reading reading)
    {
        var layout = ListLayoutOf(klass);
        var items = *(nint*)(list + layout.Items);
        var size = *(int*)(list + layout.Size);

        if (items == 0) return new ItemsValue(Array.Empty<BusValue>());

        var count = Math.Min(Math.Min(size, (int)il2cpp_array_length(items)), MostItems);

        return ReadItems(items, Math.Max(count, 0), depth, ref reading);
    }

    private static BusValue ReadDictionary(nint dictionary, nint klass, int depth, ref Reading reading)
    {
        var layout = ListLayoutOf(klass);
        var entries = *(nint*)(dictionary + layout.Items);
        var count = *(int*)(dictionary + layout.Size);

        if (entries == 0) return new PairsValue(Array.Empty<BusPair>());

        var entry = EntryLayoutOf(il2cpp_object_get_class(entries));
        var start = (byte*)(entries + ArrayData);
        var used = Math.Min(count, (int)il2cpp_array_length(entries));
        var pairs = new List<BusPair>(Math.Min(Math.Max(used, 0), MostItems));

        for (var i = 0; i < used && pairs.Count < MostItems; i++)
        {
            var at = start + i * entry.Size;

            // A removed entry keeps its slot with a hash code of -1 until the dictionary reuses it.
            if (*(int*)at < 0) continue;

            var key = ReadValue(entry.KeyType, at + entry.Key, depth + 1, ref reading);
            var value = ReadValue(entry.ValueType, at + entry.Value, depth + 1, ref reading);

            pairs.Add(new BusPair(key, value));
        }

        return new PairsValue(pairs);
    }

    private static BusValue ReadData(nint obj, nint klass, int depth, ref Reading reading)
    {
        var slots = SlotsOf(klass);
        var fields = new BusValue[slots.Length];

        for (var i = 0; i < slots.Length; i++) fields[i] = ReadValue(slots[i].Type, (byte*)(obj + slots[i].Offset), depth + 1, ref reading);

        return new FieldsValue(fields);
    }

    private static void WriteStruct(nint klass, BusValue value, byte* data, nint owner, CallbackMaker? callbacks)
    {
        if (il2cpp_class_is_enum(klass))
        {
            Write(il2cpp_class_enum_basetype(klass), value, data, owner, callbacks);

            return;
        }

        if (value is not FieldsValue fields) return;

        var slots = SlotsOf(klass);

        for (var i = 0; i < slots.Length && i < fields.Fields.Count; i++) Write(slots[i].Type, fields.Fields[i], data + slots[i].Offset - ObjectHeader, owner, callbacks);
    }

    /// <summary>A game object of <paramref name="klass"/> holding <paramref name="value"/>, or zero when it can't hold it.</summary>
    private static nint MakeObject(nint klass, BusValue value, CallbackMaker? callbacks)
    {
        if (value is NullValue) return 0;

        return (ShapeOf(klass), value) switch
        {
            (Shape.Text, TextValue text) => NewString(text.Value),
            (Shape.Callback, CallbackValue callback) => callbacks?.Invoke(klass, callback) ?? 0,
            (Shape.Array, ItemsValue items) => MakeArray(klass, items.Items, callbacks),
            (Shape.List, ItemsValue items) => MakeList(klass, items.Items, callbacks),
            (Shape.Dictionary, PairsValue pairs) => MakeDictionary(klass, pairs.Pairs, callbacks),
            (Shape.Data, FieldsValue fields) => MakeData(klass, fields.Fields, callbacks),
            _ => 0,
        };
    }

    private static nint MakeArray(nint arrayClass, IReadOnlyList<BusValue> items, CallbackMaker? callbacks)
    {
        var array = il2cpp_array_new(il2cpp_class_get_element_class(arrayClass), (nuint)Math.Min(items.Count, MostItems));

        return FillArray(array, items, callbacks);
    }

    private static nint FillArray(nint array, IReadOnlyList<BusValue> items, CallbackMaker? callbacks)
    {
        var arrayClass = il2cpp_object_get_class(array);
        var elementType = il2cpp_class_get_type(il2cpp_class_get_element_class(arrayClass));
        var size = il2cpp_array_element_size(arrayClass);
        var start = (byte*)(array + ArrayData);
        var count = (int)il2cpp_array_length(array);

        for (var i = 0; i < count; i++) Write(elementType, items[i], start + i * size, array, callbacks);

        return array;
    }

    private static nint MakeList(nint klass, IReadOnlyList<BusValue> items, CallbackMaker? callbacks)
    {
        var layout = ListLayoutOf(klass);
        var itemsType = FieldType(klass, "_items");
        var list = il2cpp_object_new(klass);
        var count = Math.Min(items.Count, MostItems);
        var array = FillArray(il2cpp_array_new(il2cpp_class_get_element_class(il2cpp_class_from_type(itemsType)), (nuint)count), items, callbacks);

        Store(list, (byte*)(list + layout.Items), array);
        *(int*)(list + layout.Size) = count;

        return list;
    }

    /// <summary>Makes the dictionary through its own Add, so its buckets match the hash codes on this copy.</summary>
    private static nint MakeDictionary(nint klass, IReadOnlyList<BusPair> pairs, CallbackMaker? callbacks)
    {
        var add = AddMethodOf(klass);
        var dictionary = il2cpp_object_new(klass);

        if (add == 0) return dictionary;

        var keyType = il2cpp_method_get_param(add, 0);
        var valueType = il2cpp_method_get_param(add, 1);
        var keyBytes = StorageOf(keyType);
        var pairBytes = keyBytes + StorageOf(valueType);
        var storage = stackalloc byte[pairBytes];
        var args = stackalloc void*[2];

        for (var i = 0; i < pairs.Count && i < MostItems; i++)
        {
            new Span<byte>(storage, pairBytes).Clear();
            Write(keyType, pairs[i].Key, storage, 0, callbacks);
            Write(valueType, pairs[i].Value, storage + keyBytes, 0, callbacks);

            // A key that came across as null or twice would make Add throw; skip it rather than lose the rest.
            if (!IsValueType(keyType) && *(nint*)storage == 0) continue;

            args[0] = Argument(keyType, storage);
            args[1] = Argument(valueType, storage + keyBytes);
            Invoke(add, dictionary, args);
        }

        return dictionary;
    }

    private static nint MakeData(nint klass, IReadOnlyList<BusValue> fields, CallbackMaker? callbacks)
    {
        if ((il2cpp_class_get_flags(klass) & (ClassAbstract | ClassInterface)) != 0) return 0;

        var obj = il2cpp_object_new(klass);
        var slots = SlotsOf(klass);

        for (var i = 0; i < slots.Length && i < fields.Count; i++) Write(slots[i].Type, fields[i], (byte*)(obj + slots[i].Offset), obj, callbacks);

        return obj;
    }

    private static void Store(nint owner, byte* data, nint value)
    {
        if (owner == 0) *(nint*)data = value;
        else SetReference(owner, (nint*)data, value);
    }

    private static long WholeNumber(BusValue value) => value switch
    {
        IntValue number => number.Value,
        FloatValue number => (long)number.Value,
        _ => 0,
    };

    private static float Fraction(BusValue value) => value switch
    {
        FloatValue number => number.Value,
        IntValue number => number.Value,
        _ => 0,
    };

    /// <summary>
    /// False for a raw pointer, a function pointer or a kind the mod doesn't know. Such a value is held as an empty
    /// pointer and reads as nothing, so check this before tapping a method that takes one.
    /// </summary>
    public static bool CanPass(nint type) => HoldingOf(type) != ValueHolding.Refused;

    private static bool IsValueType(nint type) => HoldingOf(type) == ValueHolding.Inline;

    private static ValueHolding HoldingOf(nint type)
    {
        var kind = il2cpp_type_get_type(type);
        var isValueClass = kind == TypeGenericInst && il2cpp_class_is_valuetype(il2cpp_class_from_type(type));

        return TypeKinds.HoldingOf(kind, il2cpp_type_is_byref(type), isValueClass);
    }

    private static int ValueSize(nint klass)
    {
        uint align = 0;

        return il2cpp_class_value_size(klass, ref align);
    }

    private static Shape ShapeOf(nint klass)
    {
        if (Shapes.TryGetValue(klass, out var known)) return known;

        var shape = FindShape(klass);

        Shapes[klass] = shape;

        return shape;
    }

    private static Shape FindShape(nint klass)
    {
        var type = il2cpp_type_get_type(il2cpp_class_get_type(klass));

        if (type == TypeString) return Shape.Text;
        if (type == TypeArray) return Shape.Array;
        if (il2cpp_class_is_valuetype(klass)) return Shape.Boxed;
        if (il2cpp_class_is_subclass_of(klass, Il2CppClassPointerStore<Il2CppSystem.Delegate>.NativeClassPtr, false)) return Shape.Callback;
        if (il2cpp_class_is_subclass_of(klass, Il2CppClassPointerStore<UnityEngine.Object>.NativeClassPtr, false)) return Shape.Skipped;

        var space = Text(il2cpp_class_get_namespace(Outermost(klass)));
        var name = Text(il2cpp_class_get_name(klass));

        if (space == "System.Collections.Generic" && name == "List`1") return Shape.List;
        if (space == "System.Collections.Generic" && name == "Dictionary`2") return Shape.Dictionary;
        if (space == "System" || space.StartsWith("System.", StringComparison.Ordinal) || space.StartsWith("Unity", StringComparison.Ordinal)) return Shape.Skipped;

        return Shape.Data;
    }

    /// <summary>A class's instance fields, its parents' first, in the order the runtime lists them.</summary>
    private static Slot[] SlotsOf(nint klass)
    {
        if (Fields.TryGetValue(klass, out var known)) return known;

        var chain = new List<nint>();

        for (var current = klass; current != 0; current = il2cpp_class_get_parent(current)) chain.Add(current);

        var slots = new List<Slot>();

        for (var i = chain.Count - 1; i >= 0; i--) AddInstanceFields(chain[i], slots);

        var found = slots.ToArray();

        Fields[klass] = found;

        return found;
    }

    private static void AddInstanceFields(nint klass, List<Slot> slots)
    {
        nint iter = 0;

        for (var field = il2cpp_class_get_fields(klass, ref iter); field != 0; field = il2cpp_class_get_fields(klass, ref iter))
        {
            if ((il2cpp_field_get_flags(field) & (FieldStatic | FieldLiteral)) != 0) continue;

            slots.Add(new Slot(il2cpp_field_get_type(field), (int)il2cpp_field_get_offset(field)));
        }
    }

    /// <summary>Where a list keeps its array and count; a dictionary keeps its entries and count the same way.</summary>
    private static ListLayout ListLayoutOf(nint klass)
    {
        if (Lists.TryGetValue(klass, out var known)) return known;

        var isList = ShapeOf(klass) == Shape.List;
        var layout = new ListLayout(FieldOffset(klass, isList ? "_items" : "_entries"), FieldOffset(klass, isList ? "_size" : "_count"));

        Lists[klass] = layout;

        return layout;
    }

    private static EntryLayout EntryLayoutOf(nint entriesClass)
    {
        if (Entries.TryGetValue(entriesClass, out var known)) return known;

        var entry = il2cpp_class_get_element_class(entriesClass);
        var layout = new EntryLayout(
            FieldType(entry, "key"),
            FieldOffset(entry, "key") - ObjectHeader,
            FieldType(entry, "value"),
            FieldOffset(entry, "value") - ObjectHeader,
            il2cpp_array_element_size(entriesClass));

        Entries[entriesClass] = layout;

        return layout;
    }

    private static nint AddMethodOf(nint klass)
    {
        if (AddMethods.TryGetValue(klass, out var known)) return known;

        var add = il2cpp_class_get_method_from_name(klass, "Add", 2);

        AddMethods[klass] = add;

        return add;
    }

    private static int FieldOffset(nint klass, string name) => (int)il2cpp_field_get_offset(FieldOf(klass, name));

    private static nint FieldType(nint klass, string name) => il2cpp_field_get_type(FieldOf(klass, name));

    private static nint FieldOf(nint klass, string name)
    {
        var field = il2cpp_class_get_field_from_name(klass, name);

        return field != 0 ? field : throw new MissingFieldException(ClassName(klass), name);
    }
}

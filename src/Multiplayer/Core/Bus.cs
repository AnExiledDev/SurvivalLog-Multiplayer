using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// One argument of a game event, in a shape both copies of the game can read. Both copies run the same game build, so
/// each side reads a value with the types its own game expects there.
/// </summary>
public abstract record BusValue
{
    public static readonly BusValue Nothing = new NullValue();
}

/// <summary>Any whole number: an int, a long, an enum or a bool.</summary>
public sealed record IntValue(long Value) : BusValue;

public sealed record FloatValue(float Value) : BusValue;

public sealed record TextValue(string Value) : BusValue;

/// <summary>Null, or something that can't be sent, like a Unity object.</summary>
public sealed record NullValue : BusValue;

/// <summary>A struct or a class, as its fields in the order the game declares them.</summary>
public sealed record FieldsValue(IReadOnlyList<BusValue> Fields) : BusValue;

/// <summary>A list or an array.</summary>
public sealed record ItemsValue(IReadOnlyList<BusValue> Items) : BusValue;

/// <summary>A dictionary, as its keys and values in order.</summary>
public sealed record PairsValue(IReadOnlyList<BusPair> Pairs) : BusValue;

public readonly record struct BusPair(BusValue Key, BusValue Value);

/// <summary>
/// A callback a friend's screen passed along with what it asked for. The host's game answers it with a
/// <see cref="BusReply"/> carrying this token, and the friend's copy calls the callback with the answer.
/// </summary>
public sealed record CallbackValue(int Token) : BusValue;

/// <summary>Which listeners a game event goes to on a friend's copy.</summary>
public enum BusSide : byte
{
    /// <summary>The screens and the menus.</summary>
    Screen = 1,

    /// <summary>What draws the world: the camera, lights and effects.</summary>
    Show = 2,
}

/// <summary>
/// One game event for a friend's copy. <paramref name="Entity"/> is zero for an event every listener of the key hears,
/// or the agent the one listener signed up for.
/// </summary>
public sealed record BusEvent(BusSide Side, int Key, long Entity, IReadOnlyList<BusValue> Args);

/// <summary>
/// Something a friend's screen told the game, for the host's game to run for the friend's character.
/// <paramref name="Listener"/> names the game method that heard it on the friend's copy, so the host runs that one.
/// </summary>
public sealed record BusCall(int Key, long Entity, string Listener, IReadOnlyList<BusValue> Args);

/// <summary>How bus values are written, read, sized and given the other copy's agent ids.</summary>
public static class BusWire
{
    /// <summary>Values nest at most this deep; deeper ones are sent as null.</summary>
    public const int MostDepth = 8;

    /// <summary>Agent ids carry their kind above the low 32 bits, so a smaller number is never one.</summary>
    public const long FirstAgentId = 1L << 32;

    private const byte NullTag = 0;
    private const byte IntTag = 1;
    private const byte FloatTag = 2;
    private const byte TextTag = 3;
    private const byte FieldsTag = 4;
    private const byte ItemsTag = 5;
    private const byte PairsTag = 6;
    private const byte CallbackTag = 7;

    private const int LeastValueBytes = 1;
    private const int LeastPairBytes = 2;

    public static void WriteArgs(WireWriter wire, IReadOnlyList<BusValue> args)
    {
        wire.VarUInt((ulong)args.Count);

        foreach (var arg in args) Write(wire, arg, 0);
    }

    public static IReadOnlyList<BusValue> ReadArgs(WireReader wire) => ReadList(wire, 0);

    /// <summary>The values as text that is the same for equal values, to look them up and to tell when they changed.</summary>
    public static string Fingerprint(IReadOnlyList<BusValue> values)
    {
        var wire = new WireWriter();
        WriteArgs(wire, values);

        return Convert.ToBase64String(wire.ToArray());
    }

    /// <summary>The values for a log line: numbers as numbers, anything bigger by its kind.</summary>
    public static string Text(IReadOnlyList<BusValue> values) => string.Join(", ", values.Select(TextOf));

    private static string TextOf(BusValue value) => value switch
    {
        IntValue number => number.Value.ToString(CultureInfo.InvariantCulture),
        FloatValue number => number.Value.ToString(CultureInfo.InvariantCulture),
        TextValue text => $"\"{text.Value}\"",
        NullValue => "null",
        _ => value.GetType().Name,
    };

    public static void Write(WireWriter wire, BusValue value, int depth)
    {
        if (depth >= MostDepth && value is FieldsValue or ItemsValue or PairsValue)
        {
            wire.Byte(NullTag);
            return;
        }

        switch (value)
        {
            case IntValue number:
                wire.Byte(IntTag);
                wire.VarInt(number.Value);
                break;

            case FloatValue number:
                wire.Byte(FloatTag);
                wire.Float(number.Value);
                break;

            case TextValue text:
                wire.Byte(TextTag);
                wire.String(text.Value);
                break;

            case NullValue:
                wire.Byte(NullTag);
                break;

            case FieldsValue fields:
                wire.Byte(FieldsTag);
                WriteList(wire, fields.Fields, depth);
                break;

            case ItemsValue items:
                wire.Byte(ItemsTag);
                WriteList(wire, items.Items, depth);
                break;

            case PairsValue pairs:
                wire.Byte(PairsTag);
                WritePairs(wire, pairs.Pairs, depth);
                break;

            case CallbackValue callback:
                wire.Byte(CallbackTag);
                wire.VarInt(callback.Token);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "a bus value with no way to send it");
        }
    }

    public static BusValue Read(WireReader wire, int depth)
    {
        var tag = wire.Byte();

        return tag switch
        {
            NullTag => BusValue.Nothing,
            IntTag => new IntValue(wire.VarInt()),
            FloatTag => new FloatValue(wire.Float()),
            TextTag => new TextValue(wire.String()),
            FieldsTag => new FieldsValue(ReadList(wire, Inside(depth))),
            ItemsTag => new ItemsValue(ReadList(wire, Inside(depth))),
            PairsTag => new PairsValue(ReadPairs(wire, Inside(depth))),
            CallbackTag => new CallbackValue(wire.Int()),
            _ => throw new WireException($"unknown bus value {tag}"),
        };
    }

    /// <summary>The depth of a container's contents. The writer never sends a container this deep, so one means broken data.</summary>
    private static int Inside(int depth) =>
        depth < MostDepth ? depth + 1 : throw new WireException($"bus values nest more than {MostDepth} deep");

    /// <summary>About how many bytes a value takes once written, never less, so batches can be split before they get too big.</summary>
    public static int SizeOf(BusValue value) => value switch
    {
        IntValue => 11,
        FloatValue => 5,
        TextValue text => 6 + text.Value.Length * 3,
        NullValue => 1,
        FieldsValue fields => 6 + SizeOf(fields.Fields),
        ItemsValue items => 6 + SizeOf(items.Items),
        PairsValue pairs => 6 + SizeOf(pairs.Pairs),
        CallbackValue => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "a bus value with no size"),
    };

    public static int SizeOf(IReadOnlyList<BusValue> values)
    {
        var size = 0;

        foreach (var value in values) size += SizeOf(value);

        return size;
    }

    /// <summary>
    /// Gives every agent id in <paramref name="value"/> the other copy's id for the same agent. <paramref name="other"/>
    /// returns null for a number that isn't a known agent, which stays as it is. Returns the same value when nothing changed.
    /// </summary>
    public static BusValue Translate(BusValue value, Func<long, long?> other) => value switch
    {
        IntValue { Value: >= FirstAgentId } id when other(id.Value) is { } changed => new IntValue(changed),
        FieldsValue fields when Translate(fields.Fields, other) is var changed && !ReferenceEquals(changed, fields.Fields) => new FieldsValue(changed),
        ItemsValue items when Translate(items.Items, other) is var changed && !ReferenceEquals(changed, items.Items) => new ItemsValue(changed),
        PairsValue pairs when TranslatePairs(pairs.Pairs, other) is var changed && !ReferenceEquals(changed, pairs.Pairs) => new PairsValue(changed),
        _ => value,
    };

    public static IReadOnlyList<BusValue> Translate(IReadOnlyList<BusValue> values, Func<long, long?> other)
    {
        BusValue[]? changed = null;

        for (var i = 0; i < values.Count; i++)
        {
            var value = Translate(values[i], other);

            if (ReferenceEquals(value, values[i])) continue;

            changed ??= Copy(values);
            changed[i] = value;
        }

        return changed ?? values;
    }

    private static IReadOnlyList<BusPair> TranslatePairs(IReadOnlyList<BusPair> pairs, Func<long, long?> other)
    {
        BusPair[]? changed = null;

        for (var i = 0; i < pairs.Count; i++)
        {
            var key = Translate(pairs[i].Key, other);
            var value = Translate(pairs[i].Value, other);

            if (ReferenceEquals(key, pairs[i].Key) && ReferenceEquals(value, pairs[i].Value)) continue;

            changed ??= Copy(pairs);
            changed[i] = new BusPair(key, value);
        }

        return changed ?? pairs;
    }

    private static T[] Copy<T>(IReadOnlyList<T> values)
    {
        var copy = new T[values.Count];

        for (var i = 0; i < copy.Length; i++) copy[i] = values[i];

        return copy;
    }

    private static int SizeOf(IReadOnlyList<BusPair> pairs)
    {
        var size = 0;

        foreach (var pair in pairs) size += SizeOf(pair.Key) + SizeOf(pair.Value);

        return size;
    }

    private static void WriteList(WireWriter wire, IReadOnlyList<BusValue> values, int depth)
    {
        wire.VarUInt((ulong)values.Count);

        foreach (var value in values) Write(wire, value, depth + 1);
    }

    private static IReadOnlyList<BusValue> ReadList(WireReader wire, int depth)
    {
        var count = wire.Items(LeastValueBytes);

        if (count == 0) return Array.Empty<BusValue>();

        var values = new BusValue[count];

        for (var i = 0; i < count; i++) values[i] = Read(wire, depth);

        return values;
    }

    private static void WritePairs(WireWriter wire, IReadOnlyList<BusPair> pairs, int depth)
    {
        wire.VarUInt((ulong)pairs.Count);

        foreach (var pair in pairs)
        {
            Write(wire, pair.Key, depth + 1);
            Write(wire, pair.Value, depth + 1);
        }
    }

    private static IReadOnlyList<BusPair> ReadPairs(WireReader wire, int depth)
    {
        var count = wire.Items(LeastPairBytes);
        var pairs = new BusPair[count];

        for (var i = 0; i < count; i++) pairs[i] = new BusPair(Read(wire, depth), Read(wire, depth));

        return pairs;
    }
}

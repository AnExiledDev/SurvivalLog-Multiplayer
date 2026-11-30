using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Gives bus values the other copy's agent ids. The host and a friend number the agents each copy made apart, so a
/// friend's copy swaps the ids in every event it hears and every call it sends.
/// </summary>
public static class BusIds
{
    /// <summary>
    /// <paramref name="id"/> as the other copy knows it. Zero, a number too small to be an agent id, and an id
    /// <paramref name="swap"/> doesn't know all stay as they are.
    /// </summary>
    public static long Swap(long id, Func<long, long?> swap) => id >= BusWire.FirstAgentId && swap(id) is { } other ? other : id;

    /// <summary>
    /// The agent an entity's listener signed up for, as the other copy knows it, or null when <paramref name="swap"/>
    /// doesn't know it: the other copy may have a different agent with that number. Zero, for every listener of a key,
    /// stays zero.
    /// </summary>
    public static long? Entity(long id, Func<long, long?> swap) => id < BusWire.FirstAgentId ? id : swap(id);

    /// <summary>
    /// True for a bag size from the host for an agent this copy can't match. Its number may be another agent's here,
    /// whose bag would then show the wrong size. This copy gives its screens the size of every bag it makes.
    /// </summary>
    public static bool IsBagSizeForUnknownAgent(BusEvent shown, Func<long, long?> swap) =>
        shown.Key == BusKeys.SetItemBag && shown.Args.Count > 0 && shown.Args[0] is IntValue { Value: >= BusWire.FirstAgentId } owner &&
        swap(owner.Value) == null;

    /// <summary><paramref name="value"/> with its agent ids swapped, or the same value when none changed.</summary>
    public static BusValue Swap(BusValue value, Func<long, long?> swap)
    {
        switch (value)
        {
            case IntValue number:
                var id = Swap(number.Value, swap);

                return id == number.Value ? number : new IntValue(id);

            case FieldsValue fields:
                var swappedFields = Swap(fields.Fields, swap);

                return ReferenceEquals(swappedFields, fields.Fields) ? fields : new FieldsValue(swappedFields);

            case ItemsValue items:
                var swappedItems = Swap(items.Items, swap);

                return ReferenceEquals(swappedItems, items.Items) ? items : new ItemsValue(swappedItems);

            case PairsValue pairs:
                var swappedPairs = Swap(pairs.Pairs, swap);

                return ReferenceEquals(swappedPairs, pairs.Pairs) ? pairs : new PairsValue(swappedPairs);

            case FloatValue or DoubleValue or TextValue or NullValue or CallbackValue:
                return value;

            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "a bus value with no swap");
        }
    }

    /// <summary><paramref name="values"/> with their agent ids swapped, or the same list when none changed.</summary>
    public static IReadOnlyList<BusValue> Swap(IReadOnlyList<BusValue> values, Func<long, long?> swap)
    {
        BusValue[]? swapped = null;

        for (var i = 0; i < values.Count; i++)
        {
            var value = Swap(values[i], swap);

            if (swapped == null && ReferenceEquals(value, values[i])) continue;

            swapped ??= Copy(values);
            swapped[i] = value;
        }

        return swapped ?? values;
    }

    private static IReadOnlyList<BusPair> Swap(IReadOnlyList<BusPair> pairs, Func<long, long?> swap)
    {
        BusPair[]? swapped = null;

        for (var i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            var key = Swap(pair.Key, swap);
            var value = Swap(pair.Value, swap);

            if (swapped == null && ReferenceEquals(key, pair.Key) && ReferenceEquals(value, pair.Value)) continue;

            swapped ??= Copy(pairs);
            swapped[i] = new BusPair(key, value);
        }

        return swapped ?? pairs;
    }

    /// <summary>A copy of the list, to change.</summary>
    private static T[] Copy<T>(IReadOnlyList<T> list)
    {
        var copy = new T[list.Count];

        for (var i = 0; i < list.Count; i++) copy[i] = list[i];

        return copy;
    }
}

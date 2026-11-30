using System.Globalization;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class BusTests
{
    private const long Agent = BusWire.FirstAgentId + 42;

    /// <summary>One of every kind of value, with the edge cases each one has.</summary>
    public static readonly BusValue[] EveryValue =
    {
        new IntValue(0),
        new IntValue(-1),
        new IntValue(long.MaxValue),
        new IntValue(long.MinValue),
        new FloatValue(-2.5f),
        new DoubleValue(0.1),
        new DoubleValue(-1e300),
        new TextValue(""),
        new TextValue("水 and \U0001F642"),
        BusValue.Nothing,
        new FieldsValue(new BusValue[] { new IntValue(3), new TextValue("x") }),
        new ItemsValue(Array.Empty<BusValue>()),
        new ItemsValue(new BusValue[] { new ItemsValue(new BusValue[] { new IntValue(1) }) }),
        new PairsValue(new[] { new BusPair(new IntValue(4), new TextValue("four")), new BusPair(new TextValue("k"), BusValue.Nothing) }),
        new PairsValue(Array.Empty<BusPair>()),
        new CallbackValue(int.MaxValue),
    };

    public static string Describe(BusValue value) => value switch
    {
        IntValue number => $"i{number.Value}",
        FloatValue number => $"f{number.Value.ToString("R", CultureInfo.InvariantCulture)}",
        DoubleValue number => $"d{number.Value.ToString("R", CultureInfo.InvariantCulture)}",
        TextValue text => $"'{text.Value}'",
        NullValue => "null",
        FieldsValue fields => $"{{{Describe(fields.Fields)}}}",
        ItemsValue items => $"[{Describe(items.Items)}]",
        PairsValue pairs => $"<{string.Join(",", pairs.Pairs.Select(pair => Describe(pair.Key) + ":" + Describe(pair.Value)))}>",
        CallbackValue callback => $"callback{callback.Token}",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "a bus value the tests can't describe"),
    };

    public static string Describe(IReadOnlyList<BusValue> values) => string.Join(",", values.Select(Describe));

    public static string Describe(BusEvent shown) => $"{shown.Side} {shown.Key} {shown.Entity} ({Describe(shown.Args)})";

    public static string Describe(BusCall call) => $"{call.Key} {call.Entity} {call.Listener} ({Describe(call.Args)})";

    private static byte[] Encode(IReadOnlyList<BusValue> args)
    {
        var wire = new WireWriter();
        BusWire.WriteArgs(wire, args);

        return wire.ToArray();
    }

    private static IReadOnlyList<BusValue> Decode(byte[] bytes) => BusWire.ReadArgs(new WireReader(bytes));

    private static BusValue Nest(int levels, BusValue inner)
    {
        var value = inner;

        for (var i = 0; i < levels; i++) value = new ItemsValue(new[] { value });

        return value;
    }

    private static long? OtherCopy(long id) => id == Agent ? Agent + 1000 : null;

    [Fact]
    public void Every_kind_of_value_arrives_as_it_was_sent()
    {
        var back = Decode(Encode(EveryValue));

        Assert.Equal(Describe(EveryValue), Describe(back));
    }

    [Fact]
    public void A_double_arrives_exactly_where_a_float_would_round_it()
    {
        // 0.1 as a float is 0.100000001490116..., and 1e300 doesn't fit a float at all.
        var sent = new BusValue[] { new DoubleValue(0.1), new DoubleValue(1e300), new DoubleValue(123456789.123456789) };

        var back = Decode(Encode(sent));

        Assert.Equal(0.1, BusNumbers.Fraction(back[0]));
        Assert.Equal(1e300, BusNumbers.Fraction(back[1]));
        Assert.Equal(123456789.123456789, BusNumbers.Fraction(back[2]));
        Assert.NotEqual(0.1, (double)(float)0.1);
    }

    [Fact]
    public void A_float_sent_by_an_older_copy_still_reads_as_its_number()
    {
        // What a copy from before doubles had their own kind sends for a double field: tag 2, then the float.
        var wire = new WireWriter();
        wire.VarUInt(1);
        wire.Byte(2);
        wire.Float(2.5f);

        var back = Assert.Single(Decode(wire.ToArray()));

        Assert.Equal(2.5, BusNumbers.Fraction(back));
        Assert.Equal(2, BusNumbers.Whole(back));
    }

    [Fact]
    public void Numbers_convert_to_what_the_field_wants()
    {
        Assert.Equal(-3, BusNumbers.Whole(new DoubleValue(-3.9)));
        Assert.Equal(7, BusNumbers.Whole(new IntValue(7)));
        Assert.Equal(7.0, BusNumbers.Fraction(new IntValue(7)));
        Assert.Equal(0, BusNumbers.Whole(new TextValue("7")));
        Assert.Equal(0.0, BusNumbers.Fraction(BusValue.Nothing));
    }

    [Fact]
    public void Values_nested_too_deep_arrive_as_null_and_the_rest_still_arrives()
    {
        var args = new[] { Nest(BusWire.MostDepth + 2, new IntValue(1)), new IntValue(9) };

        var back = Decode(Encode(args));

        Assert.Equal(Describe(new[] { Nest(BusWire.MostDepth, BusValue.Nothing), new IntValue(9) }), Describe(back));
    }

    [Fact]
    public void Values_nested_just_under_the_limit_arrive_whole()
    {
        var args = new[] { Nest(BusWire.MostDepth, new IntValue(1)) };

        Assert.Equal(Describe(args), Describe(Decode(Encode(args))));
    }

    [Fact]
    public void Broken_data_nested_deeper_than_any_sender_writes_is_refused()
    {
        var wire = new WireWriter();
        wire.VarUInt(1);

        for (var i = 0; i <= BusWire.MostDepth; i++)
        {
            wire.Byte(5);
            wire.VarUInt(1);
        }

        wire.Byte(0);

        Assert.Throws<WireException>(() => Decode(wire.ToArray()));
    }

    [Fact]
    public void An_unknown_kind_of_value_is_refused()
    {
        Assert.Throws<WireException>(() => Decode(new byte[] { 1, 99 }));
    }

    /// <summary>
    /// A friend's bytes that say <paramref name="count"/> values follow, inside <paramref name="prefix"/>, then a megabyte of
    /// a kind no value has, so reading stops at the first one.
    /// </summary>
    private static byte[] CountThatLies(byte[] prefix, ulong count)
    {
        var wire = new WireWriter();

        foreach (var b in prefix) wire.Byte(b);

        wire.VarUInt(count);

        for (var i = 0; i < 1_000_000; i++) wire.Byte(0xFF);

        return wire.ToArray();
    }

    /// <summary>What reading <paramref name="bytes"/> made, in bytes. A first read runs before, so one time setup isn't counted.</summary>
    private static long BytesMadeReading(byte[] bytes)
    {
        Assert.Throws<WireException>(() => Decode(new byte[] { 1, 99 }));

        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Throws<WireException>(() => Decode(bytes));

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void A_count_that_lies_about_its_values_makes_only_a_small_list()
    {
        // Before the fix this made an 8 MB array for values that never came.
        var made = BytesMadeReading(CountThatLies(Array.Empty<byte>(), 1_000_000));

        Assert.True(made < 64 * 1024, $"reading made {made} bytes");
    }

    [Fact]
    public void A_count_that_lies_about_its_dictionary_makes_only_a_small_list()
    {
        // One argument, a dictionary, that says it holds half a million pairs.
        var made = BytesMadeReading(CountThatLies(new byte[] { 1, 6 }, 500_000));

        Assert.True(made < 64 * 1024, $"reading made {made} bytes");
    }

    [Fact]
    public void Values_cut_short_are_refused()
    {
        var bytes = Encode(EveryValue);

        for (var length = 1; length < bytes.Length; length++)
        {
            var cut = bytes.AsSpan(0, length).ToArray();

            Assert.Throws<WireException>(() => Decode(cut));
        }
    }

    [Fact]
    public void A_values_size_is_never_less_than_what_it_takes_to_send()
    {
        var values = EveryValue.Append(new TextValue(new string('水', 300))).Append(Nest(12, new TextValue("deep")));

        foreach (var value in values)
        {
            var wire = new WireWriter();
            BusWire.Write(wire, value, 0);

            Assert.True(BusWire.SizeOf(value) >= wire.ToArray().Length, Describe(value));
        }
    }

    [Fact]
    public void Agent_ids_become_the_other_copys_ids_wherever_they_sit()
    {
        var args = new BusValue[]
        {
            new IntValue(Agent),
            new FieldsValue(new BusValue[] { new TextValue("who"), new IntValue(Agent) }),
            new ItemsValue(new BusValue[] { new ItemsValue(new BusValue[] { new IntValue(Agent) }) }),
            new PairsValue(new[] { new BusPair(new IntValue(Agent), new IntValue(Agent)) }),
        };

        var moved = BusIds.Swap(args, OtherCopy);

        var other = Agent + 1000;
        Assert.Equal($"i{other},{{'who',i{other}}},[[i{other}]],<i{other}:i{other}>", Describe(moved));
    }

    [Fact]
    public void Small_numbers_are_never_taken_for_agent_ids()
    {
        var args = new BusValue[] { new IntValue(5), new IntValue(-5), new IntValue(BusWire.FirstAgentId - 1) };

        var moved = BusIds.Swap(args, id => id + 1);

        Assert.Equal(Describe(args), Describe(moved));
    }

    [Fact]
    public void An_id_the_other_copy_does_not_know_stays_as_it_is()
    {
        var args = new BusValue[] { new IntValue(Agent + 1), new IntValue(Agent) };

        var moved = BusIds.Swap(args, OtherCopy);

        Assert.Equal($"i{Agent + 1},i{Agent + 1000}", Describe(moved));
    }

    [Fact]
    public void Events_with_no_agent_ids_are_not_copied()
    {
        // Most events name no agent, and copying each one every frame would only give the garbage collector work.
        var moved = BusIds.Swap(EveryValue, OtherCopy);

        Assert.Same(EveryValue, moved);
    }
}

using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Anyone who can reach the host can send it bytes before any check, so reading a message must never make far more
/// than the message itself, and a message past any real size is turned away before it is read.
/// </summary>
public class DecodeLimitTests
{
    private const byte OrdersKind = 21;
    private const byte BusEventsKind = 23;
    private const byte StartQueuedKind = 2;

    /// <summary>A message of <paramref name="totalBytes"/>: its kind, a count, then <paramref name="fill"/> to the end.</summary>
    private static byte[] Crafted(byte kind, ulong count, int totalBytes, byte fill)
    {
        var data = new byte[totalBytes];
        var at = 1;

        data[0] = kind;

        while (count >= 0x80)
        {
            data[at++] = (byte)(count | 0x80);
            count >>= 7;
        }

        data[at++] = (byte)count;
        Array.Fill(data, fill, at, totalBytes - at);

        return data;
    }

    /// <summary>What decoding <paramref name="data"/> made, in bytes. A first decode runs before, so one time setup isn't counted.</summary>
    private static long BytesMadeDecoding(byte[] data, out Decoded decoded)
    {
        Protocol.Decode(Crafted(OrdersKind, 1, 3, 0xFF));

        var before = GC.GetAllocatedBytesForCurrentThread();

        decoded = Protocol.Decode(data);

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void A_64_MB_orders_message_is_unreadable_without_making_anything_big()
    {
        var data = Crafted(OrdersKind, 64_000_000, 64 * 1024 * 1024, StartQueuedKind);

        var made = BytesMadeDecoding(data, out var decoded);

        Assert.IsType<Unreadable>(decoded);
        Assert.True(made < 64 * 1024, $"decoding made {made} bytes");
    }

    [Fact]
    public void A_count_that_lies_about_its_orders_makes_only_a_small_list()
    {
        var data = Crafted(OrdersKind, 1_000_000, Protocol.MostBytes, 0xFF);

        var made = BytesMadeDecoding(data, out var decoded);

        Assert.IsType<Unreadable>(decoded);
        Assert.True(made < 64 * 1024, $"decoding made {made} bytes");
    }

    [Fact]
    public void A_count_that_lies_about_its_bus_events_makes_only_a_small_list()
    {
        var data = Crafted(BusEventsKind, 250_000, Protocol.MostBytes, 0xFF);

        var made = BytesMadeDecoding(data, out var decoded);

        Assert.IsType<Unreadable>(decoded);
        Assert.True(made < 64 * 1024, $"decoding made {made} bytes");
    }

    [Fact]
    public void A_message_over_the_size_limit_is_turned_away_before_it_is_read()
    {
        var tooLong = Crafted(OrdersKind, 0, Protocol.MostBytes + 1, 0);

        Assert.Contains("longer", Assert.IsType<Unreadable>(Protocol.Decode(tooLong)).Why);
    }

    [Fact]
    public void A_name_over_the_limit_is_unreadable_and_one_at_it_reads()
    {
        var atLimit = new Hello("0.1.0", "1.1.21271", new string('a', Hello.MostNameChars));
        var overLimit = atLimit with { Name = new string('a', Hello.MostNameChars + 1) };

        Assert.Equal(atLimit, Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(atLimit))).Message);
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(overLimit)));
    }

    [Fact]
    public void A_password_over_the_limit_is_unreadable_and_one_at_it_reads()
    {
        var atLimit = new JoinDetails(new string('p', JoinDetails.MostPasswordChars), Array.Empty<ModEntry>());
        var overLimit = new JoinDetails(new string('p', JoinDetails.MostPasswordChars + 1), Array.Empty<ModEntry>());

        Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(atLimit)));
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(overLimit)));
    }

    [Fact]
    public void More_mods_than_the_limit_are_unreadable_and_the_limit_reads()
    {
        static List<ModEntry> Mods(int count) => Enumerable.Range(0, count).Select(i => new ModEntry($"mod{i}", "Mod", "1.0.0")).ToList();

        Assert.Equal(JoinDetails.MostMods, Assert.IsType<HostMods>(Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(new HostMods(Mods(JoinDetails.MostMods))))).Message).Mods.Count);
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(new HostMods(Mods(JoinDetails.MostMods + 1)))));
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(new JoinDetails("", Mods(JoinDetails.MostMods + 1)))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_mod_id_or_version_over_the_limit_is_unreadable(bool isId)
    {
        var atLimit = new string('v', ModEntry.MostIdChars);
        var overLimit = new string('v', ModEntry.MostIdChars + 1);
        ModEntry Entry(string text) => isId ? new ModEntry(text, "Mod", "1.0.0") : new ModEntry("mod", "Mod", text);

        Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(new JoinDetails("", new[] { Entry(atLimit) }))));
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(new JoinDetails("", new[] { Entry(overLimit) }))));
    }

    [Fact]
    public void A_mod_message_body_over_the_limit_is_unreadable_on_arrival()
    {
        var atLimit = new ModMessage("chat", new byte[ModMessage.MostBodyBytes]);
        var overLimit = new ModMessage("chat", new byte[ModMessage.MostBodyBytes + 1]);

        Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(atLimit)));
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(overLimit)));
    }

    [Fact]
    public void A_mod_message_channel_over_the_limit_is_unreadable()
    {
        var atLimit = new ModMessage(new string('c', ModMessage.MostChannelChars), new byte[1]);
        var overLimit = new ModMessage(new string('c', ModMessage.MostChannelChars + 1), new byte[1]);

        Assert.IsType<Readable>(Protocol.Decode(Protocol.Encode(atLimit)));
        Assert.IsType<Unreadable>(Protocol.Decode(Protocol.Encode(overLimit)));
    }
}

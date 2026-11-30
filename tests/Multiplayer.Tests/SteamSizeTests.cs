using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Steam won't send one message over 512 KB, while the local network takes up to 1 MB. A message that only fits the
/// local network would fail over Steam and leave a hole in what a friend gets. These kinds are capped, so each is
/// checked at its caps, with Chinese text since it takes 3 bytes a character.
/// </summary>
public class SteamSizeTests
{
    private static readonly string Chinese256 = new('\u8054', 256);
    private static readonly string Chinese128 = new('\u8054', 128);
    private static readonly string Ascii128 = new('a', 128);

    private static IReadOnlyList<ModEntry> MostMods() =>
        Enumerable.Range(0, JoinDetails.MostMods).Select(_ => new ModEntry(Ascii128, Chinese128, Ascii128)).ToList();

    private static void FitsSteam(Message message)
    {
        var bytes = Protocol.Encode(message).Length;

        Assert.True(bytes <= SteamSize.MostMessageBytes, $"{message.GetType().Name} is {bytes} bytes");
    }

    [Fact]
    public void A_mod_message_at_its_limits_fits()
    {
        FitsSteam(new ModMessage(new string('\u8054', ModMessage.MostChannelChars), new byte[ModMessage.MostBodyBytes]));
    }

    [Fact]
    public void A_piece_of_the_save_fits()
    {
        FitsSteam(new SaveChunk(0, new byte[Joining.ChunkBytes]));
    }

    [Fact]
    public void A_hello_with_the_longest_name_fits()
    {
        FitsSteam(new Hello("0.12.3", "1.1.22055", new string('\u8054', Hello.MostNameChars)));
    }

    [Fact]
    public void A_join_with_the_longest_password_and_most_mods_fits()
    {
        FitsSteam(new JoinDetails(new string('\u8054', JoinDetails.MostPasswordChars), MostMods()));
    }

    [Fact]
    public void The_host_mod_list_at_its_most_fits()
    {
        FitsSteam(new HostMods(MostMods()));
    }

    [Fact]
    public void Screen_events_are_split_into_batches_that_fit()
    {
        var batches = new BusBatches<BusEvent>(BusBatches<BusEvent>.SizeOfEvent);
        var sent = new List<IReadOnlyList<BusEvent>>();

        for (var i = 0; i < 2000; i++) batches.Add(new BusEvent(BusSide.Screen, i, i, new BusValue[] { new TextValue(Chinese256) }));

        batches.Send(sent.Add);

        Assert.True(sent.Count > 1);
        Assert.All(sent, batch => FitsSteam(new BusEvents(batch)));
    }
}

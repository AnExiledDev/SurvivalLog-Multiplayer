using System.Text;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ShortTextTests
{
    private const string Smile = "\U0001F600";

    // A Steam name with an emoji across the 32nd char. The host reads the cut name back from the wire and the friend
    // finds their own row by comparing names, so the cut name must come back from the wire unchanged.
    [Fact]
    public void A_cut_through_an_emoji_drops_the_emoji_so_the_name_survives_the_wire()
    {
        var name = new string('a', 31) + Smile + "b";

        var cut = ShortText.Cut(name, 32);

        Assert.Equal(new string('a', 31), cut);
        Assert.Equal(cut, Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(cut)));
    }

    [Fact]
    public void An_emoji_that_fits_before_the_cut_is_kept()
    {
        var name = new string('a', 30) + Smile + "bcd";

        Assert.Equal(new string('a', 30) + Smile, ShortText.Cut(name, 32));
    }

    [Fact]
    public void A_short_name_is_left_alone()
    {
        Assert.Equal("Ann" + Smile, ShortText.Cut("Ann" + Smile, 32));
    }
}

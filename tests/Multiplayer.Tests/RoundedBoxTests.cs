using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class RoundedBoxTests
{
    private const int Radius = 6;

    private static readonly int Size = RoundedBox.Size(Radius);
    private static readonly byte[] Pixels = RoundedBox.Pixels(Radius);

    [Fact]
    public void The_box_has_room_for_two_corners_and_a_middle_to_stretch()
    {
        Assert.Equal(14, Size);
        Assert.Equal(Size * Size * 4, Pixels.Length);
    }

    [Fact]
    public void The_outer_corner_pixels_are_clear()
    {
        Assert.Equal(0, Alpha(0, 0));
        Assert.Equal(0, Alpha(Size - 1, 0));
        Assert.Equal(0, Alpha(0, Size - 1));
        Assert.Equal(0, Alpha(Size - 1, Size - 1));
    }

    [Fact]
    public void The_middle_and_the_middle_of_each_side_are_solid()
    {
        Assert.Equal(255, Alpha(Size / 2, Size / 2));
        Assert.Equal(255, Alpha(0, Size / 2));
        Assert.Equal(255, Alpha(Size - 1, Size / 2));
        Assert.Equal(255, Alpha(Size / 2, 0));
        Assert.Equal(255, Alpha(Size / 2, Size - 1));
    }

    [Fact]
    public void The_curve_has_a_soft_edge()
    {
        var hasPartlyCovered = false;

        for (var i = 0; i < Size * Size; i++) hasPartlyCovered |= Pixels[i * 4 + 3] is > 0 and < 255;

        Assert.True(hasPartlyCovered);
    }

    [Fact]
    public void All_four_corners_match_so_the_row_order_doesnt_matter()
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                Assert.Equal(Alpha(x, y), Alpha(Size - 1 - x, y));
                Assert.Equal(Alpha(x, y), Alpha(x, Size - 1 - y));
            }
        }
    }

    [Fact]
    public void Every_pixel_is_white_so_the_plate_color_shows_as_it_is()
    {
        for (var i = 0; i < Size * Size; i++) Assert.Equal(new byte[] { 255, 255, 255 }, Pixels[(i * 4)..(i * 4 + 3)]);
    }

    private static byte Alpha(int x, int y) => Pixels[(y * Size + x) * 4 + 3];
}

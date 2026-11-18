using System;

namespace Multiplayer.Core;

/// <summary>
/// The picture behind a name plate: a white square with round corners and soft edges. The plate colors it and
/// stretches its middle, so the corners stay round at any size.
/// </summary>
public static class RoundedBox
{
    /// <summary>The square's side for a corner of <paramref name="radius"/> pixels: two corners and two pixels to stretch.</summary>
    public static int Size(int radius) => radius * 2 + 2;

    /// <summary>RGBA bytes, row by row. The box looks the same from either end, so the row order doesn't matter.</summary>
    public static byte[] Pixels(int radius)
    {
        var size = Size(radius);
        var pixels = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var at = (y * size + x) * 4;

                pixels[at] = pixels[at + 1] = pixels[at + 2] = 255;
                pixels[at + 3] = (byte)Math.Round(Cover(x, y, size, radius) * 255);
            }
        }

        return pixels;
    }

    /// <summary>How much of the pixel the box covers, from 0 to 1, with a one pixel soft edge on the corners.</summary>
    private static double Cover(int x, int y, int size, int radius)
    {
        var dx = PastCorner(x + 0.5, size, radius);
        var dy = PastCorner(y + 0.5, size, radius);
        var fromCorner = Math.Sqrt(dx * dx + dy * dy);

        return Math.Clamp(radius - fromCorner + 0.5, 0, 1);
    }

    /// <summary>How far a pixel's middle sits inside a corner along one side, or 0 when it is between the corners.</summary>
    private static double PastCorner(double at, int size, int radius) => Math.Max(0, Math.Max(radius - at, at - (size - radius)));
}

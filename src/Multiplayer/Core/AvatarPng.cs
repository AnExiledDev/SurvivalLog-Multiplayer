using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Multiplayer.Core;

/// <summary>
/// Turns a Steam picture (4 bytes a pixel, top row first) into a PNG the window can show. The page can't read raw
/// pixels from the game, and a PNG is the smallest thing an img tag takes.
/// </summary>
public static class AvatarPng
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly uint[] CrcTable = MakeCrcTable();

    public static byte[] Encode(int width, int height, byte[] rgba)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "a picture needs at least one pixel");
        if (rgba.Length != width * height * 4) throw new ArgumentException($"{width}x{height} needs {width * height * 4} bytes, not {rgba.Length}", nameof(rgba));

        using var png = new MemoryStream();

        png.Write(Signature);
        WriteChunk(png, "IHDR", Header(width, height));
        WriteChunk(png, "IDAT", Pixels(width, height, rgba));
        WriteChunk(png, "IEND", Array.Empty<byte>());

        return png.ToArray();
    }

    /// <summary>The PNG as a data: address an img tag loads with no file.</summary>
    public static string DataUrl(int width, int height, byte[] rgba) => "data:image/png;base64," + Convert.ToBase64String(Encode(width, height, rgba));

    private static byte[] Header(int width, int height)
    {
        var header = new byte[13];

        WriteBigEndian(header, 0, (uint)width);
        WriteBigEndian(header, 4, (uint)height);
        header[8] = 8; // bits a channel
        header[9] = 6; // red, green, blue and alpha

        return header;
    }

    /// <summary>Each row starts with filter 0 (none), then the whole lot is deflated.</summary>
    private static byte[] Pixels(int width, int height, byte[] rgba)
    {
        var rowBytes = width * 4;
        using var packed = new MemoryStream();

        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (var row = 0; row < height; row++)
            {
                zlib.WriteByte(0);
                zlib.Write(rgba, row * rowBytes, rowBytes);
            }
        }

        return packed.ToArray();
    }

    private static void WriteChunk(Stream png, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        var length = new byte[4];
        var crc = new byte[4];

        WriteBigEndian(length, 0, (uint)data.Length);
        WriteBigEndian(crc, 0, Crc(typeBytes, data));
        png.Write(length);
        png.Write(typeBytes);
        png.Write(data);
        png.Write(crc);
    }

    private static uint Crc(byte[] type, byte[] data)
    {
        var crc = 0xFFFFFFFFu;

        foreach (var b in type) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        foreach (var b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);

        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];

        for (uint n = 0; n < 256; n++)
        {
            var c = n;

            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;

            table[n] = c;
        }

        return table;
    }

    private static void WriteBigEndian(byte[] into, int at, uint value)
    {
        into[at] = (byte)(value >> 24);
        into[at + 1] = (byte)(value >> 16);
        into[at + 2] = (byte)(value >> 8);
        into[at + 3] = (byte)value;
    }
}

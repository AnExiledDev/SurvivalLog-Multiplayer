using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class AvatarPngTests
{
    /// <summary>Two by two: red, green on top, blue and see-through white below.</summary>
    private static readonly byte[] Pixels =
    {
        255, 0, 0, 255, 0, 255, 0, 255,
        0, 0, 255, 255, 255, 255, 255, 0,
    };

    [Fact]
    public void The_picture_reads_back_pixel_for_pixel()
    {
        var chunks = Chunks(AvatarPng.Encode(2, 2, Pixels));
        var header = chunks["IHDR"];

        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(header));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(4)));
        Assert.Equal(6, header[9]);
        Assert.Equal(Pixels, Unfiltered(Inflate(chunks["IDAT"]), 2, 2));
    }

    [Fact]
    public void Every_chunk_carries_the_checksum_a_browser_checks()
    {
        var png = AvatarPng.Encode(2, 2, Pixels);

        for (var at = 8; at < png.Length;)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            var typeAndData = png.AsSpan(at + 4, 4 + length);
            var stored = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at + 8 + length));

            Assert.Equal(Crc(typeAndData), stored);
            at += 12 + length;
        }

        // Every PNG ends with the same empty IEND chunk, so its checksum is always AE 42 60 82.
        Assert.Equal(new byte[] { 0xAE, 0x42, 0x60, 0x82 }, png[^4..]);
    }

    [Fact]
    public void Pixels_that_dont_fit_the_size_are_refused()
    {
        Assert.Throws<ArgumentException>(() => AvatarPng.Encode(3, 2, Pixels));
    }

    [Fact]
    public void A_data_address_starts_with_the_PNG_type()
    {
        Assert.StartsWith("data:image/png;base64,iVBORw0KGgo", AvatarPng.DataUrl(2, 2, Pixels));
    }

    /// <summary>CRC-32 worked out a bit at a time, the slow way, so it doesn't share the encoder's table.</summary>
    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;

        foreach (var b in bytes)
        {
            crc ^= b;

            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ (0xEDB88320u & (uint)-(int)(crc & 1));
        }

        return ~crc;
    }

    private static Dictionary<string, byte[]> Chunks(byte[] png)
    {
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);

        var chunks = new Dictionary<string, byte[]>();

        for (var at = 8; at < png.Length;)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            var type = Encoding.ASCII.GetString(png, at + 4, 4);

            chunks[type] = png[(at + 8)..(at + 8 + length)];
            at += 12 + length;
        }

        Assert.True(chunks.ContainsKey("IEND"));

        return chunks;
    }

    private static byte[] Inflate(byte[] packed)
    {
        using var input = new ZLibStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var output = new MemoryStream();

        input.CopyTo(output);

        return output.ToArray();
    }

    /// <summary>Drops each row's filter byte, which has to be 0 since nothing else was undone.</summary>
    private static byte[] Unfiltered(byte[] rows, int width, int height)
    {
        var rowBytes = width * 4;
        var pixels = new List<byte>();

        for (var row = 0; row < height; row++)
        {
            Assert.Equal(0, rows[row * (rowBytes + 1)]);
            pixels.AddRange(rows.AsSpan(row * (rowBytes + 1) + 1, rowBytes).ToArray());
        }

        return pixels.ToArray();
    }
}

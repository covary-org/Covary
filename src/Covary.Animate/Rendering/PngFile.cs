using System.Buffers.Binary;
using System.IO.Compression;

namespace Covary.Animate.Rendering;

/// <summary>
/// Writes pixels as a PNG file: eight bytes that every one begins with, and then chunks with a name, the size, the
/// zipped rows, and the end.
/// </summary>
internal static class PngFile
{
    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    private static readonly uint[] RemainderOfByte = [.. Enumerable.Range(0, 256).Select(FindRemainder)];

    /// <summary>The pixels with three bytes each. Throws away the opacity, so there has to be a background.</summary>
    public static byte[] Write(Raster pixels)
    {
        // 8 bits for each colour, red, green and blue (2), and the only ways there are to zip, filter and order rows
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, pixels.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), pixels.Height);
        (header[8], header[9]) = (8, 2);

        using var file = new MemoryStream();
        file.Write(Signature);
        WriteChunk(file, "IHDR"u8, header);
        WriteChunk(file, "IDAT"u8, ZipRows(pixels));
        WriteChunk(file, "IEND"u8, []);

        return file.ToArray();
    }

    private static ReadOnlySpan<byte> ZipRows(Raster pixels)
    {
        var zipped = new MemoryStream();
        using (var zip = new ZLibStream(zipped, CompressionLevel.Fastest, leaveOpen: true))
        {
            // each row says first how it was filtered. With 2, it has the differences from the row above, which are
            // nearly all 0 in a drawing
            const byte Up = 2;
            var row = new byte[1 + 3 * pixels.Width];
            var stride = 4 * pixels.Width;
            row[0] = Up;
            for (var y = 0; y < pixels.Height; y++)
            {
                var current = pixels.Pixels.Slice(y * stride, stride);
                var above = y > 0 ? pixels.Pixels.Slice((y - 1) * stride, stride) : new byte[stride];
                for (int from = 0, to = 1; from < stride; from += 4, to += 3)
                {
                    row[to] = (byte)(current[from] - above[from]);
                    row[to + 1] = (byte)(current[from + 1] - above[from + 1]);
                    row[to + 2] = (byte)(current[from + 2] - above[from + 2]);
                }

                zip.Write(row);
            }
        }

        return zipped.GetBuffer().AsSpan(0, (int)zipped.Length);
    }

    /// <summary>The length of the data, the name, the data, and a checksum of the name and the data.</summary>
    private static void WriteChunk(MemoryStream file, ReadOnlySpan<byte> name, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        file.Write(number);
        file.Write(name);
        file.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~AddToChecksum(AddToChecksum(uint.MaxValue, name), data));
        file.Write(number);
    }

    /// <summary>
    /// CRC-32, a checksum that finds nearly every mistake: the bytes are the coefficients of a polynomial with 0 and 1
    /// for numbers, and this is what is left after dividing it by a fixed one.
    /// </summary>
    private static uint AddToChecksum(uint checksum, ReadOnlySpan<byte> data)
    {
        foreach (var value in data) checksum = RemainderOfByte[(byte)(checksum ^ value)] ^ (checksum >> 8);

        return checksum;
    }

    /// <summary>What a single byte leaves, by long division bit by bit.</summary>
    private static uint FindRemainder(int value)
    {
        const uint Divisor = 0xEDB88320;
        var remainder = (uint)value;
        for (var bit = 0; bit < 8; bit++)
            remainder = (remainder & 1) == 1 ? Divisor ^ (remainder >> 1) : remainder >> 1;

        return remainder;
    }
}

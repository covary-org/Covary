using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Covary.Animate.Rendering;
using Covary.Plots;

namespace Covary.Animate.Tests.Rendering;

public class PngFileTests
{
    [Fact]
    public void Write_WhenThereArePixels_KeepsEachColor()
    {
        var pixels = new Raster(3, 2);
        pixels.Clear(new PlotColor(10, 20, 30));
        pixels.Fill([[(1, 1), (2, 1), (2, 2), (1, 2)]], new PlotColor(200, 100, 0), opacity: 1);

        var chunks = ReadChunks(PngFile.Write(pixels));

        Assert.Equal(["IHDR", "IDAT", "IEND"], chunks.Select(chunk => chunk.Name));

        // width, height, 8 bits for each of three colours
        Assert.Equal([0, 0, 0, 3, 0, 0, 0, 2, 8, 2, 0, 0, 0], chunks[0].Data);

        // the second row has the differences from the first, where 80 - 0 is 80 and 0 - 30 is 226 in a byte
        using var zip = new ZLibStream(new MemoryStream(chunks[1].Data), CompressionMode.Decompress);
        using var rows = new MemoryStream();
        zip.CopyTo(rows);
        Assert.Equal(
            [2, 10, 20, 30, 10, 20, 30, 10, 20, 30, 2, 0, 0, 0, 190, 80, 226, 0, 0, 0],
            rows.ToArray());
    }

    [Fact]
    public void Write_WhenItIsAnyPicture_HasTheBeginningAndTheEndOfEveryPng()
    {
        var file = PngFile.Write(new Raster(1, 1));

        // the last eight bytes are the same in all, with the checksum AE426082 for a chunk of nothing
        Assert.Equal("89504E470D0A1A0A", Convert.ToHexString(file.AsSpan(0, 8)));
        Assert.Equal("49454E44AE426082", Convert.ToHexString(file.AsSpan(file.Length - 8)));
    }

    private static List<(string Name, byte[] Data)> ReadChunks(byte[] file)
    {
        var chunks = new List<(string, byte[])>();
        for (var at = 8; at < file.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            chunks.Add((Encoding.ASCII.GetString(file, at + 4, 4), file[(at + 8)..(at + 8 + length)]));
            at += 12 + length;
        }

        return chunks;
    }
}

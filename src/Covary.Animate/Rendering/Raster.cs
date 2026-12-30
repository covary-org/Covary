using System.Runtime.InteropServices;
using Covary.Plots;

namespace Covary.Animate.Rendering;

/// <summary>
/// The pixels of a picture. Everything on it is an outline that is filled, a line and a letter too. Points are in
/// pixels from the top left corner, and y goes down.
/// </summary>
/// <remarks>
/// Each row of pixels is cut into thin ones, and the winding number is followed along the middle of each. It starts at
/// 0 and changes by 1 at every side of an outline that is crossed: up where the side goes down the page, and down where
/// it goes up. Where it is not 0, that is inside. The hole of a letter has sides that go the other way round, so there
/// it is back at 0, and where two outlines overlap it is 2, which is no darker than 1.
/// </remarks>
internal sealed class Raster
{
    // how many thin rows there are in a row of pixels. With 16, the edge of something that moves slowly has no steps
    // that one could see, as each is a 16th of the difference between two colours
    private const int ThinRows = 16;

    // places are rounded to this part of a pixel, or the last digit of a sine could change a colour. That digit is not
    // the same on every computer
    private const int StepsPerPixel = 256;

    // what the cover of a pixel adds up to when all of it is inside
    private const int FullCover = ThinRows * StepsPerPixel;

    // red, green, blue and opacity, from 0 to 255. The colours are not multiplied by the opacity
    private readonly byte[] _pixels;

    // the crossings of each thin row are a linked list: the number of the last one, and each knows the one before
    private readonly int[] _lastCrossing;
    private Crossing[] _crossings = new Crossing[1024];
    private int _crossingCount;

    // for one row of pixels, by how much the cover changes from each pixel to the next
    private readonly int[] _coverChanges;

    private int[] _sorted = new int[16];

    /// <summary>
    /// Pixels of this many columns and rows, with nothing on them. Throws if one array cannot hold them.
    /// </summary>
    public Raster(int width, int height)
    {
        var most = Array.MaxLength / 4;
        if ((long)width * height > most)
        {
            throw new ArgumentException(
                $"A picture of {width} by {height} pixels is too large, as it can have {most} of them", nameof(height));
        }

        Width = width;
        Height = height;
        _pixels = new byte[4 * width * height];
        _lastCrossing = new int[ThinRows * height];
        Array.Fill(_lastCrossing, Crossing.None);

        // a side at the right edge changes the pixel after the last one, and the one after that
        _coverChanges = new int[width + 2];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// Four bytes for each pixel, row by row from the top: red, green, blue and opacity. Where nothing has been drawn,
    /// the opacity is 0.
    /// </summary>
    public ReadOnlySpan<byte> Pixels => _pixels;

    /// <summary>Takes everything away.</summary>
    public void Clear() => Array.Clear(_pixels);

    /// <summary>Takes everything away, and gives every pixel the same colour.</summary>
    public void Clear(PlotColor color) =>
        MemoryMarshal.Cast<byte, Rgba>(_pixels.AsSpan()).Fill(new Rgba(color.R, color.G, color.B, 255));

    /// <summary>
    /// Fills everything inside the outlines as one shape. A pixel that is partly inside gets that part of the colour,
    /// which makes the edges smooth.
    /// </summary>
    /// <param name="outlines">Closed lines through these points. The last is joined to the first.</param>
    /// <param name="color">The colour.</param>
    /// <param name="opacity">From 0 to 1.</param>
    public void Fill(IEnumerable<IReadOnlyList<Point>> outlines, PlotColor color, double opacity)
    {
        if (opacity == 0) return;

        var (top, bottom) = (_lastCrossing.Length, 0);
        foreach (var outline in outlines)
        {
            for (var k = 0; k < outline.Count; k++)
            {
                var (first, end) = AddCrossings(Round(outline[k]), Round(outline[(k + 1) % outline.Count]));
                if (first < end) (top, bottom) = (Math.Min(top, first), Math.Max(bottom, end));
            }
        }

        for (var y = top / ThinRows; y * ThinRows < bottom; y++)
        {
            var (left, right) = FindCover(y);
            PaintRow(y, left, right, color, opacity);
        }

        _crossingCount = 0;
    }

    /// <summary>Lays other pixels over these, with their top left corner at a column and a row.</summary>
    public void Overlay(Raster sheet, int column, int row, double opacity)
    {
        var from = MemoryMarshal.Cast<byte, Rgba>(sheet._pixels);
        var to = MemoryMarshal.Cast<byte, Rgba>(_pixels.AsSpan());
        for (var y = 0; y < sheet.Height; y++)
        {
            for (var x = 0; x < sheet.Width; x++)
            {
                var pixel = from[y * sheet.Width + x];
                if (pixel.Opacity == 0) continue;

                ref var under = ref to[(row + y) * Width + column + x];
                under = Mix(under, pixel, (float)opacity * pixel.Opacity / 255);
            }
        }
    }

    private static Point Round(Point point) =>
        (Math.Round(point.X * StepsPerPixel) / StepsPerPixel, Math.Round(point.Y * StepsPerPixel) / StepsPerPixel);

    /// <summary>
    /// Notes where a side crosses the middle of the thin rows, and gives the first of those and the one after the last.
    /// </summary>
    private (int First, int End) AddCrossings(Point from, Point to)
    {
        var goesDown = from.Y < to.Y;
        var (upper, lower) = goesDown ? (from, to) : (to, from);
        var (first, end) = (FirstRowBelow(upper.Y), FirstRowBelow(lower.Y));

        if (first >= end) return (first, end);
        while (_crossings.Length < _crossingCount + end - first) Array.Resize(ref _crossings, 2 * _crossings.Length);

        // how far to the right for each thin row, and where the first one is crossed. A picture has millions of
        // crossings, so little is done for each
        var slope = StepsPerPixel * (lower.X - upper.X) / (lower.Y - upper.Y);
        var start = StepsPerPixel * upper.X + slope * ((first + 0.5) / ThinRows - upper.Y) + 0.5;
        for (var row = first; row < end; row++)
        {
            // one on the left of the picture still says that all of the row is inside, and on the right it says nothing
            var steps = (int)Math.Clamp(start + slope / ThinRows * (row - first), 0, Width * StepsPerPixel);
            _crossings[_crossingCount] = new Crossing(steps, goesDown, _lastCrossing[row]);
            _lastCrossing[row] = _crossingCount++;
        }

        return (first, end);
    }

    /// <summary>The first thin row of the picture whose middle is at a height or below it.</summary>
    private int FirstRowBelow(double y) => (int)Math.Clamp(Math.Ceiling(y * ThinRows - 0.5), 0, _lastCrossing.Length);

    /// <summary>
    /// Finds how much of each pixel of a row is inside, as changes from one pixel to the next. Gives the first pixel
    /// with one, and the one after the last.
    /// </summary>
    private (int Left, int Right) FindCover(int y)
    {
        var (left, right) = (Width, 0);
        for (var row = y * ThinRows; row < (y + 1) * ThinRows; row++)
        {
            var winding = 0;
            foreach (var crossing in TakeSorted(row))
            {
                var before = winding;
                winding += Crossing.GoesDown(crossing) ? 1 : -1;
                if (before != 0 && winding != 0) continue;

                // from here on, everything is inside or nothing is. The pixel with the edge gets a part of that
                var steps = Crossing.StepsOf(crossing);
                var (pixel, part) = (steps / StepsPerPixel, steps % StepsPerPixel);
                var sign = before == 0 ? 1 : -1;
                _coverChanges[pixel] += sign * (StepsPerPixel - part);
                _coverChanges[pixel + 1] += sign * part;
                (left, right) = (Math.Min(left, pixel), Math.Max(right, pixel + 2));
            }
        }

        return (left, right);
    }

    /// <summary>The crossings of a thin row from left to right, which are forgotten after that.</summary>
    private ReadOnlySpan<int> TakeSorted(int row)
    {
        var count = 0;
        for (var i = _lastCrossing[row]; i != Crossing.None; i = _crossings[i].Previous)
        {
            if (count == _sorted.Length) Array.Resize(ref _sorted, 2 * count);
            _sorted[count++] = _crossings[i].Code;
        }

        _lastCrossing[row] = Crossing.None;
        var sorted = _sorted.AsSpan(0, count);

        // nearly always there are two, the left and the right side of a line, and Sort takes longer than all the rest
        if (count == 2)
        {
            if (sorted[0] > sorted[1]) (sorted[0], sorted[1]) = (sorted[1], sorted[0]);
        }
        else
        {
            sorted.Sort();
        }

        return sorted;
    }

    private void PaintRow(int y, int left, int right, PlotColor color, double opacity)
    {
        var row = MemoryMarshal.Cast<byte, Rgba>(_pixels.AsSpan(4 * y * Width, 4 * Width));
        var paint = new Rgba(color.R, color.G, color.B, 255);
        var opacityPerCover = (float)opacity / FullCover;

        var cover = 0;
        for (var x = left; x < right; x++)
        {
            cover += _coverChanges[x];
            _coverChanges[x] = 0;
            if (cover > 0) row[x] = Mix(row[x], paint, opacityPerCover * cover);
        }
    }

    /// <summary>A colour over another one, as paint that one can see through in part.</summary>
    private static Rgba Mix(Rgba under, Rgba over, float opacity)
    {
        if (opacity == 1) return over;

        // the part of what is seen in the end that comes from the upper one: all if there is nothing under it
        var total = 255 * opacity + under.Opacity * (1 - opacity);
        var part = under.Opacity == 255 ? opacity : 255 * opacity / total;

        return new Rgba(
            Between(under.Red, over.Red, part),
            Between(under.Green, over.Green, part),
            Between(under.Blue, over.Blue, part),
            (byte)(total + 0.5f));
    }

    private static byte Between(byte from, byte to, float part) => (byte)(from + (to - from) * part + 0.5f);

    private readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Opacity);

    /// <summary>A place where a side crosses a thin row.</summary>
    private readonly struct Crossing(int steps, bool goesDown, int previous)
    {
        public const int None = -1;

        /// <summary>
        /// How far to the right it is in steps, and in the last bit whether the side goes down. As one whole number,
        /// thousands of them are sorted quickly.
        /// </summary>
        public int Code => 2 * steps + (goesDown ? 1 : 0);

        /// <summary>The number of another crossing in the same row.</summary>
        public int Previous => previous;

        public static int StepsOf(int code) => code >> 1;

        public static bool GoesDown(int code) => (code & 1) == 1;
    }
}

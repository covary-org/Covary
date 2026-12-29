using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Plots;

namespace Covary.Animate.Rendering;

/// <summary>Draws the pieces of a picture as pixels, in the order they are given. It looks like its SVG.</summary>
internal sealed class PixelPicture
{
    // how far a straight side may be from the curve of a letter, in pixels
    private const double Tolerance = 0.05;

    // a line thinner than this changes no colour, and its dashes would be too many to count
    private const double ThinnestLine = 1.0 / 512;

    private readonly Picture _picture;
    private readonly Raster _pixels;

    private PixelPicture(Picture picture, Raster pixels)
    {
        _picture = picture;
        _pixels = pixels;
    }

    /// <summary>Draws a picture in the place of what was there before.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="pixels">As wide and as high as the picture.</param>
    /// <param name="hasBackground">Without it, one can see through wherever nothing is.</param>
    public static void Draw(Picture picture, Raster pixels, bool hasBackground = true)
    {
        if (hasBackground) pixels.Clear(picture.Theme.Background);
        else pixels.Clear();

        var drawing = new PixelPicture(picture, pixels);
        foreach (var piece in picture.Pieces.Where(piece => piece.Opacity > 0)) drawing.Draw(piece);
    }

    private void Draw(Piece piece)
    {
        switch (piece)
        {
            case Line { HeadSize: > 0 } line: DrawArrow(line); break;
            case Line line: DrawLine(line); break;
            case Area area: DrawArea(area); break;
            case Disc disc: DrawDisc(disc); break;
            case Silhouette silhouette: DrawSilhouette(silhouette); break;
            default: throw new NotSupportedException($"There are no pixels for a {piece.GetType().Name}");
        }
    }

    // a round end would fill the gap between two dashes
    private void DrawLine(Line line) =>
        Fill(Widen(ToPixels(line.Points), line.Stroke, hasRoundEnds: line.Stroke.Gaps == 0), line.Stroke.Color, line);

    private void DrawArrow(Line line)
    {
        var width = _picture.ToPixels(line.Stroke.Width);
        var arrow = Arrowhead.On(ToPixels(line.Points), width, line.HeadSize);

        // as one shape, so that the line does not shine through its head when both fade. The corners of the head go
        // round the other way than a WideLine, and would leave a hole where they overlap
        var shaft = Widen(arrow.Shaft, line.Stroke, hasRoundEnds: false);
        Fill([.. shaft, [.. arrow.Head.Reverse()]], line.Stroke.Color, line);
    }

    private void DrawArea(Area area)
    {
        var corners = ToPixels(area.Corners);
        var outline = area.Outline is { } stroke ? WidenClosed(corners, stroke) : [];

        if (area is { Fill: { } fill, Outline.Color: var color, Opacity: < 1 })
        {
            FadeTogether(corners, fill, outline, color, area);

            return;
        }

        if (area.Fill is { } onlyFill) Fill([corners], onlyFill, area);
        if (area.Outline is { } onlyStroke) Fill(outline, onlyStroke.Color, area);
    }

    /// <summary>
    /// Draws the fill and the line around it on a sheet of their own, and lays that over the picture. Otherwise the
    /// fill would shine through the inner half of the line.
    /// </summary>
    private void FadeTogether(
        Point[] corners,
        SceneColor fill,
        IReadOnlyList<IReadOnlyList<Point>> outline,
        SceneColor outlineColor,
        Area area)
    {
        // whole pixels, so that the edges on the sheet are where they would be on the picture
        var box = Box.Around([.. corners, .. outline.SelectMany(part => part)]);
        var (left, top) = (Clamp(Math.Floor(box.Left), _pixels.Width), Clamp(Math.Floor(box.Bottom), _pixels.Height));
        var right = Clamp(Math.Ceiling(box.Right), _pixels.Width);
        var bottom = Clamp(Math.Ceiling(box.Top), _pixels.Height);
        if (left == right || top == bottom) return;

        var sheet = new Raster(right - left, bottom - top);
        FillOnSheet([corners], fill);
        FillOnSheet(outline, outlineColor);
        _pixels.Overlay(sheet, left, top, area.Opacity);

        static int Clamp(double value, int size) => (int)Math.Clamp(value, 0, size);

        void FillOnSheet(IEnumerable<IReadOnlyList<Point>> shape, SceneColor paint)
        {
            var (color, opacity) = paint.In(_picture.Theme);
            sheet.Fill(shape.Select(part => part.Select(point => point - (left, top)).ToArray()), color, opacity);
        }
    }

    private void DrawDisc(Disc disc)
    {
        var radius = disc.Radius * _picture.PixelsPerUnit;
        if (radius > 0) Fill([WideLine.Disc(_picture.ToPixels(disc.Center), radius)], disc.Color, disc);
    }

    private void DrawSilhouette(Silhouette silhouette)
    {
        var lines = silhouette.Parts
            .SelectMany(part => part.Map(point => _picture.ToPixels(silhouette.Place.Map(point))).Lines)
            .Select(line => line.SelectMany(Flatten).ToArray());

        Fill(lines, silhouette.Color, silhouette);
    }

    /// <summary>The points where the straight pieces that stand for a curve end.</summary>
    private static IEnumerable<Point> Flatten(Bezier curve)
    {
        if (curve.IsStraight) return [curve.To];
        var steps = curve.StepsWithin(Tolerance);

        return Enumerable.Range(1, steps).Select(k => curve.At((double)k / steps));
    }

    private IReadOnlyList<IReadOnlyList<Point>> Widen(IReadOnlyList<Point> line, Stroke stroke, bool hasRoundEnds)
    {
        var width = _picture.ToPixels(stroke.Width);
        if (width < ThinnestLine) return [];
        if (stroke.Gaps == 0) return [.. WideLine.Open(line, width, hasRoundEnds)];

        return [.. Cut(line, stroke).SelectMany(dash => WideLine.Open(dash, width, hasRoundEnds))];
    }

    /// <summary>The same for a line that is closed.</summary>
    private IReadOnlyList<IReadOnlyList<Point>> WidenClosed(IReadOnlyList<Point> corners, Stroke stroke)
    {
        var width = _picture.ToPixels(stroke.Width);
        if (width < ThinnestLine) return [];
        if (stroke.Gaps == 0) return [.. WideLine.Closed(corners, width)];

        // where the last dash gets to the first one, they bend round the corner as one
        var dashes = Cut([.. corners, corners[0]], stroke);
        if (dashes.Count > 1 && dashes[0][0] == corners[0] && dashes[^1][^1] == corners[0])
            dashes = [[.. dashes[^1], .. dashes[0]], .. dashes.Skip(1).SkipLast(1)];

        return [.. dashes.SelectMany(dash => WideLine.Open(dash, width, hasRoundEnds: false))];
    }

    private IReadOnlyList<IReadOnlyList<Point>> Cut(IReadOnlyList<Point> line, Stroke stroke)
    {
        // a line that is just outside can still have half of its width inside
        var room = _picture.ToPixels(stroke.Width);
        var seen = new Box(-room, -room, _picture.Width + room, _picture.Height + room);

        return Dashes.Cut(line, _picture.ToPixels(stroke.DashLength), _picture.ToPixels(stroke.GapLength), seen);
    }

    private void Fill(IEnumerable<IReadOnlyList<Point>> outlines, SceneColor paint, Piece piece)
    {
        var (color, opacity) = paint.In(_picture.Theme);
        _pixels.Fill(outlines, color, opacity * piece.Opacity);
    }

    private Point[] ToPixels(IReadOnlyList<Point> points) => [.. points.Select(_picture.ToPixels)];
}

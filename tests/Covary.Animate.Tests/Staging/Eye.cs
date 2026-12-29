using Covary.Animate.Drawing;

namespace Covary.Animate.Tests.Staging;

/// <summary>
/// Says which colour one sees at a point of a picture, worked out from its pieces and not from their number or order.
/// Dashes count as a full line, and an arrowhead is left out.
/// </summary>
internal sealed class Eye(Picture picture)
{
    // the width of a line is in 1080ths of the height, which is 9 units
    private const double UnitsPerWidth = 9 / 1080.0;

    // from the back to the front
    private readonly Layer[] _layers = [.. picture.Pieces.SelectMany(LayersOf)];

    public (double Red, double Green, double Blue) LookAt(Point point)
    {
        var background = picture.Theme.Background;
        (double Red, double Green, double Blue) seen = (background.R, background.G, background.B);
        foreach (var layer in _layers.Where(layer => layer.Covers(point)))
        {
            var (paint, opacity) = layer.Color.In(picture.Theme);
            opacity *= layer.Opacity;
            seen = (
                double.Lerp(seen.Red, paint.R, opacity),
                double.Lerp(seen.Green, paint.G, opacity),
                double.Lerp(seen.Blue, paint.B, opacity));
        }

        return seen;
    }

    /// <summary>Compares what is seen at places all over two pictures. A few may differ, at an edge.</summary>
    public static void AssertLooksAlike(Picture one, Picture other, string what)
    {
        var (first, second) = (new Eye(one), new Eye(other));
        var (count, different) = (0, 0);
        for (var x = -4.03; x < 4; x += 0.37)
        {
            for (var y = -2.51; y < 3; y += 0.37)
            {
                var (a, b) = (first.LookAt((x, y)), second.LookAt((x, y)));
                count++;
                if (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) > 6) different++;
            }
        }

        Assert.True(different <= count / 200, $"{what}: {different} of {count} places differ");
    }

    private static IEnumerable<Layer> LayersOf(Piece piece)
    {
        switch (piece)
        {
            case Disc disc:
                yield return new Layer(disc.Color, disc.Opacity, [[disc.Center, disc.Center]], 2 * disc.Radius);
                break;
            case Line line:
                yield return new Layer(
                    line.Stroke.Color, line.Opacity, [line.Points], line.Stroke.Width * UnitsPerWidth);
                break;
            case Area area:
                if (area.Fill is { } fill) yield return new Layer(fill, area.Opacity, [area.ClosedLine], Width: null);
                if (area.Outline is { } stroke)
                    yield return new Layer(stroke.Color, area.Opacity, [area.ClosedLine], stroke.Width * UnitsPerWidth);
                break;
            case Silhouette { Parts.Count: > 0 } text:
                Point[][] lines = [.. text.Parts.SelectMany(part => part.Map(text.Place.Map).ToPolylines(4))];
                yield return new Layer(text.Color, text.Opacity, lines, Width: null);
                break;
        }
    }

    /// <summary>One colour: along lines with a width, or inside closed ones without.</summary>
    private sealed record Layer(SceneColor Color, double Opacity, IReadOnlyList<Point>[] Lines, double? Width)
    {
        private readonly Box _box = Box.Around([.. Lines.SelectMany(line => line)]);

        public bool Covers(Point point)
        {
            var reach = Width / 2 ?? 0;
            if (point.X < _box.Left - reach || point.X > _box.Right + reach) return false;
            if (point.Y < _box.Bottom - reach || point.Y > _box.Top + reach) return false;

            return Width is null ? Lines.Sum(line => TurnsAround(line, point)) != 0 : Lines.Any(IsNear);

            bool IsNear(IReadOnlyList<Point> line)
            {
                for (var k = 1; k < line.Count; k++)
                {
                    var (from, side) = (line[k - 1], line[k] - line[k - 1]);
                    var along = side.Length > 0 ? Math.Clamp((point - from).Dot(side) / side.Dot(side), 0, 1) : 0;
                    if ((point - from - along * side).Length < reach) return true;
                }

                return false;
            }
        }

        // the winding number: each side that passes on the right of the point counts, up or down
        private static int TurnsAround(IReadOnlyList<Point> line, Point point)
        {
            var count = 0;
            for (var k = 1; k < line.Count; k++)
            {
                var (a, b) = (line[k - 1] - point, line[k] - point);
                if (a.Y <= 0 != b.Y <= 0 && a.Cross(b).Z > 0 == b.Y > a.Y) count += b.Y > a.Y ? 1 : -1;
            }

            return count;
        }
    }
}

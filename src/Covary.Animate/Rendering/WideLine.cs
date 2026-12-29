using Covary.Animate.Geometry;

namespace Covary.Animate.Rendering;

/// <summary>
/// The outline of a line with a width, so that it can be filled like any other shape: a rectangle along each straight
/// piece, a part of a disc at each corner, and half a disc at each end if the ends are round.
/// </summary>
/// <remarks>
/// They overlap, which does no harm as long as all go round the same way. Lengths and points are in pixels.
/// </remarks>
internal static class WideLine
{
    // how far a straight side may be from the arc that it stands for. All of them are inside of it, so with much more a
    // small dot would be too small
    private const double Tolerance = 0.005;

    /// <summary>A line that begins and ends somewhere.</summary>
    public static IEnumerable<IReadOnlyList<Point>> Open(IReadOnlyList<Point> line, double width, bool hasRoundEnds)
    {
        Point[] points = [.. WithoutRepeats(line)];

        return points.Length == 1
            ? hasRoundEnds ? [Disc(points[0], width / 2)] : []
            : Follow(points, width / 2, isClosed: false, hasRoundEnds);
    }

    /// <summary>A line that comes back to its first point. There is nothing if it never leaves it.</summary>
    public static IEnumerable<IReadOnlyList<Point>> Closed(IReadOnlyList<Point> corners, double width)
    {
        Point[] points = [.. WithoutRepeats([.. corners, corners[0]])];

        return points.Length == 1 ? [] : Follow(points, width / 2, isClosed: true, hasRoundEnds: false);
    }

    /// <summary>A polygon that cannot be told from a circle.</summary>
    public static IReadOnlyList<Point> Disc(Point center, double radius) =>
        [.. Arc(center, (radius, 0), 2 * Math.PI).SkipLast(1)];

    private static IEnumerable<IReadOnlyList<Point>> Follow(
        Point[] points,
        double radius,
        bool isClosed,
        bool hasRoundEnds)
    {
        // at a right angle to each piece, and as long as half of the width
        var sides = new Point[points.Length - 1];
        for (var k = 0; k < sides.Length; k++)
        {
            var along = points[k + 1] - points[k];
            sides[k] = radius / along.Length * new Point(-along.Y, along.X);

            var (from, to, side) = (points[k], points[k + 1], sides[k]);
            yield return [from + side, to + side, to - side, from - side];
        }

        for (var k = 1; k < sides.Length; k++)
        {
            foreach (var corner in Corner(points[k], sides[k - 1], sides[k])) yield return corner;
        }

        if (isClosed)
        {
            foreach (var corner in Corner(points[0], sides[^1], sides[0])) yield return corner;
        }

        if (hasRoundEnds)
        {
            yield return [.. Arc(points[0], -sides[0], Math.PI)];
            yield return [.. Arc(points[^1], sides[^1], Math.PI)];
        }
    }

    /// <summary>Fills the gap between two pieces, which is on the outer side of the corner.</summary>
    private static IEnumerable<IReadOnlyList<Point>> Corner(Point corner, Point before, Point after)
    {
        var turn = before.Cross(after).Z;
        if (turn == 0 && before.Dot(after) > 0) yield break;

        var angle = Math.Atan2(Math.Abs(turn), before.Dot(after));
        yield return [corner, .. Arc(corner, turn > 0 ? -after : before, angle)];
    }

    /// <summary>
    /// Points on a circle, from an offset on. It goes round the same way as the rectangles, which is from y to x.
    /// </summary>
    private static IEnumerable<Point> Arc(Point center, Point from, double angle)
    {
        // a side over an angle a is up to radius * (1 - cos(a / 2)) from the circle, which is about radius * a^2 / 8.
        // A tiny disc has 16 sides too
        var largestStep = Math.Min(Math.PI / 8, Math.Sqrt(8 * Tolerance / from.Length));
        var steps = Math.Max(1, (int)Math.Ceiling(angle / largestStep));
        for (var k = 0; k <= steps; k++) yield return center + from.Rotated(-angle * k / steps);
    }

    /// <summary>A step of no length has no direction.</summary>
    private static IEnumerable<Point> WithoutRepeats(IReadOnlyList<Point> points) =>
        points.Where((point, k) => k == 0 || point != points[k - 1]);
}

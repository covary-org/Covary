namespace Covary.Animate.Geometry;

/// <summary>Points joined by straight lines, measured along the way.</summary>
internal static class Polyline
{
    public static double Length(IReadOnlyList<Point> points) =>
        points.Zip(points.Skip(1), (a, b) => (b - a).Length).Sum();

    /// <summary>What a pen has drawn once it has gone this far. The last point is where it is.</summary>
    public static IReadOnlyList<Point> FirstPart(IReadOnlyList<Point> points, double length)
    {
        List<Point> part = [points[0]];
        var left = length;
        for (var i = 1; i < points.Count && left > 0; i++)
        {
            var step = (points[i] - points[i - 1]).Length;
            if (step > left)
            {
                part.Add(Point.Lerp(points[i - 1], points[i], left / step));
                break;
            }

            part.Add(points[i]);
            left -= step;
        }

        return part;
    }

    /// <summary>The same line with more points on it, so that no two in a row are further apart than a step.</summary>
    public static IReadOnlyList<Point> Refine(IReadOnlyList<Point> points, double longestStep)
    {
        List<Point> refined = [points[0]];
        for (var i = 1; i < points.Count; i++)
        {
            var steps = Math.Max(1, (int)Math.Ceiling((points[i] - points[i - 1]).Length / longestStep));
            for (var k = 1; k <= steps; k++) refined.Add(Point.Lerp(points[i - 1], points[i], (double)k / steps));
        }

        return refined;
    }

    /// <summary>
    /// The part of one straight piece that is inside a box, as two fractions of the way (Liang and Barsky). At each of
    /// the four sides it either comes in, which moves the start on, or goes out, which moves the end back. Null if
    /// nothing is inside.
    /// </summary>
    /// <param name="from">Where the piece starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="box">The box.</param>
    /// <param name="tolerance">How far outside of a side both ends can be and still count as inside.</param>
    public static (double Enters, double Leaves)? FindInside(Point from, Point to, Box box, double tolerance = 0)
    {
        var (enters, leaves) = (0.0, 1.0);
        ReadOnlySpan<(double Room, double Way)> sides =
        [
            (box.Right - from.X, to.X - from.X),
            (from.X - box.Left, from.X - to.X),
            (box.Top - from.Y, to.Y - from.Y),
            (from.Y - box.Bottom, from.Y - to.Y),
        ];

        foreach (var (room, way) in sides)
        {
            if (Math.Max(-room, way - room) <= tolerance) continue; // both ends are on this side

            if (way > 0) leaves = Math.Min(leaves, room / way);
            else if (way < 0) enters = Math.Max(enters, room / way);
            else return null;
        }

        return enters < leaves ? (enters, leaves) : null;
    }

    /// <summary>The points as an array. Throws if there are too few, or if one is not on a flat canvas.</summary>
    public static Point[] Check(IEnumerable<Point> points, int atLeast, string name)
    {
        ArgumentNullException.ThrowIfNull(points, name);
        Point[] all = [.. points];
        if (all.Length < atLeast)
            throw new ArgumentException($"{name} has {all.Length} points, but needs at least {atLeast}", name);

        // the name of a point is only put together if something is wrong with it, as a curve has hundreds
        var wrong = Array.FindIndex(all, point => !point.IsFinite);
        if (wrong >= 0) Point.CheckFinite(all[wrong], $"{name}[{wrong}]");

        return all;
    }
}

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

    /// <summary>The points as an array. Throws if there are too few, or if one is not on a flat canvas.</summary>
    public static Point[] Check(IEnumerable<Point> points, int atLeast, string name)
    {
        ArgumentNullException.ThrowIfNull(points, name);
        Point[] all = [.. points];
        if (all.Length < atLeast)
            throw new ArgumentException($"{name} has {all.Length} points, but needs at least {atLeast}", name);
        for (var i = 0; i < all.Length; i++) Point.CheckFlat(all[i], $"{name}[{i}]");

        return all;
    }
}

namespace Covary.Animate;

/// <summary>The smallest upright rectangle around something, by the places of its four sides.</summary>
public readonly record struct Box(double Left, double Bottom, double Right, double Top)
{
    /// <summary>The point in the middle.</summary>
    public Point Center => new((Left + Right) / 2, (Bottom + Top) / 2);

    public double Width => Right - Left;

    public double Height => Top - Bottom;

    internal Point[] Corners => [(Left, Bottom), (Right, Bottom), (Right, Top), (Left, Top)];

    /// <summary>Whether it is the same as another one, but for rounding.</summary>
    internal bool IsNear(Box other) =>
        Corners[0].IsNear(other.Corners[0]) && Corners[2].IsNear(other.Corners[2]);

    /// <summary>The smallest one with all of these points in it. There has to be at least one.</summary>
    internal static Box Around(IReadOnlyList<Point> points)
    {
        var (min, max) = (points[0], points[0]);
        foreach (var point in points)
        {
            min = (Math.Min(min.X, point.X), Math.Min(min.Y, point.Y));
            max = (Math.Max(max.X, point.X), Math.Max(max.Y, point.Y));
        }

        return new Box(min.X, min.Y, max.X, max.Y);
    }
}

namespace Covary.Animate;

/// <summary>The smallest upright rectangle around something, by the places of its four sides.</summary>
public readonly record struct Box(double Left, double Bottom, double Right, double Top)
{
    /// <summary>The point in the middle.</summary>
    public Point Center => new((Left + Right) / 2, (Bottom + Top) / 2);

    public double Width => Right - Left;

    public double Height => Top - Bottom;

    internal Point[] Corners => [(Left, Bottom), (Right, Bottom), (Right, Top), (Left, Top)];

    /// <summary>The smallest one with all of these points in it. There has to be at least one.</summary>
    internal static Box Around(IReadOnlyCollection<Point> points) => new(
        points.Min(p => p.X),
        points.Min(p => p.Y),
        points.Max(p => p.X),
        points.Max(p => p.Y));
}

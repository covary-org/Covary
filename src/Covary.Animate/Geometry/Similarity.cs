namespace Covary.Animate.Geometry;

/// <summary>
/// A similarity transformation: scales about (0, 0), rotates, and then moves (0, 0) to the center. Shapes keep their
/// shape. The angle is in radians.
/// </summary>
internal readonly struct Similarity(Point center, double angle, double scale)
{
    // worked out once, as a curve has hundreds of points
    private readonly double _cos = scale * Math.Cos(angle);
    private readonly double _sin = scale * Math.Sin(angle);

    public static Similarity Identity { get; } = new((0, 0), 0, 1);

    public Point Center => center;

    public double Angle => angle;

    public double Scale => scale;

    public static Similarity MoveBy(Point offset) => new(offset, 0, 1);

    /// <summary>Scales about a point, which stays where it is.</summary>
    public static Similarity ScaleAbout(Point point, double scale) => new((1 - scale) * point, 0, scale);

    public Point Map(Point point) =>
        center + new Point(_cos * point.X - _sin * point.Y, _sin * point.X + _cos * point.Y);

    /// <summary>The point that is mapped to this one. The scale must not be 0.</summary>
    public Point MapBack(Point point) => MapBackArrow(point - center);

    /// <summary>The same for the arrow from one point to another, which does not care where the center is.</summary>
    public Point MapBackArrow(Point arrow) => arrow.Rotated(-angle) / scale;

    /// <summary>Whether it takes everything to the same place as another one, but for rounding.</summary>
    public bool IsNear(Similarity other) =>
        center.IsNear(other.Center) && Map((1, 0)).IsNear(other.Map((1, 0)));

    /// <summary>Another one first, and then this.</summary>
    public Similarity After(Similarity first) =>
        new(Map(first.Center), angle + first.Angle, scale * first.Scale);
}

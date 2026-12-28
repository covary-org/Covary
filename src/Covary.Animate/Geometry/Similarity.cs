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

    public Point Center => center;

    public double Angle => angle;

    public double Scale => scale;

    /// <summary>Scales about a point, which stays where it is.</summary>
    public static Similarity ScaleAbout(Point point, double scale) => new((1 - scale) * point, 0, scale);

    public Point Map(Point point) =>
        center + new Point(_cos * point.X - _sin * point.Y, _sin * point.X + _cos * point.Y);

    /// <summary>The point that is mapped to this one. The scale must not be 0.</summary>
    public Point MapBack(Point point) => (point - center).Rotated(-angle) / scale;

    /// <summary>Another one first, and then this.</summary>
    public Similarity After(Similarity first) =>
        new(Map(first.Center), angle + first.Angle, scale * first.Scale);
}

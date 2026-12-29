namespace Covary.Animate.Geometry;

/// <summary>
/// A similarity transformation: scales about (0, 0), rotates, and then moves (0, 0) to the center. Shapes keep their
/// shape. The angle is in radians.
/// </summary>
internal readonly struct Similarity(Point center, double angle, double scale)
{
    // nobody can see it, and it can still be undone
    private const double SmallestScale = 1e-6;

    // worked out once, as a curve has hundreds of points
    private readonly double _cos = scale * Math.Cos(angle);
    private readonly double _sin = scale * Math.Sin(angle);

    public static Similarity Identity { get; } = new((0, 0), 0, 1);

    public Point Center => center;

    public double Angle => angle;

    public double Scale => scale;

    /// <summary>Takes every point back to where it was. The scale must not be 0.</summary>
    public Similarity Inverse => new(MapBack((0, 0)), -angle, 1 / scale);

    public static Similarity MoveBy(Point offset) => new(offset, 0, 1);

    /// <summary>Scales about a point, which stays where it is.</summary>
    public static Similarity ScaleAbout(Point point, double scale) => new((1 - scale) * point, 0, scale);

    public Point Map(Point point) =>
        center + new Point(_cos * point.X - _sin * point.Y, _sin * point.X + _cos * point.Y);

    /// <summary>The point that is mapped to this one. The scale must not be 0.</summary>
    public Point MapBack(Point point) => MapBackArrow(point - center);

    /// <summary>The arrow that is mapped to this one, whatever the center is.</summary>
    public Point MapBackArrow(Point arrow) => arrow.Rotated(-angle) / scale;

    /// <summary>Whether it takes everything to the same place as another one, but for rounding.</summary>
    public bool IsNear(Similarity other) =>
        center.IsNear(other.Center) && Map((1, 0)).IsNear(other.Map((1, 0)));

    /// <summary>
    /// Part of the way to another one. All points go in straight lines if the angles are the same. A t outside of 0 to
    /// 1 can make it very small, but turns nothing inside out.
    /// </summary>
    public static Similarity Lerp(Similarity from, Similarity to, double t) => new(
        Point.Lerp(from.Center, to.Center, t),
        double.Lerp(from.Angle, to.Angle, t),
        Math.Max(SmallestScale, double.Lerp(from.Scale, to.Scale, t)));

    /// <summary>
    /// What turns this one into another size and angle, and takes a point from where it has it to somewhere else.
    /// </summary>
    /// <param name="other">The size and the angle.</param>
    /// <param name="point">In the coordinates before this one.</param>
    /// <param name="target">Where the point goes.</param>
    public Similarity To(Similarity other, Point point, Point target)
    {
        var change = new Similarity((0, 0), other.Angle - angle, other.Scale / scale);

        return new Similarity(target - change.Map(Map(point)), change.Angle, change.Scale);
    }

    /// <summary>Another one first, and then this.</summary>
    public Similarity After(Similarity first) =>
        new(Map(first.Center), angle + first.Angle, scale * first.Scale);
}

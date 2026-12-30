namespace Covary.Animate.Geometry;

/// <summary>
/// A cubic Bezier curve. It leaves the first point in the direction of the first control point, and arrives at the last
/// one from the direction of the second.
/// </summary>
internal readonly record struct Bezier(Point From, Point Control1, Point Control2, Point To)
{
    /// <summary>Whether it was made as a straight line.</summary>
    public bool IsStraight => Control1 == From && Control2 == To;

    public static Bezier Straight(Point from, Point to) => new(from, from, to, to);

    /// <summary>The point at t, from 0 at the start to 1 at the end.</summary>
    public Point At(double t)
    {
        // each weight is a term of (s + t)^3, and those add up to 1
        var s = 1 - t;

        return s * s * s * From + 3 * s * s * t * Control1 + 3 * s * t * t * Control2 + t * t * t * To;
    }

    /// <summary>
    /// How many equal steps of t it takes until straight lines between the points stay within a distance of the curve.
    /// </summary>
    public int StepsWithin(double distance)
    {
        // a chord over a step h is at most h^2 / 8 times the second derivative away, and that is at most 6 times the
        // larger of these two
        var bend = Math.Max((From - 2 * Control1 + Control2).Length, (Control1 - 2 * Control2 + To).Length);

        return Math.Max(1, (int)Math.Ceiling(Math.Sqrt(6 * bend / (8 * distance))));
    }

    /// <summary>
    /// The same curve somewhere else. This is exact if the map is linear, or linear with a shift, as the weights add up
    /// to 1.
    /// </summary>
    public Bezier Map(Func<Point, Point> map) => new(map(From), map(Control1), map(Control2), map(To));
}

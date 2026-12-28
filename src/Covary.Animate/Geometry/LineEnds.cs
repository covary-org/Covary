using Covary.Animate.Timeline;

namespace Covary.Animate.Geometry;

/// <summary>
/// The two ends of a straight line. The thing keeps only the arrow from its middle to its second end, and the ends on
/// the canvas follow from that and its <see cref="Placement"/>. So they are right however it has moved.
/// </summary>
internal sealed class LineEnds(Properties properties, Placement placement, Point from, Point to)
{
    private readonly Track<Point> _half = properties.Add("Ends", (to - from) / 2, Point.Lerp);

    public Point From
    {
        get => placement.ToCanvas.Map(-_half.Now);
        set { Point.CheckFlat(value, nameof(From)); Put(value, To); }
    }

    public Point To
    {
        get => placement.ToCanvas.Map(_half.Now);
        set { Point.CheckFlat(value, nameof(To)); Put(From, value); }
    }

    /// <summary>Both, as points of the thing.</summary>
    public Point[] Own => [-_half.Now, _half.Now];

    /// <summary>The point halfway. Throws if an end cannot be put on a flat canvas.</summary>
    public static Point Middle(Point from, Point to)
    {
        Point.CheckFlat(from, nameof(from));
        Point.CheckFlat(to, nameof(to));

        return (from + to) / 2;
    }

    private void Put(Point from, Point to)
    {
        placement.Center = Middle(from, to);

        // the arrow to the end is worked out for the angle and scale of now, and would lead elsewhere with others
        placement.KeepAngleAndScale();
        _half.Now = placement.ToCanvas.MapBack(to);
    }
}

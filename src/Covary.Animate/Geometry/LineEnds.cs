using Covary.Animate.Following;
using Covary.Animate.Timeline;

namespace Covary.Animate.Geometry;

/// <summary>
/// The two ends of a straight line. The thing keeps only the arrow from its middle to its second end, and the ends on
/// the canvas follow from that and its <see cref="Placement"/>. So they are right however it has moved.
/// </summary>
internal sealed class LineEnds
{
    private readonly Placement _placement;
    private readonly Track<Point> _half;
    private readonly Joint? _joint;

    /// <summary>Between two points of the canvas or, if there is a joint, between the things that it joins.</summary>
    public LineEnds(Properties properties, Placement placement, Point from, Point to, Joint? joint)
    {
        _placement = placement;
        _half = properties.Add("Ends", (to - from) / 2, Point.Lerp);
        _joint = joint;
    }

    public Point From
    {
        get => _placement.OnCanvas.Map(-Half);
        set { Point.CheckFlat(value, nameof(From)); Put(value, To); }
    }

    public Point To
    {
        get => _placement.OnCanvas.Map(Half);
        set { Point.CheckFlat(value, nameof(To)); Put(From, value); }
    }

    /// <summary>Both, as points of the thing.</summary>
    public Point[] Own => [-Half, Half];

    private Point Half => _joint?.Half ?? _half.Now;

    /// <summary>The point halfway. Throws if an end cannot be put on a flat canvas.</summary>
    public static Point Middle(Point from, Point to)
    {
        Point.CheckFlat(from, nameof(from));
        Point.CheckFlat(to, nameof(to));

        return (from + to) / 2;
    }

    private void Put(Point from, Point to)
    {
        var placement = _placement.Free;
        placement.SetCenter(Middle(from, to));

        // the arrow to the end is worked out for the angle and scale of now, and would lead elsewhere with others
        placement.KeepAngleAndScale();
        _half.Now = placement.ToCanvas.MapBack(to);
    }
}

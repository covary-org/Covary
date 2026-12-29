using Covary.Animate.Following;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// The two ends of a straight line. The thing keeps only the arrow from its middle to its second end, and the ends on
/// the canvas follow from that and its <see cref="Placement"/>. So they are right however it has moved.
/// </summary>
internal sealed class LineEnds
{
    private readonly Properties _properties;
    private readonly Drawable _line;
    private readonly Track<Point> _half;

    /// <summary>Between two points of the canvas or, if there is a joint, between the things that it joins.</summary>
    public LineEnds(Drawable line, Properties properties, Point from, Point to, Joint? joint)
    {
        from.CheckIsOn(line.Canvas, nameof(from));
        to.CheckIsOn(line.Canvas, nameof(to));

        _properties = properties;
        _line = line;
        _half = properties.Add("Ends", (to - from) / 2, Point.Lerp);
        Joint = joint;
    }

    /// <summary>What it follows, or null if it has ends of its own.</summary>
    public Joint? Joint { get; }

    public Point From
    {
        get => _properties.BeforeBinding(() => End(-1), nameof(From));
        set
        {
            Point.CheckFinite(value, nameof(From));
            value.CheckIsOn(_line.Canvas, nameof(From));
            _properties.BeforeBinding(() => Put(value, End(1)));
            _properties.Draft?.Note(nameof(From));
        }
    }

    public Point To
    {
        get => _properties.BeforeBinding(() => End(1), nameof(To));
        set
        {
            Point.CheckFinite(value, nameof(To));
            value.CheckIsOn(_line.Canvas, nameof(To));
            _properties.BeforeBinding(() => Put(End(-1), value));
            _properties.Draft?.Note(nameof(To));
        }
    }

    /// <summary>Both, as points of the thing.</summary>
    public Point[] Own => [-Half, Half];

    private Point Half => Joint?.Half ?? _half.Now;

    /// <summary>The point halfway. Throws if an end cannot be put on a flat canvas.</summary>
    public static Point Middle(Point from, Point to)
    {
        Point.CheckFinite(from, nameof(from));
        Point.CheckFinite(to, nameof(to));

        return (from + to) / 2;
    }

    /// <summary>The change that takes both ends somewhere else. Throws if they follow two things.</summary>
    public Action<Timing> MoveTo(Point from, Point to)
    {
        Point.CheckFinite(from, nameof(from));
        Point.CheckFinite(to, nameof(to));
        _ = _line.Placement.Free; // throws if they do

        return timing => _properties.Change(() => (From, To) = (from, to), timing);
    }

    private Point End(int side) => _line.PlaceToGoBy.OnCanvas.Map(side * Half);

    private bool Put(Point from, Point to)
    {
        var placement = _line.Placement.Free;
        placement.SetCenter(Middle(from, to));

        // the arrow to the end is worked out for the angle and scale of now, and would lead elsewhere with others
        placement.KeepAngleAndScale();
        _half.Now = placement.ToCanvas.MapBack(to);

        return true;
    }
}

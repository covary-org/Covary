using Covary.Animate.Morphing;
using Covary.Animate.Placing;
using Covary.Animate.Timeline;

namespace Covary.Animate.Shapes;

/// <summary>
/// The points of a curve or a polygon. The thing keeps them around its middle, and where they are on the canvas follows
/// from its <see cref="Placement"/>.
/// </summary>
internal sealed class ShapePoints
{
    private readonly Properties _properties;
    private readonly Placement _placement;
    private readonly Track<Point[]> _own;
    private readonly LastResult<(Point[] From, Point[] To), Correspondence> _correspondence;

    /// <param name="properties">Of the thing.</param>
    /// <param name="placement">Of the thing, whose center is the middle of the points.</param>
    /// <param name="points">On the canvas, before anything has happened to the thing.</param>
    /// <param name="isClosed">Whether the last one is joined to the first.</param>
    /// <param name="isOrdered">Whether one sees in which direction they go, as with dashes.</param>
    public ShapePoints(
        Properties properties, Placement placement, Point[] points, bool isClosed, Func<bool> isOrdered)
    {
        _properties = properties;
        _placement = placement;
        _correspondence = new LastResult<(Point[] From, Point[] To), Correspondence>(it => Correspondence.Between(
            new MeasuredLine(it.From, isClosed), new MeasuredLine(it.To, isClosed), isOrdered(), isOrdered()));

        var middle = Middle(points);
        _own = properties.Add<Point[]>("ChangeTo", [.. points.Select(point => point - middle)], Mix);
    }

    /// <summary>As the thing sees them now, around its middle.</summary>
    public Point[] Own => _own.Now;

    /// <summary>The middle of the box around them, which is the center of the thing.</summary>
    public static Point Middle(Point[] points) => Box.Around(points).Center;

    /// <summary>The change to other points of the canvas, of which there can be more or fewer.</summary>
    public Action<Timing> ChangeTo(Point[] points)
    {
        var placement = _placement.Free;

        return timing => _properties.Change(
            () =>
            {
                placement.SetCenter(Middle(points));

                // the points are worked out for the angle and scale of now, and would lead elsewhere with others
                placement.KeepAngleAndScale();
                _own.Now = [.. points.Select(placement.ToCanvas.MapBack)];
            },
            timing);
    }

    /// <summary>
    /// For a copy that has just been made. Halfway to other points, the middle of the box around them is a little off
    /// the center of the thing.
    /// </summary>
    public void StartLike(ShapePoints original) => _own.StartAt(original.Own);

    private Point[] Mix(Point[] from, Point[] to, double fraction) => fraction switch
    {
        0 => from,
        1 => to,
        _ => _correspondence.For((from, to)).At(from, to, fraction),
    };
}

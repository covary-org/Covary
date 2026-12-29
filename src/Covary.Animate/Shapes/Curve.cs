using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>A line through many points, joined in order.</summary>
public sealed class Curve : Shape
{
    private readonly ShapePoints _points;
    private readonly Track<double> _lineWidth;
    private readonly bool _isDashed;
    private readonly bool _hasHead;

    internal Curve(ICanvas canvas, Point[] points, SceneColor color, double lineWidth, bool dashed, bool arrow)
        : base(canvas, ShapePoints.Middle(points), color)
    {
        _points = new ShapePoints(Properties, Placement, points, isClosed: false, () => dashed || arrow);
        _lineWidth = Properties.Add(nameof(LineWidth), lineWidth, double.Lerp, ValueChecks.CheckPositive);
        _isDashed = dashed;
        _hasHead = arrow;
    }

    /// <summary>In 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    /// <summary>
    /// Where the point is now that lies a fraction of the way along it, from 0 to 1. Half is halfway along its length.
    /// </summary>
    public Point At(double fraction)
    {
        fraction = Easing.WithoutRounding(fraction);
        ValueChecks.CheckFromZeroToOne(fraction, nameof(fraction));

        var points = _points.Own;

        var last = Polyline.FirstPart(points, fraction * Polyline.Length(points))[^1];

        return PlaceToGoBy.OnCanvas.Map(last).ReadOn(Canvas);
    }

    /// <summary>
    /// Bends it into the line through other points of its canvas, of which there can be more or fewer. Its Center goes
    /// to the middle of those. Throws if it moves, turns or grows meanwhile, or if there are fewer than two.
    /// </summary>
    public Animation ChangeTo(IEnumerable<Point> points) =>
        MakeChange(nameof(ChangeTo), _points.ChangeTo(Polyline.Check(points, atLeast: 2, nameof(points))));

    internal override IReadOnlyList<Piece> OwnPieces() =>
        [new Line(_points.Own, new Stroke(Color, LineWidth, _isDashed ? 1 : 0), _hasHead ? 1 : 0)];

    /// <summary>One part after the other, if axes have cut it into several.</summary>
    internal override IEnumerable<Piece> PiecesDrawn(double zoom, double fraction) =>
        Pen.FirstPartInTurn([.. PiecesOnPicture(zoom)], fraction);

    internal override Drawable CopyShape(Copier copier)
    {
        var copy = new Curve(copier.CopyOrSame(Canvas), _points.Own, Color, LineWidth, _isDashed, _hasHead);
        copy._points.StartLike(_points);

        return copy;
    }
}

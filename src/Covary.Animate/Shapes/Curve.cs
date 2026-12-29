using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>A line through many points, joined in order.</summary>
public sealed class Curve : Shape
{
    private readonly Point[] _points;
    private readonly Track<double> _lineWidth;
    private readonly bool _isDashed;
    private readonly bool _hasHead;

    internal Curve(ICanvas canvas, Point[] points, SceneColor color, double lineWidth, bool dashed, bool arrow)
        : this(canvas, points, Box.Around(points).Center, color, lineWidth, dashed, arrow)
    {
    }

    private Curve(
        ICanvas canvas,
        Point[] points,
        Point middle,
        SceneColor color,
        double lineWidth,
        bool dashed,
        bool arrow)
        : base(canvas, middle, color)
    {
        _points = [.. points.Select(point => point - middle)];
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

        return Placement.OnCanvas.Map(Polyline.FirstPart(_points, fraction * Polyline.Length(_points))[^1]);
    }

    internal override IReadOnlyList<Piece> OwnPieces() =>
        [new Line(_points, new Stroke(Color, LineWidth, _isDashed ? 1 : 0), _hasHead ? 1 : 0)];

    internal override Drawable CopyShape(Copier copier) =>
        new Curve(copier.CopyOrSame(Canvas), _points, Color, LineWidth, _isDashed, _hasHead);
}

using Covary.Animate.Drawing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>All points at one distance from a center.</summary>
public sealed class Circle : FilledShape
{
    // drawn with this many corners. On a circle as high as a 1080p film, no side is a twentieth of a pixel off
    private const int Corners = 256;

    // close up it needs more. A side is off by the radius over the square of their number, so the square root of the
    // zoom keeps that the same. Closer than this one sees them, but there would be too many to draw
    private const double ClosestZoom = 10_000;

    private readonly Track<double> _radius;

    internal Circle(
        ICanvas canvas,
        Point center,
        double radius,
        SceneColor? fill,
        SceneColor? outline,
        double? lineWidth = null,
        bool dashed = false)
        : base(canvas, center, fill, outline, lineWidth, dashed) =>
        _radius = Properties.Add(nameof(Radius), radius, double.Lerp, ValueChecks.CheckNotNegative);

    /// <summary>In the units of its canvas, before Scale makes it larger. Throws if it is below 0.</summary>
    public double Radius { get => _radius.Now; set => _radius.Now = value; }

    internal override IReadOnlyList<Piece> PiecesUpClose(double zoom) =>
        PiecesAround(CornersOf(Corners * (int)Math.Ceiling(Math.Sqrt(Math.Clamp(zoom, 1, ClosestZoom)))));

    private protected override IReadOnlyList<Point> OwnCorners() => CornersOf(Corners);

    private protected override FilledShape CopyOutline(Copier copier) =>
        new Circle(copier.CopyOrSame(Canvas), (0, 0), Radius, Fill, Outline);

    private IReadOnlyList<Point> CornersOf(int count)
    {
        var radius = Radius;

        return [.. Enumerable.Range(0, count).Select(k => Point.Polar(radius, 2 * Math.PI * k / count))];
    }
}

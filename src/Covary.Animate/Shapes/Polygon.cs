using Covary.Animate.Staging;

namespace Covary.Animate.Shapes;

/// <summary>A shape with straight sides, and a corner at each of its points.</summary>
public sealed class Polygon : FilledShape
{
    private readonly Point[] _corners;

    internal Polygon(
        ICanvas canvas,
        Point[] corners,
        SceneColor? fill,
        SceneColor? outline,
        double? lineWidth = null,
        bool dashed = false)
        : base(canvas, Box.Around(corners).Center, fill, outline, lineWidth, dashed)
    {
        var middle = Box.Around(corners).Center;

        _corners = [.. corners.Select(corner => corner - middle)];
    }

    private protected override IReadOnlyList<Point> OwnCorners() => _corners;

    private protected override FilledShape CopyOutline(Copier copier) =>
        new Polygon(copier.CopyOrSame(Canvas), _corners, Fill, Outline);
}

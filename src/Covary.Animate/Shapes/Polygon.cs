using Covary.Animate.Geometry;
using Covary.Animate.Placing;
using Covary.Animate.Staging;

namespace Covary.Animate.Shapes;

/// <summary>A shape with straight sides, and a corner at each of its points.</summary>
public sealed class Polygon : FilledShape
{
    private readonly ShapePoints _corners;

    internal Polygon(
        ICanvas canvas,
        Point[] corners,
        SceneColor? fill,
        SceneColor? outline,
        double? lineWidth = null,
        bool dashed = false)
        : base(canvas, ShapePoints.Middle(corners), fill, outline, lineWidth, dashed) =>
        _corners = new ShapePoints(Properties, Placement, corners, isClosed: true, () => IsDashed);

    /// <summary>
    /// Bends it into a polygon with other corners, of which there can be more or fewer. They are points of its canvas,
    /// and its Center goes to the middle of them. Throws if it moves, turns or grows meanwhile, or if there are fewer
    /// than three.
    /// </summary>
    public Animation ChangeTo(IEnumerable<Point> corners) =>
        MakeChange(nameof(ChangeTo), _corners.ChangeTo(Polyline.Check(corners, atLeast: 3, nameof(corners))));

    private protected override IReadOnlyList<Point> OwnCorners() => _corners.Own;

    private protected override FilledShape CopyOutline(Copier copier)
    {
        var copy = new Polygon(copier.CopyOrSame(Canvas), _corners.Own, Fill, Outline);
        copy._corners.StartLike(_corners);

        return copy;
    }
}

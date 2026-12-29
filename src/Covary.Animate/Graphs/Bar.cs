using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Graphs;

/// <summary>
/// A bar that stands on 0 and goes up to its height, or down if that is below 0. It stays on 0 when the height changes,
/// which a <see cref="Rectangle"/> would not. Draw and Grow let it rise from there.
/// </summary>
public sealed class Bar : FilledShape
{
    private readonly Track<double> _height;

    // from the foot to the middle that it was made with, which its points are counted from
    private readonly double _middle;

    internal Bar(FlatCoordinates canvas, double x, double width, double height, SceneColor? fill)
        : this(canvas, new Point(x, height / 2), width, height, fill, outline: null, height / 2)
    {
    }

    private Bar(
        ICanvas canvas,
        Point center,
        double width,
        double height,
        SceneColor? fill,
        SceneColor? outline,
        double middle)
        : base(canvas, center, fill, outline)
    {
        Width = width;
        _middle = middle;
        _height = Properties.Add(nameof(Height), height, double.Lerp, ValueChecks.CheckFinite);
    }

    /// <summary>In the units of its axes, before Scale.</summary>
    public double Width { get; }

    /// <summary>
    /// How far its end is above 0, before it has moved or grown. Its Center stays where it was made: halfway up. Throws
    /// unless it is finite.
    /// </summary>
    public double Height { get => _height.Now; set => _height.Now = value; }

    internal override bool IsDrawnWithLabels => true;

    /// <summary>Its foot.</summary>
    internal override Point GrowsFrom => Placement.OnScene.Map((0, -_middle));

    internal override IEnumerable<Piece> PiecesDrawn(double zoom, double fraction) =>
        PutOnScene(PiecesAround(CornersAt(fraction * Height)));

    internal void ChangeHeight(double height, Timing timing) => _height.ChangeTo(height, timing);

    private protected override IReadOnlyList<Point> OwnCorners() => CornersAt(Height);

    private protected override FilledShape CopyOutline(Copier copier) =>
        new Bar(copier.CopyOrSame(Canvas), (0, 0), Width, Height, Fill, Outline, _middle);

    private Point[] CornersAt(double height)
    {
        var (x, foot, top) = (Width / 2, -_middle, height - _middle);

        return [(-x, foot), (x, foot), (x, top), (-x, top)];
    }
}

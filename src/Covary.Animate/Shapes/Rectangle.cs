using Covary.Animate.Following;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// A rectangle, placed by its middle, which stays there when the width or the height changes. One that goes round
/// something has its place and its size from that.
/// </summary>
public sealed class Rectangle : FilledShape
{
    // null if it has a place and a size of its own
    private readonly Frame? _frame;
    private readonly Track<double> _width;
    private readonly Track<double> _height;

    internal Rectangle(
        ICanvas canvas,
        Point center,
        double width,
        double height,
        SceneColor? fill,
        SceneColor? outline,
        double? lineWidth = null,
        bool dashed = false,
        Frame? frame = null)
        : base(canvas, center, fill, outline, lineWidth, dashed, frame)
    {
        _frame = frame;
        _width = Properties.Add(nameof(Width), width, double.Lerp, ValueChecks.CheckNotNegative);
        _height = Properties.Add(nameof(Height), height, double.Lerp, ValueChecks.CheckNotNegative);
    }

    /// <summary>
    /// In the units of its canvas, before Scale makes it larger. Throws if it is below 0. Round something, it is in
    /// units of the scene and cannot be set.
    /// </summary>
    public double Width { get => _frame?.Width ?? _width.Now; set => SetSize(_width, value); }

    /// <summary>How high it is, in the units of its canvas and before Scale, with the rules of the width.</summary>
    public double Height { get => _frame?.Height ?? _height.Now; set => SetSize(_height, value); }

    private protected override IReadOnlyList<Point> OwnCorners()
    {
        var (x, y) = (Width / 2, Height / 2);

        return [(-x, -y), (x, -y), (x, y), (-x, y)];
    }

    private protected override FilledShape CopyOutline(Copier copier) => new Rectangle(
        copier.CopyOrSame(Canvas), (0, 0), Width, Height, Fill, Outline, frame: _frame?.Copy(copier));

    private void SetSize(Track<double> size, double value)
    {
        _ = Placement.Free; // throws if it goes round something
        size.Now = value;
    }
}

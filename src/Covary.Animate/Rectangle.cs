using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>A rectangle, placed by its middle. It stays there when the width or the height changes.</summary>
public sealed class Rectangle : FilledShape
{
    private readonly Track<double> _width;
    private readonly Track<double> _height;

    internal Rectangle(
        ICanvas canvas,
        Point center,
        double width,
        double height,
        SceneColor? fill,
        SceneColor? outline)
        : base(canvas, center, fill, outline)
    {
        _width = Properties.Add(nameof(Width), width, double.Lerp, ValueChecks.CheckNotNegative);
        _height = Properties.Add(nameof(Height), height, double.Lerp, ValueChecks.CheckNotNegative);
    }

    /// <summary>In the units of its canvas, before Scale makes it larger. Throws if it is below 0.</summary>
    public double Width { get => _width.Now; set => _width.Now = value; }

    /// <summary>In the units of its canvas, before Scale makes it larger. Throws if it is below 0.</summary>
    public double Height { get => _height.Now; set => _height.Now = value; }

    private protected override IReadOnlyList<Point> OwnCorners()
    {
        var (x, y) = (Width / 2, Height / 2);

        return [(-x, -y), (x, -y), (x, y), (-x, y)];
    }
}

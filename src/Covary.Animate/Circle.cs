using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>All points at one distance from a center.</summary>
public sealed class Circle : FilledShape
{
    // drawn with this many corners. On a circle as high as a 1080p film, no side is a twentieth of a pixel off
    private const int Corners = 256;

    private static readonly Point[] Unit =
        [.. Enumerable.Range(0, Corners).Select(k => Point.Polar(1, 2 * Math.PI * k / Corners))];

    private readonly Track<double> _radius;

    internal Circle(ICanvas canvas, Point center, double radius, SceneColor? fill, SceneColor? outline)
        : base(canvas, center, fill, outline) =>
        _radius = Properties.Add(nameof(Radius), radius, double.Lerp, ValueChecks.CheckNotNegative);

    /// <summary>In the units of its canvas, before Scale makes it larger. Throws if it is below 0.</summary>
    public double Radius { get => _radius.Now; set => _radius.Now = value; }

    private protected override IReadOnlyList<Point> OwnCorners()
    {
        var radius = Radius;

        return [.. Unit.Select(point => radius * point)];
    }
}

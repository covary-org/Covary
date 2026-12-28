using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Geometry;

/// <summary>
/// Where a thing is on its canvas. The thing keeps its points around its middle, which is (0, 0) to them. Its center,
/// angle and scale take them to the canvas, and nothing else moves a thing.
/// </summary>
internal sealed class Placement(Properties properties, Point center)
{
    private readonly Track<Point> _center =
        properties.Add(nameof(Center), center, Point.Lerp, Point.CheckFlat);

    private readonly Track<double> _angle =
        properties.Add(nameof(Angle), 0.0, double.Lerp, ValueChecks.CheckFinite);

    private readonly Track<double> _scale =
        properties.Add(nameof(Scale), 1.0, double.Lerp, ValueChecks.CheckPositive);

    public Point Center { get => _center.Now; set => _center.Now = value; }

    public double Angle { get => _angle.Now; set => _angle.Now = value; }

    public double Scale { get => _scale.Now; set => _scale.Now = value; }

    /// <summary>Takes the points of the thing to its canvas, as it is now.</summary>
    public Similarity ToCanvas => new(Center, Angle, Scale);

    /// <summary>
    /// Leaves the angle and the scale as they are. This counts as a change of both, so nothing else can change them at
    /// the same time.
    /// </summary>
    public void KeepAngleAndScale()
    {
        Angle = _angle.Now;
        Scale = _scale.Now;
    }

    public void MoveTo(Point center, Timing timing) => _center.ChangeTo(center, timing);

    public void MoveBy(Point offset, Timing timing) =>
        _center.Change((from, fraction) => from + fraction * offset, timing);

    /// <summary>Rotates about a point of the canvas, or about the middle, which then stays free to move.</summary>
    public void Rotate(double angle, Point? about, Timing timing)
    {
        _angle.Change((from, fraction) => from + fraction * angle, timing);
        if (about is { } pivot)
            _center.Change((from, fraction) => pivot + (from - pivot).Rotated(fraction * angle), timing);
    }

    /// <summary>Scales about a point of the canvas, or about the middle, which then stays free to move.</summary>
    public void ScaleBy(double factor, Point? about, Timing timing)
    {
        _scale.Change((from, fraction) => from * double.Lerp(1, factor, fraction), timing);
        if (about is { } pivot)
            _center.Change((from, fraction) => pivot + double.Lerp(1, factor, fraction) * (from - pivot), timing);
    }
}

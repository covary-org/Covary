using Covary.Animate.Drawing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>A small round spot that marks a point. It stays round whatever happens to its canvas.</summary>
public sealed class Dot : Shape
{
    private readonly Track<double> _radius;

    internal Dot(ICanvas canvas, Point center, SceneColor color, double radius) : base(canvas, center, color) =>
        _radius = Properties.Add(nameof(Radius), radius, double.Lerp, ValueChecks.CheckNotNegative);

    /// <summary>In units of the scene, before Scale makes it larger. Throws if it is below 0.</summary>
    public double Radius { get => _radius.Now; set => _radius.Now = value; }

    internal override SceneColor? ColorInside => Color;

    internal override IReadOnlyList<Piece> OwnPieces() => [new Disc((0, 0), Radius / Canvas.Unit, Color)];

    internal override Drawable CopyShape(Copier copier) =>
        new Dot(copier.CopyOrSame(Canvas), (0, 0), Color, Radius);
}

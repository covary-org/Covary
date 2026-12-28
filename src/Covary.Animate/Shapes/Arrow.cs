using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// A straight line with a head at its end. One shorter than its head is all head, and one of no length is not drawn.
/// </summary>
public sealed class Arrow : Shape
{
    private readonly Joint? _joint;
    private readonly LineEnds _ends;
    private readonly Track<double> _lineWidth;

    /// <summary>Between two points or, if there is a joint, between the two things that it joins.</summary>
    internal Arrow(
        ICanvas canvas,
        Point from,
        Point to,
        SceneColor color,
        double lineWidth,
        Joint? joint = null)
        : base(canvas, LineEnds.Middle(from, to), color, joint)
    {
        _joint = joint;
        _ends = new LineEnds(Properties, Placement, from, to, joint);
        _lineWidth = Properties.Add(nameof(LineWidth), lineWidth, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>
    /// Where it starts now. Setting it leaves the other end where it is, and so moves the middle. It throws while the
    /// line moves, turns or grows, and if it follows two things. To change both ends at once, use MoveTo, or set both
    /// in one Change.
    /// </summary>
    public Point From { get => _ends.From; set => _ends.From = value; }

    /// <summary>Where it ends now. Setting it leaves From where it is, and works in the same way.</summary>
    public Point To { get => _ends.To; set => _ends.To = value; }

    /// <summary>In 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    /// <summary>Its tail.</summary>
    internal override Point GrowsFrom => Placement.OnScene.Map(_ends.Own[0]);

    /// <summary>Takes each end to a new place, in a straight line.</summary>
    public Animation MoveTo(Point from, Point to)
    {
        Point.CheckFlat(from, nameof(from));
        Point.CheckFlat(to, nameof(to));
        _ = Placement.Free; // throws if it follows two things

        return MakeChange(nameof(MoveTo), timing => Properties.Change(() => (From, To) = (from, to), timing));
    }

    internal override IReadOnlyList<Piece> OwnPieces() =>
        [new Line(_ends.Own, new Stroke(Color, LineWidth), HasHead: true)];

    internal override Drawable CopyShape(Copier copier) => new Arrow(
        copier.CopyOrSame(Canvas), _ends.Own[0], _ends.Own[1], Color, LineWidth, _joint?.Copy(copier));
}

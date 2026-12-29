using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// The point that something is held at. Words can be held at a side, which then stays where it is while they get longer
/// or larger, and a function can put it somewhere else each time. For anything else that point is its middle, and
/// stands still.
/// </summary>
/// <remarks>
/// It still turns and grows about its middle. If that is at M when it begins to, and the arm from the anchor to it is
/// a, then the anchor is at M - LRa from then on. R is how far it has been turned and grown, and L takes an arrow in it
/// to the one on its canvas, which is another one if that has been stretched. Longer words change none of M, L and a.
///
/// Nobody knows when a function that is bound turns it further. So while one says what R is, M is worked out for the
/// words of each moment, as if R were still what it was before.
/// </remarks>
/// <param name="stage">The one that the thing is on.</param>
/// <param name="properties">Of the thing.</param>
/// <param name="angle">Of the thing.</param>
/// <param name="scale">Of the thing.</param>
/// <param name="find">Where a function puts the anchor now, on its canvas or in its group.</param>
/// <param name="findArm">The arrow from the anchor to the middle now, before the thing was turned or grown.</param>
/// <param name="toCanvas">
/// Takes an arrow in it to the one between the same two places of its canvas, or of its group if it is in one.
/// </param>
/// <param name="name">Of the thing, for messages.</param>
/// <param name="mover">What else can move the middle, for messages.</param>
internal sealed class Anchor(
    Stage stage,
    Properties properties,
    Track<double> angle,
    Track<double> scale,
    Func<Point> find,
    Func<Point> findArm,
    Func<Point, Point> toCanvas,
    Func<string> name,
    string mover)
{
    private readonly Track<Pivot> _pivot =
        properties.AddSwitch("Anchor", new Pivot((0, 0), (0, 0), LinearMap.Identity));

    // whether a function says how far the thing is turned or grown now
    private bool IsTurnBound => angle.IsBoundAt(stage.Clock.Now) || scale.IsBoundAt(stage.Clock.Now);

    /// <summary>Where it is now, if the thing has not been moved.</summary>
    public Point Now => Read(() =>
    {
        var pivot = _pivot.Now;
        if (IsTurnBound) return find() + FindMiddle(pivot, track => track.Now) - ArmOnCanvas;

        return find() + (pivot.Arm == (0, 0) ? pivot.Middle : pivot.FindAnchor(angle.Now, scale.Now));
    });

    /// <summary>The arrow from it to the middle, before the thing was turned or grown.</summary>
    public Point Arm => Read(findArm);

    /// <summary>The same as it is now, on the canvas or in the group.</summary>
    public Point ArmOnCanvas => Read(
        () => toCanvas(new Similarity((0, 0), angle.Now, scale.Now).Map(findArm())));

    /// <summary>
    /// Lets the thing turn and grow about where its middle is now, or when a change starts that turns or grows it.
    /// </summary>
    public void TurnAboutMiddle(Timing? change)
    {
        var arm = Arm;
        var now = stage.Clock.Now;
        var pivot = _pivot.At(now);
        if (arm == (0, 0) && pivot.Arm == (0, 0)) return;

        var map = new LinearMap(Read(() => toCanvas((1, 0))), Read(() => toCanvas((0, 1))));
        if ((arm, map) == (pivot.Arm, pivot.ToCanvas)) return;

        // without what the function of a change has set already, as that is only there at its end
        var middle = Read(() => FindMiddle(_pivot.At(now), track => track.At(now)));
        var next = new Pivot(middle, arm, map);
        if (change is { } timing) _pivot.ChangeTo(next, Timing.Jump(timing.Start) with { Turn = timing.Turn });
        else _pivot.Now = next;
    }

    /// <summary>
    /// Runs before all bindings of the thing end, and lets it turn about where its middle is then.
    /// </summary>
    public void PrepareUnbind()
    {
        if (IsTurnBound) TurnAboutMiddle(change: null);
    }

    /// <summary>
    /// For a change that takes the middle to a fixed place. That is right only if the way from the anchor to the middle
    /// is the same once it is over, and nobody knows beforehand what a function will give. So it is checked then.
    /// </summary>
    /// <param name="timing">Of the change.</param>
    /// <param name="findMiddle">Where the middle is now, if the thing has not been moved.</param>
    public void KeepStill(Timing timing, Func<Point> findMiddle)
    {
        // the change goes by this one, also if something before its start is written later
        var before = stage.Clock.LetGo(findMiddle);

        stage.Expectations.CheckWhenReached(timing.End, () =>
        {
            var after = stage.Clock.At(timing.End, findMiddle);
            if (after.IsNear(before)) return;

            var way = after - before;
            throw new InvalidOperationException(
                $"The {name()} goes to a fixed place {timing}, but {mover} moves it by ({way.X:0.##}, {way.Y:0.##}) "
                + "meanwhile, so it would end somewhere else. MoveBy goes along with that");
        });
    }

    /// <summary>
    /// Where the middle is with the words as they are now. What a function says about the angle and the scale does not
    /// count, as the thing turns about this point.
    /// </summary>
    /// <param name="pivot">The one of now.</param>
    /// <param name="read">Reads the angle and the scale if they are not bound.</param>
    private Point FindMiddle(Pivot pivot, Func<Track<double>, double> read)
    {
        var (turned, grown) = (FindUnbound(angle), FindUnbound(scale));

        return pivot.FindAnchor(turned, grown) + toCanvas(new Similarity((0, 0), turned, grown).Map(findArm()));

        double FindUnbound(Track<double> track) =>
            track.IsBoundAt(stage.Clock.Now) ? track.BeforeBinding(stage.Clock.Now) : read(track);
    }

    private Point Read(Func<Point> read) => stage.Expectations.Read(
        read, (before, after) => before.IsNear(after), () => $"the place of the {name()}");

    /// <summary>
    /// What it turns about, the arrow from the anchor to that before it was turned or grown, and what takes such an
    /// arrow to the canvas.
    /// </summary>
    private readonly record struct Pivot(Point Middle, Point Arm, LinearMap ToCanvas)
    {
        public Point FindAnchor(double angle, double scale) =>
            Middle - ToCanvas.Map(new Similarity((0, 0), angle, scale).Map(Arm));
    }
}

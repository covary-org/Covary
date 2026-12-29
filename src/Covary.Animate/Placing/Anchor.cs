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
/// a, then the anchor is at M - Ra from then on, where R is how far it has been turned and grown. Longer words change
/// neither M nor a.
/// </remarks>
/// <param name="stage">The one that the thing is on.</param>
/// <param name="properties">Of the thing.</param>
/// <param name="turn">How far it has been turned and grown at a time.</param>
/// <param name="find">Where a function puts the anchor now, on its canvas or in its group.</param>
/// <param name="findArm">The arrow from the anchor to the middle now, before the thing was turned or grown.</param>
/// <param name="name">Of the thing, for messages.</param>
/// <param name="mover">What else can move the middle, for messages.</param>
internal sealed class Anchor(
    Stage stage,
    Properties properties,
    Func<Moment, Similarity> turn,
    Func<Point> find,
    Func<Point> findArm,
    Func<string> name,
    string mover)
{
    private readonly Track<Pivot> _pivot = properties.AddSwitch("Anchor", new Pivot((0, 0), (0, 0)));

    /// <summary>Where it is now, if the thing has not been moved.</summary>
    public Point Now => Read(() =>
    {
        var (middle, arm) = _pivot.Now;

        return find() + middle - (arm == (0, 0) ? arm : turn(stage.Clock.Now).Map(arm));
    });

    /// <summary>The arrow from it to the middle, before the thing was turned or grown.</summary>
    public Point Arm => Read(findArm);

    /// <summary>
    /// Lets the thing turn and grow about where its middle is now, or when a change starts that turns or grows it.
    /// </summary>
    public void TurnAboutMiddle(Timing? change)
    {
        var arm = Arm;
        if (arm == _pivot.At(stage.Clock.Now).Arm) return;

        var middle = Read(() =>
        {
            var pivot = _pivot.At(stage.Clock.Now);
            var turned = turn(stage.Clock.Now);

            return pivot.Middle - turned.Map(pivot.Arm) + turned.Map(arm);
        });
        var next = new Pivot(middle, arm);
        if (change is { } timing) _pivot.ChangeTo(next, Timing.Jump(timing.Start) with { Turn = timing.Turn });
        else _pivot.Now = next;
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

    private Point Read(Func<Point> read) => stage.Expectations.Read(
        read, (before, after) => before.IsNear(after), () => $"the place of the {name()}");

    /// <summary>What it turns about, and the arrow from the anchor to that before it was turned or grown.</summary>
    private readonly record struct Pivot(Point Middle, Point Arm);
}

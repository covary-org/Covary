using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// The point that something is held at. Words can be held at a side, which stays where it is while they get longer,
/// turn or grow, and a function can put it somewhere else each time. For anything else that point is its middle.
/// </summary>
/// <param name="stage">The one that the thing is on.</param>
/// <param name="find">Where it is on its canvas or in its group, if the thing has not been moved.</param>
/// <param name="findArm">The arrow from it to the middle, before the thing was turned or grown.</param>
/// <param name="name">Of the thing, for messages.</param>
/// <param name="mover">What else can move the middle, for messages.</param>
internal sealed class Anchor(
    Stage stage, Func<Point> find, Func<Point> findArm, Func<string> name, string mover)
{
    /// <summary>
    /// Whether it is for words. What moves the middle of those is known, so that a way to a fixed place can allow for
    /// it. A function can give anything.
    /// </summary>
    public bool IsOfWords { get; init; }

    /// <summary>Where it is now, if the thing has not been moved.</summary>
    public Point Now => Read(find);

    /// <summary>The arrow from it to the middle, before the thing was turned or grown.</summary>
    public Point Arm => Read(findArm);

    /// <summary>
    /// For a change that takes a point of the thing to a fixed place. That is right only if nothing else moves the
    /// point meanwhile, and what a function will give is not known beforehand. So it is checked once it is over.
    /// </summary>
    /// <param name="timing">Of the change.</param>
    /// <param name="findPoint">Where the point is now, if the thing has not been moved.</param>
    public void KeepStill(Timing timing, Func<Point> findPoint)
    {
        // the change goes by this one, also if something before its start is written later
        var before = stage.Clock.LetGo(findPoint);

        stage.Expectations.CheckWhenReached(timing.End, () =>
        {
            var after = stage.Clock.At(timing.End, findPoint);
            if (after.IsNear(before)) return;

            var way = after - before;
            throw new InvalidOperationException(
                $"The {name()} goes to a fixed place {timing}, but {mover} moves it by ({way.X:0.##}, {way.Y:0.##}) "
                + "meanwhile, so it would end somewhere else. MoveBy goes along with that");
        });
    }

    /// <summary>Reads a place that goes by the anchor, for a change that may start later.</summary>
    public Point Read(Func<Point> read) => stage.Expectations.Read(
        read, (before, after) => before.IsNear(after), () => $"the place of the {name()}");
}

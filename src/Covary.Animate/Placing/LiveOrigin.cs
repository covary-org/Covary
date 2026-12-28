using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// Where the function of a <see cref="Live"/> puts it, before anything else moves it. Its center goes on from there.
/// </summary>
/// <param name="stage">The one that it is on.</param>
/// <param name="find">Gives the place now, on its canvas.</param>
/// <param name="name">Of the Live, for messages.</param>
internal sealed class LiveOrigin(Stage stage, Func<Point> find, Func<string> name)
{
    // far below anything that can be seen, and far above rounding
    private const double Tolerance = 1e-9;

    public Point Now => find();

    /// <summary>
    /// For a change that takes the Live to a fixed place, which is right only if this is the same before and after.
    /// Nobody knows beforehand what the function will give, so it is checked as soon as the change is over.
    /// </summary>
    public void KeepStill(Timing timing) => stage.CheckWhenReached(timing.End, () =>
    {
        var (before, after) = (stage.Clock.At(timing.Start, find), stage.Clock.At(timing.End, find));
        if ((after - before).Length <= Tolerance) return;

        throw new InvalidOperationException(
            $"The {name()} goes to a fixed place {timing}, but its function takes it from ({before.X:0.##}, "
            + $"{before.Y:0.##}) to ({after.X:0.##}, {after.Y:0.##}) meanwhile, so it would end somewhere else. "
            + "MoveBy goes along with that");
    });
}

using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Graphs;
using Covary.Animate.Placing;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Following;

/// <summary>
/// The place beside something, for a thing that can still move, turn and grow there. It is worked out on the scene from
/// the boxes around both, each time it is read.
/// </summary>
/// <remarks>
/// The thing keeps its shape and stands upright, whatever happens to the target and to the plane that either is on. So
/// words can always be read.
/// </remarks>
internal sealed class Beside
{
    private readonly Drawable _thing;
    private readonly Side? _side;
    private double _gap;

    /// <param name="thing">What is put there.</param>
    /// <param name="target">What it is put beside.</param>
    /// <param name="side">Without one it is where a label looks best.</param>
    /// <param name="gap">The room between them, in units of the scene. Inside there is none.</param>
    /// <param name="isLabel">Whether it grows with the target, as if it were a part of that.</param>
    public Beside(Drawable thing, Drawable target, Side? side, double gap, bool isLabel)
    {
        if (side is { } given && !Enum.IsDefined(given))
            throw new ArgumentOutOfRangeException(nameof(side), side, "There is no such side");
        ValueChecks.CheckNotNegative(gap, nameof(gap));
        thing.Followers.CheckCanHave(target.Stage);
        FollowingOrder.CheckCanFollow(thing, target);
        target.Followers.Add(thing.Stage);

        _thing = thing;
        Target = target;
        _side = side;
        _gap = gap;
        IsLabel = isLabel;
    }

    public Drawable Target { get; }

    /// <summary>Whether it belongs to the target, and can never leave it.</summary>
    public bool IsLabel { get; }

    /// <summary>For messages, such as beside the Dot at (1, 2).</summary>
    public string Description => _side switch
    {
        Side.Above => $"above the {Target.Description}",
        Side.Below => $"below the {Target.Description}",
        Side.Inside => $"inside the {Target.Description}",
        _ => $"beside the {Target.Description}",
    };

    /// <summary>
    /// How many times larger it has become, and the gap with it. A label grows with its owner, and anything else only
    /// with a group that the target is in as well.
    /// </summary>
    public double Growth => GrowsWith?.Placement.Scale ?? 1;

    /// <summary>Whether what it is beside keeps its place on the picture, and the thing with it.</summary>
    public bool IsPinned => Memory.Once(this, nameof(IsPinned), () => Target.Placement.IsPinned);

    /// <summary>Takes the points of the thing to the scene, if it has not moved, turned or grown since.</summary>
    public Similarity ToScene => Memory.IsAssumed(this)
        ? new Similarity((0, 0), angle: 0, Scale)
        : _thing.Stage.Expectations.Read(
            () => Memory.Once(this, nameof(ToScene), Place),
            (before, after) => before.IsNear(after),
            () => $"the place {Description}");

    private Drawable? GrowsWith => IsLabel ? Target : _thing.Surroundings.FindGroupWith(Target);

    private ShortMemory Memory => _thing.Stage.Memory;

    /// <summary>How long a unit of the thing is on the scene.</summary>
    private double Scale
    {
        get
        {
            var canvas = _thing.Canvas;
            var scale = Growth * canvas.OnScene.Scale;

            // what is pinned keeps its size when the camera comes closer, and so does what is beside it
            return IsPinned && !canvas.IsPinned
                ? scale * canvas.Stage.Camera.FromPicture.Scale
                : scale;
        }
    }

    /// <summary>The place of a copy of the thing, beside the copy of the target if there is one.</summary>
    public Beside Copy(Drawable thing, Copier copier) =>
        new(thing, copier.CopyOrSame(Target), _side, _gap, IsLabel);

    /// <summary>For the copy of something in a group that has grown, if there is no copy of the group.</summary>
    public void StretchGap(double factor) => _gap *= factor;

    /// <summary>Throws if Growth changes in that time, or if something is told to change it later on.</summary>
    public void KeepGrowthStill(Timing timing)
    {
        if (GrowsWith?.Placement is FreePlacement placement) placement.KeepScaleStill(timing);
    }

    private Similarity Place()
    {
        // where the thing goes follows from its size, so that is measured as if it were at (0, 0)
        var (box, place) = Memory.Once(this, "Size", () => Memory.Assume(
            this, () => (_thing.Bounds, _thing.Placement.OnScene.Map((0, 0)))));

        // the box is what goes beside the target, and its middle may be somewhere else than the point of its place
        var middle = FindMiddle(box.Width, box.Height, _gap * Scale / _thing.Canvas.Unit);

        return new Similarity(middle - (box.Center - place), angle: 0, Scale);
    }

    /// <summary>Where the middle of a box goes, on the scene.</summary>
    private Point FindMiddle(double width, double height, double gap)
    {
        if (_side is null && Target.Contents.Seen is Arrow) return FindPlaceBeyondTip(width, height, gap);
        if (_side is null && Target.Contents.Seen is Curve or Graph)
        {
            // it can be cut into several lines, or be only a gap
            var ends = LinesOf(Target).SelectMany(line => new[] { line.Points[^1], line.Points[0] });

            return ends.DefaultIfEmpty(Target.Placement.CenterOnScene).MaxBy(end => end.X) + (gap + width / 2, 0);
        }

        var box = Target.Bounds;

        return box.Center + _side switch
        {
            Side.Inside => (0, 0),
            Side.Below => (0, -(box.Height + height) / 2 - gap),
            Side.Left => (-(box.Width + width) / 2 - gap, 0),
            Side.Right => ((box.Width + width) / 2 + gap, 0),
            _ => (0, (box.Height + height) / 2 + gap),
        };
    }

    private Point FindPlaceBeyondTip(double width, double height, double gap)
    {
        var line = LinesOf(Target).First().Points;
        var arrow = line[^1] - line[^2];
        var direction = arrow.Length > 0 ? arrow / arrow.Length : (0, 1);

        // how far the box reaches back from its middle, so that all of it is beyond the tip however the arrow turns
        var reach = (Math.Abs(direction.X) * width + Math.Abs(direction.Y) * height) / 2;

        return line[^1] + (gap + reach) * direction;
    }

    private static IEnumerable<Line> LinesOf(Drawable target) => target.PiecesOnScene().OfType<Line>();
}

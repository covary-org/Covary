using Covary.Animate.Staging;
using Covary.Numerics;

namespace Covary.Animate.Following;

/// <summary>
/// The straight line from the edge of one thing to the edge of another. It lies on the line through their middles, and
/// has no length if they touch.
/// </summary>
internal sealed class Joint : IFollowedPlace
{
    private readonly Drawable _from;
    private readonly Drawable _to;
    private readonly double _gap;

    public Joint(ICanvas canvas, Drawable from, Drawable to, double gap)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        from.Followers.Add(canvas.Stage);
        to.Followers.Add(canvas.Stage);
        if (from == to) throw new ArgumentException($"The {from.Description} cannot be joined to itself", nameof(to));
        ValueChecks.CheckNotNegative(gap, nameof(gap));

        _from = from;
        _to = to;
        _gap = gap;
    }

    public Point Middle => Ends is var (from, to) ? (from + to) / 2 : default;

    /// <summary>The arrow from the middle to the second end.</summary>
    public Point Half => Ends is var (from, to) ? (to - from) / 2 : default;

    public IReadOnlyList<Drawable> Followed => [_from, _to];

    public string Description => $"between the {_from.Description} and the {_to.Description}";

    private (Point From, Point To) Ends => _from.Stage.Expectations.Read(
        () => _from.Stage.Memory.Once(this, nameof(Ends), FindEnds),
        (before, after) => before.From.IsNear(after.From) && before.To.IsNear(after.To),
        () => $"the line {Description}");

    public Joint Copy(Copier copier) =>
        new(_from.Canvas, copier.CopyOrSame(_from), copier.CopyOrSame(_to), _gap);

    private (Point From, Point To) FindEnds()
    {
        // a Live can have nothing to show at some time, and then has no edge
        _from.CheckLimits();
        _to.CheckLimits();

        var (from, to) = (_from.Placement.CenterOnScene, _to.Placement.CenterOnScene);
        var distance = (to - from).Length;
        if (distance == 0) return (from, to);

        var direction = (to - from) / distance;
        var start = Edge.Distance(_from.PiecesOnScene(), from, direction) + _gap;
        var end = distance - Edge.Distance(_to.PiecesOnScene(), to, -direction) - _gap;

        // there is no room between them
        if (start >= end) start = end = (start + end) / 2;

        return (from + start * direction, from + end * direction);
    }
}

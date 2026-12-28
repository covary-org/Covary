namespace Covary.Animate.Geometry;

/// <summary>
/// What a plane has been through so far. While that was only matrices it is one itself, and straight lines stay
/// straight. After any other function it can only be asked where a point goes.
/// </summary>
internal sealed class PlaneMap
{
    private readonly Func<Point, Point> _map;

    private PlaneMap(LinearMap linear) => (Linear, _map) = (linear, linear.Map);

    private PlaneMap(Func<Point, Point> map) => _map = map;

    public static PlaneMap Identity { get; } = new(LinearMap.Identity);

    /// <summary>The matrix, or null once a function has been applied.</summary>
    public LinearMap? Linear { get; }

    public Point Map(Point point) => _map(point);

    /// <summary>Goes on with a matrix, or only part of the way.</summary>
    public PlaneMap Then(LinearMap next, double fraction) => Linear is { } so
        ? new PlaneMap(LinearMap.Lerp(so, next.After(so), fraction))
        : Then(next.Map, fraction);

    /// <summary>
    /// Goes on with any function. Each point moves in a straight line from where it is to where the function takes it.
    /// </summary>
    public PlaneMap Then(Func<Point, Point> next, double fraction)
    {
        // it has not begun, so what was a matrix still is one
        if (fraction == 0) return this;

        return new PlaneMap(point =>
        {
            var from = _map(point);
            var to = next(from);
            if (!double.IsFinite(to.X) || !double.IsFinite(to.Y))
            {
                throw new InvalidOperationException(
                    $"The function given to Apply takes ({from.X}, {from.Y}) to ({to.X}, {to.Y}), which is not a "
                    + "place. Give the plane limits that leave such points out");
            }

            return Point.Lerp(from, to, fraction);
        });
    }
}

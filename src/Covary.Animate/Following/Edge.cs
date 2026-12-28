using Covary.Animate.Drawing;

namespace Covary.Animate.Following;

/// <summary>Where one leaves a thing, going straight on from a point.</summary>
internal static class Edge
{
    // far below anything that can be seen on a picture 16 units wide, and far above rounding
    private const double Tolerance = 1e-9;

    /// <summary>
    /// How far it is to the last point of the thing in a direction of length 1. This is 0 if there is nothing that way.
    /// </summary>
    public static double Distance(IEnumerable<Piece> pieces, Point start, Point direction) =>
        pieces.Select(piece => Distance(piece, start, direction)).Append(0).Max();

    private static double Distance(Piece piece, Point start, Point direction) => piece switch
    {
        Disc disc => Distance(disc, start, direction),
        Area area => Distance(area.ClosedLine, start, direction),
        Line line => Distance(line.Points, start, direction),

        // a line that ended at the last letter on its way would run into a word
        Silhouette silhouette => Distance([.. silhouette.Extent, silhouette.Extent[0]], start, direction),
        _ => throw new NotSupportedException($"There is no edge for a {piece.GetType().Name}"),
    };

    private static double Distance(IReadOnlyList<Point> line, Point start, Point direction)
    {
        // seen from the start, along is how far a point is ahead, and side is how far it is to the left
        var last = 0.0;
        var (along, side) = Measure(line[0]);
        foreach (var point in line)
        {
            var (nextAlong, nextSide) = Measure(point);
            if (Math.Abs(nextSide) <= Tolerance)
                last = Math.Max(last, nextAlong);
            else if (side * nextSide < 0)
                last = Math.Max(last, double.Lerp(along, nextAlong, side / (side - nextSide)));

            (along, side) = (nextAlong, nextSide);
        }

        return last;

        (double Along, double Side) Measure(Point point) =>
            (direction.Dot(point - start), direction.Cross(point - start).Z);
    }

    private static double Distance(Disc disc, Point start, Point direction)
    {
        var along = direction.Dot(disc.Center - start);
        var side = direction.Cross(disc.Center - start).Z;

        return Math.Abs(side) > disc.Radius ? 0 : along + Math.Sqrt(disc.Radius * disc.Radius - side * side);
    }
}
